using RailwayLogistics.Web.Models;

namespace RailwayLogistics.Web.Services;

public interface IAuthApiClient
{
    Task<LoginResponse> LoginAsync(string username, string password, CancellationToken cancellationToken);
    Task<RegisterResponse> RegisterAsync(string username, string password, string email, string fullName, CancellationToken cancellationToken);
}
