using Microsoft.AspNetCore.Mvc;
using Web.Models;
using Web.Services;

namespace Web.Controllers;

public class WagonsController : Controller
{
    private readonly IWagonApiClient _apiClient;
    private readonly ITrainApiClient _trainApiClient;
    private readonly ILogger<WagonsController> _logger;

    public WagonsController(IWagonApiClient apiClient, ITrainApiClient trainApiClient, ILogger<WagonsController> logger)
    {
        _apiClient = apiClient;
        _trainApiClient = trainApiClient;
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
                StartDate = null,
                EndDate = null,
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
        // Конвертируем default DateTime в null (пустые поля datetime-local приходят как default DateTime)
        if (searchModel.StartDate.HasValue && searchModel.StartDate.Value == default(DateTime))
            searchModel.StartDate = null;
        if (searchModel.EndDate.HasValue && searchModel.EndDate.Value == default(DateTime))
            searchModel.EndDate = null;

        _logger.LogInformation("Search called with StartDate={Start}, EndDate={End}, TimeZone={Tz}, StationId={StationId}, Direction={Direction}, TrainFilter={TrainFilter}", 
            searchModel.StartDate, searchModel.EndDate, searchModel.TimeZone, searchModel.StationId, searchModel.Direction, searchModel.TrainFilter);

        searchModel.AvailableStations = await LoadStationsAsync(cancellationToken);
        searchModel.AvailableTrains = await LoadTrainsAsync(cancellationToken);

        if (searchModel.StartDate.HasValue && searchModel.EndDate.HasValue && searchModel.StartDate.Value > searchModel.EndDate.Value)
        {
            ModelState.AddModelError("", "Дата окончания должна быть позже даты начала");
            var errorViewModel = new WagonListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = "Дата окончания должна быть позже даты начала"
            };
            return View("Index", errorViewModel);
        }

        // Если даты не заданы, используем широкий диапазон (за все время)
        var startDate = searchModel.StartDate ?? new DateTime(2000, 1, 1);
        var endDate = searchModel.EndDate ?? new DateTime(2099, 12, 31);

        var response = await _apiClient.GetWagonsAsync(
            startDate,
            endDate,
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
        return await _trainApiClient.GetUniqueTrainsAsync(cancellationToken);
    }

    private async Task<List<StationOption>> LoadStationsAsync(CancellationToken cancellationToken)
    {
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        return stations.Select(s => new StationOption(s.Id, s.Name)).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> Detail(string inventoryNumber, CancellationToken cancellationToken)
    {
        var wagon = await _apiClient.GetWagonAsync(inventoryNumber, cancellationToken);
        if (wagon == null)
            return Json(new { error = "Вагон не найден" });

        return Json(new {
            inventoryNumber = wagon.InventoryNumber,
            stationName = wagon.StationName,
            eventType = wagon.EventType,
            trainId = wagon.TrainId,
            trainNumber = wagon.TrainNumber,
            positionInTrain = wagon.PositionInTrain,
            manualStationId = wagon.ManualStationId
        });
    }

    [HttpPost]
    public async Task<IActionResult> Update(string inventoryNumber, [FromBody] UpdateWagonRequest request, CancellationToken cancellationToken)
    {
        var result = await _apiClient.UpdateWagonAsync(inventoryNumber, request, cancellationToken);
        return Json(result);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string inventoryNumber, CancellationToken cancellationToken)
    {
        var result = await _apiClient.DeleteWagonAsync(inventoryNumber, cancellationToken);
        return Json(result);
    }

    [HttpPost]
    public async Task<IActionResult> RemoveFromTrain(string inventoryNumber, [FromBody] RemoveFromTrainRequest request, CancellationToken cancellationToken)
    {
        var result = await _apiClient.RemoveFromTrainAsync(inventoryNumber, request.TrainId, cancellationToken);
        return Json(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateWagonBody request, CancellationToken cancellationToken)
    {
        var result = await _apiClient.CreateWagonAsync(request.InventoryNumber, cancellationToken);
        return Json(result);
    }
}

public record RemoveFromTrainRequest(int TrainId);
public record CreateWagonBody(string InventoryNumber);
