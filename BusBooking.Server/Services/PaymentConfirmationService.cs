using System.Data;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Hubs;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace BusBooking.Server.Services;

public interface IPaymentConfirmationService
{
    Task<(bool Success, PaymentStatusResponseData? Data, string Message)> ConfirmVietQrPaymentAsync(
        int orderId,
        long? transId,
        CancellationToken ct = default);

    Task<(bool Success, PaymentStatusResponseData? Data, string Message)> ConfirmCashPaymentAsync(
        int orderId,
        CancellationToken ct = default);
}

public class PaymentConfirmationService : IPaymentConfirmationService
{
    private readonly BusBookingDbContext _db;
    private readonly IEmailService _emailService;
    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ISeatBroadcaster _seatBroadcaster;
    private readonly ILogger<PaymentConfirmationService> _logger;

    public PaymentConfirmationService(
        BusBookingDbContext db,
        IEmailService emailService,
        IHubContext<SupportHub> hubContext,
        ISeatBroadcaster seatBroadcaster,
        ILogger<PaymentConfirmationService> logger)
    {
        _seatBroadcaster = seatBroadcaster;
        _db = db;
        _emailService = emailService;
        _hubContext = hubContext;
        _logger = logger;
    }

    public Task<(bool Success, PaymentStatusResponseData? Data, string Message)> ConfirmVietQrPaymentAsync(
        int orderId,
        long? transId,
        CancellationToken ct = default)
        => ConfirmOrderPaymentInternalAsync(
            orderId,
            PaymentMethods.VietQR,
            transId,
            "Đã xác nhận thanh toán VietQR thành công",
            ct);

    public Task<(bool Success, PaymentStatusResponseData? Data, string Message)> ConfirmCashPaymentAsync(
        int orderId,
        CancellationToken ct = default)
        => ConfirmOrderPaymentInternalAsync(
            orderId,
            PaymentMethods.Cash,
            transId: null,
            "Xác nhận thanh toán tiền mặt tại quầy thành công",
            ct);

