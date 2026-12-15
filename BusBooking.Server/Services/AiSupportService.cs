using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Services;

public interface IAiSupportService
{
    Task<SupportMessageDto?> TryGenerateTier1ReplyAsync(
        int ticketId,
        int customerId,
        string customerMessage,
        CancellationToken ct = default);
}

public class AiSupportService : IAiSupportService
{
    private const string BotEmail = "ai-assistant@nhaxe.vn";
    private readonly BusBookingDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiSupportService> _logger;

    public AiSupportService(
        BusBookingDbContext db,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AiSupportService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<SupportMessageDto?> TryGenerateTier1ReplyAsync(
        int ticketId,
        int customerId,
        string customerMessage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(customerMessage))
            return null;

        var ticket = await _db.SupportTickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket == null || ticket.Status == SupportTicketStatuses.Resolved || ticket.HandlerId.HasValue)
            return null;

        // Truy vấn dữ liệu thật từ Database để AI trả lời chính xác theo nghiệp vụ
        var now = DateTime.Now;
        double maxShuttleRadiusKm = _configuration.GetValue("Shuttle:MaxRadiusKm", 5.0);

        var customerTickets = await _db.Tickets
            .AsNoTracking()
            .Where(t => t.CustomerId == customerId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(8)
            .Select(t => new CustomerTicketSnapshot(
                t.TicketCode,
                t.Trip.TripCode,
                t.Trip.Route.Origin + " - " + t.Trip.Route.Destination,
                t.Trip.DepartureTime,
                t.Seat.SeatCode,
                t.Status,
                t.TotalAmount,
                t.ShuttleAddress))
            .ToListAsync(ct);

        var upcomingTrips = await _db.Trips
            .AsNoTracking()
            .Where(tr => tr.Status == TripStatuses.Upcoming && tr.DepartureTime > now)
            .OrderBy(tr => tr.DepartureTime)
            .Take(12)
            .Select(tr => new UpcomingTripSnapshot(
                tr.TripCode,
                tr.Route.Origin,
                tr.Route.Destination,
                tr.DepartureTime,
                tr.Price + tr.Surcharge,
                tr.Vehicle.VehicleType.Name,
                tr.TripSeats.Count(s => s.Status == SeatStatuses.Available)))
            .ToListAsync(ct);

        var history = await _db.SupportMessages
            .AsNoTracking()
            .Where(m => m.SupportTicketId == ticketId)
            .OrderByDescending(m => m.SentAt)
            .Take(8)
            .OrderBy(m => m.SentAt)
            .Select(m => new { m.SenderRole, m.Content })
            .ToListAsync(ct);

        string replyText;
        string normalized = RemoveDiacritics(customerMessage).ToLowerInvariant();
        if (normalized.Contains("nhan vien") || normalized.Contains("nguoi that") || normalized.Contains("tong dai") || normalized.Contains("tu van"))
        {
            replyText = "Em đã chuyển yêu cầu của anh/chị tới nhân viên hỗ trợ trực tiếp. Anh/chị vui lòng giữ kết nối, nhân viên BusBooking sẽ phản hồi trong ít phút ạ.";
        }
        else
        {
            string? llmReply = await TryCallGeminiAsync(
                customerMessage,
                history.Select(h => $"{h.SenderRole}: {h.Content}").ToList(),
                customerTickets,
                upcomingTrips,
                maxShuttleRadiusKm,
                now,
                ct);

            replyText = !string.IsNullOrWhiteSpace(llmReply)
                ? llmReply
                : BuildDatabaseGroundedReply(customerMessage, customerTickets, upcomingTrips, maxShuttleRadiusKm, now);
        }

        var botUser = await EnsureBotUserAsync(ct);

        var aiMsg = new SupportMessage
        {
            SupportTicketId = ticketId,
            SenderId = botUser.Id,
            SenderRole = "AI",
            Content = replyText,
            SentAt = DateTime.Now
        };

        _db.SupportMessages.Add(aiMsg);
        ticket.UpdatedAt = aiMsg.SentAt;
        // Giữ ticket.HandlerId == null và Status == Pending để nhân viên hỗ trợ thật vẫn nhìn thấy và có thể tiếp nhận bất kỳ lúc nào.
        await _db.SaveChangesAsync(ct);

        return new SupportMessageDto
        {
            Id = aiMsg.Id,
            TicketId = ticketId,
            SenderId = botUser.Id,
            SenderName = botUser.FullName,
            SenderRole = aiMsg.SenderRole,
            Content = aiMsg.Content,
            SentAt = aiMsg.SentAt
        };
    }

