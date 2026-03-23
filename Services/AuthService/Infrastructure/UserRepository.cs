using System.Data;
using Dapper;
using AuthService.Models;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AuthService.Infrastructure;

public sealed class UserRepository : IUserRepository
{
    private readonly string _connectionString;
    private readonly ILogger<UserRepository> _logger;

    public UserRepository(string connectionString, ILogger<UserRepository> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public async Task<UserDto?> GetUserByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT ""Id"", ""Username"", ""PasswordHash"", ""Email"", ""FullName"", ""Role"", ""CreatedAt"", ""IsActive""
            FROM ""Users""
            WHERE ""Username"" = @Username AND ""IsActive"" = true";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(sql, new { Username = username }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<UserDto>(command);
    }

    public async Task<UserDto?> GetUserByIdAsync(int userId, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT ""Id"", ""Username"", ""PasswordHash"", ""Email"", ""FullName"", ""Role"", ""CreatedAt"", ""IsActive""
            FROM ""Users""
            WHERE ""Id"" = @UserId AND ""IsActive"" = true";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(sql, new { UserId = userId }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<UserDto>(command);
    }

    public async Task<int> CreateUserAsync(string username, string passwordHash, string email, string fullName, CancellationToken cancellationToken)
    {
        const string sql = @"
            INSERT INTO ""Users"" (""Username"", ""PasswordHash"", ""Email"", ""FullName"", ""Role"", ""CreatedAt"", ""IsActive"")
            VALUES (@Username, @PasswordHash, @Email, @FullName, 'User', @CreatedAt, true)
            RETURNING ""Id""";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new { Username = username, PasswordHash = passwordHash, Email = email, FullName = fullName, CreatedAt = DateTime.UtcNow },
            commandType: CommandType.Text,
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task<RefreshTokenDto?> GetRefreshTokenAsync(string token, CancellationToken cancellationToken)
    {
        const string sql = @"
            SELECT ""Id"", ""UserId"", ""Token"", ""ExpiresAt"", ""CreatedAt"", ""IsRevoked""
            FROM ""RefreshTokens""
            WHERE ""Token"" = @Token";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(sql, new { Token = token }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        return await connection.QueryFirstOrDefaultAsync<RefreshTokenDto>(command);
    }

    public async Task<int> SaveRefreshTokenAsync(int userId, string token, DateTime expiresAt, CancellationToken cancellationToken)
    {
        const string sql = @"
            INSERT INTO ""RefreshTokens"" (""UserId"", ""Token"", ""ExpiresAt"", ""CreatedAt"", ""IsRevoked"")
            VALUES (@UserId, @Token, @ExpiresAt, @CreatedAt, false)
            RETURNING ""Id""";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            sql,
            new { UserId = userId, Token = token, ExpiresAt = expiresAt, CreatedAt = DateTime.UtcNow },
            commandType: CommandType.Text,
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task RevokeRefreshTokenAsync(string token, CancellationToken cancellationToken)
    {
        const string sql = @"
            UPDATE ""RefreshTokens""
            SET ""IsRevoked"" = true
            WHERE ""Token"" = @Token";

        await using var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(sql, new { Token = token }, commandType: CommandType.Text, cancellationToken: cancellationToken);
        await connection.ExecuteAsync(command);
    }
}
