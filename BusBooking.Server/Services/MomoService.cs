using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BusBooking.Shared.DTOs;

namespace BusBooking.Server.Services;

public interface IMomoService
{
    Task<(bool Success, PaymentInfoDto? PaymentInfo, string ErrorMessage)> CreatePaymentAsync(
        string orderId,
        long amount,
        string orderInfo,
        string redirectUrl,
        string ipnUrl,
        CancellationToken ct = default);

    bool VerifyIpnSignature(MomoIpnRequest ipn);
    string ComputeIpnSignature(MomoIpnRequest ipn);
    (string RedirectUrl, string IpnUrl) ResolveCallbackUrls(string requestScheme, string requestHost);
    string PartnerCode { get; }
}

public class MomoService : IMomoService
{
    private const string DefaultPartnerCode = "MOMO_PARTNER_CODE";
    private const string DefaultAccessKey = "MOMO_ACCESS_KEY";
    private const string DefaultSecretKey = "MOMO_SECRET_KEY_DEV_2026";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MomoService> _logger;

    public MomoService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<MomoService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public string PartnerCode => string.IsNullOrWhiteSpace(_configuration["Momo:PartnerCode"]) ? DefaultPartnerCode : _configuration["Momo:PartnerCode"]!.Trim();
    private string AccessKey => string.IsNullOrWhiteSpace(_configuration["Momo:AccessKey"]) ? DefaultAccessKey : _configuration["Momo:AccessKey"]!.Trim();
    private string SecretKey => string.IsNullOrWhiteSpace(_configuration["Momo:SecretKey"]) ? DefaultSecretKey : _configuration["Momo:SecretKey"]!.Trim();
    private string Endpoint => _configuration["Momo:Endpoint"] ?? "https://test-payment.momo.vn/v2/gateway/api/create";
    private string RequestType => string.IsNullOrWhiteSpace(_configuration["Momo:RequestType"]) ? "captureWallet" : _configuration["Momo:RequestType"]!.Trim();
    private bool CallLiveApi => _configuration.GetValue("Momo:CallLiveApi", false);

    public (string RedirectUrl, string IpnUrl) ResolveCallbackUrls(string requestScheme, string requestHost)
    {
        string configuredBase = (_configuration["Momo:PublicBaseUrl"] ?? string.Empty).Trim().TrimEnd('/');
        string baseUrl = !string.IsNullOrWhiteSpace(configuredBase)
            ? configuredBase
            : $"{requestScheme}://{requestHost}".TrimEnd('/');

        string? customIpn = _configuration["Momo:IpnUrl"]?.Trim();
        string? customRedirect = _configuration["Momo:RedirectUrl"]?.Trim();

        string ipnUrl = !string.IsNullOrWhiteSpace(customIpn) ? customIpn : $"{baseUrl}/api/payments/momo/ipn";
        string redirectUrl = !string.IsNullOrWhiteSpace(customRedirect) ? customRedirect : $"{baseUrl}/api/payments/momo/return";

        return (redirectUrl, ipnUrl);
    }

