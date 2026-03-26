# WagonService

Микросервис управления железнодорожными вагонами. Реализует gRPC-сервер на .NET 9, обеспечивающий CRUD-операции и поиск вагонов с фильтрацией.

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

WagonService отвечает за:

- Получение списков вагонов с фильтрацией по периоду, станции, направлению и поезду
- Получение информации об отдельном вагоне по инвентарному номеру
- Создание, обновление и удаление вагонов
- Управление привязкой вагонов к поездам (прикрепление / открепление)
- Конвертацию временных меток UTC в локальное время с поддержкой IANA-часовых поясов

**Порт:** `5001` (gRPC / HTTP/2)

---

## Архитектура сервиса

```mermaid
graph TD
    subgraph WagonService["WagonService :5001"]
        GS["WagonServiceGrpc\nGrpc/WagonServiceGrpc.cs"]
        IR["IWagonRepository\nInfrastructure/IWagonRepository.cs"]
        R["WagonRepository\nInfrastructure/WagonRepository.cs"]
        DTO["WagonDto\nModels/WagonDto.cs"]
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
| `Grpc/WagonServiceGrpc.cs` | Реализация gRPC-сервиса, принимает вызовы и делегирует репозиторию |
| `Infrastructure/IWagonRepository.cs` | Интерфейс репозитория |
| `Infrastructure/WagonRepository.cs` | Реализация доступа к данным через Dapper + Npgsql |
| `Models/WagonDto.cs` | Внутренний DTO для передачи данных между слоями |
| `Program.cs` | Настройка DI, Kestrel, gRPC |
| `appsettings.json` | Конфигурация подключения и портов |
| `Dockerfile` | Многоэтапная сборка контейнера |

---

## gRPC API

### Контракт (`Proto/WagonService.proto`)

```protobuf
service WagonService {
  rpc GetWagons(PeriodRequest)          returns (WagonList);
  rpc GetWagon(GetWagonRequest)         returns (Wagon);
  rpc UpdateWagon(UpdateWagonRequest)   returns (WagonResponse);
  rpc DeleteWagon(DeleteWagonRequest)   returns (WagonResponse);
  rpc RemoveFromTrain(RemoveFromTrainRequest) returns (WagonResponse);
  rpc CreateWagon(CreateWagonRequest)   returns (WagonResponse);
}
```

### Методы

#### `GetWagons` — получение списка вагонов

**Запрос:**

```protobuf
message PeriodRequest {
  google.protobuf.Timestamp start         = 1;  // Начало периода (UTC)
  google.protobuf.Timestamp end           = 2;  // Конец периода (UTC)
  string time_zone                        = 3;  // IANA timezone (напр. "Asia/Yekaterinburg")
  optional int32 station_id              = 4;  // Фильтр по станции
  int32 direction                         = 5;  // 0=Все, 1=Отправления, 2=Прибытия
  optional int32 train_id                = 6;  // Фильтр по поезду
}
```

**Ответ:**

```protobuf
message WagonList {
  repeated Wagon wagons = 1;
}
```

#### `GetWagon` — получение одного вагона

```protobuf
message GetWagonRequest {
  string inventory_number = 1;
}
```

#### `UpdateWagon` — обновление данных вагона

```protobuf
message UpdateWagonRequest {
  string inventory_number   = 1;
  optional int32 train_id   = 2;
  int32 position_in_train   = 3;
  optional int32 station_id = 4;
}
```

#### `CreateWagon` — создание вагона

```protobuf
message CreateWagonRequest {
  string inventory_number = 1;
  int32 station_id        = 2;
  optional int32 train_id = 3;
}
```

#### `DeleteWagon` / `RemoveFromTrain`

```protobuf
message DeleteWagonRequest    { string inventory_number = 1; }
message RemoveFromTrainRequest { string inventory_number = 1; }

message WagonResponse {
  bool success   = 1;
  string message = 2;
}
```

### Сообщение `Wagon`

```protobuf
message Wagon {
  string inventory_number                          = 1;
  google.protobuf.Timestamp arrival_time_utc       = 2;
  google.protobuf.Timestamp departure_time_utc     = 3;
  string arrival_time_local                        = 4;  // "dd.MM.yyyy HH:mm"
  string departure_time_local                      = 5;
  string station_name                              = 6;
  string event_type                                = 7;  // "Parked" | "Departed" | "Arrived"
  optional int32 train_id                          = 8;
  string train_number                              = 9;
  int32 position_in_train                          = 10;
  optional int32 manual_station_id                 = 11;
}
```

---

## Модели данных

### WagonDto

```csharp
public sealed record WagonDto(
    string InventoryNumber,
    DateTime ArrivalTimeUtc,
    DateTime DepartureTimeUtc,
    DateTime ArrivalTimeLocal,
    DateTime DepartureTimeLocal,
    string StationName,
    string EventType,         // "Parked" | "Departed" | "Arrived"
    int? TrainId = null,
    string TrainNumber = "",
    int PositionInTrain = 0,
    int? ManualStationId = null);
```

---

## Доступ к данным

### Используемые таблицы БД

```mermaid
erDiagram
    Epc {
        int Id PK
        varchar Number "Инвентарный номер"
        int Type "1 = вагон"
    }
    EpcEvent {
        int Id PK
        int IdEpc FK
        int IdPath FK
        int Type "0=прибытие 1=отправление"
        timestamp Time
        int NumberInOrder
    }
    Path {
        int Id PK
        int IdStation FK
    }
    Station {
        int Id PK
        varchar Name
    }
    Train {
        int Id PK
        varchar Number
        int StationId FK
    }
    TrainWagon {
        int Id PK
        int TrainId FK
        int EpcId FK
        int PositionInTrain
    }

    Epc ||--o{ EpcEvent : ""
    Epc ||--o{ TrainWagon : ""
    EpcEvent }o--|| Path : ""
    Path }o--|| Station : ""
    Train ||--o{ TrainWagon : ""
```

### Логика запроса `GetWagonsAsync`

Репозиторий выполняет три типа SQL-запросов в зависимости от направления:

```
direction = 1 (Отправления)
  → Вагоны с событием Type=1 (отправление) в заданный период
  → JOIN с TrainWagon для получения состава

direction = 2 (Прибытия)
  → Вагоны с событием Type=0 (прибытие) в заданный период

direction = 0 (Все)
  → Объединение обоих запросов + вагоны без событий в периоде
```

Временные метки хранятся в UTC и конвертируются в локальный часовой пояс через `TimeZoneConverter` перед возвратом клиенту.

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
        "Url": "http://0.0.0.0:5001",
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
<PackageReference Include="Grpc.AspNetCore.Server" Version="2.62.0" />
<PackageReference Include="Grpc.Tools" Version="2.62.0" />
<PackageReference Include="Google.Protobuf" Version="3.27.4" />
<PackageReference Include="Dapper" Version="2.1.35" />
<PackageReference Include="Npgsql" Version="8.0.3" />
<PackageReference Include="TimeZoneConverter" Version="6.0.1" />
```

---

## Запуск

### Локально

```bash
cd Services/WagonService
dotnet run
```

Сервис будет доступен по адресу `http://localhost:5001` (только gRPC, не HTTP REST).

### Docker

```bash
docker build -t konstantmk/wagon-service:latest \
  -f Services/WagonService/Dockerfile .
docker run -p 5001:5001 \
  -e ConnectionStrings__DefaultConnection="Host=host.docker.internal;..." \
  konstantmk/wagon-service:latest
```
