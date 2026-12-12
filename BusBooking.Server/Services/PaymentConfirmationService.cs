using System.Data;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Hubs;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Services;

public enum IpnProcessOutcome
{
    Success,
    InvalidSignatureOrData,
    OrderNotFound
}

public interface IPaymentConfirmationService
{
    Task<(IpnProcessOutcome Outcome, string Message)> ProcessMomoIpnAsync(MomoIpnRequest ipn, CancellationToken ct = default);
}

public class PaymentConfirmationService : IPaymentConfirmationService
{
    private readonly BusBookingDbContext _db;
    private readonly IMomoService _momoService;
    private readonly IEmailService _emailService;
    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ISeatBroadcaster _seatBroadcaster;
    private readonly ILogger<PaymentConfirmationService> _logger;

    public PaymentConfirmationService(
        BusBookingDbContext db,
        IMomoService momoService,
        IEmailService emailService,
        IHubContext<SupportHub> hubContext,
        ISeatBroadcaster seatBroadcaster,
        ILogger<PaymentConfirmationService> logger)
    {
        _seatBroadcaster = seatBroadcaster;
        _db = db;
        _momoService = momoService;
        _emailService = emailService;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<(IpnProcessOutcome Outcome, string Message)> ProcessMomoIpnAsync(MomoIpnRequest ipn, CancellationToken ct = default)
    {
        if (!_momoService.VerifyIpnSignature(ipn))
        {
            return (IpnProcessOutcome.InvalidSignatureOrData, "Chữ ký HMAC SHA256 hoặc partnerCode không hợp lệ");
        }

        // orderId gửi sang MoMo là OrderCode của đơn hàng: một lần thanh toán cho mọi vé trong đơn.
        var orderInfo = await _db.Orders
            .AsNoTracking()
            .Where(o => o.OrderCode == ipn.OrderId)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                o.TripId,
                o.CustomerId,
                o.ContactName,
                o.ContactEmail,
                o.TotalAmount,
                o.Status,
                TripCode = o.Trip.TripCode,
                DepartureTime = o.Trip.DepartureTime,
                RouteName = o.Trip.Route.Origin + " - " + o.Trip.Route.Destination
            })
            .FirstOrDefaultAsync(ct);

        if (orderInfo == null)
        {
            return (IpnProcessOutcome.OrderNotFound, "Không tìm thấy đơn hàng ứng với orderId");
        }

        long expectedAmount = (long)decimal.Round(orderInfo.TotalAmount, 0, MidpointRounding.AwayFromZero);
        if (expectedAmount != ipn.Amount)
        {
            return (IpnProcessOutcome.InvalidSignatureOrData, "Số tiền thanh toán không khớp với giá trị đơn hàng");
        }

        // Idempotent: nếu đơn đã thanh toán rồi thì trả về thành công mà không xử lý lặp
        if (orderInfo.Status == TicketStatuses.Paid)
        {
            return (IpnProcessOutcome.Success, "Giao dịch đã được ghi nhận trước đó");
        }

