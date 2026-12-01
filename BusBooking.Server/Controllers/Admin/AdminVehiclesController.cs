using System.Globalization;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Helpers;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers.Admin;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Staff}")]
public class AdminVehiclesController : ControllerBase
{
    private static readonly HashSet<string> ValidVehicleStatuses = new(StringComparer.Ordinal)
    {
        VehicleStatuses.Active,
        VehicleStatuses.Maintenance,
        VehicleStatuses.Inactive
    };

    private readonly BusBookingDbContext _db;

    public AdminVehiclesController(BusBookingDbContext db)
    {
        _db = db;
    }

    // 34. GET /api/admin/vehicles
    [HttpGet("vehicles")]
    public async Task<IActionResult> GetVehicles(
        [FromQuery] string? licensePlate,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        if (pageSize <= 0) pageSize = 10;
        if (pageSize > 100) pageSize = 100;

        var query = _db.Vehicles.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(licensePlate))
        {
            string plateFilter = licensePlate.Trim();
            query = query.Where(v => v.LicensePlate.Contains(plateFilter));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            string statusFilter = status.Trim();
            query = query.Where(v => v.Status == statusFilter);
        }

        int totalItems = await query.CountAsync(ct);

        var items = await query
            .OrderBy(v => v.LicensePlate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(v => new AdminVehicleDto
            {
                VehicleId = v.Id,
                LicensePlate = v.LicensePlate,
                VehicleTypeId = v.VehicleTypeId,
                VehicleType = v.VehicleType.Name,
                Status = v.Status
            })
            .ToListAsync(ct);

        var paged = new PagedResult<AdminVehicleDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems
        };

