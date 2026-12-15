using System.Data;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Extensions;
using BusBooking.Server.Helpers;
using BusBooking.Server.Hubs;
using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers.Admin;

[ApiController]
[Route("api/admin/trips")]
[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Support},{UserRoles.Staff}")]
public class AdminTripsController : ControllerBase
{
    private static readonly HashSet<string> ValidTripStatuses = new(StringComparer.Ordinal)
    {
        TripStatuses.Upcoming,
        TripStatuses.Running,
        TripStatuses.Completed,
        TripStatuses.Cancelled
    };

    private readonly BusBookingDbContext _db;
    private readonly ISeatLockService _seatLockService;
    private readonly IHubContext<SupportHub> _hubContext;
    private readonly ISeatBroadcaster _seatBroadcaster;

    public AdminTripsController(
        BusBookingDbContext db,
        ISeatLockService seatLockService,
        IHubContext<SupportHub> hubContext,
        ISeatBroadcaster seatBroadcaster)
    {
        _db = db;
        _seatLockService = seatLockService;
        _hubContext = hubContext;
        _seatBroadcaster = seatBroadcaster;
    }

    // 25. GET /api/admin/trips
    [HttpGet]
    public async Task<IActionResult> GetTrips(
        [FromQuery] string? tripCode,
        [FromQuery] int? routeId,
        [FromQuery] string? status,
        [FromQuery] DateTime? date,
        CancellationToken ct = default)
    {
        await _seatLockService.ReleaseExpiredLocksAsync(ct: ct);

        var query = _db.Trips.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(tripCode))
        {
            string codeFilter = tripCode.Trim();
            query = query.Where(tr => tr.TripCode.Contains(codeFilter));
        }

        if (routeId.HasValue && routeId.Value > 0)
        {
            query = query.Where(tr => tr.RouteId == routeId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            string statusFilter = status.Trim();
            query = query.Where(tr => tr.Status == statusFilter);
        }

        if (date.HasValue)
        {
            var start = date.Value.Date;
            var end = start.AddDays(1);
            query = query.Where(tr => tr.DepartureTime >= start && tr.DepartureTime < end);
        }

        var items = await query
            .OrderByDescending(tr => tr.DepartureTime)
            .ThenByDescending(tr => tr.Id)
            .Select(tr => new AdminTripDto
            {
                TripId = tr.Id,
                TripCode = tr.TripCode,
                RouteName = tr.Route.Origin + " - " + tr.Route.Destination,
                DepartureTime = tr.DepartureTime,
                VehiclePlate = tr.Vehicle.LicensePlate,
                DriverName = tr.Driver.FullName,
                AssistantName = tr.Assistant != null ? tr.Assistant.FullName : null,
                Price = tr.Price,
                BookedSeats = tr.TripSeats.Count(s => s.Status != SeatStatuses.Available),
                TotalSeats = tr.TripSeats.Count,
                Status = tr.Status
            })
            .ToListAsync(ct);

        var paged = new PagedResult<AdminTripDto>
        {
            Items = items,
            Page = 1,
            PageSize = items.Count,
            TotalItems = items.Count
        };

        return Ok(ApiResponse<PagedResult<AdminTripDto>>.Ok(paged, "Thành công"));
    }

    // 26. GET /api/admin/trips/form-options
    [HttpGet("form-options")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Support},{UserRoles.Staff}")]
    public async Task<IActionResult> GetFormOptions([FromQuery] int? tripId, CancellationToken ct)
    {
        // Khi sửa chuyến: luôn kèm tuyến/xe/tài xế/phụ xe hiện tại của chuyến dù chúng đã ngừng hoạt động,
        // bảo trì hay bị khóa; nếu không, combobox không chọn được giá trị cũ và lặng lẽ đổi sang mục đầu tiên.
        var current = tripId is > 0
            ? await _db.Trips.AsNoTracking()
                .Where(tr => tr.Id == tripId.Value)
                .Select(tr => new { tr.RouteId, tr.VehicleId, tr.DriverId, tr.AssistantId })
                .FirstOrDefaultAsync(ct)
            : null;
        int keepRouteId = current?.RouteId ?? 0;
        int keepVehicleId = current?.VehicleId ?? 0;
        int keepDriverId = current?.DriverId ?? 0;
        int keepAssistantId = current?.AssistantId ?? 0;

        var routes = await _db.Routes
            .AsNoTracking()
            .Where(r => r.Status == RouteStatuses.Active || r.Id == keepRouteId)
            .OrderBy(r => r.Origin)
            .ThenBy(r => r.Destination)
            .Select(r => new OptionItemDto
            {
                Id = r.Id,
                Name = r.Origin + " - " + r.Destination
            })
            .ToListAsync(ct);

        // Xe "Bảo trì" theo lịch (còn lịch chưa kết thúc) vẫn hiện để xếp chuyến SAU đợt bảo trì;
        // trùng ngày bảo trì sẽ bị CheckScheduleConflictAsync chặn. Xe bảo trì đặt tay (không lịch) thì ẩn.
        var today = DateTime.Today;
        var vehicles = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.Status == VehicleStatuses.Active
                        || (v.Status == VehicleStatuses.Maintenance
                            && _db.MaintenanceSchedules.Any(m => m.VehicleId == v.Id && m.EndDate >= today))
                        || v.Id == keepVehicleId)
            .OrderBy(v => v.LicensePlate)
            .Select(v => new VehicleOptionDto
            {
                Id = v.Id,
                LicensePlate = v.LicensePlate
            })
            .ToListAsync(ct);