    private async Task<User> EnsureBotUserAsync(CancellationToken ct)
    {
        var bot = await _db.Users.FirstOrDefaultAsync(u => u.Email == BotEmail, ct);
        if (bot != null)
            return bot;

        bot = new User
        {
            FullName = "Trợ lý AI BusBooking",
            Email = BotEmail,
            Phone = "19006868",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
            Role = UserRoles.Support,
            Status = AccountStatuses.Locked, // Tài khoản hệ thống, không dùng để đăng nhập
            CreatedAt = DateTime.Now
        };
        _db.Users.Add(bot);
        await _db.SaveChangesAsync(ct);
        return bot;
    }

    private async Task<string?> TryCallGeminiAsync(
        string customerMessage,
        IReadOnlyList<string> recentHistory,
        IReadOnlyList<CustomerTicketSnapshot> tickets,
        IReadOnlyList<UpcomingTripSnapshot> trips,
        double maxShuttleRadiusKm,
        DateTime now,
        CancellationToken ct)
    {
        string? apiKey = _configuration["AiSupport:ApiKey"]?.Trim();
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        string model = _configuration["AiSupport:Model"]?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(model))
            model = "gemini-2.5-flash";

        var contextSb = new StringBuilder();
        contextSb.AppendLine("Bạn là Trợ lý AI hỗ trợ bước 1 của hệ thống đặt vé xe khách BusBooking.");
        contextSb.AppendLine("Hãy trả lời ngắn gọn, lịch sự bằng tiếng Việt, CHỈ dùng dữ liệu thật bên dưới. Không bịa thêm tuyến xe, giá vé hay mã vé.");
        contextSb.AppendLine($"Thời điểm hiện tại: {now:HH:mm dd/MM/yyyy}.");
        contextSb.AppendLine($"Quy định nghiệp vụ: Đặt tối đa {BookingLimits.MaxSeatsPerOrder} ghế/đơn; giữ ghế 15 phút khi chờ thanh toán VietQR; chỉ được hủy vé trước giờ khởi hành ít nhất 12 tiếng (do nhân viên hỗ trợ xử lý); xe trung chuyển đón tận nơi trong bán kính tối đa {maxShuttleRadiusKm:0.##} km quanh điểm đón.");
        contextSb.AppendLine();
        contextSb.AppendLine("VÉ GẦN ĐÂY CỦA KHÁCH HÀNG:");
        if (tickets.Count == 0)
        {
            contextSb.AppendLine("- Khách chưa có vé nào.");
        }
        else
        {
            foreach (var tk in tickets)
            {
                bool canCancel = tk.Status != TicketStatuses.Cancelled && tk.DepartureTime > now.AddHours(12);
                contextSb.AppendLine($"- Mã vé {tk.TicketCode} | Chuyến {tk.TripCode} ({tk.RouteName}) | Ghế {tk.SeatCode} | Khởi hành {tk.DepartureTime:HH:mm dd/MM/yyyy} | Giá {tk.TotalAmount:N0}đ | Trạng thái: {tk.Status} | Đủ điều kiện hủy (>=12h): {(canCancel ? "Có" : "Không")}");
            }
        }
        contextSb.AppendLine();
        contextSb.AppendLine("CÁC CHUYẾN XE SẮP CHẠY TRONG HỆ THỐNG:");
        if (trips.Count == 0)
        {
            contextSb.AppendLine("- Hiện chưa có chuyến sắp chạy.");
        }
        else
        {
            foreach (var tr in trips)
            {
                contextSb.AppendLine($"- {tr.TripCode}: {tr.Origin} -> {tr.Destination} | {tr.DepartureTime:HH:mm dd/MM/yyyy} | {tr.VehicleType} | Giá {tr.Fare:N0}đ | Còn {tr.AvailableSeats} ghế trống");
            }
        }
        if (recentHistory.Count > 0)
        {
            contextSb.AppendLine();
            contextSb.AppendLine("LỊCH SỬ HỘI THOẠI GẦN ĐÂY:");
            foreach (var line in recentHistory)
                contextSb.AppendLine(line);
        }

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(12);

