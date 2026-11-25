using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class VehicleType
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public int SeatCount { get; set; }

    public string? Description { get; set; }

    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
}