        return Ok(ApiResponse<PagedResult<AdminVehicleDto>>.Ok(paged, "Thành công"));
    }

    // 35. GET /api/admin/maintenance
    [HttpGet("maintenance")]
    public async Task<IActionResult> GetMaintenanceOverview(CancellationToken ct)
    {
        var vehicles = await _db.Vehicles
            .AsNoTracking()
            .OrderBy(v => v.LicensePlate)
            .Select(v => new AdminVehicleDto
            {
                VehicleId = v.Id,
                LicensePlate = v.LicensePlate,
                VehicleTypeId = v.VehicleTypeId,
                VehicleType = v.VehicleType.Name,
                Status = v.Status
            })
            .ToListAsync(ct);

        var schedules = await _db.MaintenanceSchedules
            .AsNoTracking()
            .OrderByDescending(m => m.StartDate)
            .ThenByDescending(m => m.Id)
            .Select(m => new MaintenanceScheduleDto
            {
                Id = m.Id,
                VehicleId = m.VehicleId,
                LicensePlate = m.Vehicle.LicensePlate,
                StartDate = m.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                EndDate = m.EndDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Note = m.Note
            })
            .ToListAsync(ct);

        var data = new MaintenanceOverviewDto
        {
            Vehicles = vehicles,
            Schedules = schedules
        };

        return Ok(ApiResponse<MaintenanceOverviewDto>.Ok(data, "Thành công"));
    }

    // 36. GET /api/admin/vehicle-types
    [HttpGet("vehicle-types")]
    public async Task<IActionResult> GetVehicleTypes(CancellationToken ct)
    {
        var types = await _db.VehicleTypes
            .AsNoTracking()
            .OrderBy(vt => vt.SeatCount)
            .Select(vt => new VehicleTypeDto
            {
                Id = vt.Id,
                Name = vt.Name,
                SeatCount = vt.SeatCount
            })
            .ToListAsync(ct);

        return Ok(ApiResponse<List<VehicleTypeDto>>.Ok(types, "Thành công"));
    }

    // 37. POST /api/admin/vehicles
    [HttpPost("vehicles")]
    public async Task<IActionResult> CreateVehicle([FromBody] CreateVehicleRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.LicensePlate) || request.VehicleTypeId <= 0)
            return BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng"));

        string plate = request.LicensePlate.Trim().ToUpperInvariant();

        bool typeExists = await _db.VehicleTypes.AsNoTracking().AnyAsync(vt => vt.Id == request.VehicleTypeId, ct);
        if (!typeExists)
            return BadRequest(ApiResponse.Fail("Loại xe không tồn tại"));

        bool plateExists = await _db.Vehicles.AsNoTracking().AnyAsync(v => v.LicensePlate.ToUpper() == plate, ct);
        if (plateExists)
            return Conflict(ApiResponse.Fail("Biển số xe đã tồn tại"));

        var vehicle = new Vehicle
        {
            LicensePlate = plate,
            VehicleTypeId = request.VehicleTypeId,
            Status = VehicleStatuses.Active,
            CreatedAt = DateTime.Now
        };

        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync(ct);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<object>.Ok(new { vehicleId = vehicle.Id }, "Thêm xe thành công"));
    }

    // 38. GET /api/admin/vehicles/{vehicleId}
    [HttpGet("vehicles/{vehicleId:int}")]
    public async Task<IActionResult> GetVehicleDetail(int vehicleId, CancellationToken ct)
    {
        var vehicle = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.Id == vehicleId)
            .Select(v => new AdminVehicleDto
            {
                VehicleId = v.Id,
                LicensePlate = v.LicensePlate,
                VehicleTypeId = v.VehicleTypeId,
                VehicleType = v.VehicleType.Name,
                Status = v.Status
            })
            .FirstOrDefaultAsync(ct);

        if (vehicle == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy xe"));

        return Ok(ApiResponse<AdminVehicleDto>.Ok(vehicle, "Thành công"));
    }

    // 39. PUT /api/admin/vehicles/{vehicleId}
    [HttpPut("vehicles/{vehicleId:int}")]
    public async Task<IActionResult> UpdateVehicle(int vehicleId, [FromBody] UpdateVehicleRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.LicensePlate) || request.VehicleTypeId <= 0)
            return BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng"));

        string? targetStatus = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            targetStatus = request.Status.Trim();
            if (!ValidVehicleStatuses.Contains(targetStatus))
                return BadRequest(ApiResponse.Fail("Trạng thái xe không hợp lệ"));
        }

        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId, ct);
        if (vehicle == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy xe"));

        bool typeExists = await _db.VehicleTypes.AsNoTracking().AnyAsync(vt => vt.Id == request.VehicleTypeId, ct);
        if (!typeExists)
            return BadRequest(ApiResponse.Fail("Loại xe không tồn tại"));

        string plate = request.LicensePlate.Trim().ToUpperInvariant();
        bool duplicatePlate = await _db.Vehicles
            .AsNoTracking()
            .AnyAsync(v => v.Id != vehicleId && v.LicensePlate.ToUpper() == plate, ct);

        if (duplicatePlate)
            return Conflict(ApiResponse.Fail("Biển số xe đã tồn tại"));

        if (vehicle.VehicleTypeId != request.VehicleTypeId)
        {
            bool hasScheduledTrips = await _db.Trips.AnyAsync(
                tr => tr.VehicleId == vehicleId && (tr.Status == TripStatuses.Upcoming || tr.Status == TripStatuses.Running), ct);
            if (hasScheduledTrips)
                return Conflict(ApiResponse.Fail("Không thể đổi loại xe khi xe đang được gán cho chuyến sắp khởi hành hoặc đang chạy"));
        }

        // Xe đang trong lịch bảo trì (lịch phủ hôm nay) chỉ được về "Hoạt động" khi bảo trì xong:
        // muốn cho xe chạy sớm hơn thì phải sửa ngày kết thúc hoặc xóa lịch bảo trì trước.
        if (targetStatus == VehicleStatuses.Active && vehicle.Status != VehicleStatuses.Active)
        {
            var today = DateTime.Today;
            var activeSchedule = await _db.MaintenanceSchedules
                .AsNoTracking()
                .Where(m => m.VehicleId == vehicleId && m.StartDate <= today && m.EndDate >= today)
                .Select(m => new { m.EndDate })
                .FirstOrDefaultAsync(ct);
            if (activeSchedule != null)
            {
                return Conflict(ApiResponse.Fail(
                    $"Xe đang bảo trì đến hết ngày {activeSchedule.EndDate:dd/MM/yyyy}, chỉ chuyển sang \"{VehicleStatuses.Active}\" khi bảo trì xong. " +
                    "Nếu xe đã sửa xong sớm, hãy sửa ngày kết thúc hoặc xóa lịch bảo trì."));
            }
        }

        // Đặt tay "Ngừng hoạt động" hoặc "Bảo trì" (không thời hạn) khi xe còn chuyến sắp chạy/đang chạy
        // sẽ để các chuyến đó tiếp tục bán vé trên một xe không chạy được: bắt đổi xe hoặc hủy chuyến trước.
        // (Bảo trì có thời hạn thì dùng "Thêm lịch bảo trì", nơi đã kiểm tra trùng chuyến theo ngày.)
        if (targetStatus is VehicleStatuses.Inactive or VehicleStatuses.Maintenance && targetStatus != vehicle.Status)
        {
            var assignedTrip = await _db.Trips
                .AsNoTracking()
                .Where(tr => tr.VehicleId == vehicleId
                             && (tr.Status == TripStatuses.Upcoming || tr.Status == TripStatuses.Running))
                .OrderBy(tr => tr.DepartureTime)
                .Select(tr => new { tr.TripCode, tr.DepartureTime })
                .FirstOrDefaultAsync(ct);
            if (assignedTrip != null)
            {
                return Conflict(ApiResponse.Fail(
                    $"Xe đang được xếp chạy chuyến {assignedTrip.TripCode} lúc {assignedTrip.DepartureTime:dd/MM/yyyy HH:mm}. " +
                    $"Hãy đổi xe hoặc hủy các chuyến của xe trước khi chuyển sang \"{targetStatus}\"."));
            }
        }

        vehicle.LicensePlate = plate;
        vehicle.VehicleTypeId = request.VehicleTypeId;
        if (targetStatus != null)
        {
            vehicle.Status = targetStatus;
            // Khi đặt tay sang "Bảo trì", xóa lịch cũ đã hoàn thành để job nền không tự bật lại "Hoạt động".
            if (targetStatus == VehicleStatuses.Maintenance)
            {
                var today = DateTime.Today;
                var completedSchedules = await _db.MaintenanceSchedules
                    .Where(m => m.VehicleId == vehicleId && m.EndDate < today)
                    .ToListAsync(ct);
                if (completedSchedules.Count > 0)
                    _db.MaintenanceSchedules.RemoveRange(completedSchedules);
            }
        }

        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<object>.Ok(new { vehicleId = vehicle.Id }, "Cập nhật xe thành công"));
    }

    // 40. POST /api/admin/maintenance
    [HttpPost("maintenance")]
    public async Task<IActionResult> CreateMaintenance([FromBody] CreateMaintenanceRequest request, CancellationToken ct)
    {
        var (error, vehicle, startDate, endDate) = await ValidateMaintenanceAsync(request, excludeScheduleId: null, ct);
        if (error != null)
            return error;

        // Mỗi xe chỉ có MỘT dòng lịch bảo trì.
        // - Lịch cũ chưa xong: không thêm, admin phải sửa lịch đó.
        // - Lịch cũ đã xong: ghi đè lên chính dòng đó bằng đợt bảo trì mới.
        string? note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var existing = await _db.MaintenanceSchedules
            .Where(m => m.VehicleId == vehicle!.Id)
            .OrderByDescending(m => m.EndDate)
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            if (existing.EndDate.Date >= DateTime.Today)
            {
                return Conflict(ApiResponse.Fail(
                    $"Xe {vehicle!.LicensePlate} đã có lịch bảo trì {existing.StartDate:dd/MM/yyyy} - {existing.EndDate:dd/MM/yyyy} chưa hoàn thành. " +
                    "Mỗi xe chỉ có một lịch bảo trì, hãy chọn lịch đó và bấm \"Sửa lịch\"."));
            }

            existing.StartDate = startDate;
            existing.EndDate = endDate;
            existing.Note = note;
            existing.CreatedAt = DateTime.Now;
            MarkMaintenanceIfCoversToday(vehicle!, CoversToday(startDate, endDate));
            await _db.SaveChangesAsync(ct);
            return Ok(ApiResponse<object>.Ok(new { id = existing.Id },
                "Đã lên lịch bảo trì mới (thay cho lịch cũ đã hoàn thành của xe này)"));
        }

        var schedule = new MaintenanceSchedule
        {
            VehicleId = vehicle!.Id,
            StartDate = startDate,
            EndDate = endDate,
            Note = note,
            CreatedAt = DateTime.Now
        };

        _db.MaintenanceSchedules.Add(schedule);
        MarkMaintenanceIfCoversToday(vehicle, CoversToday(startDate, endDate));

        await _db.SaveChangesAsync(ct);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<object>.Ok(new { id = schedule.Id }, "Thêm lịch bảo trì thành công"));
    }

    // PUT /api/admin/maintenance/{id}
    [HttpPut("maintenance/{id:int}")]
    public async Task<IActionResult> UpdateMaintenance(int id, [FromBody] CreateMaintenanceRequest request, CancellationToken ct)
    {
        var schedule = await _db.MaintenanceSchedules.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (schedule == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy lịch bảo trì"));

        var (error, vehicle, startDate, endDate) = await ValidateMaintenanceAsync(request, excludeScheduleId: id, ct);
        if (error != null)
            return error;

        // Mỗi xe một dòng: không cho chuyển lịch sang xe đã có lịch bảo trì khác.
        bool targetHasOther = await _db.MaintenanceSchedules.AnyAsync(m => m.VehicleId == vehicle!.Id && m.Id != id, ct);
        if (targetHasOther)
            return Conflict(ApiResponse.Fail($"Xe {vehicle!.LicensePlate} đã có lịch bảo trì riêng, mỗi xe chỉ có một lịch bảo trì."));

        // Đổi sang xe khác: xe cũ có thể phải trả về "Hoạt động" nếu lịch này là lý do nó đang bảo trì.
        bool oldCoveredToday = CoversToday(schedule.StartDate, schedule.EndDate);
        if (schedule.VehicleId != vehicle!.Id)
        {
            var oldVehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == schedule.VehicleId, ct);
            if (oldVehicle != null)
                await SyncVehicleAfterRemovalAsync(oldVehicle, id, oldCoveredToday, ct);
            oldCoveredToday = false;
        }

        schedule.VehicleId = vehicle.Id;
        schedule.StartDate = startDate;
        schedule.EndDate = endDate;
        schedule.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();

        bool nowCovers = CoversToday(startDate, endDate);
        if (nowCovers)
            MarkMaintenanceIfCoversToday(vehicle, true);
        else
            await SyncVehicleAfterRemovalAsync(vehicle, id, oldCoveredToday, ct);

        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse<object>.Ok(new { id = schedule.Id }, "Cập nhật lịch bảo trì thành công"));
    }

    // DELETE /api/admin/maintenance/{id}
    [HttpDelete("maintenance/{id:int}")]
    public async Task<IActionResult> DeleteMaintenance(int id, CancellationToken ct)
    {
        var schedule = await _db.MaintenanceSchedules.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (schedule == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy lịch bảo trì"));

        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == schedule.VehicleId, ct);
        if (vehicle != null)
            await SyncVehicleAfterRemovalAsync(vehicle, id, CoversToday(schedule.StartDate, schedule.EndDate), ct);

        _db.MaintenanceSchedules.Remove(schedule);
        await _db.SaveChangesAsync(ct);
        return Ok(ApiResponse.Ok(null, "Đã xóa lịch bảo trì"));
    }

    /// <summary>
    /// Kiểm tra dữ liệu lịch bảo trì dùng chung cho thêm và sửa: ngày hợp lệ, xe tồn tại,
    /// không trùng chuyến đang bán vé của xe. Quy tắc "mỗi xe một dòng" do Create/Update tự xử lý.
    /// </summary>
    private async Task<(IActionResult? Error, Vehicle? Vehicle, DateTime Start, DateTime End)> ValidateMaintenanceAsync(
        CreateMaintenanceRequest request, int? excludeScheduleId, CancellationToken ct)
    {
        if (request.VehicleId <= 0 ||
            string.IsNullOrWhiteSpace(request.StartDate) ||
            string.IsNullOrWhiteSpace(request.EndDate))
        {
            return (BadRequest(ApiResponse.Fail("Dữ liệu gửi lên thiếu hoặc sai định dạng")), null, default, default);
        }

        if (!InputParseHelper.TryParseDate(request.StartDate, allowGeneralFallback: true, out var startDate) ||
            !InputParseHelper.TryParseDate(request.EndDate, allowGeneralFallback: true, out var endDate) ||
            endDate < startDate)
        {
            return (BadRequest(ApiResponse.Fail("Ngày bắt đầu hoặc ngày kết thúc bảo trì không hợp lệ (yyyy-MM-dd)")), null, default, default);
        }
        startDate = startDate.Date;
        endDate = endDate.Date;

        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == request.VehicleId, ct);
        if (vehicle == null)
            return (NotFound(ApiResponse.Fail("Không tìm thấy xe")), null, default, default);

        // Không cho đặt lịch bảo trì trùng ngày xe đã được xếp chạy chuyến (chuyến vẫn đang bán vé).
        var maintenanceEndExclusive = endDate.AddDays(1);
        var conflictTrip = await _db.Trips
            .AsNoTracking()
            .Where(t => t.VehicleId == vehicle.Id
                        && (t.Status == TripStatuses.Upcoming || t.Status == TripStatuses.Running)
                        && t.DepartureTime < maintenanceEndExclusive
                        && t.EstimatedArrival >= startDate)
            .OrderBy(t => t.DepartureTime)
            .Select(t => new { t.TripCode, t.DepartureTime })
            .FirstOrDefaultAsync(ct);
        if (conflictTrip != null)
        {
            return (Conflict(ApiResponse.Fail(
                $"Xe đã được xếp chạy chuyến {conflictTrip.TripCode} lúc {conflictTrip.DepartureTime:dd/MM/yyyy HH:mm}, hãy đổi xe hoặc hủy chuyến trước khi bảo trì")),
                null, default, default);
        }

        return (null, vehicle, startDate, endDate);
    }

    private static bool CoversToday(DateTime start, DateTime end)
    {
        var today = DateTime.Today;
        return start.Date <= today && end.Date >= today;
    }

    /// <summary>Lịch phủ hôm nay thì xe đang "Hoạt động" chuyển sang "Bảo trì".</summary>
    private static void MarkMaintenanceIfCoversToday(Vehicle vehicle, bool coversToday)
    {
        if (coversToday && vehicle.Status == VehicleStatuses.Active)
            vehicle.Status = VehicleStatuses.Maintenance;
    }

    /// <summary>
    /// Lịch bảo trì đang phủ hôm nay bị xóa/dời đi: nếu xe không còn lịch nào khác phủ hôm nay
    /// thì trả xe về "Hoạt động". Xe bảo trì đặt tay (lịch không phủ hôm nay) giữ nguyên.
    /// </summary>
    private async Task SyncVehicleAfterRemovalAsync(Vehicle vehicle, int scheduleId, bool wasCoveringToday, CancellationToken ct)
    {
        if (!wasCoveringToday || vehicle.Status != VehicleStatuses.Maintenance)
            return;

        var today = DateTime.Today;
        bool otherCovers = await _db.MaintenanceSchedules.AnyAsync(
            m => m.VehicleId == vehicle.Id && m.Id != scheduleId && m.StartDate <= today && m.EndDate >= today, ct);
        if (!otherCovers)
            vehicle.Status = VehicleStatuses.Active;
    }
}
