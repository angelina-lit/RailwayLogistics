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
    public IActionResult Index()
    {
        var viewModel = new WagonListViewModel
        {
            SearchCriteria = new WagonSearchViewModel
            {
                StartDate = DateTime.UtcNow.AddDays(-7),
                EndDate = DateTime.UtcNow,
                TimeZone = "UTC"
            }
        };

        return View(viewModel);
    }

    [HttpPost]
    public async Task<IActionResult> Search(WagonSearchViewModel searchModel, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Search called with StartDate={Start}, EndDate={End}, TimeZone={Tz}", 
            searchModel.StartDate, searchModel.EndDate, searchModel.TimeZone);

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
            TimeZone = searchModel.TimeZone
        }).ToList();

        var viewModel = new WagonListViewModel
        {
            Wagons = wagons,
            SearchCriteria = searchModel
        };

        return View("Index", viewModel);
    }
}
