namespace Station.Web.Models;

public class WagonListViewModel
{
    public IReadOnlyList<WagonViewModel> Wagons { get; set; } = Array.Empty<WagonViewModel>();
    public WagonSearchViewModel SearchCriteria { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasSearched { get; set; }
}

public class WagonViewModel
{
    public string Epc { get; set; } = string.Empty;
    public DateTime DepartureTimeUtc { get; set; }
    public DateTime DepartureTimeLocal { get; set; }
    public DateTime? ArrivalTimeUtc { get; set; }
    public DateTime? ArrivalTimeLocal { get; set; }
    public string TimeZone { get; set; } = "UTC";
    public string StationName { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
}
