using Microsoft.AspNetCore.Mvc;
using RailwayLogistics.Web.Models;
using RailwayLogistics.Web.Services;

namespace RailwayLogistics.Web.Controllers;

public class StationsController : Controller
{
    private readonly IWagonApiClient _apiClient;
    private readonly ITrainApiClient _trainApiClient;
    private readonly ILogger<StationsController> _logger;

    public StationsController(IWagonApiClient apiClient, ITrainApiClient trainApiClient, ILogger<StationsController> logger)
    {
        _apiClient = apiClient;
        _trainApiClient = trainApiClient;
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

    [HttpGet]
    public async Task<IActionResult> GetStations(CancellationToken cancellationToken)
    {
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        return Json(stations);
    }

    [HttpGet]
    public async Task<IActionResult> GetStationTrains(int id, CancellationToken cancellationToken)
    {
        // Получаем поезда за последний месяц для данной станции
        var endDate = DateTime.UtcNow;
        var startDate = endDate.AddMonths(-1);
        
        var response = await _trainApiClient.GetTrainsAsync(
            startDate,
            endDate,
            "UTC",
            id, // stationId
            null, // trainNumber
            0, // status (все)
            cancellationToken);

        if (!response.IsSuccess)
        {
            return Json(new { error = response.ErrorMessage });
        }

        var trains = response.Trains.Select(t => new
        {
            t.Id,
            t.Number,
            t.DepartureTimeUtc,
            t.ArrivalTimeUtc,
            t.Status,
            t.WagonCount
        }).ToList();

        return Json(trains);
    }
}
