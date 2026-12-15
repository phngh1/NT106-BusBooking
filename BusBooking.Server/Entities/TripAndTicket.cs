using System.ComponentModel.DataAnnotations;
using BusBooking.Shared.Enums;

namespace BusBooking.Server.Entities;

public class Trip
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string TripCode { get; set; } = string.Empty;

    public int RouteId { get; set; }
    public int VehicleId { get; set; }
    public int DriverId { get; set; }
    public int? AssistantId { get; set; }

    public DateTime DepartureTime { get; set; }
    public DateTime EstimatedArrival { get; set; }
    public decimal Price { get; set; }
    public decimal Surcharge { get; set; }

    [Required, MaxLength(30)]
    public string Status { get; set; } = TripStatuses.Upcoming;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    // Navigation properties
    public Route Route { get; set; } = null!;
    public Vehicle Vehicle { get; set; } = null!;
    public User Driver { get; set; } = null!;
    public User? Assistant { get; set; }
    public ICollection<TripSeat> TripSeats { get; set; } = new List<TripSeat>();
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}

public class TripSeat
{
    public int Id { get; set; }
    public int TripId { get; set; }

    [Required, MaxLength(10)]
    public string SeatCode { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Status { get; set; } = SeatStatuses.Available;

    public DateTime? LockedUntil { get; set; }

    /// <summary>
    /// Khách đang giữ ghế (bấm chọn trên sơ đồ hoặc đã tạo đơn chờ thanh toán).
    /// Chỉ có ý nghĩa khi Status = "Chờ xác nhận"; ở trạng thái khác thì bỏ qua giá trị này.
    /// </summary>
    public int? HeldByUserId { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }

    // Navigation properties
    public Trip Trip { get; set; } = null!;
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
}

public class Ticket
{
    public int Id { get; set; }

    [Required, MaxLength(30)]
    public string TicketCode { get; set; } = string.Empty;

    public int TripId { get; set; }
    public int SeatId { get; set; }
    public int? CustomerId { get; set; }

    /// <summary>Đơn hàng chứa vé này (null với vé tạo trước khi có đơn hàng).</summary>
    public int? OrderId { get; set; }

    [Required, MaxLength(150)]
    public string PassengerName { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string PassengerPhone { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? PassengerEmail { get; set; }

    public int PickupPointId { get; set; }
    public int DropoffPointId { get; set; }

    [MaxLength(300)]
    public string? ShuttleAddress { get; set; }
    public double? ShuttleLat { get; set; }
    public double? ShuttleLng { get; set; }
    public double? ShuttleDistanceKm { get; set; }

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

    // Thông tin hủy vé (nhân viên hủy tại quầy hoặc hủy theo chuyến). Lưu tên người hủy dạng
    // "ảnh chụp" để vẫn tra được kể cả khi tài khoản đó bị đổi tên/khóa sau này.
    public DateTime? CancelledAt { get; set; }
    public int? CancelledByUserId { get; set; }

    [MaxLength(200)]
    public string? CancelledByName { get; set; }

    [MaxLength(500)]
    public string? CancelReason { get; set; }

    // Navigation properties
    public Trip Trip { get; set; } = null!;
    public TripSeat Seat { get; set; } = null!;
    public User? Customer { get; set; }
    public Order? Order { get; set; }
    public RoutePoint PickupPoint { get; set; } = null!;
    public RoutePoint DropoffPoint { get; set; } = null!;
}
