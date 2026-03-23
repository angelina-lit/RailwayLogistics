using AuthService.Grpc;
using AuthService.Infrastructure;
using AuthService.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddSingleton<IUserRepository>(sp =>
    new UserRepository(connectionString, sp.GetRequiredService<ILogger<UserRepository>>()));

builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();

var app = builder.Build();

app.MapGrpcService<AuthServiceGrpc>();

app.MapGet("/", () => "AuthService is running. Use gRPC client to communicate.");

app.Run();
