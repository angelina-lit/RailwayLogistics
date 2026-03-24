using System.Text.Json;
using RailwayLogistics.Web.Models;

namespace RailwayLogistics.Web.Services;

public class AuthApiClient : IAuthApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AuthApiClient> _logger;

    public AuthApiClient(HttpClient httpClient, ILogger<AuthApiClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<LoginResponse> LoginAsync(string username, string password, CancellationToken cancellationToken)
    {
        try
        {
            var request = new { username, password };
            var response = await _httpClient.PostAsJsonAsync("/api/auth/login", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Login failed. Status: {StatusCode}, Content: {Content}", response.StatusCode, errorContent);

                return new LoginResponse
                {
                    Success = false,
                    Message = $"Ошибка авторизации: {response.StatusCode}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<LoginResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result ?? new LoginResponse { Success = false, Message = "Ошибка десериализации ответа" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login");
            return new LoginResponse
            {
                Success = false,
                Message = ex.Message
            };
        }
    }

    public async Task<RegisterResponse> RegisterAsync(string username, string password, string email, string fullName, CancellationToken cancellationToken)
    {
        try
        {
            var request = new { username, password, email, full_name = fullName };
            var response = await _httpClient.PostAsJsonAsync("/api/auth/register", request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError("Registration failed. Status: {StatusCode}, Content: {Content}", response.StatusCode, errorContent);

                return new RegisterResponse
                {
                    Success = false,
                    Message = $"Ошибка регистрации: {response.StatusCode}"
                };
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<RegisterResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return result ?? new RegisterResponse { Success = false, Message = "Ошибка десериализации ответа" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration");
            return new RegisterResponse
            {
                Success = false,
                Message = ex.Message
            };
        }
    }
}
