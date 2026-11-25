using System;
using System.Collections.Generic;

namespace BusBooking.Server.Models;

public partial class SupportMessage
{
    public int Id { get; set; }

    public int SupportTicketId { get; set; }

    public int SenderId { get; set; }

    public string SenderRole { get; set; } = null!;

    public string Content { get; set; } = null!;

    public DateTime SentAt { get; set; }

    public virtual User Sender { get; set; } = null!;

    public virtual SupportTicket SupportTicket { get; set; } = null!;
}
