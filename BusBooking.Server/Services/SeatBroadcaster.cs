using BusBooking.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace BusBooking.Server.Services;

/// <summary>
/// Báo realtime (SignalR) cho mọi client đang mở sơ đồ ghế của một chuyến rằng trạng thái ghế vừa đổi.
/// Chỉ gửi mã chuyến: client tự tải lại sơ đồ để biết ghế nào là của mình (HeldByMe).
/// </summary>
public interface ISeatBroadcaster
{
    Task SeatsChangedAsync(int tripId);
    Task SeatsChangedAsync(IEnumerable<int> tripIds);
}

public class SeatBroadcaster : ISeatBroadcaster
{
    public const string EventName = "SeatsChanged";

    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ILogger<SeatBroadcaster> _logger;

    public SeatBroadcaster(IHubContext<SupportHub> hubContext, ILogger<SeatBroadcaster> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public static string TripGroup(int tripId) => $"trip_{tripId}";

    public async Task SeatsChangedAsync(int tripId)
    {
        try
        {
            await _hubContext.Clients.Group(TripGroup(tripId)).SendAsync(EventName, tripId);
        }
        catch (Exception ex)
        {
            // Không làm hỏng nghiệp vụ chính chỉ vì gửi realtime lỗi: client vẫn còn cơ chế tự làm mới định kỳ.
            _logger.LogWarning(ex, "Không gửi được sự kiện {Event} cho chuyến {TripId}", EventName, tripId);
        }
    }

    public async Task SeatsChangedAsync(IEnumerable<int> tripIds)
    {
        foreach (int tripId in tripIds.Distinct())
            await SeatsChangedAsync(tripId);
    }
}
