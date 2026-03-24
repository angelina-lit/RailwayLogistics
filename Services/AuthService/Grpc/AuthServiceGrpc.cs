using Grpc.Core;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Auth;
using AuthService.Infrastructure;
using AuthService.Services;
using BCrypt.Net;

namespace AuthService.Grpc;

public class AuthServiceGrpc : RailwayLogistics.Auth.AuthService.AuthServiceBase
{
    private readonly IUserRepository _repository;
    private readonly IJwtTokenService _jwtService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthServiceGrpc> _logger;

    public AuthServiceGrpc(
        IUserRepository repository,
        IJwtTokenService jwtService,
        IConfiguration configuration,
        ILogger<AuthServiceGrpc> logger)
    {
        _repository = repository;
        _jwtService = jwtService;
        _configuration = configuration;
        _logger = logger;
    }

    public override async Task<LoginResponse> Login(LoginRequest request, ServerCallContext context)
    {
        _logger.LogInformation("Login attempt for user: {Username}", request.Username);

        try
        {
            var user = await _repository.GetUserByUsernameAsync(request.Username, context.CancellationToken);
            
            if (user == null)
            {
                _logger.LogWarning("Login failed: User not found - {Username}", request.Username);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Неверное имя пользователя или пароль"
                };
            }

            if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                _logger.LogWarning("Login failed: Invalid password for user - {Username}", request.Username);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Неверное имя пользователя или пароль"
                };
            }

            var accessToken = _jwtService.GenerateAccessToken(user.Id, user.Username, user.Role);
            var refreshToken = _jwtService.GenerateRefreshToken();

            var refreshTokenExpirationDays = int.Parse(_configuration["JwtSettings:RefreshTokenExpirationDays"] ?? "7");
            var expiresAt = DateTime.UtcNow.AddDays(refreshTokenExpirationDays);

            await _repository.SaveRefreshTokenAsync(user.Id, refreshToken, expiresAt, context.CancellationToken);

            _logger.LogInformation("Login successful for user: {Username}", request.Username);

            return new LoginResponse
            {
                Success = true,
                Message = "Успешная авторизация",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                Username = user.Username,
                Role = user.Role
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login for user: {Username}", request.Username);
            return new LoginResponse
            {
                Success = false,
                Message = "Произошла ошибка при авторизации"
            };
        }
    }

    public override async Task<RegisterResponse> Register(RegisterRequest request, ServerCallContext context)
    {
        _logger.LogInformation("Registration attempt for user: {Username}", request.Username);

        try
        {
            var existingUser = await _repository.GetUserByUsernameAsync(request.Username, context.CancellationToken);
            
            if (existingUser != null)
            {
                _logger.LogWarning("Registration failed: Username already exists - {Username}", request.Username);
                return new RegisterResponse
                {
                    Success = false,
                    Message = "Пользователь с таким именем уже существует"
                };
            }

            var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            var userId = await _repository.CreateUserAsync(
                request.Username,
                passwordHash,
                request.Email,
                request.FullName,
                context.CancellationToken);

            _logger.LogInformation("Registration successful for user: {Username}, UserId: {UserId}", request.Username, userId);

            return new RegisterResponse
            {
                Success = true,
                Message = "Регистрация успешно завершена",
                UserId = userId
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration for user: {Username}", request.Username);
            return new RegisterResponse
            {
                Success = false,
                Message = "Произошла ошибка при регистрации"
            };
        }
    }

    public override Task<ValidateTokenResponse> ValidateToken(ValidateTokenRequest request, ServerCallContext context)
    {
        _logger.LogInformation("Token validation request");

        try
        {
            var principal = _jwtService.ValidateToken(request.Token);
            
            if (principal == null)
            {
                return Task.FromResult(new ValidateTokenResponse
                {
                    IsValid = false
                });
            }

            var userIdClaim = principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value 
                ?? principal.FindFirst("sub")?.Value;
            var username = principal.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value 
                ?? principal.FindFirst("unique_name")?.Value;
            var role = principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

            return Task.FromResult(new ValidateTokenResponse
            {
                IsValid = true,
                UserId = int.Parse(userIdClaim ?? "0"),
                Username = username ?? "",
                Role = role ?? ""
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during token validation");
            return Task.FromResult(new ValidateTokenResponse
            {
                IsValid = false
            });
        }
    }

    public override async Task<RefreshTokenResponse> RefreshToken(RefreshTokenRequest request, ServerCallContext context)
    {
        _logger.LogInformation("Refresh token request");

        try
        {
            var refreshToken = await _repository.GetRefreshTokenAsync(request.RefreshToken, context.CancellationToken);
            
            if (refreshToken == null || refreshToken.IsRevoked || refreshToken.ExpiresAt < DateTime.UtcNow)
            {
                _logger.LogWarning("Refresh token invalid or expired");
                return new RefreshTokenResponse
                {
                    Success = false
                };
            }

            var user = await _repository.GetUserByIdAsync(refreshToken.UserId, context.CancellationToken);
            
            if (user == null)
            {
                _logger.LogWarning("User not found for refresh token");
                return new RefreshTokenResponse
                {
                    Success = false
                };
            }

            await _repository.RevokeRefreshTokenAsync(request.RefreshToken, context.CancellationToken);

            var newAccessToken = _jwtService.GenerateAccessToken(user.Id, user.Username, user.Role);
            var newRefreshToken = _jwtService.GenerateRefreshToken();

            var refreshTokenExpirationDays = int.Parse(_configuration["JwtSettings:RefreshTokenExpirationDays"] ?? "7");
            var expiresAt = DateTime.UtcNow.AddDays(refreshTokenExpirationDays);

            await _repository.SaveRefreshTokenAsync(user.Id, newRefreshToken, expiresAt, context.CancellationToken);

            _logger.LogInformation("Refresh token successful for user: {UserId}", user.Id);

            return new RefreshTokenResponse
            {
                Success = true,
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during token refresh");
            return new RefreshTokenResponse
            {
                Success = false
            };
        }
    }
}
