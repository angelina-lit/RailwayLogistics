using AuthService.Models;

namespace AuthService.Infrastructure;

public interface IUserRepository
{
    Task<UserDto?> GetUserByUsernameAsync(string username, CancellationToken cancellationToken);
    Task<UserDto?> GetUserByIdAsync(int userId, CancellationToken cancellationToken);
    Task<int> CreateUserAsync(string username, string passwordHash, string email, string fullName, CancellationToken cancellationToken);
    Task<RefreshTokenDto?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken);
    Task<int> SaveRefreshTokenAsync(int userId, string token, DateTime expiresAt, CancellationToken cancellationToken);
    Task RevokeRefreshTokenAsync(string token, CancellationToken cancellationToken);
}