        var tickets = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.OrderId == orderInfo.Id)
            .Select(t => new { t.Id, t.SeatId, t.TicketCode, t.TotalAmount, SeatCode = t.Seat.SeatCode })
            .OrderBy(t => t.SeatCode)
            .ToListAsync(ct);

        var ticketIds = tickets.Select(t => t.Id).ToList();
        var seatIds = tickets.Select(t => t.SeatId).ToList();
        string seatList = string.Join(", ", tickets.Select(t => t.SeatCode));

        if (ipn.ResultCode == 0)
        {
            if (orderInfo.Status == TicketStatuses.Cancelled)
            {
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Orders
                    SET [PaymentMethod] = {PaymentMethods.MoMo}, [PaymentTransId] = {ipn.TransId}
                    WHERE [Id] = {orderInfo.Id} AND [PaymentTransId] IS NULL", ct);

                return (IpnProcessOutcome.InvalidSignatureOrData, "Đơn hàng đã bị hủy trước khi nhận IPN");
            }

            var paidAt = DateTime.Now;
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // Chiếm đơn nguyên tử từ "Chờ thanh toán" -> "Đã thanh toán" để chặn hủy đơn / IPN trùng chạy song song.
            int claimed = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Orders
                SET [Status] = {TicketStatuses.Paid},
                    [PaymentMethod] = {PaymentMethods.MoMo},
                    [PaymentTransId] = {ipn.TransId},
                    [PaidAt] = {paidAt}
                WHERE [Id] = {orderInfo.Id}
                  AND [Status] = {TicketStatuses.PendingPayment}", ct);

            if (claimed == 0)
            {
                await transaction.RollbackAsync(ct);
                string? currentStatus = await _db.Orders.AsNoTracking()
                    .Where(o => o.Id == orderInfo.Id)
                    .Select(o => o.Status)
                    .FirstOrDefaultAsync(ct);

                if (currentStatus == TicketStatuses.Paid)
                    return (IpnProcessOutcome.Success, "Giao dịch đã được ghi nhận trước đó");

                // Bổ sung đoạn này để lưu lại mã giao dịch MoMo phục vụ hoàn tiền:
                await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Orders
                    SET [PaymentMethod] = {PaymentMethods.MoMo},
                        [PaymentTransId] = {ipn.TransId}
                    WHERE [Id] = {orderInfo.Id}
                    AND [PaymentTransId] IS NULL", ct);

                return (IpnProcessOutcome.InvalidSignatureOrData, "Đơn hàng đã bị hủy trước khi nhận IPN");
            }

            string? currentTripStatus = await _db.Trips.AsNoTracking()
                .Where(t => t.Id == orderInfo.TripId)
                .Select(t => t.Status)
                .FirstOrDefaultAsync(ct);

            if (currentTripStatus == TripStatuses.Cancelled)
            {
                await CancelClaimedOrderInTransactionAsync(orderInfo.Id, orderInfo.CustomerId, seatIds, releaseSeats: true, ct);
                await transaction.CommitAsync(ct);
                await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);
                return (IpnProcessOutcome.InvalidSignatureOrData, "Chuyến xe đã bị hủy, không thể ghi nhận vé");
            }

            // Thanh toán đến sau khi hết hạn giữ ghế hoặc ghế đã có khách khác giữ/đặt: không bán trùng / không hồi sinh vé đã hủy.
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
                                 && s.HeldByUserId.HasValue
                                 && s.HeldByUserId != orderInfo.CustomerId)), ct);

            if (anyTicketCancelled || seatTakenByOthers)
            {
                await CancelClaimedOrderInTransactionAsync(
                    orderInfo.Id, orderInfo.CustomerId, seatIds, releaseSeats: !seatTakenByOthers, ct);
                await transaction.CommitAsync(ct);
                await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);
                _logger.LogWarning("Đơn {OrderCode} thanh toán muộn nhưng ghế đã thuộc đơn khác hoặc hết hạn giữ, đã hủy đơn (cần hoàn tiền giao dịch {TransId}).",
                    orderInfo.OrderCode, ipn.TransId);
                return (IpnProcessOutcome.InvalidSignatureOrData, "Ghế trong đơn hàng đã hết thời gian giữ và được người khác đặt");
            }

            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Tickets
                SET [Status] = {TicketStatuses.Paid},
                    [PaymentMethod] = {PaymentMethods.MoMo},
                    [PaymentTransId] = {ipn.TransId},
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

            Notification? notif = null;
            if (orderInfo.CustomerId.HasValue)
            {
                notif = new Notification
                {
                    UserId = orderInfo.CustomerId.Value,
                    Type = NotificationTypes.PaymentConfirmed,
                    Title = "Thanh toán thành công",
                    Content = $"Đơn {orderInfo.OrderCode} ({orderInfo.RouteName}, {tickets.Count} vé: {seatList}) đã được thanh toán qua MoMo.",
                    IsRead = false,
                    CreatedAt = paidAt
                };
                _db.Notifications.Add(notif);
                await _db.SaveChangesAsync(ct);
            }

            await transaction.CommitAsync(ct);
            await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);

            if (orderInfo.CustomerId.HasValue)
            {
                try
                {
                    var group = _hubContext.Clients.Group($"user_{orderInfo.CustomerId.Value}");

                    await group.SendAsync("PaymentConfirmed", new PaymentConfirmedEventDto
                    {
                        OrderId = orderInfo.Id,
                        OrderCode = orderInfo.OrderCode,
                        Status = TicketStatuses.Paid
                    }, ct);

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
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Không gửi được thông báo SignalR sau thanh toán đơn {OrderCode}", orderInfo.OrderCode);
                }
            }

            if (!string.IsNullOrWhiteSpace(orderInfo.ContactEmail))
            {
                static string H(string? s) => System.Net.WebUtility.HtmlEncode(s ?? string.Empty);
                string ticketRows = string.Concat(tickets.Select(t =>
                    $"<tr><td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;\">{H(t.SeatCode)}</td>" +
                    $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;font-family:Consolas,monospace;\">{H(t.TicketCode)}</td>" +
                    $"<td style=\"padding:8px 10px;border-bottom:1px solid #e2e8f0;text-align:right;\">{t.TotalAmount:N0} đ</td></tr>"));
                string subject = $"[BusBooking] Hóa đơn điện tử đơn hàng {orderInfo.OrderCode}";
                string body = $"""
                    <!DOCTYPE html>
                    <html lang="vi">
                    <body style="margin:0;padding:0;background:#f1f5f9;font-family:Segoe UI,Arial,sans-serif;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;padding:32px 0;">
                        <tr><td align="center">
                          <table role="presentation" width="560" cellpadding="0" cellspacing="0" style="background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e2e8f0;">
                            <tr><td style="background:#1e1b4b;padding:20px 28px;color:#ffffff;">
                              <div style="font-size:20px;font-weight:bold;">BusBooking</div>
                              <div style="font-size:13px;color:#c7d2fe;">Hóa đơn điện tử &middot; Đơn {H(orderInfo.OrderCode)}</div>
                            </td></tr>
                            <tr><td style="padding:28px;color:#0f172a;font-size:15px;line-height:1.6;">
                              <p style="margin:0 0 12px;">Kính gửi Quý khách <b>{H(orderInfo.ContactName)}</b>,</p>
                              <p style="margin:0 0 18px;">Đơn hàng của Quý khách đã được <b style="color:#15803d;">thanh toán thành công</b> qua ví điện tử MoMo.</p>
                              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="font-size:14px;margin:0 0 18px;">
                                <tr><td style="padding:4px 0;color:#64748b;width:150px;">Mã đơn hàng</td><td style="padding:4px 0;"><b>{H(orderInfo.OrderCode)}</b></td></tr>
                                <tr><td style="padding:4px 0;color:#64748b;">Tuyến xe</td><td style="padding:4px 0;">{H(orderInfo.RouteName)}</td></tr>
                                <tr><td style="padding:4px 0;color:#64748b;">Chuyến</td><td style="padding:4px 0;">{H(orderInfo.TripCode)}</td></tr>
                                <tr><td style="padding:4px 0;color:#64748b;">Khởi hành</td><td style="padding:4px 0;"><b>{orderInfo.DepartureTime:HH:mm dd/MM/yyyy}</b></td></tr>
                                <tr><td style="padding:4px 0;color:#64748b;">Mã giao dịch MoMo</td><td style="padding:4px 0;">{ipn.TransId}</td></tr>
                              </table>
                              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="font-size:14px;border:1px solid #e2e8f0;border-radius:8px;">
                                <tr style="background:#f8fafc;color:#475569;">
                                  <th align="left" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Ghế</th>
                                  <th align="left" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Mã vé</th>
                                  <th align="right" style="padding:8px 10px;border-bottom:1px solid #e2e8f0;">Giá</th>
                                </tr>
                                {ticketRows}
                                <tr><td colspan="2" style="padding:10px;font-weight:bold;">Tổng tiền ({tickets.Count} vé)</td>
                                    <td style="padding:10px;text-align:right;font-weight:bold;color:#4338ca;">{orderInfo.TotalAmount:N0} đ</td></tr>
                              </table>
                              <p style="margin:18px 0 0;">Mỗi ghế có một mã vé riêng, vui lòng xuất trình mã vé khi lên xe.<br/>Chúc Quý khách có một chuyến đi an toàn và thoải mái!</p>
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

                bool emailSent = await _emailService.SendEmailAsync(orderInfo.ContactEmail, subject, body, isHtml: true, ct);
                if (!emailSent)
                {
                    _logger.LogWarning("Không gửi được email hóa đơn cho đơn {OrderCode} tới {Email}", orderInfo.OrderCode, orderInfo.ContactEmail);
                }
            }

            return (IpnProcessOutcome.Success, "Đã xác nhận thanh toán thành công");
        }
        else
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            int claimed = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Orders
                SET [Status] = {TicketStatuses.Cancelled}
                WHERE [Id] = {orderInfo.Id}
                  AND [Status] = {TicketStatuses.PendingPayment}", ct);

            if (claimed == 0)
            {
                await transaction.RollbackAsync(ct);
                return (IpnProcessOutcome.Success, "Đơn hàng đã được xử lý trước đó");
            }

            await CancelClaimedOrderInTransactionAsync(orderInfo.Id, orderInfo.CustomerId, seatIds, releaseSeats: true, ct);
            await transaction.CommitAsync(ct);
            await _seatBroadcaster.SeatsChangedAsync(orderInfo.TripId);
            return (IpnProcessOutcome.Success, "Giao dịch thất bại, đã hủy đơn hàng và nhả ghế");
        }
    }

    /// <summary>
    /// Hủy đơn và các vé trong đơn. Chỉ nhả ghế còn đang "Chờ xác nhận" của chính khách hàng này
    /// (releaseSeats = false khi ghế đã thuộc về đơn khác).
    /// </summary>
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
            await _db.TripSeats
                .Where(s => seatIds.Contains(s.Id)
                            && s.Status == SeatStatuses.Pending
                            && (!s.HeldByUserId.HasValue || s.HeldByUserId == customerId)
                            && !s.Tickets.Any(t => t.Status != TicketStatuses.Cancelled))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, SeatStatuses.Available)
                    .SetProperty(x => x.LockedUntil, (DateTime?)null)
                    .SetProperty(x => x.HeldByUserId, (int?)null), ct);
        }
    }
}
