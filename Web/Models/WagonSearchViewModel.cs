using System.ComponentModel.DataAnnotations;

namespace Station.Web.Models;

public class WagonSearchViewModel
{
    [Required(ErrorMessage = "Start date is required")]
    [Display(Name = "Start Date")]
    public DateTime? StartDate { get; set; }

    [Required(ErrorMessage = "End date is required")]
    [Display(Name = "End Date")]
    public DateTime? EndDate { get; set; }

    [Required(ErrorMessage = "Time zone is required")]
    [Display(Name = "Time Zone")]
    public string TimeZone { get; set; } = "UTC";

    [Display(Name = "Departure Station")]
    public int? StationId { get; set; }

    [Display(Name = "Direction")]
    public int Direction { get; set; } = 0;

    [Display(Name = "Train")]
    public int? TrainFilter { get; set; }

    public List<TrainOption> AvailableTrains { get; set; } = new();

    public List<TimeZoneOption> AvailableTimeZones { get; set; } = new()
    {
        new TimeZoneOption("UTC", "UTC"),
        new TimeZoneOption("Europe/Moscow", "Moscow (Europe/Moscow)"),
        new TimeZoneOption("Europe/London", "London (Europe/London)"),
        new TimeZoneOption("America/New_York", "New York (America/New_York)"),
        new TimeZoneOption("Asia/Tokyo", "Tokyo (Asia/Tokyo)")
    };

    public List<StationOption> AvailableStations { get; set; } = new();
}

public record TimeZoneOption(string Value, string DisplayName);

public record StationOption(int Id, string Name);

public record TrainOption(int Id, string Number);
