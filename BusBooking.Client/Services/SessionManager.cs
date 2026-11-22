using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;

namespace BusBooking.Client.Services;

public static class SessionManager
{
    public static UserInfoDto? CurrentUser { get; set; } = new UserInfoDto
    {
        Id = 1,
        FullName = "Quản trị viên (Demo UI)",
        Email = "admin@nhaxe.vn",
        Role = UserRoles.Admin,
        Phone = "0901234567"
    };
}
