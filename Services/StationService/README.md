# StationService

Микросервис управления железнодорожными станциями. Предоставляет справочник станций и агрегированную статистику движения вагонов и поездов через gRPC.

## Содержание

- [Назначение](#назначение)
- [Архитектура сервиса](#архитектура-сервиса)
- [gRPC API](#grpc-api)
- [Модели данных](#модели-данных)
- [Доступ к данным](#доступ-к-данным)
- [Конфигурация](#конфигурация)
- [Запуск](#запуск)

---

## Назначение

StationService отвечает за:

- Предоставление полного справочника станций
- Вычисление детальной статистики по станции: количество отправлений, прибытий, поездов, вагонов
- Агрегацию статистики по дням с указанием конкретных поездов и вагонов

**Порт:** `5003` (gRPC / HTTP/2)

---

## Архитектура сервиса

```mermaid
graph TD
    subgraph StationService["StationService :5003"]
        GS["StationServiceGrpc\nGrpc/StationServiceGrpc.cs"]
        IR["IStationRepository\nInfrastructure/IStationRepository.cs"]
        R["StationRepository\nInfrastructure/StationRepository.cs"]
        DTO["StationDto\nModels/StationDto.cs"]
    end

    subgraph External["Внешние зависимости"]
        PG[("PostgreSQL\nscheduler DB")]
        API["API Gateway\n(gRPC-клиент)"]
    end

    API -->|gRPC запрос| GS
    GS -->|вызов через интерфейс| IR
    IR -.->|реализация| R
    R -->|SQL агрегации через Dapper| PG
    R -->|возвращает| DTO
    GS -->|маппинг DTO в protobuf| API
```

### Компоненты

| Файл | Описание |
|------|---------|
| `Grpc/StationServiceGrpc.cs` | Реализация gRPC-сервиса |
| `Infrastructure/IStationRepository.cs` | Интерфейс репозитория |
| `Infrastructure/StationRepository.cs` | Агрегирующие SQL-запросы через Dapper |
| `Models/StationDto.cs` | Внутренние DTO |
| `Program.cs` | Настройка DI, Kestrel, gRPC |

---

## gRPC API

### Контракт (`Proto/StationService.proto`)

```protobuf
service StationService {
  rpc GetStations(Empty)                        returns (StationList);
  rpc GetStationDetail(StationDetailRequest)    returns (StationDetailResponse);
}
```

### Методы

#### `GetStations` — список всех станций

```protobuf
message StationList {
  repeated Station stations = 1;
}

message Station {
  int32 id    = 1;
  string name = 2;
}
```

#### `GetStationDetail` — детальная статистика по станции

**Запрос:**

```protobuf
message StationDetailRequest {
  int32 id = 1;
}
```

**Ответ:**

```protobuf
message StationDetailResponse {
  int32 id               = 1;
  string name            = 2;
  int32 total_departures = 3;  // Суммарное число отправлений
  int32 total_arrivals   = 4;  // Суммарное число прибытий
  int32 total_trains     = 5;  // Количество поездов
  int32 total_wagons     = 6;  // Количество уникальных вагонов
  repeated DailyStats daily_stats = 7;
}

message DailyStats {
  string date              = 1;  // "yyyy-MM-dd"
  int32 departures         = 2;
  int32 arrivals           = 3;
  repeated int32 train_ids    = 4;
  repeated string wagon_ids   = 5;
}
```

### Пример ответа `GetStationDetail`

```json
{
  "id": 1,
  "name": "Екатеринбург-Сортировочный",
  "total_departures": 142,
  "total_arrivals": 138,
  "total_trains": 24,
  "total_wagons": 310,
  "daily_stats": [
    {
      "date": "2024-01-15",
      "departures": 12,
      "arrivals": 11,
      "train_ids": [3, 7, 12],
      "wagon_ids": ["94012345", "94012346", "94012347"]
    }
  ]
}
```

---

## Модели данных

### StationDto

```csharp
public sealed record StationDto(
    int Id,
    string Name);

public sealed record StationDetailDto(
    int Id,
    string Name,
    int TotalDepartures,
    int TotalArrivals,
    int TotalTrains,
    int TotalWagons,
    IReadOnlyList<DailyStatsDto> DailyStats);

public sealed record DailyStatsDto(
    string Date,
    int Departures,
    int Arrivals,
    IReadOnlyList<int> TrainIds,
    IReadOnlyList<string> WagonIds);
```

---

## Доступ к данным

### Используемые таблицы БД

```mermaid
erDiagram
    Station {
        int Id PK
        varchar Name
    }
    EpcEvent {
        int Id PK
        int IdEpc FK
        int IdPath FK
        int Type "0=прибытие 1=отправление"
        timestamp Time
    }
    Path {
        int Id PK
        int IdStation FK
    }
    Train {
        int Id PK
        int StationId FK
        varchar Number
    }
    TrainWagon {
        int TrainId FK
        int EpcId FK
    }
    Epc {
        int Id PK
        varchar Number
    }

    Station ||--o{ Path : "имеет пути"
    Path ||--o{ EpcEvent : "фиксирует события"
    Station ||--o{ Train : "отправной пункт"
    Train ||--o{ TrainWagon : "состав"
    TrainWagon }o--|| Epc : "вагон"
```

### Логика агрегации статистики

Статистика вычисляется на стороне БД агрегирующими запросами:

```sql
-- Суммарная статистика по станции
SELECT
  COUNT(DISTINCT CASE WHEN ee."Type" = 1 THEN ee."Id" END) AS TotalDepartures,
  COUNT(DISTINCT CASE WHEN ee."Type" = 0 THEN ee."Id" END) AS TotalArrivals,
  COUNT(DISTINCT t."Id")  AS TotalTrains,
  COUNT(DISTINCT tw."EpcId") AS TotalWagons
FROM "Station" s
LEFT JOIN "Path" p ON p."IdStation" = s."Id"
LEFT JOIN "EpcEvent" ee ON ee."IdPath" = p."Id"
LEFT JOIN "Train" t ON t."StationId" = s."Id"
LEFT JOIN "TrainWagon" tw ON tw."TrainId" = t."Id"
WHERE s."Id" = @StationId;

-- Ежедневная разбивка
SELECT
  DATE(ee."Time") AS Date,
  COUNT(CASE WHEN ee."Type" = 1 THEN 1 END) AS Departures,
  COUNT(CASE WHEN ee."Type" = 0 THEN 1 END) AS Arrivals
FROM "EpcEvent" ee
JOIN "Path" p ON p."Id" = ee."IdPath"
WHERE p."IdStation" = @StationId
GROUP BY DATE(ee."Time")
ORDER BY Date DESC;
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
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=scheduler;Username=postgres;Password=postgres"
  },
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://0.0.0.0:5003",
        "Protocols": "Http2"
      }
    }
  }
}
```

### Переменные окружения (Docker)

| Переменная | Описание |
|-----------|---------|
| `ConnectionStrings__DefaultConnection` | Строка подключения к PostgreSQL |
| `ASPNETCORE_ENVIRONMENT` | `Production` / `Development` |

---

## Зависимости

```xml
<PackageReference Include="Grpc.AspNetCore" Version="2.62.0" />
<PackageReference Include="Grpc.Tools" Version="2.62.0" />
<PackageReference Include="Google.Protobuf" Version="3.27.4" />
<PackageReference Include="Dapper" Version="2.1.35" />
<PackageReference Include="Npgsql" Version="8.0.3" />
```

---

## Запуск

### Локально

```bash
cd Services/StationService
dotnet run
```

### Docker

```bash
docker build -t konstantmk/station-service:latest \
  -f Services/StationService/Dockerfile .
docker run -p 5003:5003 \
  -e ConnectionStrings__DefaultConnection="Host=host.docker.internal;..." \
  konstantmk/station-service:latest
```
