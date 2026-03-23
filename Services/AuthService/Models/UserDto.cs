namespace AuthService.Models;

public sealed record UserDto(
    int Id,
    string Username,
    string PasswordHash,
    string Email,
    string FullName,
    string Role,
    DateTime CreatedAt,
    bool IsActive);

public sealed record RefreshTokenDto(
    int Id,
    int UserId,
    string Token,
    DateTime ExpiresAt,
    DateTime CreatedAt,
    bool IsRevoked);
