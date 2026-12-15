using System.Globalization;
using System.Text.Json;
using BusBooking.Server.Data;
using BusBooking.Server.Entities;
using BusBooking.Shared.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BusBooking.Server.Services;

public interface IShuttleLocationService
{
    double MaxRadiusKm { get; }
    double CalculateDistanceKm(double lat1, double lng1, double lat2, double lng2);
    Task<List<GeocodeResultDto>> SearchAddressAsync(string query, CancellationToken ct = default);
    Task<(bool Success, ShuttleCheckResponseData? Data, string Message)> CheckShuttleRadiusAsync(
        int pickupPointId,
        double lat,
        double lng,
        CancellationToken ct = default);
}

public class ShuttleLocationService : IShuttleLocationService
{
    private readonly BusBookingDbContext _db;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ShuttleLocationService> _logger;

    public ShuttleLocationService(
        BusBookingDbContext db,
        IHttpClientFactory httpClientFactory,
        IMemoryCache cache,
        IConfiguration configuration,
        ILogger<ShuttleLocationService> logger)
    {
        _db = db;
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _configuration = configuration;
        _logger = logger;
    }

    public double MaxRadiusKm => _configuration.GetValue("Shuttle:MaxRadiusKm", 15.0);

    public double CalculateDistanceKm(double lat1, double lng1, double lat2, double lng2)
    {
        const double R = 6371.0;
        double dLat = DegreesToRadians(lat2 - lat1);
        double dLng = DegreesToRadians(lng2 - lng1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2)) *
                   Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(R * c, 2);
    }

    private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);

    public async Task<List<GeocodeResultDto>> SearchAddressAsync(string query, CancellationToken ct = default)
    {
        string normalized = query.Trim();
        if (normalized.Length < 2)
            return new List<GeocodeResultDto>();

        string cacheKey = $"geo:{normalized.ToLowerInvariant()}";
        if (_cache.TryGetValue(cacheKey, out List<GeocodeResultDto>? cached) && cached != null)
            return cached;

        var results = new List<GeocodeResultDto>();
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(8);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BusBooking-NT106/1.0");

            string url = $"https://nominatim.openstreetmap.org/search?format=json&limit=5&countrycodes=vn&q={Uri.EscapeDataString(normalized)}";
            using var resp = await client.GetAsync(url, ct);
            if (resp.IsSuccessStatusCode)
            {
                using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in doc.RootElement.EnumerateArray())
                    {
                        string? display = item.TryGetProperty("display_name", out var dn) ? dn.GetString() : null;
                        string? latStr = item.TryGetProperty("lat", out var la) ? la.GetString() : null;
                        string? lonStr = item.TryGetProperty("lon", out var lo) ? lo.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(display) &&
                            double.TryParse(latStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) &&
                            double.TryParse(lonStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double lng))
                        {
                            results.Add(new GeocodeResultDto
                            {
                                DisplayName = display,
                                Latitude = lat,
                                Longitude = lng
                            });
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Không thể tra cứu địa chỉ từ Nominatim cho '{Query}'", normalized);
        }

        if (results.Count > 0)
            _cache.Set(cacheKey, results, TimeSpan.FromMinutes(15));

        return results;
    }

    public async Task<(bool Success, ShuttleCheckResponseData? Data, string Message)> CheckShuttleRadiusAsync(
        int pickupPointId,
        double lat,
        double lng,
        CancellationToken ct = default)
    {
        if (lat < -90 || lat > 90 || lng < -180 || lng > 180)
            return (false, null, "Tọa độ không hợp lệ");

        var point = await _db.RoutePoints.FirstOrDefaultAsync(p => p.Id == pickupPointId, ct);
        if (point == null)
            return (false, null, "Không tìm thấy điểm đón");

        if (!point.Latitude.HasValue || !point.Longitude.HasValue)
        {
            // Thử geocode tự động địa chỉ điểm đón nếu điểm đó chưa được gắn tọa độ
            var geo = await SearchAddressAsync(point.Address, ct);
            if (geo.Count == 0)
                geo = await SearchAddressAsync(point.Name, ct);
            if (geo.Count > 0)
            {
                point.Latitude = geo[0].Latitude;
                point.Longitude = geo[0].Longitude;
                await _db.SaveChangesAsync(ct);
            }
        }

        if (!point.Latitude.HasValue || !point.Longitude.HasValue)
        {
            return (false, null, $"Điểm đón '{point.Name}' chưa có tọa độ trên bản đồ để tính bán kính trung chuyển.");
        }

        double maxRadius = MaxRadiusKm;
        double distanceKm = CalculateDistanceKm(point.Latitude.Value, point.Longitude.Value, lat, lng);
        bool supported = distanceKm <= maxRadius;

        string msg = supported
            ? $"Hợp lệ: cách {point.Name} {distanceKm:0.##} km (trong bán kính hỗ trợ {maxRadius:0.##} km)."
            : $"Ngoài phạm vi trung chuyển: cách {point.Name} {distanceKm:0.##} km (tối đa {maxRadius:0.##} km). Vui lòng chọn điểm gần hơn hoặc tự ra bến.";

        return (true, new ShuttleCheckResponseData
        {
            IsSupported = supported,
            DistanceKm = distanceKm,
            MaxRadiusKm = maxRadius,
            PickupPointName = point.Name,
            Message = msg
        }, msg);
    }
}