            var payload = new
            {
                systemInstruction = new
                {
                    parts = new[] { new { text = contextSb.ToString() } }
                },
                contents = new[]
                {
                    new
                    {
                        role = "user",
                        parts = new[] { new { text = customerMessage } }
                    }
                },
                generationConfig = new
                {
                    temperature = 0.2,
                    maxOutputTokens = 400
                }
            };

            string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            using var resp = await client.PostAsJsonAsync(url, payload, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var text = candidates[0]
                    .GetProperty("content")
                    .GetProperty("parts")[0]
                    .GetProperty("text")
                    .GetString();
                return text?.Trim();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gọi Gemini API cho AI Support thất bại, chuyển sang trả lời theo DB nội bộ.");
        }

        return null;
    }

    private static string RemoveDiacritics(string text)
    {
        var formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (char ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch == 'đ' ? 'd' : ch == 'Đ' ? 'D' : ch);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
    }

    private static string BuildDatabaseGroundedReply(
        string question,
        IReadOnlyList<CustomerTicketSnapshot> tickets,
        IReadOnlyList<UpcomingTripSnapshot> trips,
        double maxShuttleRadiusKm,
        DateTime now)
    {
        string q = RemoveDiacritics(question).ToLowerInvariant();
        var sb = new StringBuilder();

        if (q.Contains("huy") || q.Contains("hoan"))
        {
            sb.AppendLine("Về quy định hủy vé: hệ thống chỉ hỗ trợ hủy vé trước giờ khởi hành ít nhất 12 tiếng.");
            var activeTickets = tickets.Where(t => t.Status != TicketStatuses.Cancelled).ToList();
            if (activeTickets.Count == 0)
            {
                sb.AppendLine("Tra cứu tài khoản của anh/chị hiện chưa có vé nào đang hoạt động để hủy.");
            }
            else
            {
                sb.AppendLine("Thông tin vé của anh/chị trong hệ thống:");
                foreach (var tk in activeTickets.Take(4))
                {
                    bool eligible = tk.DepartureTime > now.AddHours(12);
                    sb.AppendLine($"• Vé {tk.TicketCode} ({tk.RouteName}, ghế {tk.SeatCode}, chạy lúc {tk.DepartureTime:HH:mm dd/MM}): {(eligible ? "Đủ điều kiện hủy (>=12h)" : "Không thể hủy (còn dưới 12h hoặc đã chạy)")}");
                }
                sb.AppendLine("Nếu anh/chị muốn hủy vé hợp lệ, hãy nhắn mã vé kèm lý do để nhân viên hỗ trợ xử lý ngay ạ.");
            }
            return sb.ToString().Trim();
        }

        if (q.Contains("ve cua toi") || q.Contains("ma ve") || q.Contains("don") || q.Contains("kiem tra ve") || q.Contains("trang thai") || q.Contains("tra cuu"))
        {
            if (tickets.Count == 0)
            {
                return "Em đã tra cứu nhưng tài khoản của anh/chị hiện chưa có vé nào được đặt trong hệ thống ạ.";
            }

            sb.AppendLine($"Em đã tra cứu {tickets.Count} vé gần nhất của anh/chị:");
            foreach (var tk in tickets.Take(5))
            {
                sb.Append($"• {tk.TicketCode} | {tk.RouteName} ({tk.TripCode}) | Ghế {tk.SeatCode} | {tk.DepartureTime:HH:mm dd/MM} | {tk.Status} ({tk.TotalAmount:N0}đ)");
                if (!string.IsNullOrWhiteSpace(tk.ShuttleAddress))
                    sb.Append($" | Trung chuyển: {tk.ShuttleAddress}");
                sb.AppendLine();
            }
            return sb.ToString().Trim();
        }

        if (q.Contains("trung chuyen") || q.Contains("don tan noi") || q.Contains("ban kinh") || q.Contains("ban do"))
        {
            return $"BusBooking hỗ trợ đặt xe trung chuyển tận nơi miễn phí trong bán kính tối đa {maxShuttleRadiusKm:0.##} km tính từ điểm đón của tuyến. Khi chọn ghế ở màn hình Đặt vé, anh/chị tích chọn 'Đón trung chuyển tận nơi' và chọn vị trí trên bản đồ để hệ thống kiểm tra khoảng cách tự động ạ.";
        }

        if (q.Contains("thanh toan") || q.Contains("vietqr") || q.Contains("chuyen khoan"))
        {
            return "Khi đặt vé online, hệ thống giữ ghế trong 15 phút và tạo mã VietQR. Sau khi anh/chị chuyển khoản đúng nội dung, hệ thống tự động xác nhận qua SePay và gửi vé điện tử kèm mã QR vào email của anh/chị ngay lập tức ạ.";
        }

        if (q.Contains("chuyen") || q.Contains("tuyen") || q.Contains("gia") || q.Contains("lich") || q.Contains("con ghe") ||
            q.Contains("da lat") || q.Contains("vung tau") || q.Contains("can tho") || q.Contains("hcm") || q.Contains("sai gon"))
        {
            var matched = trips.Where(tr =>
                q.Contains(RemoveDiacritics(tr.Origin).ToLowerInvariant()) ||
                q.Contains(RemoveDiacritics(tr.Destination).ToLowerInvariant())).ToList();
            var list = matched.Count > 0 ? matched : trips.ToList();

            if (list.Count == 0)
            {
                return "Hiện tại hệ thống chưa có chuyến xe sắp khởi hành nào được mở bán ạ.";
            }

            sb.AppendLine("Em đã tra cứu các chuyến xe sắp khởi hành từ hệ thống:");
            foreach (var tr in list.Take(5))
            {
                sb.AppendLine($"• {tr.TripCode}: {tr.Origin} → {tr.Destination} | {tr.DepartureTime:HH:mm dd/MM} | {tr.VehicleType} | {tr.Fare:N0}đ | Còn {tr.AvailableSeats} ghế trống");
            }
            return sb.ToString().Trim();
        }

        return "Xin chào anh/chị! Em là Trợ lý AI BusBooking (hỗ trợ bước 1). Em có thể tra cứu trực tiếp từ dữ liệu hệ thống giúp anh/chị:\n" +
               "• Kiểm tra thông tin vé đã đặt & điều kiện hủy vé (trước >=12h)\n" +
               "• Tra cứu lịch chạy, giá vé, số ghế trống các tuyến xe\n" +
               "• Hướng dẫn thanh toán VietQR & đặt xe trung chuyển theo bán kính\n" +
               "Hoặc anh/chị nhắn 'gặp nhân viên' để kết nối với tư vấn viên trực tiếp ạ.";
    }

    private sealed record CustomerTicketSnapshot(
        string TicketCode,
        string TripCode,
        string RouteName,
        DateTime DepartureTime,
        string SeatCode,
        string Status,
        decimal TotalAmount,
        string? ShuttleAddress);

    private sealed record UpcomingTripSnapshot(
        string TripCode,
        string Origin,
        string Destination,
        DateTime DepartureTime,
        decimal Fare,
        string VehicleType,
        int AvailableSeats);
}