    public async Task<(bool Success, PaymentInfoDto? PaymentInfo, string ErrorMessage)> CreatePaymentAsync(
        string orderId,
        long amount,
        string orderInfo,
        string redirectUrl,
        string ipnUrl,
        CancellationToken ct = default)
    {
        string requestId = $"RQ{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{RandomNumberGenerator.GetInt32(100, 999)}";
        string requestType = RequestType;
        string extraData = string.Empty;

        // Chuỗi ký chuẩn MoMo v2 (các khóa sắp xếp theo thứ tự a-z)
        string rawHash =
            $"accessKey={AccessKey}" +
            $"&amount={amount}" +
            $"&extraData={extraData}" +
            $"&ipnUrl={ipnUrl}" +
            $"&orderId={orderId}" +
            $"&orderInfo={orderInfo}" +
            $"&partnerCode={PartnerCode}" +
            $"&redirectUrl={redirectUrl}" +
            $"&requestId={requestId}" +
            $"&requestType={requestType}";

        string signature = ComputeHmacSha256(rawHash, SecretKey);

        if (!CallLiveApi)
        {
            string mockPayUrl = $"https://test-payment.momo.vn/v2/gateway/pay?t={signature[..16]}&orderId={Uri.EscapeDataString(orderId)}";
            string qrPayload = $"2|99|{PartnerCode}|MoMo|{orderId}|0|0|{amount}|{orderInfo}";

            _logger.LogInformation("MoMo local sandbox mode: tạo giao dịch OrderId={OrderId}, Amount={Amount}, Signature={Signature}", orderId, amount, signature);

            return (true, new PaymentInfoDto
            {
                Provider = "MoMo",
                OrderId = orderId,
                PayUrl = mockPayUrl,
                QrCodeUrl = qrPayload
            }, string.Empty);
        }

        if (string.IsNullOrWhiteSpace(PartnerCode) || PartnerCode == DefaultPartnerCode ||
            string.IsNullOrWhiteSpace(AccessKey) || AccessKey == DefaultAccessKey ||
            string.IsNullOrWhiteSpace(SecretKey) || SecretKey == DefaultSecretKey)
        {
            return (false, null, "Chưa cấu hình Momo:PartnerCode, Momo:AccessKey hoặc Momo:SecretKey thật để gọi cổng MoMo.");
        }
        if (ipnUrl.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
            ipnUrl.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase))
        {
            return (false, null, "Khi bật Momo:CallLiveApi = true, vui lòng cấu hình Momo:PublicBaseUrl bằng domain HTTPS công khai (vd: ngrok) để MoMo có thể gửi IPN.");
        }
        try
        {
            var payload = new
            {
                partnerCode = PartnerCode,
                partnerName = "BusBooking",
                storeId = "BusBookingStore",
                requestId,
                amount,
                orderId,
                orderInfo,
                redirectUrl,
                ipnUrl,
                lang = "vi",
                extraData,

                requestType,
                signature
            };

            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(15);

            using var response = await client.PostAsJsonAsync(Endpoint, payload, ct);
            string body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("MoMo HTTP error {StatusCode}: {Body}", response.StatusCode, body);
                string? detail = TryExtractMomoMessage(body);
                return (false, null, string.IsNullOrWhiteSpace(detail)
                    ? $"Không tạo được giao dịch với MoMo (HTTP {(int)response.StatusCode})"
                    : $"Không tạo được giao dịch với MoMo: {detail}");
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            int resultCode = root.TryGetProperty("resultCode", out var rc) ? rc.GetInt32() : -1;
            if (resultCode != 0)
            {
                string msg = root.TryGetProperty("message", out var m) ? m.GetString() ?? "Lỗi MoMo" : "Lỗi MoMo";
                _logger.LogWarning("MoMo từ chối tạo giao dịch ({ResultCode}): {Message}", resultCode, msg);
                return (false, null, $"Không tạo được giao dịch với MoMo: {msg}");
            }

            string payUrl = root.TryGetProperty("payUrl", out var pUrl) ? pUrl.GetString() ?? string.Empty : string.Empty;
            string qrCodeUrl = root.TryGetProperty("qrCodeUrl", out var qUrl) ? qUrl.GetString() ?? string.Empty : string.Empty;
            if (string.IsNullOrWhiteSpace(qrCodeUrl) && !string.IsNullOrWhiteSpace(payUrl))
            {
                qrCodeUrl = payUrl;
            }

            return (true, new PaymentInfoDto
            {
                Provider = "MoMo",
                OrderId = orderId,
                PayUrl = payUrl,
                QrCodeUrl = qrCodeUrl
            }, string.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi kết nối cổng thanh toán MoMo cho OrderId={OrderId}", orderId);
            return (false, null, "Không tạo được giao dịch với MoMo");
        }
    }

    public string ComputeIpnSignature(MomoIpnRequest ipn)
    {
        string rawHash =
            $"accessKey={AccessKey}" +
            $"&amount={ipn.Amount}" +
            $"&extraData={ipn.ExtraData ?? string.Empty}" +
            $"&message={ipn.Message ?? string.Empty}" +
            $"&orderId={ipn.OrderId ?? string.Empty}" +
            $"&orderInfo={ipn.OrderInfo ?? string.Empty}" +
            $"&orderType={ipn.OrderType ?? string.Empty}" +
            $"&partnerCode={ipn.PartnerCode ?? string.Empty}" +
            $"&payType={ipn.PayType ?? string.Empty}" +
            $"&requestId={ipn.RequestId ?? string.Empty}" +
            $"&responseTime={ipn.ResponseTime}" +
            $"&resultCode={ipn.ResultCode}" +
            $"&transId={ipn.TransId}";

        return ComputeHmacSha256(rawHash, SecretKey);
    }

    public bool VerifyIpnSignature(MomoIpnRequest ipn)
    {
        if (string.IsNullOrWhiteSpace(ipn.Signature))
            return false;

        if (!string.Equals(ipn.PartnerCode, PartnerCode, StringComparison.Ordinal))
            return false;

        string expected = ComputeIpnSignature(ipn);
        byte[] expectedBytes = Encoding.UTF8.GetBytes(expected.ToLowerInvariant());
        byte[] actualBytes = Encoding.UTF8.GetBytes(ipn.Signature.Trim().ToLowerInvariant());

        return expectedBytes.Length == actualBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    private static string? TryExtractMomoMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var msg))
                return msg.GetString();
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static string ComputeHmacSha256(string data, string secretKey)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        byte[] hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}
