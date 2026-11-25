using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class Ticket
{
    public int Id { get; set; }

    public string TicketCode { get; set; } = null!;

    public int TripId { get; set; }

    public int SeatId { get; set; }

    public int? CustomerId { get; set; }

    public string PassengerName { get; set; } = null!;

    public string PassengerPhone { get; set; } = null!;

    public string? PassengerEmail { get; set; }

    public int PickupPointId { get; set; }

    public int DropoffPointId { get; set; }

    public decimal TotalAmount { get; set; }

    public string Channel { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? PaymentMethod { get; set; }

    public long? PaymentTransId { get; set; }

    public DateTime? PaidAt { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual User? Customer { get; set; }

    public virtual RoutePoint DropoffPoint { get; set; } = null!;

    public virtual RoutePoint PickupPoint { get; set; } = null!;

    public virtual TripSeat Seat { get; set; } = null!;

    public virtual Trip Trip { get; set; } = null!;
}
