using System.ComponentModel.DataAnnotations;

namespace Web.Models;

public class TrainSearchViewModel
{
    [Display(Name = "Start Date")]
    public DateTime? StartDate { get; set; }

    [Display(Name = "End Date")]
    public DateTime? EndDate { get; set; }

    [Display(Name = "Time Zone")]
    public string TimeZone { get; set; } = "UTC";

    [Display(Name = "Station")]
    public int? StationId { get; set; }

    [Display(Name = "Train Number")]
    public string? TrainNumber { get; set; }

    [Display(Name = "Status")]
    public int Status { get; set; } = 0; // 0=All, 1=Active, 2=Completed

    // Используем существующие типы из WagonSearchViewModel
    public List<StationOption> AvailableStations { get; set; } = new();

    public List<TimeZoneOption> AvailableTimeZones { get; set; } = new()
    {
        new TimeZoneOption("UTC", "UTC"),
        new TimeZoneOption("Europe/Moscow", "Moscow (Europe/Moscow)"),
        new TimeZoneOption("Europe/London", "London (Europe/London)"),
        new TimeZoneOption("America/New_York", "New York (America/New_York)"),
        new TimeZoneOption("Asia/Tokyo", "Tokyo (Asia/Tokyo)")
    };

    public List<StatusOption> AvailableStatuses { get; set; } = new()
    {
        new StatusOption(0, "Все"),
        new StatusOption(1, "Отправленные"),
        new StatusOption(2, "Прибывшие"),
        new StatusOption(3, "На стоянке")
    };

    public List<TrainOption> AvailableTrains { get; set; } = new();
}

// Используем существующие типы из WagonSearchViewModel
// public record TimeZoneOption(string Value, string DisplayName);
// public record StationOption(int Id, string Name);

public record StatusOption(int Value, string DisplayName);

public record TrainOption(int Id, string Number);

public record TrainViewModel(
    int Id,
    string Number,
    string StationName,
    DateTime? DepartureTimeUtc,
    DateTime? ArrivalTimeUtc,
    DateTime? DepartureTimeLocal,
    DateTime? ArrivalTimeLocal,
    string TimeZone,
    int Status,
    int WagonCount,
    string StatusText
);

public class TrainListViewModel
{
    public TrainSearchViewModel SearchCriteria { get; set; } = new();
    public List<TrainViewModel> Trains { get; set; } = new();
    public bool HasSearched { get; set; }
    public string? ErrorMessage { get; set; }
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
}
