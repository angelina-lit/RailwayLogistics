using Microsoft.AspNetCore.Mvc;
using Web.Models;
using Web.Services;

namespace Web.Controllers;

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

    [HttpGet]
    public async Task<IActionResult> GetStationWagons(int id, CancellationToken cancellationToken)
    {
        // Get station name to filter wagons by current location (not historical events)
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        var stationName = stations.FirstOrDefault(s => s.Id == id)?.Name;

        var response = await _apiClient.GetWagonsAsync(
            new DateTime(2000, 1, 1),
            new DateTime(2099, 12, 31),
            "UTC",
            id,
            0,
            cancellationToken: cancellationToken);

        if (!response.IsSuccess)
            return Json(new { error = response.ErrorMessage });

        // Only include wagons whose current StationName matches this station
        // (excludes wagons with historical events here but now in trains at other stations)
        var wagons = response.Wagons
            .Where(w => string.IsNullOrEmpty(stationName) || w.StationName == stationName)
            .Select(w => new
            {
                Epc = w.Epc,
                EventType = w.EventType,
                TrainNumber = w.TrainNumber,
                TrainId = w.TrainId,
                DepartureTimeUtc = w.DepartureTimeUtc != DateTime.MinValue ? w.DepartureTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ") : (string?)null,
                ArrivalTimeUtc = w.ArrivalTimeUtc.HasValue && w.ArrivalTimeUtc != DateTime.MinValue ? w.ArrivalTimeUtc.Value.ToString("yyyy-MM-ddTHH:mm:ssZ") : (string?)null
            }).ToList();

        return Json(wagons);
    }
}