        var staffUsers = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRoles.Staff
                        && (u.Status == AccountStatuses.Active || u.Id == keepDriverId || u.Id == keepAssistantId))
            .OrderBy(u => u.FullName)
            .Select(u => new StaffOptionDto
            {
                Id = u.Id,
                FullName = u.FullName
            })
            .ToListAsync(ct);

        var data = new TripFormOptionsDto
        {
            Routes = routes,
            Vehicles = vehicles,
            Drivers = staffUsers,
            Assistants = staffUsers
        };

        return Ok(ApiResponse<TripFormOptionsDto>.Ok(data, "Thành công"));
    }

    // 27. POST /api/admin/trips
    [HttpPost]
    [Authorize(Roles = UserRoles.Admin)] // Support chỉ được xem chuyến & sơ đồ ghế
    public async Task<IActionResult> CreateTrip([FromBody] CreateTripRequest request, CancellationToken ct)
    {
        if (request.RouteId <= 0 ||
            request.VehicleId <= 0 ||
            request.DriverId <= 0 ||
            request.DepartureTime == default ||
            request.Price <= 0 ||
            request.Surcharge < 0 ||
            (request.AssistantId.HasValue && request.AssistantId.Value <= 0))
        {
            return BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng"));
        }

        if (request.AssistantId.HasValue && request.AssistantId.Value == request.DriverId)
            return BadRequest(ApiResponse.Fail("Tài xế và phụ xe không thể là cùng một người"));

        if (request.DepartureTime <= DateTime.Now)
            return BadRequest(ApiResponse.Fail("Giờ khởi hành phải ở tương lai"));

        var (errorResult, route, vehicle) = await ValidateTripResourcesAsync(
            null, request, isCancelledTarget: false, ct);
        if (errorResult != null || route == null || vehicle == null)
            return errorResult!;

        int durationMinutes = route.DurationMinutes is > 0 ? route.DurationMinutes.Value : 180;
        var estimatedArrival = request.DepartureTime.AddMinutes(durationMinutes);

        var conflictError = await CheckScheduleConflictAsync(
            null, request.VehicleId, request.DriverId, request.AssistantId,
            request.DepartureTime, estimatedArrival, ct);
        if (conflictError != null)
            return conflictError;

        string tripCode = await GenerateNextTripCodeAsync(ct);

        var strategy = _db.Database.CreateExecutionStrategy();
        var trip = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            var newTrip = new Trip
            {
                TripCode = tripCode,
                RouteId = route.Id,
                VehicleId = vehicle.Id,
                DriverId = request.DriverId,
                AssistantId = request.AssistantId,
                DepartureTime = request.DepartureTime,
                EstimatedArrival = estimatedArrival,
                Price = request.Price,
                Surcharge = request.Surcharge,
                Status = TripStatuses.Upcoming,
                CreatedAt = DateTime.Now
            };

            _db.Trips.Add(newTrip);
            await _db.SaveChangesAsync(ct);

            var seats = DbSeeder.GenerateSeatsForTrip(newTrip.Id, vehicle.VehicleType.SeatCount);
            _db.TripSeats.AddRange(seats);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return newTrip;
        });

        var data = new CreateTripResponseData
        {
            TripId = trip.Id,
            TripCode = trip.TripCode
        };

        return StatusCode(StatusCodes.Status201Created, ApiResponse<CreateTripResponseData>.Ok(data, "Thêm chuyến thành công"));
    }

    // 27b. POST /api/admin/trips/batch (Tạo chuyến xe hàng loạt theo lịch cố định)
    [HttpPost("batch")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> BatchCreateTrips([FromBody] BatchCreateTripsRequest request, CancellationToken ct)
    {
        if (request.RouteId <= 0 ||
            request.VehicleId <= 0 ||
            request.DriverId <= 0 ||
            request.Price <= 0 ||
            request.Surcharge < 0 ||
            request.DepartureTimes.Count == 0 ||
            (request.AssistantId.HasValue && request.AssistantId.Value <= 0))
        {
            return BadRequest(ApiResponse.Fail("Dữ liệu tạo lịch hàng loạt thiếu hoặc sai định dạng"));
        }

        if (request.AssistantId.HasValue && request.AssistantId.Value == request.DriverId)
            return BadRequest(ApiResponse.Fail("Tài xế và phụ xe không thể là cùng một người"));

        var startDate = request.StartDate.Date;
        var endDate = request.EndDate.Date;
        if (endDate < startDate)
            return BadRequest(ApiResponse.Fail("Ngày kết thúc phải lớn hơn hoặc bằng ngày bắt đầu"));

        if ((endDate - startDate).TotalDays > 60)
            return BadRequest(ApiResponse.Fail("Mỗi lần tạo lịch hàng loạt tối đa 60 ngày"));

        var parsedTimes = new List<TimeSpan>();
        foreach (var raw in request.DepartureTimes.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct())
        {
            if (!TimeSpan.TryParseExact(raw, new[] { @"hh\:mm", @"h\:mm" }, null, out var ts))
                return BadRequest(ApiResponse.Fail($"Khung giờ '{raw}' không hợp lệ (định dạng HH:mm)"));
            parsedTimes.Add(ts);
        }
        if (parsedTimes.Count == 0)
            return BadRequest(ApiResponse.Fail("Vui lòng nhập ít nhất 1 khung giờ khởi hành"));

        var allowedDays = request.DaysOfWeek.Count > 0
            ? request.DaysOfWeek.Select(d => (DayOfWeek)((d % 7 + 7) % 7)).ToHashSet()
            : Enum.GetValues<DayOfWeek>().ToHashSet();

        var dummySingle = new CreateTripRequest
        {
            RouteId = request.RouteId,
            VehicleId = request.VehicleId,
            DriverId = request.DriverId,
            AssistantId = request.AssistantId,
            Price = request.Price,
            Surcharge = request.Surcharge
        };

        var (errorResult, route, vehicle) = await ValidateTripResourcesAsync(
            null, dummySingle, isCancelledTarget: false, ct);
        if (errorResult != null || route == null || vehicle == null)
            return errorResult!;

        int durationMinutes = route.DurationMinutes is > 0 ? route.DurationMinutes.Value : 180;
        var now = DateTime.Now;

        var candidateSlots = new List<DateTime>();
        for (var day = startDate; day <= endDate; day = day.AddDays(1))
        {
            if (!allowedDays.Contains(day.DayOfWeek))
                continue;
            foreach (var ts in parsedTimes.OrderBy(x => x))
            {
                candidateSlots.Add(day.Add(ts));
            }
        }

        if (candidateSlots.Count == 0)
            return BadRequest(ApiResponse.Fail("Không có ngày nào khớp với thứ trong tuần đã chọn"));

        if (candidateSlots.Count > 100)
            return BadRequest(ApiResponse.Fail("Mỗi lần tạo hàng loạt tối đa 100 chuyến"));

        var validSlots = new List<(DateTime Departure, DateTime Arrival)>();
        var skippedReasons = new List<string>();

        foreach (var dep in candidateSlots)
        {
            if (dep <= now)
            {
                skippedReasons.Add($"{dep:dd/MM HH:mm}: Thời gian đã qua");
                continue;
            }

            var arr = dep.AddMinutes(durationMinutes);

            // Kiểm tra chồng lấn với các chuyến vừa được duyệt trong cùng đợt
            var batchOverlap = validSlots.FirstOrDefault(s =>
                dep < s.Arrival.AddMinutes(ScheduleRules.TurnaroundMinutes) &&
                arr > s.Departure.AddMinutes(-ScheduleRules.TurnaroundMinutes));
            if (batchOverlap != default)
            {
                skippedReasons.Add($"{dep:dd/MM HH:mm}: Quá sát chuyến {batchOverlap.Departure:dd/MM HH:mm} trong cùng lịch");
                continue;
            }

            var conflict = await CheckScheduleConflictAsync(
                null, request.VehicleId, request.DriverId, request.AssistantId, dep, arr, ct);
            if (conflict != null)
            {
                string reason = conflict is ObjectResult { Value: ApiResponse<object> resp }
                    ? resp.Message
                    : "Trùng lịch xe hoặc nhân viên";
                skippedReasons.Add($"{dep:dd/MM HH:mm}: {reason}");
                continue;
            }

            validSlots.Add((dep, arr));
        }

        var createdTrips = new List<CreateTripResponseData>();
        if (validSlots.Count > 0)
        {
            string basePrefix = await GenerateNextTripCodeAsync(ct);
            int nextSeq = int.Parse(basePrefix[2..]);

            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

                var batchEntities = new List<Trip>();
                foreach (var slot in validSlots)
                {
                    string code = $"CH{nextSeq:D4}";
                    while (await _db.Trips.AnyAsync(tr => tr.TripCode == code, ct))
                    {
                        nextSeq++;
                        code = $"CH{nextSeq:D4}";
                    }
                    nextSeq++;

                    batchEntities.Add(new Trip
                    {
                        TripCode = code,
                        RouteId = route.Id,
                        VehicleId = vehicle.Id,
                        DriverId = request.DriverId,
                        AssistantId = request.AssistantId,
                        DepartureTime = slot.Departure,
                        EstimatedArrival = slot.Arrival,
                        Price = request.Price,
                        Surcharge = request.Surcharge,
                        Status = TripStatuses.Upcoming,
                        CreatedAt = now
                    });
                }

                _db.Trips.AddRange(batchEntities);
                await _db.SaveChangesAsync(ct);

                var allSeats = new List<TripSeat>();
                foreach (var tr in batchEntities)
                {
                    allSeats.AddRange(DbSeeder.GenerateSeatsForTrip(tr.Id, vehicle.VehicleType.SeatCount));
                    createdTrips.Add(new CreateTripResponseData { TripId = tr.Id, TripCode = tr.TripCode });
                }

                _db.TripSeats.AddRange(allSeats);
                await _db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
            });
        }

        var result = new BatchCreateTripsResponseData
        {
            CreatedCount = createdTrips.Count,
            SkippedCount = skippedReasons.Count,
            CreatedTrips = createdTrips,
            SkippedReasons = skippedReasons
        };

        return Ok(ApiResponse<BatchCreateTripsResponseData>.Ok(
            result,
            $"Đã tạo {result.CreatedCount} chuyến, bỏ qua {result.SkippedCount} khung giờ"));
    }

    // 28. GET /api/admin/trips/{tripId}
    [HttpGet("{tripId:int}")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Support},{UserRoles.Staff}")]
    public async Task<IActionResult> GetTripDetail(int tripId, CancellationToken ct)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .Where(tr => tr.Id == tripId)
            .Select(tr => new AdminTripDetailDto
            {
                TripId = tr.Id,
                TripCode = tr.TripCode,
                RouteId = tr.RouteId,
                DepartureTime = tr.DepartureTime,
                VehicleId = tr.VehicleId,
                DriverId = tr.DriverId,
                AssistantId = tr.AssistantId,
                Price = tr.Price,
                Surcharge = tr.Surcharge,
                Status = tr.Status
            })
            .FirstOrDefaultAsync(ct);

        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        return Ok(ApiResponse<AdminTripDetailDto>.Ok(trip, "Thành công"));
    }

    // 28b. GET /api/admin/trips/{tripId}/passengers (Xem DS hành khách & điểm đón trung chuyển trên chuyến)
    [HttpGet("{tripId:int}/passengers")]
    public async Task<IActionResult> GetTripPassengers(int tripId, CancellationToken ct)
    {
        bool exists = await _db.Trips.AsNoTracking().AnyAsync(tr => tr.Id == tripId, ct);
        if (!exists)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        var passengers = await _db.Tickets
            .AsNoTracking()
            .Where(tk => tk.TripId == tripId && tk.Status != TicketStatuses.Cancelled)
            .OrderBy(tk => tk.Seat.SeatCode)
            .Select(tk => new TripPassengerDto
            {
                TicketId = tk.Id,
                TicketCode = tk.TicketCode,
                SeatCode = tk.Seat.SeatCode,
                PassengerName = tk.PassengerName,
                PassengerPhone = tk.PassengerPhone,
                PickupPoint = tk.PickupPoint.Name,
                DropoffPoint = tk.DropoffPoint.Name,
                Status = tk.Status
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<List<TripPassengerDto>>.Ok(passengers, "Thành công"));
    }

    // 29. PUT /api/admin/trips/{tripId}
    [HttpPut("{tripId:int}")]
    [Authorize(Roles = UserRoles.Admin)] // Support chỉ được xem chuyến & sơ đồ ghế
    public async Task<IActionResult> UpdateTrip(int tripId, [FromBody] UpdateTripRequest request, CancellationToken ct)
    {
        if (request.RouteId <= 0 ||
            request.VehicleId <= 0 ||
            request.DriverId <= 0 ||
            request.DepartureTime == default ||
            request.Price <= 0 ||
            request.Surcharge < 0 ||
            string.IsNullOrWhiteSpace(request.Status) ||
            (request.AssistantId.HasValue && request.AssistantId.Value <= 0))
        {
            return BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng"));
        }

        string targetStatus = request.Status.Trim();
        if (!ValidTripStatuses.Contains(targetStatus))
            return BadRequest(ApiResponse.Fail("Trạng thái chuyến xe không hợp lệ"));

        if (request.AssistantId.HasValue && request.AssistantId.Value == request.DriverId)
            return BadRequest(ApiResponse.Fail("Tài xế và phụ xe không thể là cùng một người"));

        var trip = await _db.Trips.FirstOrDefaultAsync(tr => tr.Id == tripId, ct);
        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        bool isCancelledTarget = targetStatus == TripStatuses.Cancelled;

        // Chuyến đang chạy hoặc đã chạy xong thì vé đã được sử dụng: hủy lúc này sẽ hủy luôn vé/đơn
        // và làm mất doanh thu đã ghi nhận, nên không cho phép.
        if (isCancelledTarget
            && (trip.Status == TripStatuses.Running || trip.Status == TripStatuses.Completed))
        {
            return Conflict(ApiResponse.Fail($"Không thể hủy chuyến xe đang ở trạng thái \"{trip.Status}\""));
        }

        if (trip.Status == TripStatuses.Completed && targetStatus != TripStatuses.Completed)
        {
            return Conflict(ApiResponse.Fail("Chuyến xe đã hoàn thành, không thể chuyển lại trạng thái trước đó"));
        }

        var (errorResult, route, vehicle) = await ValidateTripResourcesAsync(
            trip, request, isCancelledTarget, ct);
        if (errorResult != null || route == null || vehicle == null)
            return errorResult!;

        bool vehicleChanged = trip.VehicleId != vehicle.Id;
        bool routeChanged = trip.RouteId != route.Id;
        if (vehicleChanged || routeChanged)
        {
            bool hasAnyTickets = await _db.Tickets.AnyAsync(tk => tk.TripId == trip.Id, ct);
            if (hasAnyTickets && vehicleChanged)
                return Conflict(ApiResponse.Fail("Không thể thay đổi xe khi chuyến đã phát sinh vé gắn với sơ đồ ghế"));
            // Vé đã bán gắn với điểm đón/trả của tuyến cũ, đổi tuyến sẽ làm vé sai điểm đón/trả.
            if (hasAnyTickets && routeChanged)
                return Conflict(ApiResponse.Fail("Không thể thay đổi tuyến khi chuyến đã phát sinh vé"));
        }

        // Không cho dời một chuyến đang mở bán về thời điểm đã qua, hoặc khôi phục chuyến cũ ở quá khứ về "Sắp khởi hành".
        if (targetStatus == TripStatuses.Upcoming
            && (request.DepartureTime != trip.DepartureTime || trip.Status != TripStatuses.Upcoming)
            && request.DepartureTime <= DateTime.Now)
        {
            return BadRequest(ApiResponse.Fail("Giờ khởi hành mới phải ở tương lai"));
        }

        int durationMinutes = route.DurationMinutes is > 0 ? route.DurationMinutes.Value : 180;
        var estimatedArrival = request.DepartureTime.AddMinutes(durationMinutes);

        if (!isCancelledTarget)
        {
            var conflictError = await CheckScheduleConflictAsync(
                trip.Id, request.VehicleId, request.DriverId, request.AssistantId,
                request.DepartureTime, estimatedArrival, ct);
            if (conflictError != null)
                return conflictError;
        }

        DateTime oldDeparture = trip.DepartureTime;
        string oldStatus = trip.Status;

        trip.RouteId = route.Id;
        trip.VehicleId = vehicle.Id;
        trip.DriverId = request.DriverId;
        trip.AssistantId = request.AssistantId;
        trip.DepartureTime = request.DepartureTime;
        trip.EstimatedArrival = estimatedArrival;
        trip.Price = request.Price;
        trip.Surcharge = request.Surcharge;
        trip.Status = targetStatus;

        List<Notification> pendingNotifications = new();

        var strategy = _db.Database.CreateExecutionStrategy();
        IActionResult? updateError = await strategy.ExecuteAsync<IActionResult?>(async () =>
        {
            pendingNotifications.Clear();
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

            if (routeChanged)
            {
                bool hasTicketsOnRoute = await _db.Tickets.AnyAsync(tk => tk.TripId == trip.Id, ct);
                if (hasTicketsOnRoute)
                {
                    await transaction.RollbackAsync(ct);
                    return Conflict(ApiResponse.Fail("Không thể thay đổi tuyến khi chuyến đã phát sinh vé"));
                }
            }

            if (vehicleChanged)
            {
                // Kiểm tra lại trong transaction để không xóa ghế khi vừa phát sinh vé hoặc đang có khách giữ ghế.
                bool hasTicketsOrHolds = await _db.Tickets.AnyAsync(tk => tk.TripId == trip.Id, ct)
                                         || await _db.TripSeats.AnyAsync(s => s.TripId == trip.Id && s.Status != SeatStatuses.Available, ct);
                if (hasTicketsOrHolds)
                {
                    await transaction.RollbackAsync(ct);
                    return Conflict(ApiResponse.Fail("Không thể thay đổi xe khi chuyến đã có vé hoặc đang có khách giữ ghế"));
                }

                var oldSeats = await _db.TripSeats.Where(s => s.TripId == trip.Id).ToListAsync(ct);
                _db.TripSeats.RemoveRange(oldSeats);
                _db.TripSeats.AddRange(DbSeeder.GenerateSeatsForTrip(trip.Id, vehicle.VehicleType.SeatCount));
            }

            if (oldStatus != TripStatuses.Cancelled && targetStatus == TripStatuses.Cancelled)
            {
                var activeTickets = await _db.Tickets
                    .Where(tk => tk.TripId == trip.Id && tk.Status != TicketStatuses.Cancelled)
                    .ToListAsync(ct);

                int? cancelledById = User.TryGetUserId(out int uid) ? uid : null;
                string? cancelledByName = cancelledById == null
                    ? null
                    : await _db.Users.AsNoTracking()
                        .Where(u => u.Id == cancelledById.Value)
                        .Select(u => u.FullName + " (" + u.Role + ")")
                        .FirstOrDefaultAsync(ct);
                var cancelledAt = DateTime.Now;

                foreach (var tk in activeTickets)
                {
                    tk.Status = TicketStatuses.Cancelled;
                    tk.CancelledAt = cancelledAt;
                    tk.CancelledByUserId = cancelledById;
                    tk.CancelledByName = cancelledByName;
                    tk.CancelReason = $"Chuyến xe {trip.TripCode} bị hủy";
                }

                // Hủy luôn các đơn hàng của chuyến (một đơn chỉ thuộc một chuyến), để thanh toán VietQR
                // đến muộn không thể "hồi sinh" vé của chuyến đã hủy.
                var tripOrders = await _db.Orders
                    .Where(o => o.TripId == trip.Id && o.Status != TicketStatuses.Cancelled)
                    .ToListAsync(ct);
                foreach (var order in tripOrders)
                {
                    order.Status = TicketStatuses.Cancelled;
                }

                var seats = await _db.TripSeats.Where(s => s.TripId == trip.Id).ToListAsync(ct);
                foreach (var s in seats)
                {
                    s.Status = SeatStatuses.Available;
                    s.LockedUntil = null;
                    s.HeldByUserId = null;
                }

                var customerIds = activeTickets
                    .Where(tk => tk.CustomerId.HasValue)
                    .Select(tk => tk.CustomerId!.Value)
                    .Distinct();

                var now = DateTime.Now;
                foreach (int customerId in customerIds)
                {
                    pendingNotifications.Add(new Notification
                    {
                        UserId = customerId,
                        Type = NotificationTypes.TripCancelled,
                        Title = "Chuyến xe đã bị hủy",
                        Content = $"Chuyến xe {trip.TripCode} ({route.Origin} - {route.Destination}) khởi hành lúc {trip.DepartureTime:dd/MM/yyyy HH:mm} đã bị hủy.",
                        IsRead = false,
                        CreatedAt = now
                    });
                }
            }
            else if (!isCancelledTarget && oldDeparture != trip.DepartureTime)
            {
                var customerIds = await _db.Tickets
                    .AsNoTracking()
                    .Where(tk => tk.TripId == trip.Id && tk.Status != TicketStatuses.Cancelled && tk.CustomerId.HasValue)
                    .Select(tk => tk.CustomerId!.Value)
                    .Distinct()
                    .ToListAsync(ct);

                var now = DateTime.Now;
                foreach (int customerId in customerIds)
                {
                    pendingNotifications.Add(new Notification
                    {
                        UserId = customerId,
                        Type = NotificationTypes.TripUpdated,
                        Title = "Thay đổi giờ khởi hành",
                        Content = $"Chuyến xe {trip.TripCode} ({route.Origin} - {route.Destination}) đã cập nhật giờ khởi hành sang {trip.DepartureTime:dd/MM/yyyy HH:mm}.",
                        IsRead = false,
                        CreatedAt = now
                    });
                }
            }

            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return null;
        });

        if (updateError != null)
            return updateError;
        await _seatBroadcaster.SeatsChangedAsync(trip.Id);   // đổi xe / hủy chuyến làm sơ đồ ghế thay đổi

        if (pendingNotifications.Count > 0)
        {
            await NotificationHelper.SaveAndPushAsync(_db, _hubContext, pendingNotifications, ct);
        }

        return Ok(ApiResponse<object>.Ok(new { tripId = trip.Id }, "Cập nhật chuyến thành công"));
    }

    // 41. GET /api/admin/trips/{tripId}/seats
    [HttpGet("{tripId:int}/seats")]
    public async Task<IActionResult> GetTripSeats(int tripId, CancellationToken ct)
    {
        var trip = await _db.Trips
            .AsNoTracking()
            .Include(tr => tr.Route)
            .FirstOrDefaultAsync(tr => tr.Id == tripId, ct);

        if (trip == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy chuyến xe"));

        await _seatLockService.ReleaseExpiredLocksAsync(tripId, ct);

        decimal seatPrice = trip.Price + trip.Surcharge;
        int userId = User.TryGetUserId(out int uid) ? uid : 0;
        var now = DateTime.Now;

        var seats = await _db.TripSeats
            .AsNoTracking()
            .Where(s => s.TripId == tripId)
            .OrderBy(s => s.SeatCode)
            .Select(s => new TripSeatDto
            {
                SeatId = s.Id,
                SeatCode = s.SeatCode,
                Status = s.Status,
                Price = seatPrice,
                // Ghế người đang đăng nhập đang giữ (chưa thành đơn): máy của họ hiện "Đang chọn".
                HeldByMe = userId > 0
                           && s.Status == SeatStatuses.Pending
                           && s.HeldByUserId == userId
                           && s.LockedUntil > now
                           && !s.Tickets.Any(t => t.Status == TicketStatuses.PendingPayment)
            })
            .ToListAsync(ct);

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

        var data = new AdminTripSeatsResponseData
        {
            Trip = new AdminTripHeaderDto
            {
                TripId = trip.Id,
                TripCode = trip.TripCode,
                RouteName = trip.Route.Origin + " - " + trip.Route.Destination,
                DepartureTime = trip.DepartureTime
            },
            Seats = seats,
            PickupPoints = points.Where(p => p.Type == RoutePointTypes.Pickup).ToList(),
            DropoffPoints = points.Where(p => p.Type == RoutePointTypes.Dropoff).ToList()
        };

        return Ok(ApiResponse<AdminTripSeatsResponseData>.Ok(data, "Thành công"));
    }

    private async Task<(IActionResult? Error, Entities.Route? Route, Vehicle? Vehicle)> ValidateTripResourcesAsync(
        Trip? existingTrip,
        CreateTripRequest request,
        bool isCancelledTarget,
        CancellationToken ct)
    {
        var route = await _db.Routes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.RouteId, ct);
        if (route == null)
            return (BadRequest(ApiResponse.Fail("Không tìm thấy tuyến xe")), null, null);

        if (!isCancelledTarget && route.Status != RouteStatuses.Active && (existingTrip == null || existingTrip.RouteId != route.Id))
            return (Conflict(ApiResponse.Fail("Tuyến xe hiện đã ngừng hoạt động")), null, null);

        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .Include(v => v.VehicleType)
            .FirstOrDefaultAsync(v => v.Id == request.VehicleId, ct);
        if (vehicle == null)
            return (BadRequest(ApiResponse.Fail("Không tìm thấy xe")), null, null);

        // Trạng thái xe là trạng thái HÔM NAY, còn chuyến có thể ở tương lai:
        // - "Ngừng hoạt động": không xếp chuyến.
        // - "Bảo trì" theo lịch: vẫn xếp được chuyến ngoài đợt bảo trì (trùng ngày bị CheckScheduleConflictAsync chặn).
        // - "Bảo trì" đặt tay (không có lịch còn hiệu lực): không biết khi nào xong nên không xếp chuyến mới.
        // Giữ nguyên xe cũ của chuyến đang sửa thì không chặn theo trạng thái.
        bool keepsSameVehicle = existingTrip != null && existingTrip.VehicleId == vehicle.Id;
        if (!isCancelledTarget && !keepsSameVehicle)
        {
            if (vehicle.Status == VehicleStatuses.Inactive)
                return (Conflict(ApiResponse.Fail("Xe đã ngừng hoạt động, không thể xếp chuyến")), null, null);

            if (vehicle.Status == VehicleStatuses.Maintenance)
            {
                var today = DateTime.Today;
                bool hasSchedule = await _db.MaintenanceSchedules.AsNoTracking()
                    .AnyAsync(m => m.VehicleId == vehicle.Id && m.EndDate >= today, ct);
                if (!hasSchedule)
                    return (Conflict(ApiResponse.Fail("Xe đang bảo trì không có lịch kết thúc, hãy thêm lịch bảo trì hoặc chuyển xe về hoạt động trước khi xếp chuyến")), null, null);
            }
        }

        var driver = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.DriverId, ct);
        if (driver == null || driver.Role != UserRoles.Staff)
            return (BadRequest(ApiResponse.Fail("Tài xế không tồn tại hoặc không thuộc nhóm nhân viên")), null, null);

        if (!isCancelledTarget && driver.Status != AccountStatuses.Active)
            return (Conflict(ApiResponse.Fail("Tài khoản tài xế hiện đang bị khóa")), null, null);

        if (request.AssistantId.HasValue)
        {
            var assistant = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.AssistantId.Value, ct);
            if (assistant == null || assistant.Role != UserRoles.Staff)
                return (BadRequest(ApiResponse.Fail("Phụ xe không tồn tại hoặc không thuộc nhóm nhân viên")), null, null);

            if (!isCancelledTarget && assistant.Status != AccountStatuses.Active)
                return (Conflict(ApiResponse.Fail("Tài khoản phụ xe hiện đang bị khóa")), null, null);
        }

        return (null, route, vehicle);
    }

    private async Task<IActionResult?> CheckScheduleConflictAsync(
        int? excludeTripId,
        int vehicleId,
        int driverId,
        int? assistantId,
        DateTime departureTime,
        DateTime estimatedArrival,
        CancellationToken ct)
    {
        var departureDate = departureTime.Date;
        bool hasMaintenanceConflict = await _db.MaintenanceSchedules
            .AsNoTracking()
            .AnyAsync(m => m.VehicleId == vehicleId
                           && m.StartDate < estimatedArrival
                           && m.EndDate >= departureDate, ct);

        if (hasMaintenanceConflict)
            return Conflict(ApiResponse.Fail("Xe đang có lịch bảo trì trùng với thời gian chạy"));

        // Hai chuyến của cùng xe/tài xế/phụ xe phải cách nhau ít nhất ScheduleRules.TurnaroundMinutes
        // (nghỉ, vệ sinh xe, đón khách): nới khoảng thời gian của chuyến mới ra hai đầu rồi xét chồng lấn.
        var windowStart = departureTime.AddMinutes(-ScheduleRules.TurnaroundMinutes);
        var windowEnd = estimatedArrival.AddMinutes(ScheduleRules.TurnaroundMinutes);

        var overlappingTrips = await _db.Trips
            .AsNoTracking()
            .Where(tr => tr.Status != TripStatuses.Cancelled
                         && (!excludeTripId.HasValue || tr.Id != excludeTripId.Value)
                         && tr.DepartureTime < windowEnd
                         && tr.EstimatedArrival > windowStart)
            .Select(tr => new { tr.TripCode, tr.VehicleId, tr.DriverId, tr.AssistantId, tr.DepartureTime, tr.EstimatedArrival })
            .ToListAsync(ct);

        string Describe(DateTime dep, DateTime arr) =>
            $"({dep:dd/MM HH:mm} - {arr:dd/MM HH:mm}); hai chuyến phải cách nhau ít nhất {ScheduleRules.TurnaroundMinutes} phút";

        var vehicleConflict = overlappingTrips.FirstOrDefault(t => t.VehicleId == vehicleId);
        if (vehicleConflict != null)
            return Conflict(ApiResponse.Fail($"Xe bị trùng lịch với chuyến {vehicleConflict.TripCode} {Describe(vehicleConflict.DepartureTime, vehicleConflict.EstimatedArrival)}"));

        var driverConflict = overlappingTrips.FirstOrDefault(t => t.DriverId == driverId || t.AssistantId == driverId);
        if (driverConflict != null)
            return Conflict(ApiResponse.Fail($"Tài xế bị trùng lịch với chuyến {driverConflict.TripCode} {Describe(driverConflict.DepartureTime, driverConflict.EstimatedArrival)}"));

        if (assistantId.HasValue)
        {
            var assistantConflict = overlappingTrips.FirstOrDefault(
                t => t.DriverId == assistantId.Value || t.AssistantId == assistantId.Value);
            if (assistantConflict != null)
                return Conflict(ApiResponse.Fail($"Phụ xe bị trùng lịch với chuyến {assistantConflict.TripCode} {Describe(assistantConflict.DepartureTime, assistantConflict.EstimatedArrival)}"));
        }

        return null;
    }

    private async Task<string> GenerateNextTripCodeAsync(CancellationToken ct)
    {
        int nextSeq = (await _db.Trips.MaxAsync(tr => (int?)tr.Id, ct) ?? 0) + 1;
        string code = $"CH{nextSeq:D4}";
        while (await _db.Trips.AnyAsync(tr => tr.TripCode == code, ct))
        {
            nextSeq++;
            code = $"CH{nextSeq:D4}";
        }
        return code;
    }
}
