using System.Globalization;
using BusBooking.Server.Data;
using BusBooking.Server.Extensions;
using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers;

[ApiController]
[Route("api/trips")]
[Authorize(Roles = $"{UserRoles.Customer},{UserRoles.Staff},{UserRoles.Admin}")]
public class TripsController : ControllerBase
{
    /// <summary>Thời gian giữ ghế khi khách bấm chọn trên sơ đồ (tạo đơn thì gia hạn thành 10 phút).</summary>
    private const int SeatHoldMinutes = 5;

    private readonly BusBookingDbContext _db;
    private readonly ISeatLockService _seatLockService;

    public TripsController(BusBookingDbContext db, ISeatLockService seatLockService)
    {
        _db = db;
        _seatLockService = seatLockService;
    }

    // GET /api/trips/locations
    [HttpGet("locations")]
    public async Task<IActionResult> GetLocations(CancellationToken ct)
    {
        var activeRoutes = await _db.Routes
            .AsNoTracking()
            .Where(r => r.Status == RouteStatuses.Active)
            .Select(r => new { r.Origin, r.Destination })
            .ToListAsync(ct);

        var data = new TripLocationsResponseData
        {
            Origins = activeRoutes
                .Select(r => r.Origin)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Destinations = activeRoutes
                .Select(r => r.Destination)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };

        return Ok(ApiResponse<TripLocationsResponseData>.Ok(data, "Thành công"));
    }

    // 12. GET /api/trips?from=...&to=...&date=yyyy-MM-dd
    [HttpGet]
    public async Task<IActionResult> SearchTrips(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? date,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(date))
            return BadRequest(ApiResponse.Fail("Vui lòng nhập ngày khởi hành (date)"));

        if (!DateTime.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
            return BadRequest(ApiResponse.Fail("Ngày khởi hành không đúng định dạng yyyy-MM-dd"));

        await _seatLockService.ReleaseExpiredLocksAsync(null, ct);

        string fromKeyword = from?.Trim() ?? string.Empty;
        string toKeyword = to?.Trim() ?? string.Empty;
        bool filterFrom = !string.IsNullOrWhiteSpace(fromKeyword) && !string.Equals(fromKeyword, "Tất cả", StringComparison.OrdinalIgnoreCase);
        bool filterTo = !string.IsNullOrWhiteSpace(toKeyword) && !string.Equals(toKeyword, "Tất cả", StringComparison.OrdinalIgnoreCase);
        var dayStart = parsedDate.Date;
        var dayEnd = dayStart.AddDays(1);
        var now = DateTime.Now;

        var trips = await _db.Trips
            .AsNoTracking()
            .Where(t => t.Status == TripStatuses.Upcoming &&
                        t.Route.Status == RouteStatuses.Active &&
                        t.DepartureTime > now &&   // không hiện chuyến đã khởi hành (khi tìm trong ngày hôm nay)
                        t.DepartureTime >= dayStart &&
                        t.DepartureTime < dayEnd &&
                        (!filterFrom || t.Route.Origin.Contains(fromKeyword)) &&
                        (!filterTo || t.Route.Destination.Contains(toKeyword)))
            .OrderBy(t => t.DepartureTime)
            .Select(t => new TripSearchItemDto
            {
                TripId = t.Id,
                TripCode = t.TripCode,
                RouteName = t.Route.Origin + " - " + t.Route.Destination,
                Origin = t.Route.Origin,
                Destination = t.Route.Destination,
                DepartureTime = t.DepartureTime,
                EstimatedArrival = t.EstimatedArrival,
                VehicleType = t.Vehicle.VehicleType.Name,
                Price = t.Price + t.Surcharge,
                TotalSeats = t.TripSeats.Count,
                AvailableSeats = t.TripSeats.Count(s => s.Status == SeatStatuses.Available)
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<List<TripSearchItemDto>>.Ok(trips, "Thành công"));
    }

    // 13. GET /api/trips/{tripId}/seats
    [HttpGet("{tripId:int}/seats")]
    public async Task<IActionResult> GetTripSeats(int tripId, CancellationToken ct)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .Include(t => t.Vehicle)
                .ThenInclude(v => v.VehicleType)
            .FirstOrDefaultAsync(t => t.Id == tripId, ct);

        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        await _seatLockService.ReleaseExpiredLocksAsync(tripId, ct);

        decimal seatPrice = trip.Price + trip.Surcharge;
        int userId = User.TryGetUserId(out int uid) ? uid : 0;
        var now = DateTime.Now;

        var rawSeats = await _db.TripSeats
            .AsNoTracking()
            .Where(s => s.TripId == tripId)
            .OrderBy(s => s.SeatCode)
            .Select(s => new
            {
                s.Id,
                s.SeatCode,
                s.Status,
                s.LockedUntil,
                // Ghế khách này đang chọn (chưa tạo đơn): hiện "Đang chọn" trên máy của chính họ.
                HeldByMe = userId > 0
                           && s.Status == SeatStatuses.Pending
                           && s.HeldByUserId == userId
                           && s.LockedUntil > now
                           && !s.Tickets.Any(t => t.Status == TicketStatuses.PendingPayment)
            })
            .ToListAsync(ct);

        var seats = rawSeats
            .Select(s => new TripSeatDto
            {
                SeatId = s.Id,
                SeatCode = s.SeatCode,
                Status = s.Status,
                Price = seatPrice,
                HeldByMe = s.HeldByMe
            })
            .ToList();

        DateTime? myHoldExpiresAt = rawSeats.Where(s => s.HeldByMe).Min(s => s.LockedUntil);

        var points = await _db.RoutePoints
            .AsNoTracking()
            .Where(p => p.RouteId == trip.RouteId)
            .OrderBy(p => p.OrderIndex)
            .ThenBy(p => p.Id)
            .Select(p => new RoutePointDto
            {
                Id = p.Id,
                Type = p.Type,
                Name = p.Name,
                Address = p.Address,
                Latitude = p.Latitude,
                Longitude = p.Longitude
            })
            .ToListAsync(ct);

        var data = new TripSeatsResponseData
        {
            TripId = trip.Id,
            VehicleType = trip.Vehicle.VehicleType.Name,
            Seats = seats,
            PickupPoints = points.Where(p => p.Type == RoutePointTypes.Pickup).ToList(),
            DropoffPoints = points.Where(p => p.Type == RoutePointTypes.Dropoff).ToList(),
            MyHoldExpiresAt = myHoldExpiresAt
        };

        return Ok(ApiResponse<TripSeatsResponseData>.Ok(data, "Thành công"));
    }

