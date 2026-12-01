namespace BusBooking.Server.Services;

/// <summary>
/// Chạy nền định kỳ để nhả các ghế giữ chỗ đã hết hạn và hủy vé chờ thanh toán tương ứng,
/// không phụ thuộc vào việc có request nào gọi tới hay không.
/// </summary>
public class SeatLockCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SeatLockCleanupService> _logger;

    public SeatLockCleanupService(IServiceScopeFactory scopeFactory, ILogger<SeatLockCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        try
        {
            // Chạy một lần ngay khi server khởi động (không đợi hết 1 phút đầu), sau đó lặp theo chu kỳ.
            do
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var seatLockService = scope.ServiceProvider.GetRequiredService<ISeatLockService>();
                    await seatLockService.ReleaseExpiredLocksAsync(null, stoppingToken);

                    // Chuyến tới giờ -> Đang chạy, quá giờ đến -> Hoàn thành; xe hết lịch bảo trì -> Hoạt động.
                    var db = scope.ServiceProvider.GetRequiredService<BusBooking.Server.Data.BusBookingDbContext>();
                    await TripStatusService.AdvanceStatusesAsync(db, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Database có thể chưa sẵn sàng (đang khởi tạo / mất kết nối): ghi log và thử lại ở lần sau.
                    _logger.LogWarning(ex, "Không thể dọn ghế hết hạn trong lần chạy này.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Server đang tắt.
        }
    }
}
