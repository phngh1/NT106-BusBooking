using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using BusBooking.Shared.Enums;

namespace BusBooking.Server.Services;

public class SmtpEmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IConfiguration configuration, ILogger<SmtpEmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<bool> SendOtpEmailAsync(string toEmail, string code, string purpose, CancellationToken cancellationToken = default)
    {
        string subject = purpose == OtpPurposes.Register
            ? "[BusBooking] Mã xác thực đăng ký tài khoản"
            : "[BusBooking] Mã xác thực khôi phục mật khẩu";

        string actionText = purpose == OtpPurposes.Register
            ? "hoàn tất đăng ký tài khoản"
            : "đặt lại mật khẩu tài khoản";

        string body = $"""
            <!DOCTYPE html>
            <html lang="vi">
            <body style="margin:0;padding:0;background:#f1f5f9;font-family:Segoe UI,Arial,sans-serif;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f1f5f9;padding:32px 0;">
                <tr><td align="center">
                  <table role="presentation" width="480" cellpadding="0" cellspacing="0" style="background:#ffffff;border-radius:12px;overflow:hidden;border:1px solid #e2e8f0;">
                    <tr><td style="background:#1e1b4b;padding:20px 28px;color:#ffffff;font-size:20px;font-weight:bold;">BusBooking</td></tr>
                    <tr><td style="padding:28px;color:#0f172a;font-size:15px;line-height:1.6;">
                      <p style="margin:0 0 12px;">Xin chào Quý khách,</p>
                      <p style="margin:0 0 20px;">Mã xác thực (OTP) để {actionText} của bạn là:</p>
                      <div style="text-align:center;margin:0 0 20px;">
                        <span style="display:inline-block;padding:14px 28px;background:#eef2ff;border:1px solid #c7d2fe;border-radius:10px;font-size:30px;font-weight:bold;letter-spacing:8px;color:#4338ca;">{code}</span>
                      </div>
                      <p style="margin:0 0 8px;">Mã có hiệu lực trong <b>5 phút</b>. Vui lòng <b>không chia sẻ</b> mã này cho bất kỳ ai, kể cả nhân viên BusBooking.</p>
                      <p style="margin:0;color:#64748b;font-size:13px;">Nếu bạn không thực hiện yêu cầu này, hãy bỏ qua email.</p>
                    </td></tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;

        _logger.LogInformation("Chuẩn bị gửi OTP mục đích {Purpose} tới {Email}", purpose, toEmail);
        return await SendEmailInternalAsync(toEmail, subject, body, isHtml: true, devOtpCode: code, inlinePngImages: null, cancellationToken);
    }

    public Task<bool> SendEmailAsync(string toEmail, string subject, string body, bool isHtml = false, CancellationToken cancellationToken = default)
        => SendEmailInternalAsync(toEmail, subject, body, isHtml, devOtpCode: null, inlinePngImages: null, cancellationToken);

    public Task<bool> SendEmailWithInlineImagesAsync(
        string toEmail,
        string subject,
        string htmlBody,
        IReadOnlyDictionary<string, byte[]> inlinePngImages,
        CancellationToken cancellationToken = default)
        => SendEmailInternalAsync(toEmail, subject, htmlBody, isHtml: true, devOtpCode: null, inlinePngImages, cancellationToken);

    private async Task<bool> SendEmailInternalAsync(
        string toEmail,
        string subject,
        string body,
        bool isHtml,
        string? devOtpCode,
        IReadOnlyDictionary<string, byte[]>? inlinePngImages,
        CancellationToken cancellationToken)
    {
        string host = _configuration["Smtp:Host"] ?? "smtp.gmail.com";
        int port = _configuration.GetValue("Smtp:Port", 587);
        string? user = _configuration["Smtp:User"];
        string? pass = _configuration["Smtp:Pass"];
        string fromName = _configuration["Smtp:FromName"] ?? "BusBooking System";
        bool enableFallbackLog = _configuration.GetValue("Smtp:EnableFallbackLog", true);

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(pass))
        {
            if (enableFallbackLog)
            {
                _logger.LogWarning(
                    "Chưa cấu hình Smtp:User/Smtp:Pass trong appsettings.json. Bật chế độ fallback log Email tới {Email}. {OtpInfo}",
                    toEmail,
                    devOtpCode != null ? $"OTP={devOtpCode}" : string.Empty);

                Console.WriteLine("=======================================================");
                Console.WriteLine($"[DEV EMAIL FALLBACK] To: {toEmail}");
                Console.WriteLine($"Subject: {subject}");
                if (devOtpCode != null)
                    Console.WriteLine($"OTP CODE: >>> {devOtpCode} <<<");
                Console.WriteLine("=======================================================");
                return true;
            }

            _logger.LogError("Chưa cấu hình Smtp:User hoặc Smtp:Pass và EnableFallbackLog=false.");
            return false;
        }

        try
        {
            using var client = new SmtpClient(host, port)
            {
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(user.Trim(), pass),
                EnableSsl = true,
                Timeout = 15000
            };

            using var message = new MailMessage
            {
                From = new MailAddress(user.Trim(), fromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = isHtml,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8
            };
            message.To.Add(toEmail.Trim());

            var disposables = new List<IDisposable>();
            try
            {
                if (isHtml && inlinePngImages is { Count: > 0 })
                {
                    var htmlView = AlternateView.CreateAlternateViewFromString(body, Encoding.UTF8, MediaTypeNames.Text.Html);
                    foreach (var kv in inlinePngImages)
                    {
                        var stream = new MemoryStream(kv.Value);
                        var resource = new LinkedResource(stream, "image/png")
                        {
                            ContentId = kv.Key,
                            TransferEncoding = TransferEncoding.Base64
                        };
                        htmlView.LinkedResources.Add(resource);
                        disposables.Add(stream);
                    }
                    message.AlternateViews.Add(htmlView);
                    disposables.Add(htmlView);
                }

                cancellationToken.ThrowIfCancellationRequested();
                await client.SendMailAsync(message, cancellationToken);
            }
            finally
            {
                foreach (var d in disposables)
                    d.Dispose();
            }

            _logger.LogInformation("Đã gửi email thành công tới {Email} qua SMTP {Host}:{Port}", toEmail, host, port);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gửi email qua máy chủ SMTP {Host}:{Port} tới {Email}", host, port, toEmail);
            return false;
        }
    }
}
