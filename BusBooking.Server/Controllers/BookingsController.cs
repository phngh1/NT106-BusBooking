using System.ComponentModel.DataAnnotations;
using System.Data;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Extensions;
using BusBooking.Server.Helpers;
using BusBooking.Server.Hubs;
using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize(Roles = $"{UserRoles.Customer},{UserRoles.Staff},{UserRoles.Admin}")]
public class BookingsController : ControllerBase
{
    private const int SeatLockMinutes = 10;
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly BusBookingDbContext _db;
    private readonly IVietQrService _vietQrService;
    private readonly ISeatLockService _seatLockService;
    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ISeatBroadcaster _seatBroadcaster;
    private readonly IShuttleLocationService _shuttleLocationService;

    public BookingsController(
        BusBookingDbContext db,
        IVietQrService vietQrService,
        ISeatLockService seatLockService,
        IHubContext<SupportHub> hubContext,
        ISeatBroadcaster seatBroadcaster,
        IShuttleLocationService shuttleLocationService)
    {
        _db = db;
        _vietQrService = vietQrService;
        _seatLockService = seatLockService;
        _hubContext = hubContext;
        _seatBroadcaster = seatBroadcaster;
        _shuttleLocationService = shuttleLocationService;
    }

    // 14. POST /api/bookings
    [HttpPost]
    public async Task<IActionResult> CreateBooking([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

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

        if (seatIds.Count > BookingLimits.MaxSeatsPerOrder)
            return BadRequest(ApiResponse.Fail($"Mỗi đơn hàng chỉ được đặt tối đa {BookingLimits.MaxSeatsPerOrder} ghế"));

        if (!BookingCodeHelper.IsValidPhone(request.PassengerPhone))
            return BadRequest(ApiResponse.Fail("Số điện thoại hành khách không hợp lệ"));

        if (!string.IsNullOrWhiteSpace(request.PassengerEmail) && !EmailValidator.IsValid(request.PassengerEmail.Trim()))
            return BadRequest(ApiResponse.Fail("Định dạng email hành khách không hợp lệ"));

        var customer = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (customer == null)
            return Unauthorized(ApiResponse.Fail("Token không hợp lệ"));
        if (customer.Status == AccountStatuses.Locked)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Tài khoản của bạn đã bị khóa"));

        var trip = await _db.Trips
            .AsNoTracking()
            .Include(t => t.Route)
            .FirstOrDefaultAsync(t => t.Id == request.TripId, ct);
        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        if (trip.Status != TripStatuses.Upcoming)
            return Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé"));

        if (trip.DepartureTime <= DateTime.Now)
            return Conflict(ApiResponse.Fail("Chuyến xe đã khởi hành, không thể đặt vé"));

        var seatCodes = await _db.TripSeats
            .AsNoTracking()
            .Where(s => seatIds.Contains(s.Id) && s.TripId == request.TripId)
            .ToDictionaryAsync(s => s.Id, s => s.SeatCode, ct);
        if (seatCodes.Count != seatIds.Count)
            return NotFound(ApiResponse.Fail("Không tìm thấy ghế trên chuyến xe này"));

        bool validPickup = await _db.RoutePoints.AnyAsync(
            p => p.Id == request.PickupPointId && p.RouteId == trip.RouteId && p.Type == RoutePointTypes.Pickup, ct);
        bool validDropoff = await _db.RoutePoints.AnyAsync(
            p => p.Id == request.DropoffPointId && p.RouteId == trip.RouteId && p.Type == RoutePointTypes.Dropoff, ct);

        if (!validPickup || !validDropoff)
            return NotFound(ApiResponse.Fail("Không tìm thấy điểm đón hoặc điểm trả hợp lệ cho tuyến xe"));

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

        await _seatLockService.ReleaseExpiredLocksAsync(request.TripId, ct);

        var now = DateTime.Now;
        var lockUntil = now.AddMinutes(SeatLockMinutes);

        decimal pricePerSeat = trip.Price + trip.Surcharge;
        string passengerName = request.PassengerName.Trim();
        string passengerPhone = request.PassengerPhone.Trim();
        bool isCounterRole = User.IsInRole(UserRoles.Staff) || User.IsInRole(UserRoles.Admin);
        string channel = isCounterRole ? BookingChannels.Direct : BookingChannels.Online;

        string? passengerEmail = string.IsNullOrWhiteSpace(request.PassengerEmail)
            ? (isCounterRole ? null : customer.Email)
            : request.PassengerEmail.Trim();

        int? orderCustomerId = userId;
        if (isCounterRole)
        {
            orderCustomerId = null;
            if (!string.IsNullOrWhiteSpace(passengerEmail))
            {
                string emailLower = passengerEmail.ToLowerInvariant();
                orderCustomerId = await _db.Users
                    .AsNoTracking()
                    .Where(u => u.Role == UserRoles.Customer && u.Email.ToLower() == emailLower)
                    .Select(u => (int?)u.Id)
                    .FirstOrDefaultAsync(ct);
            }
        }

        var strategy = _db.Database.CreateExecutionStrategy();
        var (errorResult, order) = await strategy.ExecuteAsync<(IActionResult? ErrorResult, Order? CreatedOrder)>(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // Kiểm tra lại trạng thái chuyến trong transaction (tránh đặt vé lên chuyến vừa bị hủy).
            var freshTrip = await _db.Trips
                .AsNoTracking()
                .Where(t => t.Id == request.TripId)
                .Select(t => new { t.Status, t.DepartureTime })
                .FirstOrDefaultAsync(ct);
            if (freshTrip == null || freshTrip.Status != TripStatuses.Upcoming || freshTrip.DepartureTime <= DateTime.Now)
            {
                await transaction.RollbackAsync(ct);
                return (Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé")), null);
            }

            // Khóa TẤT CẢ ghế trong cùng một transaction: chỉ cần 1 ghế đã bị người khác giữ
            // là rollback toàn bộ (được cả hoặc không được gì), không có chuyện đặt được nửa nhóm.
            // Vẫn thử hết các ghế để báo cho khách đầy đủ những ghế bị trùng, không chỉ ghế đầu tiên.
            var unavailableCodes = new List<string>();
            foreach (int seatId in seatIds)
            {
                bool acquired = await _seatLockService.TryAcquireSeatAsync(
                    request.TripId, seatId, SeatStatuses.Pending, lockUntil, now, holderUserId: userId, ct);

                if (!acquired)
                    unavailableCodes.Add(seatCodes[seatId]);
            }

            if (unavailableCodes.Count > 0)
            {
                await transaction.RollbackAsync(ct);
                string codes = string.Join(", ", unavailableCodes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase));
                return (Conflict(ApiResponse.Fail($"Ghế {codes} đã có người đặt hoặc đang được giữ. Vui lòng chọn ghế khác.")), null);
            }

            var newOrder = new Order
            {
                OrderCode = BookingCodeHelper.NewOrderCode(now),
                TripId = trip.Id,
                CustomerId = orderCustomerId,
                ContactName = passengerName,
                ContactPhone = passengerPhone,
                ContactEmail = passengerEmail,
                TotalAmount = pricePerSeat * seatIds.Count,
                Channel = channel,
                Status = TicketStatuses.PendingPayment,
                PaymentMethod = PaymentMethods.VietQR,
                ShuttleAddress = shuttleAddress,
                ShuttleLat = shuttleLat,
                ShuttleLng = shuttleLng,
                ShuttleDistanceKm = shuttleDistanceKm,
                CreatedAt = now
            };

            // Mỗi ghế là một vé riêng (mã vé riêng) nhưng cùng thuộc một đơn hàng.
            foreach (int seatId in seatIds)
            {
                newOrder.Tickets.Add(new Ticket
                {
                    TicketCode = BookingCodeHelper.NewTicketCode(now),
                    TripId = trip.Id,
                    SeatId = seatId,
                    CustomerId = orderCustomerId,
                    PassengerName = passengerName,
                    PassengerPhone = passengerPhone,
                    PassengerEmail = passengerEmail,
                    PickupPointId = request.PickupPointId,
                    DropoffPointId = request.DropoffPointId,
                    ShuttleAddress = shuttleAddress,
                    ShuttleLat = shuttleLat,
                    ShuttleLng = shuttleLng,
                    ShuttleDistanceKm = shuttleDistanceKm,
                    TotalAmount = pricePerSeat,
                    Channel = channel,
                    Status = TicketStatuses.PendingPayment,
                    PaymentMethod = PaymentMethods.VietQR,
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

        // Sinh mã QR VietQR cho cả đơn hàng: addInfo = OrderCode, amount = tổng tiền các ghế.
        var paymentInfo = _vietQrService.CreatePaymentInfo(order.OrderCode, (long)order.TotalAmount);

        // Không gửi thông báo lúc tạo đơn: khách đang ở màn hình QR, đóng màn hình là đơn bị hủy.
        // Chỉ thông báo khi thanh toán thành công (PaymentConfirmationService).
        var data = new BookingResponseData
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            Status = order.Status,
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

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<BookingResponseData>.Ok(data, "Tạo đơn hàng thành công, vui lòng thanh toán"));
    }

    // 16. GET /api/bookings/orders/{orderId}/payment-status
    [HttpGet("orders/{orderId:int}/payment-status")]
    public async Task<IActionResult> GetPaymentStatus(int orderId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var order = await _db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

        if (order == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy đơn hàng"));

        bool isCounterStaff = User.IsInRole(UserRoles.Staff) || User.IsInRole(UserRoles.Admin);
        if (!isCounterStaff && order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        var data = new PaymentStatusResponseData
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            Status = order.Status,
            PaidAt = order.PaidAt
        };

        return Ok(ApiResponse<PaymentStatusResponseData>.Ok(data, "Thành công"));
    }

    // 16b. GET /api/bookings/orders/{orderId}/payment-info (Lấy lại thông tin & mã VietQR cho đơn đang chờ thanh toán)
    [HttpGet("orders/{orderId:int}/payment-info")]
    public async Task<IActionResult> GetOrderPaymentInfo(int orderId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Tickets)
                .ThenInclude(t => t.Seat)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

        if (order == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy đơn hàng"));

        bool isCounterStaff = User.IsInRole(UserRoles.Staff) || User.IsInRole(UserRoles.Admin);
        if (!isCounterStaff && order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        if (order.Status != TicketStatuses.PendingPayment)
            return Conflict(ApiResponse.Fail($"Đơn hàng đang ở trạng thái \"{order.Status}\", không thể thanh toán"));

        var paymentInfo = _vietQrService.CreatePaymentInfo(order.OrderCode, (long)order.TotalAmount);
        var data = new BookingResponseData
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            Status = order.Status,
            TotalAmount = order.TotalAmount,
            Tickets = order.Tickets
                .OrderBy(t => t.Seat.SeatCode)
                .Select(t => new OrderTicketDto
                {
                    TicketId = t.Id,
                    TicketCode = t.TicketCode,
                    SeatCode = t.Seat.SeatCode,
                    Amount = t.TotalAmount
                })
                .ToList(),
            Payment = paymentInfo
        };

        return Ok(ApiResponse<BookingResponseData>.Ok(data, "Thành công"));
    }

    // POST /api/bookings/orders/{orderId}/cancel
    // Khách đóng màn hình QR mà chưa thanh toán: hủy cả đơn (mọi vé trong đơn) và trả ghế ngay,
    // không phải chờ hết 10 phút giữ ghế. Đơn đã thanh toán thì không hủy, chỉ trả về trạng thái hiện tại.
    [HttpPost("orders/{orderId:int}/cancel")]
    public async Task<IActionResult> CancelPendingOrder(int orderId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var order = await _db.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

        if (order == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy đơn hàng"));

        bool isCounterStaff = User.IsInRole(UserRoles.Staff) || User.IsInRole(UserRoles.Admin);
        if (!isCounterStaff && order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        var strategy = _db.Database.CreateExecutionStrategy();
        int affected = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // Đổi trạng thái có điều kiện: nếu webhook vừa ghi nhận thanh toán thì câu lệnh không tác động dòng nào,
            // đơn đã trả tiền sẽ không bị hủy nhầm.
            int rows = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Orders
                SET [Status] = {TicketStatuses.Cancelled}
                WHERE [Id] = {orderId}
                  AND [Status] = {TicketStatuses.PendingPayment}", ct);

            if (rows > 0)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE TripSeats
                    SET [Status] = {SeatStatuses.Available}, [LockedUntil] = NULL, [HeldByUserId] = NULL
                    WHERE [Status] = {SeatStatuses.Pending}
                      AND ({isCounterStaff} = CAST(1 AS bit) OR [HeldByUserId] IS NULL OR [HeldByUserId] = {userId})
                      AND [Id] IN (SELECT [SeatId] FROM Tickets
                                   WHERE [OrderId] = {orderId} AND [Status] = {TicketStatuses.PendingPayment})
                      AND NOT EXISTS (SELECT 1 FROM Tickets tk
                                      WHERE tk.[SeatId] = TripSeats.[Id]
                                        AND tk.[OrderId] <> {orderId}
                                        AND tk.[Status] <> {TicketStatuses.Cancelled})", ct);

                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Tickets
                    SET [Status] = {TicketStatuses.Cancelled}
                    WHERE [OrderId] = {orderId}
                      AND [Status] = {TicketStatuses.PendingPayment}", ct);
            }

            await transaction.CommitAsync(ct);
            return rows;
        });

        if (affected > 0)
            await _seatBroadcaster.SeatsChangedAsync(order.TripId);

        string currentStatus = affected > 0
            ? TicketStatuses.Cancelled
            : await _db.Orders.AsNoTracking()
                .Where(o => o.Id == orderId)
                .Select(o => o.Status)
                .FirstAsync(ct);

        var data = new PaymentStatusResponseData
        {
            OrderId = order.Id,
            OrderCode = order.OrderCode,
            Status = currentStatus,
            PaidAt = order.PaidAt
        };

        string message = affected > 0
            ? $"Đã hủy đơn {order.OrderCode} và trả lại ghế"
            : $"Đơn {order.OrderCode} không còn chờ thanh toán (trạng thái: {currentStatus})";

        return Ok(ApiResponse<PaymentStatusResponseData>.Ok(data, message));
    }
}
