using BusBooking.Shared.DTOs;
using BusBooking.Shared.Enums;

namespace BusBooking.Client.Services;

public static class SessionManager
{
    public static UserInfoDto? CurrentUser { get; private set; }
    public static string? AccessToken { get; private set; }
    public static DateTime ExpireAt { get; private set; }
    public static bool IsLoggedIn => CurrentUser != null && !string.IsNullOrWhiteSpace(AccessToken) && (ExpireAt.Kind == DateTimeKind.Utc ? ExpireAt > DateTime.UtcNow : ExpireAt > DateTime.Now);
    public static bool IsCustomer => CurrentUser?.Role == UserRoles.Customer;
    public static bool IsAdmin => CurrentUser?.Role == UserRoles.Admin;
    public static bool IsStaff => CurrentUser?.Role == UserRoles.Staff;
    public static bool IsSupport => CurrentUser?.Role == UserRoles.Support;
    public static event Action? SessionChanged;
    private static readonly object _lock = new object();
    
    public static bool IsInRole(params string[] roles)
    {
        var currentRole = CurrentUser?.Role;
        if (string.IsNullOrWhiteSpace(currentRole)) return false;

        return roles.Any(r => string.Equals(currentRole, r, StringComparison.OrdinalIgnoreCase));
    }
    
    public static void Login(LoginResponseData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(data.User);

        lock (_lock)
        {
            CurrentUser = data.User;
            AccessToken = data.Token;
            ExpireAt = data.ExpiresAt;
            ApiClient.Token = data.Token;
        }

        SessionChanged?.Invoke();
    }

    public static void Logout()
    {
        lock (_lock)
        {
            CurrentUser = null;
            AccessToken = null;
            ExpireAt = default;
            ApiClient.Token = null;
        }
    }
}
