using System.Data;
using BusBooking.Server.Data;
using BusBooking.Shared.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BusBooking.Server.Services;

public enum SeatHoldOutcome
{
    Held,
    Taken,
    LimitReached
}

public interface ISeatLockService
{
    Task ReleaseExpiredLocksAsync(int? tripId = null, CancellationToken ct = default);

    /// <summary>
    /// Chiếm ghế nguyên tử. Ghế chiếm được khi đang trống, khi khóa cũ đã hết hạn, hoặc khi chính
    /// <paramref name="holderUserId"/> đang giữ ghế đó (bấm chọn, chưa tạo đơn).
    /// </summary>
    Task<bool> TryAcquireSeatAsync(int tripId, int seatId, string targetStatus, DateTime? lockedUntil, DateTime now,
        int? holderUserId, CancellationToken ct = default);

    /// <summary>Giữ ghế khi khách bấm chọn trên sơ đồ; mọi ghế khách đang chọn trên chuyến được gia hạn cùng mốc.</summary>
    Task<(SeatHoldOutcome Outcome, DateTime HeldUntil)> HoldSeatAsync(int tripId, int seatId, int userId, int maxSeats,
        TimeSpan duration, CancellationToken ct = default);

    /// <summary>Nhả ghế khách đang chọn (một ghế, hoặc mọi ghế trên chuyến khi seatId = null). Không đụng tới ghế đã tạo đơn.</summary>
    Task<int> ReleaseHoldsAsync(int tripId, int userId, int? seatId, CancellationToken ct = default);
}

public class SeatLockService : ISeatLockService
{
    private readonly BusBookingDbContext _db;
    private readonly ISeatBroadcaster _broadcaster;

    public SeatLockService(BusBookingDbContext db, ISeatBroadcaster broadcaster)
    {
        _db = db;
        _broadcaster = broadcaster;
    }

