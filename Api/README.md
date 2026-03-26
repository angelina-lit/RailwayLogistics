# API Gateway

HTTP REST API Gateway — единая точка входа для внешних клиентов. Принимает HTTP-запросы, транслирует их в gRPC-вызовы к микросервисам и возвращает JSON-ответы. Предоставляет Swagger-документацию.

## Содержание

- [Назначение](#назначение)
- [Архитектура](#архитектура)
- [REST API](#rest-api)
- [gRPC-клиенты](#grpc-клиенты)
- [Паттерн проектирования](#паттерн-проектирования)
- [Конфигурация](#конфигурация)
- [Запуск](#запуск)

---

## Назначение

API Gateway отвечает за:

- Предоставление единого HTTP REST интерфейса для Web UI и внешних клиентов
- Маршрутизацию запросов к соответствующим gRPC-микросервисам
- Конвертацию HTTP-параметров в protobuf-сообщения и обратно
- Разбор и конвертацию часовых поясов (IANA → UTC)
- Swagger-документацию всех эндпоинтов
- Обработку ошибок gRPC и трансляцию в HTTP-коды ответа

**Порт:** `8080` (HTTP REST)
**Swagger UI:** `http://localhost:8080/swagger`

---

## Архитектура

```mermaid
graph TD
    subgraph ApiGateway["API Gateway :8080"]
        EP["Endpoints\n16 Minimal API endpoints"]
        APP["Application\nIGetWagonsQuery + GetWagonsQuery"]
        GW["Services / Gateways\nGrpcWagonGateway\nGrpcTrainGateway\nGrpcStationGateway\nGrpcAuthGateway"]
        DOM["Domain\nWagon, Train, StationInfo"]
        CON["Contracts\nWagonResponse, TrainResponse..."]
    end

    subgraph Clients["gRPC-клиенты"]
        WC["WagonServiceClient"]
        TC["TrainServiceClient"]
        SC["StationServiceClient"]
        AC["AuthServiceClient"]
    end

    subgraph Services["Микросервисы"]
        WS["WagonService :5001"]
        TS["TrainService :5002"]
        SS["StationService :5003"]
        AS["AuthService :5004"]
    end

    WebUI["Web UI / Внешний клиент"] -->|HTTP REST| EP
    EP -->|вызов| APP
    APP -->|через шлюз| GW
    GW -->|gRPC| WC & TC & SC & AC
    WC -->|HTTP/2| WS
    TC -->|HTTP/2| TS
    SC -->|HTTP/2| SS
    AC -->|HTTP/2| AS
    GW -->|маппинг в| DOM
    EP -->|возвращает| CON
```

### Структура проекта

```
Api/
├── Endpoints/
│   ├── IEndpoint.cs                   # Интерфейс для регистрации эндпоинта
│   ├── GetWagonsEndpoint.cs           # GET /api/wagons
│   ├── GetWagonEndpoint.cs            # GET /api/wagons/{inventoryNumber}
│   ├── UpdateWagonEndpoint.cs         # PUT /api/wagons/{inventoryNumber}
│   ├── DeleteWagonEndpoint.cs         # DELETE /api/wagons/{inventoryNumber}
│   ├── RemoveFromTrainEndpoint.cs     # POST /api/wagons/{inventoryNumber}/remove-from-train
│   ├── CreateWagonEndpoint.cs         # POST /api/wagons
│   ├── GetStationsEndpoint.cs         # GET /api/stations
│   ├── GetStationDetailEndpoint.cs    # GET /api/stations/{stationId}
│   ├── GetTrainEndpoint.cs            # GET /api/trains/{trainId}
│   ├── GetTrainsEndpoint.cs           # GET /api/trains
│   ├── GetUniqueTrainsEndpoint.cs     # GET /api/trains/unique
│   ├── UpdateTrainEndpoint.cs         # PUT /api/trains/{trainId}
│   ├── CreateTrainEndpoint.cs         # POST /api/trains
│   ├── LoginEndpoint.cs               # POST /api/auth/login
│   └── RegisterEndpoint.cs            # POST /api/auth/register
├── Application/
│   ├── IGetWagonsQuery.cs
│   ├── GetWagonsQuery.cs
│   └── GetWagonsQueryRequest.cs
├── Services/
│   └── GrpcWagonGateway.cs
├── Domain/
│   ├── Wagon.cs
│   ├── Train.cs
│   └── StationInfo.cs
└── Contracts/
    └── Endpoints/Responses/
        └── WagonResponse.cs
```

---

## REST API

### Вагоны

| Метод | URL | Описание |
|-------|-----|---------|
| `GET` | `/api/wagons` | Список вагонов с фильтрами |
| `GET` | `/api/wagons/{inventoryNumber}` | Данные одного вагона |
| `POST` | `/api/wagons` | Создать вагон |
| `PUT` | `/api/wagons/{inventoryNumber}` | Обновить вагон |
| `DELETE` | `/api/wagons/{inventoryNumber}` | Удалить вагон |
| `POST` | `/api/wagons/{inventoryNumber}/remove-from-train` | Открепить от поезда |

**Параметры `GET /api/wagons`:**

| Параметр | Тип | Обязателен | Описание |
|---------|-----|-----------|---------|
| `start` | string | Да | Начало периода (`yyyy-MM-ddTHH:mm:ss`) |
| `end` | string | Да | Конец периода |
| `tz` | string | Да | IANA timezone (`Asia/Yekaterinburg`) |
| `stationId` | int | Нет | Фильтр по станции |
| `direction` | int | Нет | `0`=Все, `1`=Отправления, `2`=Прибытия |
| `trainId` | int | Нет | Фильтр по поезду |

### Поезда

| Метод | URL | Описание |
|-------|-----|---------|
| `GET` | `/api/trains` | Список поездов с фильтрами |
| `GET` | `/api/trains/{trainId}` | Поезд с составом |
| `GET` | `/api/trains/unique` | Справочник поездов |
| `POST` | `/api/trains` | Создать поезд |
| `PUT` | `/api/trains/{trainId}` | Обновить поезд |

### Станции

| Метод | URL | Описание |
|-------|-----|---------|
| `GET` | `/api/stations` | Все станции |
| `GET` | `/api/stations/{stationId}` | Детальная статистика станции |

### Аутентификация

| Метод | URL | Описание |
|-------|-----|---------|
| `POST` | `/api/auth/login` | Вход (возвращает JWT) |
| `POST` | `/api/auth/register` | Регистрация |

**Тело запроса `POST /api/auth/login`:**
```json
{
  "username": "ivan",
  "password": "secret123"
}
```

**Ответ:**
```json
{
  "success": true,
  "access_token": "eyJhbGci...",
  "refresh_token": "abc123...",
  "user_id": 1,
  "username": "ivan",
  "role": "Admin"
}
```

---

## gRPC-клиенты

### Настройка в `Program.cs`

```csharp
builder.Services.AddGrpcClient<WagonService.WagonServiceClient>(options =>
{
    options.Address = new Uri(grpc["WagonService"] ?? "http://localhost:5001");
}).ConfigureChannel(channel =>
{
    channel.MaxReceiveMessageSize = 64 * 1024 * 1024;  // 64 MB
    channel.MaxSendMessageSize    = 64 * 1024 * 1024;
});

// Аналогично для TrainService, StationService, AuthService
```

Лимит 64 МБ задан для обработки больших выборок вагонов.

### GrpcWagonGateway

Шлюз транслирует HTTP-параметры в protobuf-запросы:

```csharp
public async Task<IReadOnlyList<Wagon>> GetWagonsAsync(
    DateTime startUtc, DateTime endUtc, string timeZone,
    int? stationId, int direction, int? trainId,
    CancellationToken ct)
{
    var request = new PeriodRequest
    {
        Start     = Timestamp.FromDateTime(startUtc),
        End       = Timestamp.FromDateTime(endUtc),
        TimeZone  = timeZone,
        Direction = direction
    };
    if (stationId.HasValue) request.StationId = stationId.Value;
    if (trainId.HasValue)   request.TrainId   = trainId.Value;

    var response = await _client.GetWagonsAsync(request, cancellationToken: ct);
    return response.Wagons.Select(MapToDomain).ToList();
}
```

---

## Паттерн проектирования

### Minimal API + Interface-based Endpoints

```csharp
public interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}

// Регистрация всех эндпоинтов через рефлексию
var endpointTypes = Assembly.GetExecutingAssembly()
    .GetTypes()
    .Where(t => t.IsAssignableTo(typeof(IEndpoint)) && !t.IsAbstract);

foreach (var type in endpointTypes)
{
    var endpoint = (IEndpoint)Activator.CreateInstance(type)!;
    endpoint.Map(app);
}
```

### Application Layer (CQRS-lite)

```mermaid
graph LR
    EP["GetWagonsEndpoint"] -->|GetWagonsQueryRequest| Q["IGetWagonsQuery"]
    Q -.->|реализация| QI["GetWagonsQuery"]
    QI -->|вызов| GW["IWagonGateway"]
    GW -.->|реализация| GWI["GrpcWagonGateway"]
    GWI -->|gRPC| WS["WagonServiceClient"]
```

---

## Конфигурация

### `appsettings.json`

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "Urls": "http://0.0.0.0:8080",
  "GrpcServices": {
    "WagonService":   "http://localhost:5001",
    "TrainService":   "http://localhost:5002",
    "StationService": "http://localhost:5003",
    "AuthService":    "http://localhost:5004"
  }
}
```

### Переменные окружения (Docker)

| Переменная | Описание |
|-----------|---------|
| `GrpcServices__WagonService` | Адрес WagonService |
| `GrpcServices__TrainService` | Адрес TrainService |
| `GrpcServices__StationService` | Адрес StationService |
| `GrpcServices__AuthService` | Адрес AuthService |
| `ASPNETCORE_ENVIRONMENT` | `Production` / `Development` |

---

## Зависимости

```xml
<PackageReference Include="Grpc.Net.Client" Version="2.62.0" />
<PackageReference Include="Grpc.Net.ClientFactory" Version="2.62.0" />
<PackageReference Include="Grpc.Tools" Version="2.62.0" />
<PackageReference Include="Google.Protobuf" Version="3.27.4" />
<PackageReference Include="Swashbuckle.AspNetCore" Version="6.5.0" />
<PackageReference Include="TimeZoneConverter" Version="6.0.1" />
```

---

## Запуск

### Требования

Работающие экземпляры микросервисов на портах 5001–5004 и PostgreSQL.

### Локально

```bash
cd Api
dotnet run
```

Swagger UI: http://localhost:8080/swagger

### Docker

```bash
docker build -t konstantmk/api:latest -f Api/Dockerfile .
docker run -p 8080:8080 \
  -e GrpcServices__WagonService="http://host.docker.internal:5001" \
  -e GrpcServices__TrainService="http://host.docker.internal:5002" \
  -e GrpcServices__StationService="http://host.docker.internal:5003" \
  -e GrpcServices__AuthService="http://host.docker.internal:5004" \
  konstantmk/api:latest
```
