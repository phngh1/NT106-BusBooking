namespace BusBooking.Server.Helpers;

/// <summary>Quy tắc xếp lịch chuyến dùng chung (Admin tạo/sửa chuyến và dữ liệu demo tự sinh).</summary>
public static class ScheduleRules
{
    /// <summary>Thời gian nghỉ tối thiểu giữa hai chuyến của cùng một xe / tài xế / phụ xe.</summary>
    public const int TurnaroundMinutes = 60;

    /// <summary>
    /// Hai khoảng chạy [start1, end1) và [start2, end2) có "đụng" nhau không,
    /// tính cả thời gian nghỉ bắt buộc ở giữa.
    /// </summary>
    public static bool Clashes(DateTime start1, DateTime end1, DateTime start2, DateTime end2)
        => start1 < end2.AddMinutes(TurnaroundMinutes) && start2 < end1.AddMinutes(TurnaroundMinutes);
}
