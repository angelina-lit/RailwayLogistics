using System.Net;
using System.Text.Json;

namespace Web.Services;

public class WagonApiClient : IWagonApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<WagonApiClient> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public WagonApiClient(HttpClient httpClient, ILogger<WagonApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<WagonApiResponse> GetWagonsAsync(
        DateTime start, 
        DateTime end, 
        string timeZone, 
        int? stationId,
        int direction,
        int? trainId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var startStr = start.ToString("yyyy-MM-ddTHH:mm:ss");
            var endStr = end.ToString("yyyy-MM-ddTHH:mm:ss");
            var url = $"/api/wagons?start={startStr}&end={endStr}&tz={timeZone}";
            if (stationId.HasValue)
                url += $"&stationId={stationId.Value}";
            url += $"&direction={direction}";
            if (trainId.HasValue)
                url += $"&trainId={trainId.Value}";

            _logger.LogInformation("Calling API: {Url}", url);

            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("API returned {StatusCode}: {Error}", response.StatusCode, errorContent);

                return new WagonApiResponse(
                    Array.Empty<WagonDto>(),
                    false,
                    $"API error: {response.StatusCode}"
                );
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogDebug("API response: {Content}", content);
            
            var apiWagons = JsonSerializer.Deserialize<List<ApiWagon>>(content, JsonOptions);

            if (apiWagons == null)
            {
                _logger.LogWarning("API returned null wagons list");
                return new WagonApiResponse(Array.Empty<WagonDto>(), true, null);
            }

            var wagons = apiWagons.Select(w => new WagonDto(
                w.InventoryNumber,
                w.DepartureTimeUtc,
                DateTime.TryParse(w.DepartureTimeLocal, out var depLocal) ? depLocal : w.DepartureTimeUtc,
                w.ArrivalTimeUtc,
                DateTime.TryParse(w.ArrivalTimeLocal, out var arrLocal) ? arrLocal : w.ArrivalTimeUtc,
                w.StationName ?? string.Empty,
                w.EventType ?? string.Empty,
                w.TrainId,
                w.TrainNumber ?? string.Empty,
                w.PositionInTrain
            )).ToList();

            _logger.LogInformation("Successfully retrieved {Count} wagons", wagons.Count);
            return new WagonApiResponse(wagons, true);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed");
            return new WagonApiResponse(
                Array.Empty<WagonDto>(),
                false,
                "Backend service is unavailable"
            );
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(ex, "Request timeout");
            return new WagonApiResponse(
                Array.Empty<WagonDto>(),
                false,
                "Request timeout"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error calling API");
            return new WagonApiResponse(
                Array.Empty<WagonDto>(),
                false,
                "Unexpected error occurred"
            );
        }
    }

    public async Task<IReadOnlyList<StationOptionDto>> GetStationsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/stations", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to fetch stations: {StatusCode}", response.StatusCode);
                return Array.Empty<StationOptionDto>();
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<List<StationOptionDto>>(content, JsonOptions) ?? new List<StationOptionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching stations");
            return Array.Empty<StationOptionDto>();
        }
    }

    public async Task<TrainDetailDto?> GetTrainAsync(int trainId, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/trains/{trainId}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to fetch train {TrainId}: {StatusCode}", trainId, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<TrainDetailDto>(content, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching train {TrainId}", trainId);
            return null;
        }
    }

    public async Task<StationDetailApiDto?> GetStationDetailAsync(int stationId, string? start = null, string? end = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var url = $"/api/stations/{stationId}";
            if (!string.IsNullOrEmpty(start) && !string.IsNullOrEmpty(end))
                url += $"?start={start}&end={end}";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to fetch station detail {StationId}: {StatusCode}", stationId, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<StationDetailApiDto>(content, JsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching station detail {StationId}", stationId);
            return null;
        }
    }

    public async Task<WagonDetailDto?> GetWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/wagons/{Uri.EscapeDataString(inventoryNumber)}", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to fetch wagon {InventoryNumber}: {StatusCode}", inventoryNumber, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var raw = JsonSerializer.Deserialize<System.Text.Json.JsonElement>(content, JsonOptions);
            return new WagonDetailDto(
                raw.GetProperty("inventoryNumber").GetString() ?? "",
                raw.TryGetProperty("stationName", out var sn) ? sn.GetString() ?? "" : "",
                raw.TryGetProperty("eventType", out var et) ? et.GetString() ?? "" : "",
                raw.TryGetProperty("trainId", out var ti) && ti.ValueKind != System.Text.Json.JsonValueKind.Null ? ti.GetInt32() : null,
                raw.TryGetProperty("trainNumber", out var tn) ? tn.GetString() ?? "" : "",
                raw.TryGetProperty("positionInTrain", out var pos) ? pos.GetInt32() : 0,
                raw.TryGetProperty("manualStationId", out var msi) && msi.ValueKind != System.Text.Json.JsonValueKind.Null ? msi.GetInt32() : null
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching wagon {InventoryNumber}", inventoryNumber);
            return null;
        }
    }

    public async Task<WagonUpdateResponse> UpdateWagonAsync(string inventoryNumber, UpdateWagonRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(request, JsonOptions);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PutAsync($"/api/wagons/{Uri.EscapeDataString(inventoryNumber)}", content, cancellationToken);
            
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            
            var result = JsonSerializer.Deserialize<WagonUpdateResponse>(responseContent, JsonOptions);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to update wagon {InventoryNumber}: {StatusCode}", inventoryNumber, response.StatusCode);
                return new WagonUpdateResponse(false, result?.Message ?? $"Ошибка: {response.StatusCode}");
            }

            return result ?? new WagonUpdateResponse(false, "Неизвестная ошибка");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating wagon {InventoryNumber}", inventoryNumber);
            return new WagonUpdateResponse(false, $"Ошибка: {ex.Message}");
        }
    }

    public async Task<WagonUpdateResponse> DeleteWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.DeleteAsync($"/api/wagons/{Uri.EscapeDataString(inventoryNumber)}", cancellationToken);
            
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Failed to delete wagon {InventoryNumber}: {StatusCode}", inventoryNumber, response.StatusCode);
                return new WagonUpdateResponse(false, $"Ошибка удаления: {response.StatusCode}");
            }

            var result = JsonSerializer.Deserialize<WagonUpdateResponse>(responseContent, JsonOptions);
            return result ?? new WagonUpdateResponse(false, "Неизвестная ошибка");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting wagon {InventoryNumber}", inventoryNumber);
            return new WagonUpdateResponse(false, $"Ошибка: {ex.Message}");
        }
    }

    public async Task<WagonUpdateResponse> RemoveFromTrainAsync(string inventoryNumber, int trainId, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { trainId }, JsonOptions);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"/api/wagons/{Uri.EscapeDataString(inventoryNumber)}/remove-from-train", content, cancellationToken);

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<WagonUpdateResponse>(responseContent, JsonOptions);

            if (!response.IsSuccessStatusCode)
                return new WagonUpdateResponse(false, result?.Message ?? $"Ошибка: {response.StatusCode}");

            return result ?? new WagonUpdateResponse(false, "Неизвестная ошибка");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing wagon {InventoryNumber} from train", inventoryNumber);
            return new WagonUpdateResponse(false, ex.Message);
        }
    }

    public async Task<WagonUpdateResponse> CreateWagonAsync(string inventoryNumber, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(new { inventoryNumber }, JsonOptions);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync("/api/wagons", content, cancellationToken);
            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<WagonUpdateResponse>(responseContent, JsonOptions);

            if (!response.IsSuccessStatusCode)
                return new WagonUpdateResponse(false, result?.Message ?? $"Ошибка: {response.StatusCode}");

            return result ?? new WagonUpdateResponse(false, "Неизвестная ошибка");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating wagon {InventoryNumber}", inventoryNumber);
            return new WagonUpdateResponse(false, ex.Message);
        }
    }

    private record ApiWagon(
        string InventoryNumber,
        DateTime ArrivalTimeUtc,
        DateTime DepartureTimeUtc,
        string ArrivalTimeLocal,
        string DepartureTimeLocal,
        string TimeZone,
        string? StationName,
        string? EventType,
        int? TrainId,
        string? TrainNumber,
        int PositionInTrain
    );
}
