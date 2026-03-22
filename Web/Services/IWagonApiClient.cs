namespace Station.Web.Services;

public interface IWagonApiClient
{
    Task<WagonApiResponse> GetWagonsAsync(DateTime start, DateTime end, string timeZone, CancellationToken cancellationToken = default);
}

public record WagonApiResponse(
    IReadOnlyList<WagonDto> Wagons,
    bool IsSuccess,
    string? ErrorMessage = null
);

public record WagonDto(
    string Epc,
    DateTime DepartureTimeUtc,
    DateTime DepartureTimeLocal,
    DateTime? ArrivalTimeUtc,
    DateTime? ArrivalTimeLocal
);