    /// <summary>
    /// Giải phóng các ghế đã hết hạn giữ chỗ (LockedUntil <= hiện tại) và hủy vé chờ thanh toán tương ứng.
    /// Cập nhật nguyên tử bằng SQL để tránh DbUpdateConcurrencyException khi có nhiều request chạy song song.
    /// </summary>
    public async Task ReleaseExpiredLocksAsync(int? tripId = null, CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        var releasedSeats = await strategy.ExecuteAsync(async () =>
        {
            var now = DateTime.Now;
            var seats = new List<(int SeatId, int TripId)>();

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            var connection = _db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                await _db.Database.OpenConnectionAsync(ct);

            await using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = transaction.GetDbTransaction();
                cmd.CommandText = tripId.HasValue
                    ? @"UPDATE TripSeats
                        SET [Status] = @avail, [LockedUntil] = NULL, [HeldByUserId] = NULL
                        OUTPUT INSERTED.[Id], INSERTED.[TripId]
                        WHERE [TripId] = @tripId
                          AND [Status] = @pending
                          AND [LockedUntil] IS NOT NULL
                          AND [LockedUntil] <= @now"
                    : @"UPDATE TripSeats
                        SET [Status] = @avail, [LockedUntil] = NULL, [HeldByUserId] = NULL
                        OUTPUT INSERTED.[Id], INSERTED.[TripId]
                        WHERE [Status] = @pending
                          AND [LockedUntil] IS NOT NULL
                          AND [LockedUntil] <= @now";

                AddParam(cmd, "@avail", SeatStatuses.Available);
                AddParam(cmd, "@pending", SeatStatuses.Pending);
                AddParam(cmd, "@now", now);
                if (tripId.HasValue)
                    AddParam(cmd, "@tripId", tripId.Value);

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    seats.Add((reader.GetInt32(0), reader.GetInt32(1)));
                }
            }

            if (seats.Count == 0)
            {
                await PurgeAbandonedTicketsAsync(ct);
                await transaction.CommitAsync(ct);
                return seats;
            }

            var seatIds = seats.Select(s => s.SeatId).Distinct().ToList();
            var affectedOrderIds = await _db.Tickets
                .Where(t => seatIds.Contains(t.SeatId) && t.Status == TicketStatuses.PendingPayment && t.OrderId.HasValue)
                .Select(t => t.OrderId!.Value)
                .Distinct()
                .ToListAsync(ct);

            await _db.Tickets
                .Where(t => seatIds.Contains(t.SeatId) && t.Status == TicketStatuses.PendingPayment)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TicketStatuses.Cancelled), ct);

            if (affectedOrderIds.Count > 0)
            {
                // Đơn hàng chờ thanh toán mà mọi vé bên trong đã bị hủy (hết hạn giữ ghế) thì hủy theo.
                await _db.Orders
                    .Where(o => affectedOrderIds.Contains(o.Id)
                                && o.Status == TicketStatuses.PendingPayment
                                && !o.Tickets.Any(t => t.Status != TicketStatuses.Cancelled))
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, TicketStatuses.Cancelled), ct);
            }

            await PurgeAbandonedTicketsAsync(ct);
            await transaction.CommitAsync(ct);
            return seats;
        });

        if (releasedSeats.Count > 0)
            await _broadcaster.SeatsChangedAsync(releasedSeats.Select(s => s.TripId));
    }

    /// <summary>
    /// Xóa hẳn vé bị hủy khi chưa từng thanh toán (hết hạn giữ ghế, đóng màn hình QR, thanh toán thất bại,
    /// chuyến bị hủy trước khi khách trả tiền). Chỉ xóa khi cả đơn đã "Đã hủy": đơn hủy là trạng thái cuối,
    /// webhook đến muộn bị từ chối ngay ở bước kiểm tra trạng thái đơn nên không cần vé nữa.
    /// Dòng Orders được giữ lại để đối soát giao dịch đến muộn.
    /// Vé hủy sau khi đã thanh toán (PaidAt có giá trị) luôn được giữ.
    /// </summary>
    private Task<int> PurgeAbandonedTicketsAsync(CancellationToken ct) =>
    _db.Database.ExecuteSqlInterpolatedAsync($@"
        DELETE tk FROM Tickets tk
        WHERE tk.[Status] = {TicketStatuses.Cancelled}
          AND tk.[PaidAt] IS NULL
          AND (tk.[OrderId] IS NULL
               OR EXISTS (SELECT 1 FROM Orders o
                          WHERE o.[Id] = tk.[OrderId]
                            AND o.[Status] = {TicketStatuses.Cancelled}
                            AND o.[PaymentTransId] IS NULL
                            AND o.[PaidAt] IS NULL))", ct);

    private static void AddParam(System.Data.Common.DbCommand cmd, string name, object value)
    {
        var param = cmd.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        cmd.Parameters.Add(param);
    }

    /// <summary>
    /// Khóa hoặc chiếm ghế nguyên tử trong transaction để chống đặt trùng cùng một ghế.
    /// </summary>
    public async Task<bool> TryAcquireSeatAsync(
        int tripId,
        int seatId,
        string targetStatus,
        DateTime? lockedUntil,
        DateTime now,
        int? holderUserId,
        CancellationToken ct = default)
    {
        // Điều kiện thứ ba: ghế do chính khách này đang giữ (bấm chọn) và chưa thuộc đơn chờ thanh toán nào.
        // Với holderUserId = null (bán tại quầy) thì [HeldByUserId] = NULL luôn sai: không lấy được ghế khách đang giữ.
        int affectedRows = await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE TripSeats
            SET [Status] = {targetStatus}, [LockedUntil] = {lockedUntil}, [HeldByUserId] = {holderUserId}
            WHERE [Id] = {seatId}
              AND [TripId] = {tripId}
              AND (
                  [Status] = {SeatStatuses.Available}
                  OR ([Status] = {SeatStatuses.Pending} AND ([LockedUntil] IS NULL OR [LockedUntil] <= {now}))
                  OR ([Status] = {SeatStatuses.Pending} AND [HeldByUserId] = {holderUserId}
                      AND NOT EXISTS (SELECT 1 FROM Tickets tk
                                      WHERE tk.[SeatId] = TripSeats.[Id] AND tk.[Status] = {TicketStatuses.PendingPayment}))
              )", ct);

        if (affectedRows == 0)
            return false;

        // Ghế vừa chiếm được thì mọi vé "Chờ thanh toán" cũ trên ghế này đều đã hết hạn giữ chỗ
        // (vé mới chưa được tạo): hủy chúng để thanh toán đến muộn của đơn cũ không bán trùng ghế.
        await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE Tickets
            SET [Status] = {TicketStatuses.Cancelled}
            WHERE [SeatId] = {seatId}
              AND [Status] = {TicketStatuses.PendingPayment}", ct);

        return true;
    }

    public async Task<(SeatHoldOutcome Outcome, DateTime HeldUntil)> HoldSeatAsync(
        int tripId,
        int seatId,
        int userId,
        int maxSeats,
        TimeSpan duration,
        CancellationToken ct = default)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        var result = await strategy.ExecuteAsync(async () =>
        {
            var now = DateTime.Now;
            var heldUntil = now.Add(duration);

            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            // Tuần tự hóa thao tác giữ ghế của cùng một khách trên cùng một chuyến để kiểm tra giới hạn ghế an toàn.
            string lockKey = $"hold:{tripId}:{userId}";
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC sp_getapplock @Resource = {lockKey}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 5000;",
                ct);

            // Số ghế khách đang chọn (chưa tạo đơn) trên chuyến, không tính ghế đang bấm (bấm lại để gia hạn).
            int heldCount = await _db.TripSeats.CountAsync(s =>
                s.TripId == tripId
                && s.Id != seatId
                && s.Status == SeatStatuses.Pending
                && s.LockedUntil > now
                && (s.HeldByUserId == userId
                    || s.Tickets.Any(t => t.CustomerId == userId && t.Status == TicketStatuses.PendingPayment)), ct);
            if (heldCount >= maxSeats)
            {
                await transaction.RollbackAsync(ct);
                return (Outcome: SeatHoldOutcome.LimitReached, HeldUntil: default(DateTime));
            }

            bool acquired = await TryAcquireSeatAsync(tripId, seatId, SeatStatuses.Pending, heldUntil, now, userId, ct);
            if (!acquired)
            {
                await transaction.RollbackAsync(ct);
                return (Outcome: SeatHoldOutcome.Taken, HeldUntil: default(DateTime));
            }

            // Mỗi lần chọn thêm ghế thì cả nhóm ghế đang chọn được tính lại thời gian giữ (một đồng hồ chung).
            await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE TripSeats
                SET [LockedUntil] = {heldUntil}
                WHERE [TripId] = {tripId}
                  AND [Status] = {SeatStatuses.Pending}
                  AND [HeldByUserId] = {userId}
                  AND [LockedUntil] > {now}
                  AND NOT EXISTS (SELECT 1 FROM Tickets tk
                                  WHERE tk.[SeatId] = TripSeats.[Id] AND tk.[Status] = {TicketStatuses.PendingPayment})", ct);

            await transaction.CommitAsync(ct);
            return (Outcome: SeatHoldOutcome.Held, HeldUntil: heldUntil);
        });

        if (result.Outcome == SeatHoldOutcome.Held)
            await _broadcaster.SeatsChangedAsync(tripId);

        return result;
    }

    public async Task<int> ReleaseHoldsAsync(int tripId, int userId, int? seatId, CancellationToken ct = default)
    {
        int onlySeatId = seatId ?? 0;   // 0 = mọi ghế khách đang chọn trên chuyến
        int affected = await _db.Database.ExecuteSqlInterpolatedAsync($@"
            UPDATE TripSeats
            SET [Status] = {SeatStatuses.Available}, [LockedUntil] = NULL, [HeldByUserId] = NULL
            WHERE [TripId] = {tripId}
              AND ({onlySeatId} = 0 OR [Id] = {onlySeatId})
              AND [Status] = {SeatStatuses.Pending}
              AND [HeldByUserId] = {userId}
              AND NOT EXISTS (SELECT 1 FROM Tickets tk
                              WHERE tk.[SeatId] = TripSeats.[Id] AND tk.[Status] = {TicketStatuses.PendingPayment})", ct);

        if (affected > 0)
            await _broadcaster.SeatsChangedAsync(tripId);

        return affected;
    }
}
