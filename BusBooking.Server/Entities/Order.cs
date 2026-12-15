using System.ComponentModel.DataAnnotations;
using BusBooking.Shared.Enums;

namespace BusBooking.Server.Entities;

/// <summary>
/// Đơn hàng: một lần đặt và một lần thanh toán cho nhiều ghế trên cùng một chuyến.
/// Mỗi ghế vẫn là một vé (Ticket) riêng có mã vé riêng; OrderCode được dùng làm nội dung chuyển khoản VietQR.
/// </summary>
public class Order
{
    public int Id { get; set; }

    [Required, MaxLength(30)]
    public string OrderCode { get; set; } = string.Empty;

    public int TripId { get; set; }
    public int? CustomerId { get; set; }

    [Required, MaxLength(150)]
    public string ContactName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string ContactPhone { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? ContactEmail { get; set; }

    public decimal TotalAmount { get; set; }

    [Required, MaxLength(20)]
    public string Channel { get; set; } = BookingChannels.Online;

    [Required, MaxLength(30)]
    public string Status { get; set; } = TicketStatuses.PendingPayment;

    [MaxLength(50)]
    public string? PaymentMethod { get; set; }

    public long? PaymentTransId { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [MaxLength(300)]
    public string? ShuttleAddress { get; set; }
    public double? ShuttleLat { get; set; }
    public double? ShuttleLng { get; set; }
    public double? ShuttleDistanceKm { get; set; }

    // Navigation properties
    public Trip Trip { get; set; } = null!;
    public User? Customer { get; set; }
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}
