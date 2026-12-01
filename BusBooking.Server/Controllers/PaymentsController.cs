using System.Net;
using BusBooking.Server.Data;
using BusBooking.Server.Extensions;
using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers;

[ApiController]
[Route("api/payments")]
public class PaymentsController : ControllerBase
{
    private readonly BusBookingDbContext _db;
    private readonly IMomoService _momoService;
    private readonly IPaymentConfirmationService _confirmationService;

    public PaymentsController(
        BusBookingDbContext db,
        IMomoService momoService,
        IPaymentConfirmationService confirmationService)
    {
        _db = db;
        _momoService = momoService;
        _confirmationService = confirmationService;
    }

    // 15. POST /api/payments/momo/ipn
    [HttpPost("momo/ipn")]
    [AllowAnonymous]
    public async Task<IActionResult> MomoIpn([FromBody] MomoIpnRequest request, CancellationToken ct)
    {
        var (outcome, message) = await _confirmationService.ProcessMomoIpnAsync(request, ct);

        return outcome switch
        {
            IpnProcessOutcome.Success => NoContent(),
            IpnProcessOutcome.OrderNotFound => NotFound(ApiResponse.Fail(message)),
            _ => BadRequest(ApiResponse.Fail(message))
        };
    }

    // Trang redirect sau khi khách bấm "Mở liên kết MoMo" và thanh toán trên trình duyệt.
    // Xác thực chữ ký từ query string (idempotent với IPN) để cập nhật đơn ngay cả khi test local chưa có webhook public.
    [HttpGet("momo/return")]
    [AllowAnonymous]
    public async Task<IActionResult> MomoReturn([FromQuery] MomoIpnRequest request, CancellationToken ct)
    {
        var (outcome, message) = await _confirmationService.ProcessMomoIpnAsync(request, ct);
        bool paidSuccess = outcome == IpnProcessOutcome.Success && request.ResultCode == 0;

        string title = paidSuccess ? "Thanh toán MoMo thành công" : "Thanh toán MoMo chưa hoàn tất";
        string color = paidSuccess ? "#15803d" : "#b91c1c";
        string safeOrderId = WebUtility.HtmlEncode(request.OrderId ?? string.Empty);
        string safeMessage = WebUtility.HtmlEncode(
            paidSuccess ? "Đơn đặt vé của bạn đã được xác nhận." : (string.IsNullOrWhiteSpace(request.Message) ? message : request.Message));

        string html = $"""
            <!DOCTYPE html>
            <html lang="vi">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>{title}</title>
            </head>
            <body style="margin:0;background:#f1f5f9;font-family:Segoe UI,Arial,sans-serif;display:flex;align-items:center;justify-content:center;min-height:100vh;">
              <div style="background:#ffffff;border:1px solid #e2e8f0;border-radius:14px;padding:32px;max-width:460px;width:90%;text-align:center;box-shadow:0 8px 24px rgba(15,23,42,0.08);">
                <h2 style="margin:0 0 12px;color:{color};">{title}</h2>
                <p style="margin:0 0 8px;color:#334155;font-size:15px;">Mã đơn: <b>{safeOrderId}</b></p>
                <p style="margin:0 0 20px;color:#475569;font-size:14px;">{safeMessage}</p>
                <p style="margin:0;color:#64748b;font-size:13px;">Bạn có thể đóng tab trình duyệt này và quay lại ứng dụng <b>BusBooking</b>.</p>
              </div>
            </body>
            </html>
            """;

        return Content(html, "text/html; charset=utf-8");
    }

    // Endpoint hỗ trợ giả lập thanh toán MoMo thành công để test local khi chưa có public IP cho Webhook (Chỉ mở trong môi trường Development)
    // POST /api/payments/momo/simulate/{orderId}: giả lập MoMo thanh toán thành công cho cả đơn hàng.
    [HttpPost("momo/simulate/{orderId:int}")]
    [Authorize(Roles = UserRoles.Customer)]
    public async Task<IActionResult> SimulateMomoPaymentSuccess(
        int orderId,
        [FromServices] IWebHostEnvironment env,
        CancellationToken ct)
    {
        if (!env.IsDevelopment())
            return NotFound(ApiResponse.Fail("Chức năng giả lập chỉ hỗ trợ trong môi trường kiểm thử (Development)"));

        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var order = await _db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy đơn hàng"));

        if (order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        if (order.Status == TicketStatuses.Cancelled)
            return Conflict(ApiResponse.Fail("Đơn hàng đã bị hủy, không thể thanh toán"));

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var ipn = new MomoIpnRequest
        {
            PartnerCode = _momoService.PartnerCode,
            OrderId = order.OrderCode,
            RequestId = $"SIM{nowMs}",
            Amount = (long)order.TotalAmount,
            OrderInfo = $"Thanh toan don {order.OrderCode}",
            OrderType = "momo_wallet",
            TransId = nowMs,
            ResultCode = 0,
            Message = "Successful.",
            PayType = "qr",
            ResponseTime = nowMs,
            ExtraData = string.Empty
        };
        ipn.Signature = _momoService.ComputeIpnSignature(ipn);

        var (outcome, message) = await _confirmationService.ProcessMomoIpnAsync(ipn, ct);
        if (outcome != IpnProcessOutcome.Success)
            return BadRequest(ApiResponse.Fail(message));

        var updated = await _db.Orders.AsNoTracking().FirstAsync(o => o.Id == orderId, ct);
        return Ok(ApiResponse<PaymentStatusResponseData>.Ok(new PaymentStatusResponseData
        {
            OrderId = updated.Id,
            OrderCode = updated.OrderCode,
            Status = updated.Status,
            PaidAt = updated.PaidAt
        }, "Giả lập thanh toán MoMo thành công"));
    }
}
