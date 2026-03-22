using Npgsql;
using Server.Application;
using Server.Application.Services;
using Server.Grpc;
using Server.Infrastructure;
using Server.Infrastructure.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddGrpc(options =>
{
    options.MaxReceiveMessageSize = 64 * 1024 * 1024; // 64 MB
    options.MaxSendMessageSize = 64 * 1024 * 1024;
});

builder.Services.AddSingleton(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();
    var connectionString = configuration.GetConnectionString("Pg")
        ?? throw new InvalidOperationException("Connection string 'Pg' is not configured.");

    var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
    return dataSourceBuilder.Build();
});

builder.Services.AddScoped<IWagonRepository, WagonRepository>();
builder.Services.AddSingleton<IPeriodService, PeriodService>();
builder.Services.AddScoped<IGetWagonsUseCase, GetWagonsUseCase>();

var app = builder.Build();

app.MapGrpcService<WagonServiceGrpc>();
app.MapEndpoints();

app.Run();
