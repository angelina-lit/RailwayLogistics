namespace RailwayLogistics.Web.Models;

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
    public int? TrainId { get; set; }
    public string TrainNumber { get; set; } = string.Empty;
    public int PositionInTrain { get; set; }
}

public class TrainDetailViewModel
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public string StationName { get; set; } = string.Empty;
    public DateTime? DepartureTimeUtc { get; set; }
    public DateTime? ArrivalTimeUtc { get; set; }
    public int Status { get; set; }
    public int WagonCount { get; set; }
    public List<TrainWagonViewModel> Wagons { get; set; } = new();
}

public class TrainWagonViewModel
{
    public int PositionInTrain { get; set; }
    public string InventoryNumber { get; set; } = string.Empty;
}
