using BusBooking.Shared.DTOs;

namespace BusBooking.Server.Services;

public interface IVietQrService
{
    PaymentInfoDto CreatePaymentInfo(string orderCode, long amount);
}

public class VietQrService : IVietQrService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<VietQrService> _logger;

    public VietQrService(IConfiguration configuration, ILogger<VietQrService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public PaymentInfoDto CreatePaymentInfo(string orderCode, long amount)
    {
        bool enabled = _configuration.GetValue("VietQr:Enabled", true);
        string bankId = (_configuration["VietQr:BankId"] ?? "MB").Trim();
        string accountNo = (_configuration["VietQr:AccountNo"] ?? string.Empty).Trim();
        string accountName = (_configuration["VietQr:AccountName"] ?? string.Empty).Trim();
        string template = (_configuration["VietQr:Template"] ?? "compact2").Trim();

        if (enabled && !string.IsNullOrWhiteSpace(bankId) && !string.IsNullOrWhiteSpace(accountNo))
        {
            string tpl = string.IsNullOrWhiteSpace(template) ? "compact2" : template;
            // img.vietqr.io hiện redirect .png sang .svg (WinForms Image.FromStream không đọc được SVG),
            // nên dùng endpoint PNG trực tiếp của SePay (chuẩn VietQR/Napas247, trả HTTP 200 image/png).
            string vietQrUrl =
                $"https://qr.sepay.vn/img?acc={Uri.EscapeDataString(accountNo)}" +
                $"&bank={Uri.EscapeDataString(bankId)}" +
                $"&amount={amount}" +
                $"&des={Uri.EscapeDataString(orderCode)}" +
                $"&template={Uri.EscapeDataString(tpl)}";

            _logger.LogInformation("VietQR (SePay PNG): tạo mã QR cho OrderCode={OrderCode}, Amount={Amount}, Bank={BankId}", orderCode, amount, bankId);

            return new PaymentInfoDto
            {
                Provider = "VietQR",
                OrderId = orderCode,
                PayUrl = string.Empty,
                QrCodeUrl = vietQrUrl
            };
        }

        if (enabled && string.IsNullOrWhiteSpace(accountNo))
        {
            _logger.LogWarning("VietQr:Enabled=true nhưng chưa cấu hình VietQr:AccountNo; dùng mã QR dự phòng nội bộ cho OrderCode={OrderCode}.", orderCode);
        }

        return new PaymentInfoDto
        {
            Provider = "VietQR",
            OrderId = orderCode,
            PayUrl = string.Empty,
            QrCodeUrl = $"VIETQR|DEMO|{orderCode}|{amount}"
        };
    }
}
