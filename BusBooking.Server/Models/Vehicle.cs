using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class Vehicle
{
    public int Id { get; set; }

    public string LicensePlate { get; set; } = null!;

    public int VehicleTypeId { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<MaintenanceSchedule> MaintenanceSchedules { get; set; } = new List<MaintenanceSchedule>();

    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();

    public virtual VehicleType VehicleType { get; set; } = null!;
}
