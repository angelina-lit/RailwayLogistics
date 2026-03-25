using Microsoft.AspNetCore.Mvc;
using Web.Models;
using Web.Services;

namespace Web.Controllers;

public class TrainsController : Controller
{
    private readonly ITrainApiClient _apiClient;
    private readonly ILogger<TrainsController> _logger;

    public TrainsController(ITrainApiClient apiClient, ILogger<TrainsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var stations = await LoadStationsAsync(cancellationToken);
        var trains = await LoadTrainsAsync(cancellationToken);

        var viewModel = new TrainListViewModel
        {
            SearchCriteria = new TrainSearchViewModel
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
    public async Task<IActionResult> Search(TrainSearchViewModel searchModel, CancellationToken cancellationToken)
    {
        // Конвертируем default DateTime в null (пустые поля datetime-local приходят как default DateTime)
        if (searchModel.StartDate.HasValue && searchModel.StartDate.Value == default(DateTime))
            searchModel.StartDate = null;
        if (searchModel.EndDate.HasValue && searchModel.EndDate.Value == default(DateTime))
            searchModel.EndDate = null;

        _logger.LogInformation("Train search called with StartDate={Start}, EndDate={End}, TimeZone={Tz}, StationId={StationId}, TrainNumber={TrainNumber}, Status={Status}", 
            searchModel.StartDate, searchModel.EndDate, searchModel.TimeZone, searchModel.StationId, searchModel.TrainNumber, searchModel.Status);

        searchModel.AvailableStations = await LoadStationsAsync(cancellationToken);
        searchModel.AvailableTrains = await LoadTrainsAsync(cancellationToken);

        if (searchModel.StartDate.HasValue && searchModel.EndDate.HasValue && searchModel.StartDate.Value > searchModel.EndDate.Value)
        {
            ModelState.AddModelError("", "Дата окончания должна быть позже даты начала");
            var errorViewModel = new TrainListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = "Дата окончания должна быть позже даты начала"
            };
            return View("Index", errorViewModel);
        }

        // Если даты не заданы, используем широкий диапазон (за все время)
        var startDate = searchModel.StartDate ?? new DateTime(2000, 1, 1);
        var endDate = searchModel.EndDate ?? new DateTime(2099, 12, 31);

        try
        {
            var response = await _apiClient.GetTrainsAsync(
                startDate,
                endDate,
                searchModel.TimeZone,
                searchModel.StationId,
                searchModel.TrainNumber,
                searchModel.Status,
                cancellationToken);

            if (!response.IsSuccess)
            {
                var errorViewModel = new TrainListViewModel
                {
                    SearchCriteria = searchModel,
                    ErrorMessage = response.ErrorMessage ?? "Failed to retrieve data from backend service"
                };
                return View("Index", errorViewModel);
            }

            var trains = response.Trains.Select(t => new TrainViewModel(
                t.Id,
                t.Number,
                t.StationName,
                t.DepartureTimeUtc,
                t.ArrivalTimeUtc,
                !string.IsNullOrEmpty(t.DepartureTimeLocal) && DateTime.TryParse(t.DepartureTimeLocal, out var depLocal) ? depLocal : (DateTime?)null,
                !string.IsNullOrEmpty(t.ArrivalTimeLocal) && DateTime.TryParse(t.ArrivalTimeLocal, out var arrLocal) ? arrLocal : (DateTime?)null,
                searchModel.TimeZone,
                t.Status,
                t.WagonCount,
                GetStatusText(t.Status)
            )).ToList();

            var viewModel = new TrainListViewModel
            {
                Trains = trains,
                SearchCriteria = searchModel,
                HasSearched = true
            };

            return View("Index", viewModel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while searching trains");
            var errorViewModel = new TrainListViewModel
            {
                SearchCriteria = searchModel,
                ErrorMessage = "An error occurred while processing your request"
            };
            return View("Index", errorViewModel);
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetTrains(CancellationToken cancellationToken)
    {
        var trains = await LoadTrainsAsync(cancellationToken);
        return Json(trains);
    }

    private async Task<List<TrainOption>> LoadTrainsAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Получаем уникальные поезда из БД через API
            var response = await _apiClient.GetUniqueTrainsAsync(cancellationToken);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading trains from API");
            return new List<TrainOption>();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id, CancellationToken cancellationToken)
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

    [HttpPost]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTrainRequest request, CancellationToken cancellationToken)
    {
        var result = await _apiClient.UpdateTrainAsync(id, request, cancellationToken);
        return Json(result);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTrainRequest request, CancellationToken cancellationToken)
    {
        var result = await _apiClient.CreateTrainAsync(request, cancellationToken);
        return Json(result);
    }

    private async Task<List<StationOption>> LoadStationsAsync(CancellationToken cancellationToken)
    {
        var stations = await _apiClient.GetStationsAsync(cancellationToken);
        return stations.Select(s => new StationOption(s.Id, s.Name)).ToList();
    }

    private static string GetStatusText(int status)
    {
        return status switch
        {
            1 => "Отправлен",
            2 => "Прибыл",
            3 => "На стоянке",
            _ => "Неизвестно"
        };
    }
}
