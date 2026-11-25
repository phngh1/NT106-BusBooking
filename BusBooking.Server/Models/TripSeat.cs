using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class TripSeat
{
    public int Id { get; set; }

    public int TripId { get; set; }

    public string SeatCode { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime? LockedUntil { get; set; }

    public byte[]? RowVersion { get; set; }

    public virtual ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

    public virtual Trip Trip { get; set; } = null!;
}
