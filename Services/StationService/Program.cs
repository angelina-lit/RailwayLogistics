using StationService.Grpc;
using StationService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Add gRPC services
builder.Services.AddGrpc();

// Add repository
builder.Services.AddScoped<IStationRepository, StationRepository>();

// Configure connection string
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Host=localhost;Port=5432;Database=railway_logistics;Username=postgres;Password=postgres";
builder.Services.AddSingleton(connectionString);

var app = builder.Build();

// Configure the HTTP request pipeline
app.MapGrpcService<StationServiceGrpc>();
app.MapGet("/", () => "StationService is running. Use gRPC client to communicate.");

app.Run();
