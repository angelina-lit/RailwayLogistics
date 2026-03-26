# TrainService

Микросервис управления железнодорожными составами. Реализует gRPC-сервер на .NET 9 для создания, поиска и редактирования поездов с полным составом вагонов.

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

TrainService отвечает за:

- Получение детальной информации о поезде с полным составом вагонов
- Поиск поездов по периоду, станции, номеру и статусу
- Получение справочника всех уникальных поездов
- Создание новых поездов и привязку вагонов по позициям
- Обновление расписания и статуса поезда

**Порт:** `5002` (gRPC / HTTP/2)

---

## Архитектура сервиса

```mermaid
graph TD
    subgraph TrainService["TrainService :5002"]
        GS["TrainServiceGrpc\nGrpc/TrainServiceGrpc.cs"]
        IR["ITrainRepository\nInfrastructure/ITrainRepository.cs"]
        R["TrainRepository\nInfrastructure/TrainRepository.cs"]
        DTO["TrainDto\nModels/TrainDto.cs"]
    end

    subgraph External["Внешние зависимости"]
        PG[("PostgreSQL\nscheduler DB")]
        API["API Gateway\n(gRPC-клиент)"]
    end

    API -->|gRPC запрос| GS
    GS -->|вызов через интерфейс| IR
    IR -.->|реализация| R
    R -->|SQL через Dapper| PG
    R -->|возвращает| DTO
    GS -->|маппинг DTO в protobuf| API
```

### Компоненты

| Файл | Описание |
|------|---------|
| `Grpc/TrainServiceGrpc.cs` | Реализация gRPC-сервиса |
| `Infrastructure/ITrainRepository.cs` | Интерфейс репозитория |
| `Infrastructure/TrainRepository.cs` | Доступ к данным через Dapper + Npgsql |
| `Models/TrainDto.cs` | Внутренний DTO |
| `Program.cs` | Настройка DI, Kestrel, gRPC |

---

## gRPC API

### Контракт (`Proto/TrainService.proto`)

```protobuf
service TrainService {
  rpc GetTrain(TrainRequest)               returns (TrainDetail);
  rpc GetTrains(TrainsRequest)             returns (TrainsResponse);
  rpc GetUniqueTrains(Empty)               returns (UniqueTrainsResponse);
  rpc UpdateTrain(UpdateTrainRequest)      returns (UpdateTrainResponse);
  rpc CreateTrain(CreateTrainRequest)      returns (CreateTrainResponse);
}
```

### Методы

#### `GetTrain` — полная информация о поезде

```protobuf
message TrainRequest {
  int32 id = 1;
}

message TrainDetail {
  int32 id                                     = 1;
  string number                                = 2;
  string station_name                          = 3;
  google.protobuf.Timestamp departure_time_utc = 4;
  google.protobuf.Timestamp arrival_time_utc   = 5;
  int32 status                                 = 6;  // 1=Активный, 2=Завершён
  int32 wagon_count                            = 7;
  repeated TrainWagonItem wagons               = 8;
}

message TrainWagonItem {
  int32 position_in_train  = 1;
  string inventory_number  = 2;
}
```

#### `GetTrains` — поиск поездов с фильтрами

```protobuf
message TrainsRequest {
  google.protobuf.Timestamp start   = 1;  // Начало периода
  google.protobuf.Timestamp end     = 2;  // Конец периода
  string time_zone                  = 3;  // IANA timezone
  optional int32 station_id        = 4;  // Фильтр по станции
  optional string train_number     = 5;  // Фильтр по номеру
  int32 status                      = 6;  // 0=Все, 1=Активные, 2=Завершённые
}

message TrainsResponse {
  repeated TrainDetail trains = 1;
}
```

#### `GetUniqueTrains` — справочник поездов

```protobuf
message UniqueTrainsResponse {
  repeated UniqueTrainItem trains = 1;
}

message UniqueTrainItem {
  int32 id      = 1;
  string number = 2;
}
```

#### `CreateTrain` — создание поезда

```protobuf
message CreateTrainRequest {
  string number                                = 1;
  int32 station_id                             = 2;
  google.protobuf.Timestamp departure_time_utc = 3;
  google.protobuf.Timestamp arrival_time_utc   = 4;
  repeated CreateTrainWagonItem wagons         = 5;
}

message CreateTrainWagonItem {
  string inventory_number = 1;
  int32 position          = 2;
}

message CreateTrainResponse {
  bool success   = 1;
  string message = 2;
  int32 train_id = 3;
}
```

#### `UpdateTrain` — обновление поезда

```protobuf
message UpdateTrainRequest {
  int32 id                                     = 1;
  string number                                = 2;
  int32 station_id                             = 3;
  google.protobuf.Timestamp departure_time_utc = 4;
  google.protobuf.Timestamp arrival_time_utc   = 5;
  int32 status                                 = 6;
}

message UpdateTrainResponse {
  bool success   = 1;
  string message = 2;
}
```

---

## Модели данных

### TrainDto

```csharp
public sealed record TrainDto(
    int Id,
    string Number,
    string StationName,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeUtc,
    int Status,
    int WagonCount,
    IReadOnlyList<TrainWagonItemDto> Wagons);

public sealed record TrainWagonItemDto(
    int PositionInTrain,
    string InventoryNumber);
```

### Статусы поезда

| Значение | Название | Описание |
|---------|---------|---------|
| `0` | Pending | Ожидает отправления |
| `1` | Active | В пути |
| `2` | Completed | Завершил маршрут |

---

## Доступ к данным

### Используемые таблицы БД

```mermaid
erDiagram
    Train {
        int Id PK
        varchar Number
        int StationId FK
        timestamp DepartureTimeUtc
        timestamp ArrivalTimeUtc
        int Status
    }
    TrainWagon {
        int Id PK
        int TrainId FK
        int EpcId FK
        int PositionInTrain
    }
    Epc {
        int Id PK
        varchar Number "Инвентарный номер"
    }
    Station {
        int Id PK
        varchar Name
    }

    Train ||--o{ TrainWagon : "состоит из"
    TrainWagon }o--|| Epc : "ссылается на"
    Train }o--|| Station : "отправляется с"
```

### Ключевые запросы

**Получение поезда с составом:**

```sql
SELECT t."Id", t."Number", s."Name" AS StationName,
       t."DepartureTimeUtc", t."ArrivalTimeUtc", t."Status",
       tw."PositionInTrain", e."Number" AS InventoryNumber
FROM "Train" t
JOIN "Station" s ON s."Id" = t."StationId"
LEFT JOIN "TrainWagon" tw ON tw."TrainId" = t."Id"
LEFT JOIN "Epc" e ON e."Id" = tw."EpcId"
WHERE t."Id" = @Id
ORDER BY tw."PositionInTrain"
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
        "Url": "http://0.0.0.0:5002",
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
cd Services/TrainService
dotnet run
```

### Docker

```bash
docker build -t konstantmk/train-service:latest \
  -f Services/TrainService/Dockerfile .
docker run -p 5002:5002 \
  -e ConnectionStrings__DefaultConnection="Host=host.docker.internal;..." \
  konstantmk/train-service:latest
```
