using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class Trip
{
    public int Id { get; set; }

    public string TripCode { get; set; } = null!;

    public int RouteId { get; set; }

    public int VehicleId { get; set; }

    public int DriverId { get; set; }

    public int? AssistantId { get; set; }

    public DateTime DepartureTime { get; set; }

    public DateTime EstimatedArrival { get; set; }

    public decimal Price { get; set; }

    public decimal Surcharge { get; set; }

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual User? Assistant { get; set; }

    public virtual User Driver { get; set; } = null!;

    public virtual Route Route { get; set; } = null!;

    public virtual ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

    public virtual ICollection<TripSeat> TripSeats { get; set; } = new List<TripSeat>();

    public virtual Vehicle Vehicle { get; set; } = null!;
}
