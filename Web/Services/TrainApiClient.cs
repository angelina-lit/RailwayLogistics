using System.Globalization;
using System.Text.Json;
using Web.Models;

namespace Web.Services;

public class TrainApiClient : ITrainApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<TrainApiClient> _logger;

    public TrainApiClient(HttpClient httpClient, ILogger<TrainApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<TrainListResponse> GetTrainsAsync(
        DateTime startDate,
        DateTime endDate,
        string timeZone,
        int? stationId,
        string? trainNumber,
        int status,
        CancellationToken cancellationToken)
    {
        try
        {
            var url = $"/api/trains?startDate={startDate:yyyy-MM-ddTHH:mm}&endDate={endDate:yyyy-MM-ddTHH:mm}&timeZone={Uri.EscapeDataString(timeZone)}&status={status}";
            
            if (stationId.HasValue)
                url += $"&stationId={stationId}";
            
            if (!string.IsNullOrEmpty(trainNumber))
                url += $"&trainNumber={Uri.EscapeDataString(trainNumber)}";

            _logger.LogInformation("Requesting trains from {Url}", url);

            var response = await _httpClient.GetAsync(url, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Failed to get trains. Status: {StatusCode}, Content: {Content}", 
                    response.StatusCode, errorContent);
                
                return new TrainListResponse
                {
                    IsSuccess = false,
                    ErrorMessage = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogInformation("Received trains response: {Content}", content.Length > 500 ? content.Substring(0, 500) + "..." : content);
            
            var trains = JsonSerializer.Deserialize<List<TrainDto>>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            _logger.LogInformation("Deserialized {Count} trains", trains?.Count ?? 0);

            return new TrainListResponse
            {
                IsSuccess = true,
                Trains = trains ?? new List<TrainDto>()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting trains");
            return new TrainListResponse
            {
                IsSuccess = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<TrainDetailDto?> GetTrainAsync(int id, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.GetAsync($"/api/trains/{id}", cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    return null;
                    
                _logger.LogError("Failed to get train {TrainId}. Status: {StatusCode}", id, response.StatusCode);
                return null;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<TrainDetailDto>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting train {TrainId}", id);
            return null;
        }
    }

    public async Task<List<StationOptionDto>> GetStationsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/stations", cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Failed to get stations. Status: {StatusCode}", response.StatusCode);
                return new List<StationOptionDto>();
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<List<StationOptionDto>>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<StationOptionDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting stations");
            return new List<StationOptionDto>();
        }
    }

    public async Task<List<TrainOption>> GetUniqueTrainsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.GetAsync("/api/trains/unique", cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Failed to get unique trains. Status: {StatusCode}", response.StatusCode);
                return new List<TrainOption>();
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            return JsonSerializer.Deserialize<List<TrainOption>>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new List<TrainOption>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while getting unique trains");
            return new List<TrainOption>();
        }
    }

    public async Task<UpdateTrainResponse> UpdateTrainAsync(int id, UpdateTrainRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PutAsJsonAsync($"/api/trains/{id}", request, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Failed to update train {TrainId}. Status: {StatusCode}, Content: {Content}", 
                    id, response.StatusCode, errorContent);
                
                return new UpdateTrainResponse
                {
                    Success = false,
                    Message = $"Ошибка обновления: {response.StatusCode}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<UpdateTrainResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result ?? new UpdateTrainResponse { Success = false, Message = "Ошибка десериализации ответа" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while updating train {TrainId}", id);
            return new UpdateTrainResponse
            {
                Success = false,
                Message = ex.Message
            };
        }
    }

    public async Task<CreateTrainResponse> CreateTrainAsync(CreateTrainRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("/api/trains", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Failed to create train. Status: {StatusCode}, Content: {Content}",
                    response.StatusCode, errorContent);
                return new CreateTrainResponse { Success = false, Message = $"Ошибка: {response.StatusCode}" };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = System.Text.Json.JsonSerializer.Deserialize<CreateTrainResponse>(content, new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
            return result ?? new CreateTrainResponse { Success = false, Message = "Ошибка десериализации" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error occurred while creating train");
            return new CreateTrainResponse { Success = false, Message = ex.Message };
        }
    }
}
