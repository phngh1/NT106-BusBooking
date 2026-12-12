using BusBooking.Server.Data;
using BusBooking.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Services;

/// <summary>
/// Tự cập nhật trạng thái theo thời gian thực, chạy định kỳ cùng job dọn ghế:
/// - Chuyến "Sắp khởi hành" đã tới giờ chạy  -> "Đang chạy".
/// - Chuyến "Đang chạy"/"Sắp khởi hành" đã quá giờ đến dự kiến -> "Hoàn thành".
/// - Xe "Bảo trì" mà mọi lịch bảo trì đã kết thúc -> "Hoạt động";
///   xe "Hoạt động" có lịch bảo trì phủ ngày hôm nay -> "Bảo trì".
/// Chuyến đã hủy và xe bảo trì đặt tay (không có lịch) không bị đụng tới.
/// </summary>
public static class TripStatusService
{
    public static async Task AdvanceStatusesAsync(BusBookingDbContext db, CancellationToken ct = default)
    {
        var now = DateTime.Now;
        var today = DateTime.Today;

        await db.Trips
            .Where(t => (t.Status == TripStatuses.Upcoming || t.Status == TripStatuses.Running)
                        && t.EstimatedArrival <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TripStatuses.Completed), ct);

        await db.Trips
            .Where(t => t.Status == TripStatuses.Upcoming && t.DepartureTime <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TripStatuses.Running), ct);

        await db.Vehicles
            .Where(v => v.Status == VehicleStatuses.Maintenance
                        && db.MaintenanceSchedules.Any(m => m.VehicleId == v.Id)
                        && !db.MaintenanceSchedules.Any(m => m.VehicleId == v.Id && m.EndDate >= today))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VehicleStatuses.Active), ct);

        await db.Vehicles
            .Where(v => v.Status == VehicleStatuses.Active
                        && db.MaintenanceSchedules.Any(m => m.VehicleId == v.Id && m.StartDate <= today && m.EndDate >= today)
                        && !db.Trips.Any(t => t.VehicleId == v.Id && t.Status == TripStatuses.Running))
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VehicleStatuses.Maintenance), ct);
    }
}
