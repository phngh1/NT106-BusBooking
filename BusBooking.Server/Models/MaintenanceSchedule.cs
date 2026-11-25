using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class MaintenanceSchedule
{
    public int Id { get; set; }

    public int VehicleId { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Vehicle Vehicle { get; set; } = null!;
}
