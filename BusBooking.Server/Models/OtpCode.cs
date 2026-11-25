using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class OtpCode
{
    public int Id { get; set; }

    public string Email { get; set; } = null!;

    public string Code { get; set; } = null!;

    public string Purpose { get; set; } = null!;

    public string? TempToken { get; set; }

    public DateTime ExpiresAt { get; set; }

    public bool IsVerified { get; set; }

    public bool IsUsed { get; set; }

    public DateTime CreatedAt { get; set; }
}
