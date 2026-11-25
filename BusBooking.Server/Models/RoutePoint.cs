using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class RoutePoint
{
    public int Id { get; set; }

    public int RouteId { get; set; }

    public string Type { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Address { get; set; } = null!;

    public int OrderIndex { get; set; }

    public virtual Route Route { get; set; } = null!;

    public virtual ICollection<Ticket> TicketDropoffPoints { get; set; } = new List<Ticket>();

    public virtual ICollection<Ticket> TicketPickupPoints { get; set; } = new List<Ticket>();
}