    // POST /api/trips/{tripId}/seats/{seatId}/hold
    // Khách bấm chọn ghế trên sơ đồ: giữ ghế ngay (SeatHoldMinutes phút) để người khác không chọn trùng.
    [HttpPost("{tripId:int}/seats/{seatId:int}/hold")]
    public async Task<IActionResult> HoldSeat(int tripId, int seatId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var trip = await _db.Trips.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tripId, ct);
        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));
        if (trip.Status != TripStatuses.Upcoming)
            return Conflict(ApiResponse.Fail("Chuyến xe hiện không còn mở đặt vé"));
        if (trip.DepartureTime <= DateTime.Now)
            return Conflict(ApiResponse.Fail("Chuyến xe đã khởi hành, không thể đặt vé"));

        string? seatCode = await _db.TripSeats.AsNoTracking()
            .Where(s => s.Id == seatId && s.TripId == tripId)
            .Select(s => s.SeatCode)
            .FirstOrDefaultAsync(ct);
        if (seatCode == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy ghế trên chuyến xe này"));

        await _seatLockService.ReleaseExpiredLocksAsync(tripId, ct);

        var (outcome, heldUntil) = await _seatLockService.HoldSeatAsync(
            tripId, seatId, userId, BookingLimits.MaxSeatsPerOrder, TimeSpan.FromMinutes(SeatHoldMinutes), ct);

        return outcome switch
        {
            SeatHoldOutcome.Held => Ok(ApiResponse<SeatHoldResponseData>.Ok(
                new SeatHoldResponseData { SeatId = seatId, HeldUntil = heldUntil },
                $"Đã giữ ghế {seatCode} trong {SeatHoldMinutes} phút")),
            SeatHoldOutcome.LimitReached => Conflict(ApiResponse.Fail(
                $"Mỗi đơn hàng chỉ được đặt tối đa {BookingLimits.MaxSeatsPerOrder} ghế")),
            _ => Conflict(ApiResponse.Fail($"Ghế {seatCode} vừa có khách khác chọn, vui lòng chọn ghế khác"))
        };
    }

    // DELETE /api/trips/{tripId}/seats/{seatId}/hold — khách bỏ chọn một ghế.
    [HttpDelete("{tripId:int}/seats/{seatId:int}/hold")]
    public async Task<IActionResult> ReleaseSeat(int tripId, int seatId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        int released = await _seatLockService.ReleaseHoldsAsync(tripId, userId, seatId, ct);
        return Ok(ApiResponse<int>.Ok(released, released > 0 ? "Đã bỏ giữ ghế" : "Ghế không do bạn giữ"));
    }

    // DELETE /api/trips/{tripId}/holds — khách đóng sơ đồ ghế: nhả mọi ghế đang chọn (không đụng ghế đã tạo đơn).
    [HttpDelete("{tripId:int}/holds")]
    public async Task<IActionResult> ReleaseAllSeats(int tripId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int userId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        int released = await _seatLockService.ReleaseHoldsAsync(tripId, userId, null, ct);
        return Ok(ApiResponse<int>.Ok(released, $"Đã bỏ giữ {released} ghế"));
    }
}
