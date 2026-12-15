using BusBooking.Server.Services;
using BusBooking.Shared.DTOs;
using BusBooking.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusBooking.Server.Controllers;

[ApiController]
[Route("api/locations")]
[Authorize]
public class LocationsController : ControllerBase
{
    private readonly IShuttleLocationService _shuttleService;

    public LocationsController(IShuttleLocationService shuttleService)
    {
        _shuttleService = shuttleService;
    }

    // GET /api/locations/geocode?query=...
    [HttpGet("geocode")]
    public async Task<IActionResult> Geocode([FromQuery] string query, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Trim().Length < 2)
            return BadRequest(ApiResponse.Fail("Vui lòng nhập ít nhất 2 ký tự để tìm địa chỉ"));

        var items = await _shuttleService.SearchAddressAsync(query, ct);
        return Ok(ApiResponse<List<GeocodeResultDto>>.Ok(items, "Thành công"));
    }

    // POST /api/locations/check-shuttle
    [HttpPost("check-shuttle")]
    public async Task<IActionResult> CheckShuttle([FromBody] ShuttleCheckRequest request, CancellationToken ct)
    {
        if (request.PickupPointId <= 0)
            return BadRequest(ApiResponse.Fail("Vui lòng chọn điểm đón của tuyến"));

        var (success, data, message) = await _shuttleService.CheckShuttleRadiusAsync(
            request.PickupPointId, request.Latitude, request.Longitude, ct);

        if (!success || data == null)
            return BadRequest(ApiResponse.Fail(message));

        return Ok(ApiResponse<ShuttleCheckResponseData>.Ok(data, message));
    }
}
