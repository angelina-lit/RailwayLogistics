using Microsoft.AspNetCore.Mvc;
using Station.Web.Models;
using Station.Web.Services;

namespace Station.Web.Controllers;

public class WagonsController : Controller
{
    private readonly IWagonApiClient _apiClient;
    private readonly ILogger<WagonsController> _logger;

    public WagonsController(IWagonApiClient apiClient, ILogger<WagonsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var stations = await LoadStationsAsync(cancellationToken);
        var trains = await LoadTrainsAsync(cancellationToken);

        var viewModel = new WagonListViewModel
        {
            SearchCriteria = new WagonSearchViewModel
            {
                StartDate = new DateTime(2024, 3, 1),
                EndDate = new DateTime(2024, 3, 2),
                TimeZone = "UTC",
                AvailableStations = stations,
                AvailableTrains = trains
            }
        };

        return View(viewModel);
    }

    [HttpPost]
    public async Task<IActionResult> Search(WagonSearchViewModel searchModel, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Search called with StartDate={Start}, EndDate={End}, TimeZone={Tz}, StationId={StationId}, Direction={Direction}, TrainFilter={TrainFilter}", 
            searchModel.StartDate, searchModel.EndDate, searchModel.TimeZone, searchModel.StationId, searchModel.Direction, searchModel.TrainFilter);

        searchModel.AvailableStations = await LoadStationsAsync(cancellationToken);
        searchModel.AvailableTrains = await LoadTrainsAsync(cancellationToken);

        if (!ModelState.IsValid)
        {
            foreach (var error in ModelState)
            {
                _logger.LogWarning("ModelState error for {Key}: {Errors}", 
                    error.Key, string.Join(", ", error.Value?.Errors.Select(e => e.ErrorMessage) ?? Array.Empty<string>()));
            }
            
            var errorViewModel = new WagonListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = "Please correct the validation errors"
            };
            return View("Index", errorViewModel);
        }

        if (searchModel.StartDate >= searchModel.EndDate)
        {
            ModelState.AddModelError("", "End date must be after start date");
            var errorViewModel = new WagonListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = "End date must be after start date"
            };
            return View("Index", errorViewModel);
        }

        var response = await _apiClient.GetWagonsAsync(
            searchModel.StartDate!.Value,
            searchModel.EndDate!.Value,
            searchModel.TimeZone,
            searchModel.StationId,
            searchModel.Direction,
            searchModel.TrainFilter,
            cancellationToken
        );

        if (!response.IsSuccess)
        {
            _logger.LogWarning("Failed to retrieve wagons: {Error}", response.ErrorMessage);
            
            var errorViewModel = new WagonListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = response.ErrorMessage ?? "Failed to retrieve data from backend service"
            };
            return View("Index", errorViewModel);
        }

        var wagons = response.Wagons.Select(w => new WagonViewModel
        {
            Epc = w.Epc,
            DepartureTimeUtc = w.DepartureTimeUtc,
            DepartureTimeLocal = w.DepartureTimeLocal,
            ArrivalTimeUtc = w.ArrivalTimeUtc,
            ArrivalTimeLocal = w.ArrivalTimeLocal,
            TimeZone = searchModel.TimeZone,
            StationName = w.StationName,
            EventType = w.EventType,
            TrainId = w.TrainId,
            TrainNumber = w.TrainNumber,
            PositionInTrain = w.PositionInTrain
        }).ToList();

        var viewModel = new WagonListViewModel
        {
            Wagons = wagons,
            SearchCriteria = searchModel,
            HasSearched = true
        };

        return View("Index", viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> TrainDetail(int id, CancellationToken cancellationToken)
    {
        var train = await _apiClient.GetTrainAsync(id, cancellationToken);
        if (train == null)
            return Json(new { error = "Train not found" });

        var vm = new TrainDetailViewModel
        {
            Id = train.Id,
            Number = train.Number,
            StationName = train.StationName,
            DepartureTimeUtc = train.DepartureTimeUtc,
            ArrivalTimeUtc = train.ArrivalTimeUtc,
            Status = train.Status,
            WagonCount = train.WagonCount,
            Wagons = train.Wagons.Select(w => new TrainWagonViewModel
            {
                PositionInTrain = w.PositionInTrain,
                InventoryNumber = w.InventoryNumber
            }).ToList()
        };
        return Json(vm);
    }

    [HttpGet]
    public async Task<IActionResult> GetTrains(CancellationToken cancellationToken)
    {
        var trains = await LoadTrainsAsync(cancellationToken);
        return Json(trains);
    }

    private async Task<List<TrainOption>> LoadTrainsAsync(CancellationToken cancellationToken)
    {
        // Получаем все вагоны за период, чтобы извлечь уникальные поезда
        var response = await _apiClient.GetWagonsAsync(
            new DateTime(2024, 3, 1),
            new DateTime(2024, 3, 2),
            "UTC",
            null,
            0,
            null,
            cancellationToken);

        if (!response.IsSuccess)
            return new List<TrainOption>();

        var uniqueTrains = response.Wagons
            .Where(w => w.TrainId.HasValue && !string.IsNullOrEmpty(w.TrainNumber))
            .GroupBy(w => new { w.TrainId!.Value, w.TrainNumber })
            .Select(g => new TrainOption(g.Key.Value, g.Key.TrainNumber))
            .OrderBy(t => t.Number)
            .ToList();

        return uniqueTrains;
    }

    private async Task<List<StationOption>> LoadStationsAsync(CancellationToken cancellationToken)
    {
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        return stations.Select(s => new StationOption(s.Id, s.Name)).ToList();
    }
}
