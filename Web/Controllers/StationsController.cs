using Microsoft.AspNetCore.Mvc;
using Station.Web.Models;
using Station.Web.Services;

namespace Station.Web.Controllers;

public class StationsController : Controller
{
    private readonly IWagonApiClient _apiClient;
    private readonly ILogger<StationsController> _logger;

    public StationsController(IWagonApiClient apiClient, ILogger<StationsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        return View(stations.ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
    {
        var detail = await _apiClient.GetStationDetailAsync(id, cancellationToken: cancellationToken);
        if (detail == null)
            return NotFound();

        return View(detail);
    }

    [HttpGet]
    public async Task<IActionResult> StationStats(int id, string? start, string? end, CancellationToken cancellationToken)
    {
        var detail = await _apiClient.GetStationDetailAsync(id, start, end, cancellationToken);
        if (detail == null)
            return Json(new { error = "Станция не найдена" });

        return Json(detail);
    }
}
