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
[Authorize(Roles = UserRoles.Customer)]
public class BookingsController : ControllerBase
{
    private const int SeatLockMinutes = 10;
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly BusBookingDbContext _db;
    private readonly IMomoService _momoService;
    private readonly ISeatLockService _seatLockService;
    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ISeatBroadcaster _seatBroadcaster;

    public BookingsController(
        BusBookingDbContext db,
        IMomoService momoService,
        ISeatLockService seatLockService,
        IHubContext<SupportHub> hubContext,
        ISeatBroadcaster seatBroadcaster)
    {
        _db = db;
        _momoService = momoService;
        _seatLockService = seatLockService;
        _hubContext = hubContext;
        _seatBroadcaster = seatBroadcaster;
    }

    // 14. POST /api/bookings
    [HttpPost]
    public async Task<IActionResult> CreateBooking([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var seatIds = BookingCodeHelper.NormalizeSeatIds(request.SeatIds, request.SeatId);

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

        await _seatLockService.ReleaseExpiredLocksAsync(request.TripId, ct);

        var now = DateTime.Now;
        var lockUntil = now.AddMinutes(SeatLockMinutes);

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
            return Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé"));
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
            return Conflict(ApiResponse.Fail($"Ghế {codes} đã có người đặt hoặc đang được giữ. Vui lòng chọn ghế khác."));
        }

        decimal pricePerSeat = trip.Price + trip.Surcharge;
        string passengerName = request.PassengerName.Trim();
        string passengerPhone = request.PassengerPhone.Trim();
        string passengerEmail = string.IsNullOrWhiteSpace(request.PassengerEmail)
            ? customer.Email
            : request.PassengerEmail.Trim();

        var order = new Order
        {
            OrderCode = BookingCodeHelper.NewOrderCode(now),
            TripId = trip.Id,
            CustomerId = userId,
            ContactName = passengerName,
            ContactPhone = passengerPhone,
            ContactEmail = passengerEmail,
            TotalAmount = pricePerSeat * seatIds.Count,
            Channel = BookingChannels.Online,
            Status = TicketStatuses.PendingPayment,
            PaymentMethod = PaymentMethods.MoMo,
            CreatedAt = now
        };

        // Mỗi ghế là một vé riêng (mã vé riêng) nhưng cùng thuộc một đơn hàng.
        foreach (int seatId in seatIds)
        {
            order.Tickets.Add(new Ticket
            {
                TicketCode = BookingCodeHelper.NewTicketCode(now),
                TripId = trip.Id,
                SeatId = seatId,
                CustomerId = userId,
                PassengerName = passengerName,
                PassengerPhone = passengerPhone,
                PassengerEmail = passengerEmail,
                PickupPointId = request.PickupPointId,
                DropoffPointId = request.DropoffPointId,
                TotalAmount = pricePerSeat,
                Channel = BookingChannels.Online,
                Status = TicketStatuses.PendingPayment,
                PaymentMethod = PaymentMethods.MoMo,
                CreatedAt = now
            });
        }

        // Transaction chỉ bao gồm thao tác DB (chiếm ghế + tạo đơn và vé). Việc gọi MoMo (HTTP ra ngoài)
        // được thực hiện SAU khi commit để không giữ khóa dòng khi cổng thanh toán phản hồi chậm.
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await _seatBroadcaster.SeatsChangedAsync(trip.Id);

        var (redirectUrl, ipnUrl) = _momoService.ResolveCallbackUrls(Request.Scheme, Request.Host.Value);

        // Một mã QR MoMo cho cả đơn hàng: orderId = OrderCode, amount = tổng tiền các ghế.
        var (momoSuccess, paymentInfo, momoError) = await _momoService.CreatePaymentAsync(
            order.OrderCode,
            (long)order.TotalAmount,
            $"Thanh toan don {order.OrderCode} ({seatIds.Count} ve)",
            redirectUrl,
            ipnUrl,
            ct);

        if (!momoSuccess || paymentInfo == null)
        {
            // Bù trừ nguyên tử: chỉ hủy đơn nếu vẫn đang Chờ thanh toán và chỉ nhả ghế vẫn do chính user này giữ.
            await using var compTx = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, CancellationToken.None);
            int cancelled = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Orders
                SET [Status] = {TicketStatuses.Cancelled}
                WHERE [Id] = {order.Id}
                  AND [Status] = {TicketStatuses.PendingPayment}", CancellationToken.None);

            if (cancelled > 0)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Tickets
                    SET [Status] = {TicketStatuses.Cancelled}
                    WHERE [OrderId] = {order.Id}
                      AND [Status] = {TicketStatuses.PendingPayment}", CancellationToken.None);

                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE TripSeats
                    SET [Status] = {SeatStatuses.Available}, [LockedUntil] = NULL, [HeldByUserId] = NULL
                    WHERE [TripId] = {request.TripId}
                      AND [Status] = {SeatStatuses.Pending}
                      AND [HeldByUserId] = {userId}
                      AND [Id] IN (SELECT [SeatId] FROM Tickets WHERE [OrderId] = {order.Id})
                      AND NOT EXISTS (SELECT 1 FROM Tickets tk
                                      WHERE tk.[SeatId] = TripSeats.[Id] AND tk.[Status] <> {TicketStatuses.Cancelled})",
                    CancellationToken.None);
            }

            await compTx.CommitAsync(CancellationToken.None);
            if (cancelled > 0)
                await _seatBroadcaster.SeatsChangedAsync(trip.Id);

            return StatusCode(StatusCodes.Status502BadGateway, ApiResponse.Fail(momoError));
        }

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

        if (order.CustomerId != userId)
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

        if (order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Đổi trạng thái có điều kiện: nếu IPN MoMo vừa ghi nhận thanh toán thì câu lệnh không tác động dòng nào,
        // đơn đã trả tiền sẽ không bị hủy nhầm.
        int affected = await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Orders
            SET [Status] = {TicketStatuses.Cancelled}
            WHERE [Id] = {orderId}
              AND [Status] = {TicketStatuses.PendingPayment}", ct);

        if (affected > 0)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE TripSeats
                SET [Status] = {SeatStatuses.Available}, [LockedUntil] = NULL, [HeldByUserId] = NULL
                WHERE [Status] = {SeatStatuses.Pending}
                  AND ([HeldByUserId] IS NULL OR [HeldByUserId] = {userId})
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
