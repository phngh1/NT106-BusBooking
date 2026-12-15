using System.ComponentModel.DataAnnotations;
using System.Data;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Extensions;
using BusBooking.Server.Helpers;
using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers.Admin;

[ApiController]
[Route("api/admin/tickets")]
[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Support},{UserRoles.Staff}")]
public class AdminTicketsController : ControllerBase
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly BusBookingDbContext _db;
    private readonly ISeatLockService _seatLockService;
    private readonly ISeatBroadcaster _seatBroadcaster;
    private readonly IVietQrService _vietQrService;
    private readonly IShuttleLocationService _shuttleLocationService;

    public AdminTicketsController(
        BusBookingDbContext db,
        ISeatLockService seatLockService,
        ISeatBroadcaster seatBroadcaster,
        IVietQrService vietQrService,
        IShuttleLocationService shuttleLocationService)
    {
        _db = db;
        _seatLockService = seatLockService;
        _seatBroadcaster = seatBroadcaster;
        _vietQrService = vietQrService;
        _shuttleLocationService = shuttleLocationService;
    }

    // POST /api/admin/tickets/holds/{tripId}/seats/{seatId}: nhân viên quầy bấm chọn ghế thì giữ ghế ngay.
    [HttpPost("holds/{tripId:int}/seats/{seatId:int}")]
    public async Task<IActionResult> HoldSeat(int tripId, int seatId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int staffId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        bool open = await _db.Trips.AsNoTracking().AnyAsync(
            t => t.Id == tripId && t.Status == TripStatuses.Upcoming && t.DepartureTime > DateTime.Now, ct);
        if (!open)
            return Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé"));

        await _seatLockService.ReleaseExpiredLocksAsync(tripId, ct);

        var (outcome, heldUntil) = await _seatLockService.HoldSeatAsync(
            tripId, seatId, staffId, int.MaxValue, TimeSpan.FromMinutes(5), ct);

        return outcome switch
        {
            SeatHoldOutcome.Held => Ok(ApiResponse<SeatHoldResponseData>.Ok(
                new SeatHoldResponseData { SeatId = seatId, HeldUntil = heldUntil }, "Đã giữ ghế trong 5 phút")),
            _ => Conflict(ApiResponse.Fail("Ghế vừa có người khác chọn, vui lòng chọn ghế khác"))
        };
    }

    // DELETE /api/admin/tickets/holds/{tripId}/seats/{seatId}: bỏ chọn một ghế.
    [HttpDelete("holds/{tripId:int}/seats/{seatId:int}")]
    public async Task<IActionResult> ReleaseSeat(int tripId, int seatId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int staffId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        int released = await _seatLockService.ReleaseHoldsAsync(tripId, staffId, seatId, ct);
        return Ok(ApiResponse<int>.Ok(released, "Đã bỏ giữ ghế"));
    }

    // DELETE /api/admin/tickets/holds/{tripId}: đổi chuyến hoặc đóng hộp đặt vé thì nhả mọi ghế đang giữ.
    [HttpDelete("holds/{tripId:int}")]
    public async Task<IActionResult> ReleaseAllSeats(int tripId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int staffId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        int released = await _seatLockService.ReleaseHoldsAsync(tripId, staffId, null, ct);
        return Ok(ApiResponse<int>.Ok(released, $"Đã bỏ giữ {released} ghế"));
    }

    // 42. GET /api/admin/tickets
    [HttpGet]
    public async Task<IActionResult> GetTickets(
        [FromQuery] string? ticketCode,
        [FromQuery] int? tripId,
        [FromQuery] string? status,
        CancellationToken ct = default)
    {
        await _seatLockService.ReleaseExpiredLocksAsync(tripId, ct);

        // Ẩn vé hủy khi chưa từng thanh toán (hết hạn giữ ghế, đóng QR, thanh toán thất bại):
        // chỉ là đơn nháp bỏ dở, không phải vé "đã hủy" thật.
        var query = _db.Tickets.AsNoTracking()
            .Where(tk => !(tk.Status == TicketStatuses.Cancelled && tk.PaidAt == null));

        if (!string.IsNullOrWhiteSpace(ticketCode))
        {
            string codeFilter = ticketCode.Trim();
            query = query.Where(tk => tk.TicketCode.Contains(codeFilter));
        }

        if (tripId.HasValue && tripId.Value > 0)
        {
            query = query.Where(tk => tk.TripId == tripId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            string statusFilter = status.Trim();
            query = query.Where(tk => tk.Status == statusFilter);
        }

        int totalItems = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(tk => tk.CreatedAt)
            .ThenByDescending(tk => tk.Id)
            .Select(tk => new AdminTicketDto
            {
                TicketId = tk.Id,
                TicketCode = tk.TicketCode,
                TripCode = tk.Trip.TripCode,
                PassengerName = tk.PassengerName,
                SeatCode = tk.Seat.SeatCode,
                TotalAmount = tk.TotalAmount,
                Channel = tk.Channel,
                Status = tk.Status
            })
            .ToListAsync(ct);

        var paged = new PagedResult<AdminTicketDto>
        {
            Items = items,
            Page = 1,
            PageSize = items.Count,
            TotalItems = items.Count
        };

        return Ok(ApiResponse<PagedResult<AdminTicketDto>>.Ok(paged, "Thành công"));
    }

    // 43. GET /api/admin/tickets/{ticketId}
    [HttpGet("{ticketId:int}")]
    public async Task<IActionResult> GetTicketDetail(int ticketId, CancellationToken ct)
    {
        var ticket = await _db.Tickets
            .AsNoTracking()
            .Where(tk => tk.Id == ticketId)
            .Select(tk => new AdminTicketDetailDto
            {
                TicketId = tk.Id,
                OrderId = tk.OrderId,
                TicketCode = tk.TicketCode,
                Status = tk.Status,
                Channel = tk.Channel,
                PaymentMethod = tk.PaymentMethod,
                Trip = new TicketTripSummaryDto
                {
                    TripId = tk.Trip.Id,
                    TripCode = tk.Trip.TripCode,
                    RouteName = tk.Trip.Route.Origin + " - " + tk.Trip.Route.Destination,
                    DepartureTime = tk.Trip.DepartureTime,
                    VehiclePlate = tk.Trip.Vehicle.LicensePlate
                },
                SeatCode = tk.Seat.SeatCode,
                Passenger = new PassengerInfoDto
                {
                    Name = tk.PassengerName,
                    Phone = tk.PassengerPhone
                },
                PickupPoint = tk.PickupPoint.Name,
                DropoffPoint = tk.DropoffPoint.Name,
                ShuttleAddress = tk.ShuttleAddress,
                ShuttleDistanceKm = tk.ShuttleDistanceKm,
                TotalAmount = tk.TotalAmount,
                CancelledAt = tk.CancelledAt,
                CancelledByName = tk.CancelledByName,
                CancelReason = tk.CancelReason
            })
            .FirstOrDefaultAsync(ct);

        if (ticket == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy vé"));

        return Ok(ApiResponse<AdminTicketDetailDto>.Ok(ticket, "Thành công"));
    }

    // POST /api/admin/tickets/{ticketId}/cancel (Hủy một vé, trả ghế về trạng thái trống)
    // Bắt buộc nhập lý do; lưu lại ai hủy và lúc nào để tra cứu khi có khiếu nại.
    // Chỉ Admin và Support được phép hủy vé (Staff chỉ bán vé tại quầy).
    [HttpPost("{ticketId:int}/cancel")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Support}")]
    public async Task<IActionResult> CancelTicket(int ticketId, [FromBody] CancelTicketRequest? request, CancellationToken ct)
    {
        string reason = request?.Reason?.Trim() ?? string.Empty;
        if (reason.Length < 3)
            return BadRequest(ApiResponse.Fail("Vui lòng nhập lý do hủy vé (ít nhất 3 ký tự)"));
        if (reason.Length > 500)
            return BadRequest(ApiResponse.Fail("Lý do hủy vé tối đa 500 ký tự"));

        if (!User.TryGetUserId(out int staffUserId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var staff = await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == staffUserId)
            .Select(u => new { u.FullName, u.Role })
            .FirstOrDefaultAsync(ct);
        string staffName = staff == null ? $"#{staffUserId}" : $"{staff.FullName} ({staff.Role})";

        var strategy = _db.Database.CreateExecutionStrategy();
        var (errorResult, ticketTripId, ticketCode, seatCode) = await strategy.ExecuteAsync<(IActionResult? ErrorResult, int TripId, string TicketCode, string SeatCode)>(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            var ticket = await _db.Tickets
                .Include(tk => tk.Trip).ThenInclude(tr => tr.Route)
                .Include(tk => tk.Seat)
                .FirstOrDefaultAsync(tk => tk.Id == ticketId, ct);

            if (ticket == null)
            {
                await transaction.RollbackAsync(ct);
                return (NotFound(ApiResponse.Fail("Không tìm thấy vé")), 0, string.Empty, string.Empty);
            }

            if (ticket.Status == TicketStatuses.Cancelled)
            {
                await transaction.RollbackAsync(ct);
                return (Conflict(ApiResponse.Fail($"Vé {ticket.TicketCode} đã bị hủy trước đó")), 0, string.Empty, string.Empty);
            }

            if (ticket.Trip.Status != TripStatuses.Upcoming)
            {
                await transaction.RollbackAsync(ct);
                return (Conflict(ApiResponse.Fail($"Chuyến {ticket.Trip.TripCode} đang ở trạng thái \"{ticket.Trip.Status}\", không thể hủy vé")), 0, string.Empty, string.Empty);
            }

            if (ticket.Trip.DepartureTime <= DateTime.Now.AddHours(12))
            {
                await transaction.RollbackAsync(ct);
                return (BadRequest(ApiResponse.Fail("Chỉ được hủy vé trước giờ khởi hành ít nhất 12 tiếng")), 0, string.Empty, string.Empty);
            }

            ticket.Status = TicketStatuses.Cancelled;
            ticket.CancelledAt = DateTime.Now;
            ticket.CancelledByUserId = staffUserId;
            ticket.CancelledByName = staffName;
            ticket.CancelReason = reason;

            // Trả ghế nếu không còn vé hiệu lực nào khác đang giữ ghế này.
            bool seatStillUsed = await _db.Tickets.AnyAsync(
                tk => tk.SeatId == ticket.SeatId && tk.Id != ticket.Id && tk.Status != TicketStatuses.Cancelled, ct);
            if (!seatStillUsed)
            {
                ticket.Seat.Status = SeatStatuses.Available;
                ticket.Seat.LockedUntil = null;
                ticket.Seat.HeldByUserId = null;
            }

            // Nếu mọi vé trong đơn đều đã hủy thì hủy luôn đơn, để thanh toán đến muộn
            // không thể "hồi sinh" đơn này.
            if (ticket.OrderId.HasValue)
            {
                var order = await _db.Orders
                    .Include(o => o.Tickets)
                    .FirstOrDefaultAsync(o => o.Id == ticket.OrderId.Value, ct);
                if (order != null && order.Tickets.All(t => t.Status == TicketStatuses.Cancelled))
                    order.Status = TicketStatuses.Cancelled;
            }

            if (ticket.CustomerId.HasValue)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = ticket.CustomerId.Value,
                    Type = NotificationTypes.TicketCancelled,
                    Title = "Vé của bạn đã bị hủy",
                    Content = $"Vé {ticket.TicketCode} (ghế {ticket.Seat.SeatCode}) chuyến {ticket.Trip.TripCode} " +
                              $"({ticket.Trip.Route.Origin} - {ticket.Trip.Route.Destination}) khởi hành lúc " +
                              $"{ticket.Trip.DepartureTime:dd/MM/yyyy HH:mm} đã bị hủy bởi nhà xe. Lý do: {reason}",
                    IsRead = false,
                    CreatedAt = DateTime.Now
                });
            }

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (null, ticket.TripId, ticket.TicketCode, ticket.Seat.SeatCode);
        });

        if (errorResult != null)
            return errorResult;

        await _seatBroadcaster.SeatsChangedAsync(ticketTripId);

        return Ok(ApiResponse.Ok(null, $"Đã hủy vé {ticketCode} và trả ghế {seatCode}"));
    }

    // 45. POST /api/admin/tickets (Đặt vé trực tiếp tại quầy)
    [HttpPost]
    public async Task<IActionResult> CreateCounterTicket([FromBody] CounterBookingRequest request, CancellationToken ct)
    {
        var seatIds = BookingCodeHelper.NormalizeSeatIds(request.SeatIds);

        if (request.TripId <= 0 ||
            seatIds.Count == 0 ||
            request.PickupPointId <= 0 ||
            request.DropoffPointId <= 0 ||
            string.IsNullOrWhiteSpace(request.PassengerName) ||
            string.IsNullOrWhiteSpace(request.PassengerPhone))
        {
            return BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng"));
        }

        if (!BookingCodeHelper.IsValidPhone(request.PassengerPhone))
            return BadRequest(ApiResponse.Fail("Số điện thoại hành khách không hợp lệ"));

        string? normalizedEmail = null;
        if (!string.IsNullOrWhiteSpace(request.PassengerEmail))
        {
            normalizedEmail = request.PassengerEmail.Trim();
            if (!EmailValidator.IsValid(normalizedEmail))
                return BadRequest(ApiResponse.Fail("Định dạng email hành khách không hợp lệ"));
        }

        var trip = await _db.Trips
            .AsNoTracking()
            .FirstOrDefaultAsync(tr => tr.Id == request.TripId, ct);

        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        if (trip.Status != TripStatuses.Upcoming)
            return Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé"));

        if (trip.DepartureTime <= DateTime.Now)
            return Conflict(ApiResponse.Fail("Chuyến xe đã khởi hành, không thể bán vé"));

        var seatCodes = await _db.TripSeats
            .AsNoTracking()
            .Where(s => seatIds.Contains(s.Id) && s.TripId == request.TripId)
            .ToDictionaryAsync(s => s.Id, s => s.SeatCode, ct);
        if (seatCodes.Count != seatIds.Count)
            return NotFound(ApiResponse.Fail("Không tìm thấy ghế trên chuyến xe này"));

        bool validPickup = await _db.RoutePoints.AsNoTracking().AnyAsync(
            p => p.Id == request.PickupPointId && p.RouteId == trip.RouteId && p.Type == RoutePointTypes.Pickup, ct);
        bool validDropoff = await _db.RoutePoints.AsNoTracking().AnyAsync(
            p => p.Id == request.DropoffPointId && p.RouteId == trip.RouteId && p.Type == RoutePointTypes.Dropoff, ct);

        if (!validPickup || !validDropoff)
            return BadRequest(ApiResponse.Fail("Điểm đón hoặc điểm trả không hợp lệ cho tuyến xe"));

        string? shuttleAddress = string.IsNullOrWhiteSpace(request.ShuttleAddress) ? null : request.ShuttleAddress.Trim();
        double? shuttleLat = request.ShuttleLat;
        double? shuttleLng = request.ShuttleLng;
        double? shuttleDistanceKm = null;

        bool wantsShuttle = shuttleAddress != null || shuttleLat.HasValue || shuttleLng.HasValue;
        if (wantsShuttle)
        {
            if (shuttleAddress == null || !shuttleLat.HasValue || !shuttleLng.HasValue)
                return BadRequest(ApiResponse.Fail("Vui lòng chọn vị trí trung chuyển trên bản đồ và nhập địa chỉ đón"));

            var (ok, checkData, checkMsg) = await _shuttleLocationService.CheckShuttleRadiusAsync(
                request.PickupPointId, shuttleLat.Value, shuttleLng.Value, ct);
            if (!ok || checkData == null)
                return BadRequest(ApiResponse.Fail(checkMsg));
            if (!checkData.IsSupported)
                return BadRequest(ApiResponse.Fail(checkData.Message));

            shuttleDistanceKm = checkData.DistanceKm;
        }

        int? linkedCustomerId = null;
        if (normalizedEmail != null)
        {
            linkedCustomerId = await _db.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRoles.Customer && u.Email.ToLower() == normalizedEmail.ToLower())
                .Select(u => (int?)u.Id)
                .FirstOrDefaultAsync(ct);
        }

        await _seatLockService.ReleaseExpiredLocksAsync(request.TripId, ct);

        var now = DateTime.Now;

        // Truyền mã nhân viên để bán được chính những ghế mình đang giữ.
        int? staffUserId = User.TryGetUserId(out int staffId) ? staffId : null;

        bool isQrPayment = string.Equals(request.PaymentMethod?.Trim(), PaymentMethods.VietQR, StringComparison.OrdinalIgnoreCase);
        string chosenMethod = isQrPayment ? PaymentMethods.VietQR : PaymentMethods.Cash;
        string targetSeatStatus = isQrPayment ? SeatStatuses.Pending : SeatStatuses.Booked;
        DateTime? lockUntil = isQrPayment ? now.AddMinutes(10) : null;
        string targetOrderStatus = isQrPayment ? TicketStatuses.PendingPayment : TicketStatuses.Paid;
        DateTime? paidAt = isQrPayment ? null : now;
        decimal pricePerSeat = trip.Price + trip.Surcharge;
        string passengerName = request.PassengerName.Trim();
        string passengerPhone = request.PassengerPhone.Trim();

        var strategy = _db.Database.CreateExecutionStrategy();
        var (errorResult, order) = await strategy.ExecuteAsync<(IActionResult? ErrorResult, Order? CreatedOrder)>(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            var freshTrip = await _db.Trips
                .AsNoTracking()
                .Where(tr => tr.Id == request.TripId)
                .Select(tr => new { tr.Status, tr.DepartureTime })
                .FirstOrDefaultAsync(ct);
            if (freshTrip == null || freshTrip.Status != TripStatuses.Upcoming || freshTrip.DepartureTime <= DateTime.Now)
            {
                await transaction.RollbackAsync(ct);
                return (Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé")), null);
            }

            // Chiếm TẤT CẢ ghế trong cùng transaction: 1 ghế không còn trống là rollback toàn bộ.
            foreach (int seatId in seatIds)
            {
                bool acquired = await _seatLockService.TryAcquireSeatAsync(
                    request.TripId, seatId, targetSeatStatus, lockedUntil: lockUntil, now, holderUserId: staffUserId, ct);

                if (!acquired)
                {
                    await transaction.RollbackAsync(ct);
                    return (Conflict(ApiResponse.Fail($"Ghế {seatCodes[seatId]} không còn trống")), null);
                }
            }

            // Bán tại quầy: thu tiền mặt -> Đã thanh toán ngay; chọn VietQR -> Chờ thanh toán 10 phút và sinh mã QR.
            var newOrder = new Order
            {
                OrderCode = BookingCodeHelper.NewOrderCode(now),
                TripId = trip.Id,
                CustomerId = linkedCustomerId,
                ContactName = passengerName,
                ContactPhone = passengerPhone,
                ContactEmail = normalizedEmail,
                TotalAmount = pricePerSeat * seatIds.Count,
                Channel = BookingChannels.Direct,
                Status = targetOrderStatus,
                PaymentMethod = chosenMethod,
                PaidAt = paidAt,
                ShuttleAddress = shuttleAddress,
                ShuttleLat = shuttleLat,
                ShuttleLng = shuttleLng,
                ShuttleDistanceKm = shuttleDistanceKm,
                CreatedAt = now
            };

            foreach (int seatId in seatIds)
            {
                newOrder.Tickets.Add(new Ticket
                {
                    TicketCode = BookingCodeHelper.NewTicketCode(now),
                    TripId = trip.Id,
                    SeatId = seatId,
                    CustomerId = linkedCustomerId,
                    PassengerName = passengerName,
                    PassengerPhone = passengerPhone,
                    PassengerEmail = normalizedEmail,
                    PickupPointId = request.PickupPointId,
                    DropoffPointId = request.DropoffPointId,
                    ShuttleAddress = shuttleAddress,
                    ShuttleLat = shuttleLat,
                    ShuttleLng = shuttleLng,
                    ShuttleDistanceKm = shuttleDistanceKm,
                    TotalAmount = pricePerSeat,
                    Channel = BookingChannels.Direct,
                    Status = targetOrderStatus,
                    PaymentMethod = chosenMethod,
                    PaidAt = paidAt,
                    CreatedAt = now
                });
            }

            _db.Orders.Add(newOrder);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return (null, newOrder);
        });

        if (errorResult != null || order == null)
            return errorResult!;

        await _seatBroadcaster.SeatsChangedAsync(trip.Id);

        PaymentInfoDto? paymentInfo = isQrPayment
            ? _vietQrService.CreatePaymentInfo(order.OrderCode, (long)order.TotalAmount)
            : null;

        var data = new CreateTicketResponseData
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            TotalAmount = order.TotalAmount,
            Tickets = order.Tickets
                .Select(t => new OrderTicketDto
                {
                    TicketId = t.Id,
                    TicketCode = t.TicketCode,
                    SeatCode = seatCodes[t.SeatId],
                    Amount = t.TotalAmount
                })
                .ToList(),
            Payment = paymentInfo
        };

        string msg = isQrPayment
            ? $"Tạo đơn hàng {order.OrderCode} ({seatIds.Count} vé), vui lòng quét mã thanh toán"
            : $"Tạo đơn hàng {order.OrderCode} ({seatIds.Count} vé) thành công";

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreateTicketResponseData>.Ok(data, msg));
    }
}
