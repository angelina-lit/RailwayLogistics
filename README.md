# Station

Три микросервиса под .NET 9 для работы с данными о вагонах, покинувших станцию за указанный период.

- **Server** — gRPC сервис на ASP.NET Core. Читает данные из PostgreSQL через Dapper и возвращает времена в UTC и в выбранной пользователем таймзоне.
- **Client** — HTTP фасад на Minimal API. Вызывает gRPC сервер, интерпретирует `start`/`end` в указанной пользователем таймзоне, предоставляет JSON эндпоинт и Swagger UI.
- **Web** — Web UI микросервис на ASP.NET Core MVC. Предоставляет пользовательский интерфейс для поиска вагонов, взаимодействует с Client через HTTP API.
- **Proto** — общий gRPC контракт (`Proto/WagonService.proto`).

## Требования к окружению

- .NET 9 SDK
- PostgreSQL 15 или 16 с восстановленным бэкапом `scheduler.backup`
- Docker (опционально, для контейнеризации)

### Рекомендуемые индексы БД

> Код не создаёт индексы автоматически, добавьте их вручную:
>
> ```sql
> CREATE INDEX IF NOT EXISTS idx_epcevent_remove_time
>   ON public."EpcEvent" USING btree ("Time")
>   WHERE ("Type" = 1);
>
> CREATE INDEX IF NOT EXISTS idx_epcevent_add_epc_time
>   ON public."EpcEvent" USING btree ("IdEpc", "Time")
>   WHERE ("Type" = 0);
> ```

## Конфигурация

| Переменная | Назначение | По умолчанию |
| --- | --- | --- |
| `ConnectionStrings__Pg` | Строка подключения к PostgreSQL для сервера | `Host=localhost;Port=5432;Database=scheduler;Username=postgres;Password=postgres` |
| `SERVER_URL` | URL gRPC сервера для HTTP клиента | `http://localhost:5296` |
| `API_BASE_URL` | URL HTTP API для Web-сервиса | `http://localhost:8080` |

`ASPNETCORE_ENVIRONMENT` позволяет переключать конфигурацию (`Development` / `Production`).

## Локальный запуск без Docker

1. Настройте PostgreSQL и убедитесь, что строка подключения корректна (`Server/appsettings.json`).
2. Запустите gRPC сервер (терминал 1):
   ```bash
   dotnet run --project Server/Server.csproj --launch-profile http
   ```
3. Запустите HTTP клиент (терминал 2):
   ```bash
   dotnet run --project Client/Client.csproj --launch-profile http
   ```
4. Запустите Web UI (терминал 3):
   ```bash
   dotnet run --project Web/Station.Web.csproj
   ```

### Доступные интерфейсы

- **Web UI**: <http://localhost:5041> - пользовательский интерфейс для поиска вагонов
- **Swagger UI**: <http://localhost:8080/swagger> - документация HTTP API
- **HTTP API**: `GET /api/wagons?start=2024-03-01T00:00:00&end=2024-03-02T00:00:00&tz=Europe/Moscow`

Параметры `start` и `end` — обязательные, формат ISO-8601 без суффикса `Z`, время трактуется в указанной таймзоне. `tz` принимает IANA-идентификатор временной зоны (например, `Europe/Moscow`). Если `tz` не указан, используется UTC.

Эквивалентный временной промежуток в UTC, по которому выполняется поиск на сервере:
`start` = '2024-02-29 21:00:28.74'
`end` = '2024-03-02 20:56:34.557'

## Запуск через Docker Compose

```bash
docker compose up --build
```

Доступные сервисы:
- **Web UI**: `http://localhost:5041` - пользовательский интерфейс
- **HTTP API**: `http://localhost:8080` - Swagger UI по `/swagger`
- **gRPC Server**: `http://localhost:5296`

Для изменения строки подключения прокиньте переменную окружения `CONNECTIONSTRINGS__PG`.

## Архитектура

```
┌─────────────┐      HTTP      ┌─────────────┐      gRPC      ┌─────────────┐
│ Station.Web │ ────────────> │   Client    │ ────────────> │   Server    │
│  (MVC UI)   │               │ (HTTP API)  │               │   (gRPC)    │
│  Port 5041  │               │  Port 8080  │               │  Port 5296  │
└─────────────┘               └─────────────┘               └─────────────┘
                                                                    │
                                                                    ▼
                                                              ┌─────────────┐
                                                              │ PostgreSQL  │
                                                              └─────────────┘
```

### Принципы микросервисной архитектуры

- **Независимость**: Каждый сервис - самостоятельный микросервис со своей точкой входа
- **Разделение ответственности**: UI, API Gateway и бизнес-логика разделены
- **Коммуникация через API**: Взаимодействие только через HTTP/gRPC, без прямых зависимостей
- **Масштабируемость**: Каждый сервис может масштабироваться независимо

### Server (gRPC Backend)

- `Program.cs` — регистрация gRPC, DI и подключения к PostgreSQL
- `Application/GetDepartedWagonsUseCase` — валидация периода и бизнес-логика
- `Infrastructure/WagonRepository` — выполнение SQL через Dapper
- `Grpc/WagonServiceGrpc` — gRPC слой, маппинг DTO в protobuf

### Client (HTTP API Gateway)

- Minimal API с JSON эндпоинтом и Swagger
- `Services/GrpcWagonClient` — gRPC-клиент с поддержкой HTTP/2
- Поддержка временных зон: запросы приводятся к UTC, возвращаются в выбранной таймзоне
- Не содержит бизнес-логики, только маршрутизация к Server

### Web (UI Microservice)

- ASP.NET Core MVC с Razor Views
- `Controllers/WagonsController` — обработка пользовательских запросов
- `Services/WagonApiClient` — HTTP клиент для вызова Client API
- `Models/` — ViewModels для UI (не Domain модели!)
- Не содержит бизнес-логики, только UI-логика и валидация форм

Все службы используют `ILogger` и конфигурацию из `appsettings.*.json` + переменные среды.

## Проверка решения

```bash
dotnet build Station.sln
```

Сборка должна завершиться успешно на .NET 9 SDK без дополнительных настроек.
