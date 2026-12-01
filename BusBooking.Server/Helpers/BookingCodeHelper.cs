namespace BusBooking.Server.Helpers;

/// <summary>
/// Hàm dùng chung cho đặt vé theo đơn hàng (online và tại quầy).
/// </summary>
public static class BookingCodeHelper
{
    // Cùng quy tắc với số điện thoại ở trang Tài khoản (AccountController): 8-15 ký tự số, cho phép + - và khoảng trắng.
    private static readonly System.Text.RegularExpressions.Regex PhoneRegex =
        new(@"^[0-9+\-\s]{8,15}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    public static bool IsValidPhone(string? phone)
        => !string.IsNullOrWhiteSpace(phone) && PhoneRegex.IsMatch(phone.Trim());

    public static string NewTicketCode(DateTime now)
        => $"VE{now:yyyyMMdd}{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

    public static string NewOrderCode(DateTime now)
        => $"DH{now:yyyyMMdd}{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

    /// <summary>
    /// Gộp danh sách ghế: ưu tiên SeatIds, nếu rỗng thì dùng SeatId cũ; bỏ trùng và bỏ giá trị không hợp lệ.
    /// Sắp xếp tăng dần để mọi giao dịch luôn khóa ghế theo cùng một thứ tự (tránh deadlock khi
    /// hai người cùng giữ các ghế chồng lên nhau).
    /// </summary>
    public static List<int> NormalizeSeatIds(IEnumerable<int>? seatIds, int legacySeatId)
    {
        var list = (seatIds ?? Enumerable.Empty<int>()).Where(id => id > 0).Distinct().OrderBy(id => id).ToList();
        if (list.Count == 0 && legacySeatId > 0)
            list.Add(legacySeatId);
        return list;
    }
}
