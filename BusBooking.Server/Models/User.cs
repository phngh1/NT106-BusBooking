using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class User
{
    public int Id { get; set; }

    public string FullName { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string? Phone { get; set; }

    public string PasswordHash { get; set; } = null!;

    public string Role { get; set; } = null!;

    public string Status { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    public virtual ICollection<SupportMessage> SupportMessages { get; set; } = new List<SupportMessage>();

    public virtual ICollection<SupportTicket> SupportTicketCustomers { get; set; } = new List<SupportTicket>();

    public virtual ICollection<SupportTicket> SupportTicketHandlers { get; set; } = new List<SupportTicket>();

    public virtual ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();

    public virtual ICollection<Trip> TripAssistants { get; set; } = new List<Trip>();

    public virtual ICollection<Trip> TripDrivers { get; set; } = new List<Trip>();
}
