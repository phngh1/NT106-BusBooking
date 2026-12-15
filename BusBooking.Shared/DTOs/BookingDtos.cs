namespace BusBooking.Shared.DTOs;

// ---------------- TRIPS & SEATS ----------------
public class TripSearchItemDto
{
    public int TripId { get; set; }
    public string TripCode { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public string Origin { get; set; } = string.Empty;
    public string Destination { get; set; } = string.Empty;
    public DateTime DepartureTime { get; set; }
    public DateTime EstimatedArrival { get; set; }
    public string VehicleType { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int TotalSeats { get; set; }
    public int AvailableSeats { get; set; }
}

public class TripSeatsResponseData
{
    public int TripId { get; set; }
    public string VehicleType { get; set; } = string.Empty;
    public List<TripSeatDto> Seats { get; set; } = new();
    public List<RoutePointDto> PickupPoints { get; set; } = new();
    public List<RoutePointDto> DropoffPoints { get; set; } = new();

    /// <summary>Hạn giữ các ghế người dùng hiện tại đang chọn (null nếu không giữ ghế nào).</summary>
    public DateTime? MyHoldExpiresAt { get; set; }
}

public class TripSeatDto
{
    public int SeatId { get; set; }
    public string SeatCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal Price { get; set; }

    /// <summary>Ghế đang do chính người dùng hiện tại giữ (bấm chọn trên sơ đồ, chưa tạo đơn).</summary>
    public bool HeldByMe { get; set; }
}

/// <summary>Kết quả giữ ghế khi khách bấm chọn trên sơ đồ.</summary>
public class SeatHoldResponseData
{
    public int SeatId { get; set; }
    public DateTime HeldUntil { get; set; }
}

public class RoutePointDto
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

// ---------------- BOOKINGS & VIETQR PAYMENT ----------------
public class CreateBookingRequest
{
    public int TripId { get; set; }

    /// <summary>Danh sách ghế trong một đơn hàng (tối đa BookingLimits.MaxSeatsPerOrder).</summary>
    public List<int> SeatIds { get; set; } = new();

    /// <summary>Giữ để tương thích ngược: dùng khi SeatIds rỗng.</summary>

    public string PassengerName { get; set; } = string.Empty;
    public string PassengerPhone { get; set; } = string.Empty;
    public string? PassengerEmail { get; set; }
    public int PickupPointId { get; set; }
    public int DropoffPointId { get; set; }
    public string? ShuttleAddress { get; set; }
    public double? ShuttleLat { get; set; }
    public double? ShuttleLng { get; set; }
}

/// <summary>Một vé (một ghế) nằm trong đơn hàng.</summary>
public class OrderTicketDto
{
    public int TicketId { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string SeatCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

public class BookingResponseData
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public List<OrderTicketDto> Tickets { get; set; } = new();
    public PaymentInfoDto Payment { get; set; } = new();
}

public class PaymentInfoDto
{
    public string Provider { get; set; } = "VietQR";
    public string OrderId { get; set; } = string.Empty;
    public string PayUrl { get; set; } = string.Empty;
    public string QrCodeUrl { get; set; } = string.Empty;
}

public class PaymentStatusResponseData
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
}

public class PaymentConfirmedEventDto
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class SePayWebhookRequest
{
    public long Id { get; set; }
    public string? Gateway { get; set; }
    public string? TransactionDate { get; set; }
    public string? AccountNumber { get; set; }
    public string? Code { get; set; }
    public string? Content { get; set; }
    public string? TransferType { get; set; }
    public decimal TransferAmount { get; set; }
    public decimal? Accumulated { get; set; }
    public string? SubAccount { get; set; }
    public string? ReferenceCode { get; set; }
    public string? Description { get; set; }
}

// ---------------- CUSTOMER TICKETS ----------------
public class MyTicketDto
{
    public int TicketId { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public DateTime DepartureTime { get; set; }
    public string SeatCode { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class TicketDetailDto
{
    public int TicketId { get; set; }
    public int? OrderId { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public TicketTripSummaryDto Trip { get; set; } = new();
    public string SeatCode { get; set; } = string.Empty;
    public PassengerInfoDto Passenger { get; set; } = new();
    public string PickupPoint { get; set; } = string.Empty;
    public string DropoffPoint { get; set; } = string.Empty;
    public string? ShuttleAddress { get; set; }
    public double? ShuttleDistanceKm { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime? PaidAt { get; set; }
}

public class TicketTripSummaryDto
{
    public int TripId { get; set; }
    public string TripCode { get; set; } = string.Empty;
    public string RouteName { get; set; } = string.Empty;
    public DateTime DepartureTime { get; set; }
    public string VehiclePlate { get; set; } = string.Empty;
}

public class PassengerInfoDto
{
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
}

public class TripLocationsResponseData
{
    public List<string> Origins { get; set; } = new();
    public List<string> Destinations { get; set; } = new();
}

// ---------------- SHUTTLE & GEOLOCATION ----------------
public class GeocodeResultDto
{
    public string DisplayName { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class ShuttleCheckRequest
{
    public int PickupPointId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? Address { get; set; }
}

public class ShuttleCheckResponseData
{
    public bool IsSupported { get; set; }
    public double DistanceKm { get; set; }
    public double MaxRadiusKm { get; set; }
    public string PickupPointName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
