using System;
using Client.Application;
using Client.Endpoints;
using Client.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Station;
using Microsoft.OpenApi.Models;

AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Station Wagon API",
        Version = "v1",
        Description = "HTTP facade over the Station gRPC service"
    });
});

builder.Services.AddOptions<ServerOptions>()
    .Bind(builder.Configuration.GetSection(ServerOptions.SectionName))
    .PostConfigure(options =>
    {
        options.Url ??= builder.Configuration["SERVER_URL"] ?? ServerOptions.DefaultUrl;
    })
    .Validate(
        options => Uri.TryCreate(options.Url, UriKind.Absolute, out _),
        "Server URL must be an absolute URI.");

builder.Services.AddGrpcClient<WagonService.WagonServiceClient>((provider, options) =>
{
    var serverOptions = provider.GetRequiredService<IOptions<ServerOptions>>().Value;
    options.Address = serverOptions.GetAddressOrDefault();
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024; // 64 MB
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
var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger"));

foreach (var endpoint in app.Services.GetServices<IEndpoint>())
{
    endpoint.Map(app);
}

app.Run();