    private async Task<(bool Success, PaymentStatusResponseData? Data, string Message)> ConfirmOrderPaymentInternalAsync(
        int orderId,
        string paymentMethod,
        long? transId,
        string successMessage,
        CancellationToken ct)
    {
        var orderInfo = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                o.TripId,
                o.CustomerId,
                o.Channel,
                o.ContactName,
                o.ContactEmail,
                o.TotalAmount,
                o.Status,
                o.PaidAt,
                o.ShuttleAddress,
                o.ShuttleDistanceKm,
                TripCode = o.Trip.TripCode,
                DepartureTime = o.Trip.DepartureTime,
                EstimatedArrival = o.Trip.EstimatedArrival,
                VehiclePlate = o.Trip.Vehicle.LicensePlate,
                VehicleType = o.Trip.Vehicle.VehicleType.Name,
                RouteName = o.Trip.Route.Origin + " - " + o.Trip.Route.Destination
            })
            .FirstOrDefaultAsync(ct);

        if (orderInfo == null)
            return (false, null, "Không tìm thấy đơn hàng");

        if (orderInfo.Status == TicketStatuses.Paid)
        {
            return (true, new PaymentStatusResponseData
            {
                OrderId = orderInfo.Id,
                OrderCode = orderInfo.OrderCode,
                Status = orderInfo.Status,
                PaidAt = orderInfo.PaidAt
            }, "Giao dịch đã được ghi nhận trước đó");
        }

        if (orderInfo.Status == TicketStatuses.Cancelled)
        {
            if (transId.HasValue)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Orders
                    SET [PaymentMethod] = {paymentMethod}, [PaymentTransId] = {transId}
                    WHERE [Id] = {orderInfo.Id} AND [PaymentTransId] IS NULL", ct);
            }

            return (false, null, "Đơn hàng đã bị hủy, không thể xác nhận thanh toán");
        }

        var tickets = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.OrderId == orderInfo.Id)
            .Select(t => new
            {
                t.Id,
                t.SeatId,
                t.TicketCode,
                t.TotalAmount,
                SeatCode = t.Seat.SeatCode,
                PickupName = t.PickupPoint.Name,
                PickupAddress = t.PickupPoint.Address,
                DropoffName = t.DropoffPoint.Name,
                DropoffAddress = t.DropoffPoint.Address
            })
            .OrderBy(t => t.SeatCode)
            .ToListAsync(ct);

        var ticketIds = tickets.Select(t => t.Id).ToList();
        var seatIds = tickets.Select(t => t.SeatId).ToList();
        string seatList = string.Join(", ", tickets.Select(t => t.SeatCode));

        var paidAt = DateTime.Now;
        bool isCash = paymentMethod == PaymentMethods.Cash;
        string channelDisplay = isCash ? "tiền mặt tại quầy" : "chuyển khoản VietQR";

        var strategy = _db.Database.CreateExecutionStrategy();
        var (txOutcome, earlyResult, notif) = await strategy.ExecuteAsync<(string Outcome, (bool Success, PaymentStatusResponseData? Data, string Message)? EarlyResult, Notification? Notif)>(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // Chiếm đơn nguyên tử từ "Chờ thanh toán" -> "Đã thanh toán" để chặn hủy đơn / webhook trùng chạy song song.
            int claimed = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Orders
                SET [Status] = {TicketStatuses.Paid},
                    [PaymentMethod] = {paymentMethod},
                    [PaymentTransId] = {transId},
                    [PaidAt] = {paidAt}
                WHERE [Id] = {orderInfo.Id}
                  AND [Status] = {TicketStatuses.PendingPayment}", ct);

            if (claimed == 0)
            {
                await transaction.RollbackAsync(ct);
                var latest = await _db.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId, ct);
                if (latest.Status == TicketStatuses.Paid)
                {
                    return ("early", (true, new PaymentStatusResponseData
                    {
                        OrderId = latest.Id,
                        OrderCode = latest.OrderCode,
                        Status = latest.Status,
                        PaidAt = latest.PaidAt
                    }, "Giao dịch đã được ghi nhận trước đó"), null);
                }

                if (transId.HasValue)
                {
                    await _db.Database.ExecuteSqlInterpolatedAsync($@"
                        UPDATE Orders
                        SET [PaymentMethod] = {paymentMethod},
                            [PaymentTransId] = {transId}
                        WHERE [Id] = {orderInfo.Id}
                          AND [PaymentTransId] IS NULL", ct);
                }

                return ("early", (false, null, "Đơn hàng đã bị hủy trước khi xác nhận thanh toán"), null);
            }

            string? currentTripStatus = await _db.Trips.AsNoTracking()
                .Where(t => t.Id == orderInfo.TripId)
                .Select(t => t.Status)
                .FirstOrDefaultAsync(ct);

            if (currentTripStatus == TripStatuses.Cancelled)
            {
                await CancelClaimedOrderInTransactionAsync(orderInfo.Id, orderInfo.CustomerId, seatIds, releaseSeats: true, ct);
                await transaction.CommitAsync(ct);
                return ("trip_cancelled", null, null);
            }

            // Thanh toán đến sau khi hết hạn giữ ghế hoặc ghế đã có khách khác giữ/đặt: không bán trùng / không hồi sinh vé đã hủy.
            // Lưu ý: với đơn bán tại quầy (Channel == Direct), HeldByUserId là mã nhân viên tạo đơn chứ không phải CustomerId.
            bool anyTicketCancelled = await _db.Tickets.AnyAsync(
                t => t.OrderId == orderInfo.Id && t.Status == TicketStatuses.Cancelled, ct);
            bool seatTakenByOthers = await _db.Tickets.AnyAsync(
                t => seatIds.Contains(t.SeatId)
                     && !ticketIds.Contains(t.Id)
                     && t.Status != TicketStatuses.Cancelled, ct)
                || await _db.TripSeats.AnyAsync(
                    s => seatIds.Contains(s.Id)
                         && (s.Status == SeatStatuses.Booked
                             || (s.Status == SeatStatuses.Pending
                                 && orderInfo.Channel == BookingChannels.Online
                                 && orderInfo.CustomerId.HasValue
                                 && s.HeldByUserId.HasValue
                                 && s.HeldByUserId != orderInfo.CustomerId)), ct);

            if (anyTicketCancelled || seatTakenByOthers)
            {
                await CancelClaimedOrderInTransactionAsync(
                    orderInfo.Id, orderInfo.CustomerId, seatIds, releaseSeats: !seatTakenByOthers, ct);
                await transaction.CommitAsync(ct);
                return ("seat_taken", null, null);
            }

            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Tickets
                SET [Status] = {TicketStatuses.Paid},
                    [PaymentMethod] = {paymentMethod},
                    [PaymentTransId] = {transId},
                    [PaidAt] = {paidAt}
                WHERE [OrderId] = {orderInfo.Id}
                  AND [Status] = {TicketStatuses.PendingPayment}", ct);

            if (seatIds.Count > 0)
            {
                await _db.TripSeats
                    .Where(s => seatIds.Contains(s.Id))
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Status, SeatStatuses.Booked)
                        .SetProperty(x => x.LockedUntil, (DateTime?)null)
                        .SetProperty(x => x.HeldByUserId, (int?)null), ct);
            }

            Notification? createdNotif = null;
            if (orderInfo.CustomerId.HasValue)
            {
                createdNotif = new Notification
                {
                    UserId = orderInfo.CustomerId.Value,
                    Type = NotificationTypes.PaymentConfirmed,
                    Title = "Thanh toán thành công",
                    Content = $"Đơn {orderInfo.OrderCode} ({orderInfo.RouteName}, {tickets.Count} vé: {seatList}) đã được thanh toán qua {channelDisplay}.",
                    IsRead = false,
                    CreatedAt = paidAt
                };
                _db.Notifications.Add(createdNotif);
                await _db.SaveChangesAsync(ct);
            }

            await transaction.CommitAsync(ct);
            return ("paid", null, createdNotif);
        });

        if (txOutcome == "early" && earlyResult.HasValue)
            return earlyResult.Value;

        if (txOutcome == "trip_cancelled")
        {
            await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);
            return (false, null, "Chuyến xe đã bị hủy, không thể ghi nhận vé");
        }

        if (txOutcome == "seat_taken")
        {
            await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);
            _logger.LogWarning("Đơn {OrderCode} thanh toán muộn nhưng ghế đã thuộc đơn khác hoặc hết hạn giữ, đã hủy đơn (TransId={TransId}).",
                orderInfo.OrderCode, transId);
            return (false, null, "Ghế trong đơn hàng đã hết thời gian giữ và được người khác đặt");
        }

        await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);

        try
        {
            var confirmedEvt = new PaymentConfirmedEventDto
            {
                OrderId = orderInfo.Id,
                OrderCode = orderInfo.OrderCode,
                Status = TicketStatuses.Paid
            };

            await _hubContext.Clients.Group($"order_{orderInfo.Id}").SendAsync("PaymentConfirmed", confirmedEvt, ct);

            if (orderInfo.CustomerId.HasValue)
            {
                var group = _hubContext.Clients.Group($"user_{orderInfo.CustomerId.Value}");
                await group.SendAsync("PaymentConfirmed", confirmedEvt, ct);

                if (notif != null)
                {
                    await group.SendAsync("ReceiveNotification", new NotificationDto
                    {
                        Id = notif.Id,
                        Type = notif.Type,
                        Title = notif.Title,
                        Content = notif.Content,
                        IsRead = notif.IsRead,
                        CreatedAt = notif.CreatedAt
                    }, ct);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không gửi được thông báo SignalR sau thanh toán đơn {OrderCode}", orderInfo.OrderCode);
        }

        if (!string.IsNullOrWhiteSpace(orderInfo.ContactEmail))
        {
            static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);

            static byte[] GenerateQrPng(string payload)
            {
                using var qrGen = new QRCodeGenerator();
                using var qrData = qrGen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
                var pngQr = new PngByteQRCode(qrData);
                return pngQr.GetGraphic(6);
            }

            var inlineImages = new Dictionary<string, byte[]>
            {
                ["order_qr"] = GenerateQrPng($"BUSBOOKING|ORDER|{orderInfo.OrderCode}|{orderInfo.TripCode}|{seatList}")
            };

            foreach (var t in tickets)
            {
                inlineImages[$"qr_{t.Id}"] = GenerateQrPng($"BUSBOOKING|TICKET|{t.TicketCode}|{orderInfo.TripCode}|{t.SeatCode}");
            }

            var firstTicket = tickets.FirstOrDefault();
            string pickupText = firstTicket != null ? $"{firstTicket.PickupName} ({firstTicket.PickupAddress})" : "";
            string dropoffText = firstTicket != null ? $"{firstTicket.DropoffName} ({firstTicket.DropoffAddress})" : "";

            string ticketRows = string.Concat(tickets.Select(t =>
                $"<tr>" +
                $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;\"><b>{H(t.SeatCode)}</b></td>" +
                $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;font-family:Consolas,monospace;\">{H(t.TicketCode)}</td>" +
                $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;text-align:center;\"><img src=\"cid:qr_{t.Id}\" alt=\"QR {H(t.TicketCode)}\" width=\"64\" height=\"64\" style=\"display:block;margin:0 auto;\"/></td>" +
                $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;text-align:right;\">{t.TotalAmount:N0} đ</td>" +
                $"</tr>"));
            string transRow = transId.HasValue
                ? $"<tr><td style=\"padding:4px 0;color:#64748b;\">Mã giao dịch SePay</td><td style=\"padding:4px 0;\">{transId.Value}</td></tr>"
                : string.Empty;
            string shuttleRow = !string.IsNullOrWhiteSpace(orderInfo.ShuttleAddress)
                ? $"<tr><td style=\"padding:4px 0;color:#64748b;\">Trung chuyển tận nơi</td><td style=\"padding:4px 0;\"><b>{H(orderInfo.ShuttleAddress)}</b>" +
                  (orderInfo.ShuttleDistanceKm.HasValue ? $" ({orderInfo.ShuttleDistanceKm.Value:0.##} km)" : "") +
                  "</td></tr>"
                : string.Empty;

            string subject = $"[BusBooking] Vé điện tử & Mã QR đơn hàng {orderInfo.OrderCode}";
            string body = $"""
                <!DOCTYPE html>
                <html lang="vi">
                <body style="margin:0;padding:0;background:#f1f5f9;font-family:Segoe UI,Arial,sans-serif;">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;padding:32px 0;">
                    <tr><td align="center">
                      <table role="presentation" width="580" cellpadding="0" cellspacing="0" style="background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e2e8f0;">
                        <tr><td style="background:#1e1b4b;padding:20px 28px;color:#ffffff;">
                          <div style="font-size:20px;font-weight:bold;">BusBooking &middot; Vé Điện Tử</div>
                          <div style="font-size:13px;color:#c7d2fe;">Xác nhận thanh toán &amp; mã QR lên xe &middot; Đơn {H(orderInfo.OrderCode)}</div>
                        </td></tr>
                        <tr><td style="padding:28px;color:#0f172a;font-size:15px;line-height:1.6;">
                          <p style="margin:0 0 12px;">Kính gửi Quý khách <b>{H(orderInfo.ContactName)}</b>,</p>
                          <p style="margin:0 0 18px;">Đơn hàng của Quý khách đã được <b style="color:#15803d;">thanh toán thành công</b> qua {H(channelDisplay)}.</p>
                          <div style="text-align:center;margin:0 0 20px;padding:16px;background:#f8fafc;border:1px dashed #cbd5e1;border-radius:10px;">
                            <div style="font-size:12px;color:#475569;margin-bottom:8px;font-weight:bold;">MÃ QR ĐƠN HÀNG CHECK-IN LÊN XE</div>
                            <img src="cid:order_qr" alt="QR Đơn hàng" width="150" height="150" style="display:block;margin:0 auto;"/>
                            <div style="font-family:Consolas,monospace;font-size:13px;color:#1e1b4b;margin-top:8px;">{H(orderInfo.OrderCode)}</div>
                          </div>
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="font-size:14px;margin:0 0 18px;">
                            <tr><td style="padding:4px 0;color:#64748b;width:155px;">Mã đơn hàng</td><td style="padding:4px 0;"><b>{H(orderInfo.OrderCode)}</b></td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Tuyến xe</td><td style="padding:4px 0;">{H(orderInfo.RouteName)}</td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Chuyến xe</td><td style="padding:4px 0;">{H(orderInfo.TripCode)} ({H(orderInfo.VehicleType)} - {H(orderInfo.VehiclePlate)})</td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Khởi hành</td><td style="padding:4px 0;"><b>{orderInfo.DepartureTime:HH:mm dd/MM/yyyy}</b></td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Dự kiến đến</td><td style="padding:4px 0;">{orderInfo.EstimatedArrival:HH:mm dd/MM/yyyy}</td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Điểm đón</td><td style="padding:4px 0;">{H(pickupText)}</td></tr>
                            <tr><td style="padding:4px 0;color:#64748b;">Điểm trả</td><td style="padding:4px 0;">{H(dropoffText)}</td></tr>
                            {shuttleRow}
                            {transRow}
                          </table>
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="font-size:14px;border:1px solid #e2e8f0;border-radius:8px;">
                            <tr style="background:#f8fafc;color:#475569;">
                              <th align="left" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Ghế</th>
                              <th align="left" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Mã vé</th>
                              <th align="center" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Mã QR</th>
                              <th align="right" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Giá</th>
                            </tr>
                            {ticketRows}
                            <tr><td colspan="3" style="padding:10px;font-weight:bold;">Tổng tiền ({tickets.Count} vé)</td>
                                <td style="padding:10px;text-align:right;font-weight:bold;color:#4338ca;">{orderInfo.TotalAmount:N0} đ</td></tr>
                          </table>
                          <p style="margin:18px 0 0;">Vui lòng xuất trình mã QR hoặc mã vé khi lên xe trước giờ khởi hành 15 phút.<br/>Chúc Quý khách có một chuyến đi an toàn và thoải mái!</p>
                        </td></tr>
                        <tr><td style="padding:16px 28px;background:#f8fafc;color:#64748b;font-size:12px;border-top:1px solid #e2e8f0;">
                          Hệ thống Đặt vé xe trực tuyến BusBooking &middot; Hotline CSKH: 1900 6868
                        </td></tr>
                      </table>
                    </td></tr>
                  </table>
                </body>
                </html>
                """;

            bool emailSent = await _emailService.SendEmailWithInlineImagesAsync(
                orderInfo.ContactEmail, subject, body, inlineImages, ct);
            if (!emailSent)
            {
                _logger.LogWarning("Không gửi được email vé điện tử cho đơn {OrderCode} tới {Email}", orderInfo.OrderCode, orderInfo.ContactEmail);
            }
        }

        return (true, new PaymentStatusResponseData
        {
            OrderId = orderInfo.Id,
            OrderCode = orderInfo.OrderCode,
            Status = TicketStatuses.Paid,
            PaidAt = paidAt
        }, successMessage);
    }

    private async Task CancelClaimedOrderInTransactionAsync(
        int orderId,
        int? customerId,
        List<int> seatIds,
        bool releaseSeats,
        CancellationToken ct)
    {
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Orders
            SET [Status] = {TicketStatuses.Cancelled}
            WHERE [Id] = {orderId}", ct);

        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Tickets
            SET [Status] = {TicketStatuses.Cancelled}
            WHERE [OrderId] = {orderId}
              AND [Status] <> {TicketStatuses.Cancelled}", ct);

        if (releaseSeats && seatIds.Count > 0)
        {
            int custId = customerId ?? 0;
            await _db.TripSeats
                .Where(s => seatIds.Contains(s.Id)
                            && s.Status == SeatStatuses.Pending
                            && (!s.HeldByUserId.HasValue || (customerId.HasValue && s.HeldByUserId == custId))
                            && !s.Tickets.Any(t => t.Status != TicketStatuses.Cancelled))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, SeatStatuses.Available)
                    .SetProperty(x => x.LockedUntil, (DateTime?)null)
                    .SetProperty(x => x.HeldByUserId, (int?)null), ct);
        }
    }
}
