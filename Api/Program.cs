using Api.Application;
using Api.Endpoints;
using Api.Services;
using Microsoft.OpenApi.Models;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "RailwayLogistics API",
        Version = "v1",
        Description = "HTTP facade over the RailwayLogistics gRPC services"
    });
});

// Configure gRPC clients for microservices (addresses via config, overridable by env vars)
var grpc = builder.Configuration.GetSection("GrpcServices");

builder.Services.AddGrpcClient<RailwayLogistics.Wagon.WagonService.WagonServiceClient>(options =>
{
    options.Address = new Uri(grpc["WagonService"] ?? "http://localhost:5001");
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024;
    channel.MaxSendMessageSize = 64 * 1024 * 1024;
});

builder.Services.AddGrpcClient<RailwayLogistics.Train.TrainService.TrainServiceClient>(options =>
{
    options.Address = new Uri(grpc["TrainService"] ?? "http://localhost:5002");
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024;
    channel.MaxSendMessageSize = 64 * 1024 * 1024;
});

builder.Services.AddGrpcClient<RailwayLogistics.Station.StationService.StationServiceClient>(options =>
{
    options.Address = new Uri(grpc["StationService"] ?? "http://localhost:5003");
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024;
    channel.MaxSendMessageSize = 64 * 1024 * 1024;
});

builder.Services.AddGrpcClient<RailwayLogistics.Auth.AuthService.AuthServiceClient>(options =>
{
    options.Address = new Uri(grpc["AuthService"] ?? "http://localhost:5004");
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024;
    channel.MaxSendMessageSize = 64 * 1024 * 1024;
});

builder.Services.AddScoped<IWagonGateway, GrpcWagonGateway>();
builder.Services.AddScoped<IGetWagonsQuery, GetWagonsQuery>();
builder.Services.AddSingleton<IEndpoint, GetWagonsEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetStationsEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetTrainEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetStationDetailEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetTrainsEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetUniqueTrainsEndpoint>();
builder.Services.AddSingleton<IEndpoint, LoginEndpoint>();
// Регистрация временно отключена
// builder.Services.AddSingleton<IEndpoint, RegisterEndpoint>();
builder.Services.AddSingleton<IEndpoint, UpdateTrainEndpoint>();
builder.Services.AddSingleton<IEndpoint, GetWagonEndpoint>();
builder.Services.AddSingleton<IEndpoint, UpdateWagonEndpoint>();
builder.Services.AddSingleton<IEndpoint, DeleteWagonEndpoint>();
builder.Services.AddSingleton<IEndpoint, RemoveFromTrainEndpoint>();
builder.Services.AddSingleton<IEndpoint, CreateTrainEndpoint>();
builder.Services.AddSingleton<IEndpoint, CreateWagonEndpoint>();
var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger"));

foreach (var endpoint in app.Services.GetServices<IEndpoint>())
{
    endpoint.Map(app);
}

app.Run();

