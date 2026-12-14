using System.Security.Cryptography;
using System.Text;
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
    private readonly IPaymentConfirmationService _confirmationService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentsController> _logger;

    public PaymentsController(
        BusBookingDbContext db,
        IPaymentConfirmationService confirmationService,
        IConfiguration configuration,
        ILogger<PaymentsController> logger)
    {
        _db = db;
        _confirmationService = confirmationService;
        _configuration = configuration;
        _logger = logger;
    }

    // POST /api/payments/sepay/webhook: Webhook tự động đối soát chuyển khoản VietQR từ SePay
    [HttpPost("sepay/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> SePayWebhook([FromBody] SePayWebhookRequest? request, CancellationToken ct)
    {
        string? configuredApiKey = _configuration["SePay:ApiKey"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configuredApiKey))
        {
            string authHeader = Request.Headers.Authorization.ToString().Trim();
            const string prefix = "Apikey ";
            if (!authHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("SePay webhook bị từ chối: thiếu header Authorization Apikey.");
                return Unauthorized(ApiResponse.Fail("Thiếu hoặc sai định dạng API Key"));
            }

            string providedKey = authHeader[prefix.Length..].Trim();
            byte[] expectedBytes = Encoding.UTF8.GetBytes(configuredApiKey);
            byte[] actualBytes = Encoding.UTF8.GetBytes(providedKey);
            if (expectedBytes.Length != actualBytes.Length ||
                !CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes))
            {
                _logger.LogWarning("SePay webhook bị từ chối: API Key không khớp.");
                return Unauthorized(ApiResponse.Fail("API Key không hợp lệ"));
            }
        }

        if (request == null || !string.Equals(request.TransferType, "in", StringComparison.OrdinalIgnoreCase))
        {
            return Ok(new { success = true });
        }

        string content = request.Content?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(content) || request.TransferAmount <= 0)
        {
            return Ok(new { success = true });
        }

        var pendingOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.Status == TicketStatuses.PendingPayment)
            .OrderByDescending(o => o.Id)
            .Select(o => new { o.Id, o.OrderCode, o.TotalAmount })
            .ToListAsync(ct);

        var matchedOrder = pendingOrders
            .Where(o => !string.IsNullOrWhiteSpace(o.OrderCode) &&
                        content.Contains(o.OrderCode, StringComparison.OrdinalIgnoreCase) &&
                        request.TransferAmount >= o.TotalAmount)
            .OrderByDescending(o => o.OrderCode.Length)
            .FirstOrDefault();

        if (matchedOrder == null)
        {
            _logger.LogInformation("SePay webhook bỏ qua giao dịch Id={TransId}, Amount={Amount}: không khớp đơn chờ thanh toán nào.", request.Id, request.TransferAmount);
            return Ok(new { success = true });
        }

        long transId = request.Id > 0 ? request.Id : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (success, _, message) = await _confirmationService.ConfirmVietQrPaymentAsync(matchedOrder.Id, transId, ct);
        _logger.LogInformation("SePay webhook xử lý đơn {OrderCode}: Success={Success}, Message={Message}", matchedOrder.OrderCode, success, message);

        return Ok(new { success = true });
    }

    // POST /api/payments/simulate/{orderId}: Giả lập xác nhận thanh toán thành công (chỉ bật ở Development/Local)
    [HttpPost("simulate/{orderId:int}")]
    [Authorize(Roles = $"{UserRoles.Customer},{UserRoles.Staff},{UserRoles.Admin}")]
    public async Task<IActionResult> SimulatePaymentSuccess(
        int orderId,
        [FromServices] IWebHostEnvironment env,
        CancellationToken ct)
    {
        if (!env.IsDevelopment())
            return NotFound(ApiResponse.Fail("Chức năng giả lập thanh toán đã tắt trên môi trường Production"));

        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var order = await _db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orderId, ct);
        if (order == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy đơn hàng"));

        bool isCounterStaff = User.IsInRole(UserRoles.Staff) || User.IsInRole(UserRoles.Admin);
        if (!isCounterStaff && order.CustomerId != userId)
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse.Fail("Đơn hàng không thuộc về người dùng hiện tại"));

        if (order.Status == TicketStatuses.Cancelled)
            return Conflict(ApiResponse.Fail("Đơn hàng đã bị hủy, không thể thanh toán"));

        long transId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (success, data, message) = await _confirmationService.ConfirmVietQrPaymentAsync(orderId, transId, ct);
        if (!success || data == null)
            return BadRequest(ApiResponse.Fail(message));

        return Ok(ApiResponse<PaymentStatusResponseData>.Ok(data, "Giả lập thanh toán VietQR thành công"));
    }

    // POST /api/payments/cash/confirm/{orderId}: Nhân viên / Admin xác nhận đã thu tiền mặt tại quầy cho đơn đang chờ thanh toán
    [HttpPost("cash/confirm/{orderId:int}")]
    [Authorize(Roles = $"{UserRoles.Staff},{UserRoles.Admin}")]
    public async Task<IActionResult> ConfirmCashPayment(int orderId, CancellationToken ct)
    {
        var (success, data, message) = await _confirmationService.ConfirmCashPaymentAsync(orderId, ct);
        if (!success || data == null)
            return BadRequest(ApiResponse.Fail(message));

        return Ok(ApiResponse<PaymentStatusResponseData>.Ok(data, message));
    }
}
