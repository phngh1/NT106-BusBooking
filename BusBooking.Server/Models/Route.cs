using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class Route
{
    public int Id { get; set; }

    public string RouteCode { get; set; } = null!;

    public string Origin { get; set; } = null!;

    public string Destination { get; set; } = null!;

    public decimal? DistanceKm { get; set; }

    public int? DurationMinutes { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<RoutePoint> RoutePoints { get; set; } = new List<RoutePoint>();

    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
