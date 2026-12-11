using System.ComponentModel.DataAnnotations;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Server.Extensions;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BusBooking.Server.Controllers.Admin;

[ApiController]
[Route("api/admin/staff-accounts")]
[Authorize(Roles = UserRoles.Admin)]
public class AdminStaffController : ControllerBase
{
    private static readonly List<RolePermissionDto> RolePermissionsMatrix = new()
    {
        new RolePermissionDto
        {
            Role = UserRoles.Admin,
            Functions = new List<string>
            {
                "Tổng quan hệ thống",
                "Quản lý chuyến xe",
                "Quản lý tuyến xe",
                "Quản lý xe và bảo trì",
                "Quản lý ghế",
                "Quản lý vé",
                "Quản lý quyền truy cập",
                "Tra cứu khách hàng",
                "Hỗ trợ khách hàng",
                "Báo cáo doanh thu"
            }
        },
        new RolePermissionDto
        {
            Role = UserRoles.Staff,
            Functions = new List<string>
            {
                "Tổng quan hệ thống",
                "Quản lý chuyến xe",
                "Quản lý tuyến xe",
                "Quản lý xe và bảo trì",
                "Quản lý ghế",
                "Quản lý vé",
                "Tra cứu khách hàng"
            }
        },
        new RolePermissionDto
        {
            Role = UserRoles.Support,
            Functions = new List<string>
            {
                "Tổng quan hệ thống",
                "Tra cứu khách hàng",
                "Hỗ trợ khách hàng"
            }
        }
    };

    private const int MinPasswordLength = 6;
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly BusBookingDbContext _db;

    public AdminStaffController(BusBookingDbContext db)
    {
        _db = db;
    }

    // 46. GET /api/admin/staff-accounts
    [HttpGet]
    public async Task<IActionResult> GetStaffAccounts(CancellationToken ct)
    {
        var accounts = await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRoles.Staff || u.Role == UserRoles.Support || u.Role == UserRoles.Admin)
            .OrderBy(u => u.Role)
            .ThenBy(u => u.FullName)
            .Select(u => new StaffAccountDto
            {
                AccountId = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role,
                Status = u.Status
            })
            .ToListAsync(ct);

        var data = new StaffAccountsResponseData
        {
            Accounts = accounts,
            Permissions = RolePermissionsMatrix
        };

        return Ok(ApiResponse<StaffAccountsResponseData>.Ok(data, "Thành công"));
    }

    // POST /api/admin/staff-accounts
    [HttpPost]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> CreateStaffAccount([FromBody] CreateStaffRequest request, CancellationToken ct)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.FullName) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(ApiResponse.Fail("Vui lòng điền đầy đủ họ tên, email và mật khẩu"));
        }

        string role = request.Role?.Trim() ?? string.Empty;
        if (role != UserRoles.Staff && role != UserRoles.Support)
            return BadRequest(ApiResponse.Fail("Vai trò chỉ được là Nhân viên (Staff) hoặc Hỗ trợ (Support)"));

        string email = request.Email.Trim().ToLowerInvariant();
        if (!EmailValidator.IsValid(email))
            return BadRequest(ApiResponse.Fail("Định dạng email không hợp lệ"));

        if (request.Password.Length < MinPasswordLength)
            return BadRequest(ApiResponse.Fail($"Mật khẩu phải có ít nhất {MinPasswordLength} ký tự"));

        if (await _db.Users.AnyAsync(u => u.Email == email, ct))
            return Conflict(ApiResponse.Fail("Email đã được sử dụng"));

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = role,
            Status = AccountStatuses.Active,
            CreatedAt = DateTime.Now
        };
        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(ApiResponse.Fail("Email đã được sử dụng"));
        }

        var data = new StaffAccountDto
        {
            AccountId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            Status = user.Status
        };

        return Ok(ApiResponse<StaffAccountDto>.Ok(data, "Đã thêm nhân viên"));
    }

    // 47. PUT /api/admin/staff-accounts/{accountId}/lock
    [HttpPut("{accountId:int}/lock")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> LockStaffAccount(int accountId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out int currentAdminId))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var account = await _db.Users.FirstOrDefaultAsync(
            u => u.Id == accountId && u.Role != UserRoles.Customer, ct);

        if (account == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy tài khoản nhân viên"));

        if (account.Id == currentAdminId || account.Role == UserRoles.Admin)
            return BadRequest(ApiResponse.Fail("Không thể khóa tài khoản Quản trị viên"));

        // Nhân viên đang được phân công làm tài xế/phụ xe cho chuyến sắp chạy hoặc đang chạy:
        // khóa lúc này thì chuyến vẫn bán vé mà không có người chạy. Bắt đổi người hoặc hủy chuyến trước.
        var assignedTrip = await _db.Trips
            .AsNoTracking()
            .Where(tr => (tr.DriverId == accountId || tr.AssistantId == accountId)
                         && (tr.Status == TripStatuses.Upcoming || tr.Status == TripStatuses.Running))
            .OrderBy(tr => tr.DepartureTime)
            .Select(tr => new { tr.TripCode, tr.DepartureTime, IsDriver = tr.DriverId == accountId })
            .FirstOrDefaultAsync(ct);
        if (assignedTrip != null)
        {
            return Conflict(ApiResponse.Fail(
                $"Nhân viên đang làm {(assignedTrip.IsDriver ? "tài xế" : "phụ xe")} chuyến {assignedTrip.TripCode} " +
                $"lúc {assignedTrip.DepartureTime:dd/MM/yyyy HH:mm}. Hãy đổi người hoặc hủy chuyến trước khi khóa tài khoản."));
        }

        account.Status = AccountStatuses.Locked;
        await _db.SaveChangesAsync(ct);

        var data = new LockStaffResponseData
        {
            AccountId = account.Id,
            Status = account.Status
        };

        return Ok(ApiResponse<LockStaffResponseData>.Ok(data, "Đã khóa tài khoản"));
    }

    // PUT /api/admin/staff-accounts/{accountId}/unlock
    [HttpPut("{accountId:int}/unlock")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> UnlockStaffAccount(int accountId, CancellationToken ct)
    {
        if (!User.TryGetUserId(out _))
            return Unauthorized(ApiResponse.Fail("Token thiếu hoặc không hợp lệ"));

        var account = await _db.Users.FirstOrDefaultAsync(
            u => u.Id == accountId && u.Role != UserRoles.Customer, ct);

        if (account == null)
            return NotFound(ApiResponse.Fail("Không tìm thấy tài khoản nhân viên"));

        account.Status = AccountStatuses.Active;
        await _db.SaveChangesAsync(ct);

        var data = new LockStaffResponseData
        {
            AccountId = account.Id,
            Status = account.Status
        };

        return Ok(ApiResponse<LockStaffResponseData>.Ok(data, "Đã mở khóa tài khoản"));
    }
}
