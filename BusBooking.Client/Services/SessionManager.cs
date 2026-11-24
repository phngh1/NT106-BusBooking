using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;

namespace BusBooking.Client.Services;

public static class SessionManager
{
    public static UserInfoDto? CurrentUser { get; private set; }
    public static bool IsLoggedIn => CurrentUser != null;
    public static bool IsCustomer => CurrentUser?.Role == UserRoles.Customer;
    public static bool IsAdmin => CurrentUser?.Role == UserRoles.Admin;
    public static bool IsStaff => CurrentUser?.Role == UserRoles.Staff;
    public static bool IsSupport => CurrentUser?.Role == UserRoles.Support;

    public static void Login(UserInfoDto info) { CurrentUser = info; }
    public static void Logout() { CurrentUser = null; }
}
