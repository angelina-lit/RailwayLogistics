# RailwayLogistics

Микросервисная система под .NET 9 для управления железнодорожной логистикой.

- **Api** — HTTP API Gateway на Minimal API. Предоставляет REST API и Swagger UI, взаимодействует с gRPC микросервисами.
- **Web** — Web UI на ASP.NET Core MVC. Предоставляет пользовательский интерфейс, взаимодействует с Api через HTTP.
- **Services** — gRPC микросервисы:
  - **WagonService** — управление вагонами
  - **TrainService** — управление поездами
  - **StationService** — управление станциями
  - **AuthService** — аутентификация и авторизация
- **Proto** — общие gRPC контракты (`.proto` файлы).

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
| `ConnectionStrings__DefaultConnection` | Строка подключения к PostgreSQL для gRPC сервисов | `Host=localhost;Port=5432;Database=scheduler;Username=postgres;Password=postgres` |
| `API_BASE_URL` | URL HTTP API для Web-сервиса | `http://localhost:8080` |
| `JwtSettings__SecretKey` | Секретный ключ для JWT токенов | `YourSuperSecretKeyForJWTTokenGeneration2024!` |

`ASPNETCORE_ENVIRONMENT` позволяет переключать конфигурацию (`Development` / `Production`).

## Локальный запуск без Docker

1. Настройте PostgreSQL и убедитесь, что строка подключения корректна в `appsettings.json` каждого сервиса.
2. Запустите gRPC микросервисы (терминалы 1-4):
   ```bash
   dotnet run --project Services/WagonService/WagonService.csproj
   dotnet run --project Services/TrainService/TrainService.csproj
   dotnet run --project Services/StationService/StationService.csproj
   dotnet run --project Services/AuthService/AuthService.csproj
   ```
3. Запустите HTTP API Gateway (терминал 5):
   ```bash
   dotnet run --project Api/Api.csproj
   ```
4. Запустите Web UI (терминал 6):
   ```bash
   dotnet run --project Web/RailwayLogistics.Web.csproj
   ```

### Доступные интерфейсы

- **Web UI**: <http://localhost:5041> - пользовательский интерфейс
- **Swagger UI**: <http://localhost:8080/swagger> - документация HTTP API
- **HTTP API**: <http://localhost:8080>
- **gRPC Services**:
  - WagonService: <http://localhost:5001>
  - TrainService: <http://localhost:5002>
  - StationService: <http://localhost:5003>
  - AuthService: <http://localhost:5004>

## Запуск через Docker Compose

```bash
docker compose up --build
```

Доступные сервисы:
- **Web UI**: `http://localhost:5041` - пользовательский интерфейс
- **HTTP API**: `http://localhost:8080` - Swagger UI по `/swagger`
- **gRPC Services**: порты 5001-5004

Для изменения строки подключения прокиньте переменную окружения `CONNECTIONSTRINGS__PG`.

## Архитектура

```
┌──────────────┐      HTTP      ┌──────────────┐      gRPC      ┌──────────────────┐
│     Web      │ ────────────> │     Api      │ ────────────> │  WagonService    │
│   (MVC UI)   │               │ (API Gateway)│               │   (Port 5001)    │
│  Port 5041   │               │  Port 8080   │               └──────────────────┘
└──────────────┘               └──────────────┘                        │
                                      │                                │
                                      │ gRPC                           ▼
                                      ├──────────────> ┌──────────────────┐
                                      │                │  TrainService    │
                                      │                │   (Port 5002)    │
                                      │                └──────────────────┘
                                      │                        │
                                      │ gRPC                   ▼
                                      ├──────────────> ┌──────────────────┐
                                      │                │ StationService   │
                                      │                │   (Port 5003)    │
                                      │                └──────────────────┘
                                      │                        │
                                      │ gRPC                   ▼
                                      └──────────────> ┌──────────────────┐
                                                       │   AuthService    │
                                                       │   (Port 5004)    │
                                                       └──────────────────┘
                                                                │
                                                                ▼
                                                         ┌──────────────┐
                                                         │  PostgreSQL  │
                                                         └──────────────┘
```

### Принципы микросервисной архитектуры

- **Независимость**: Каждый сервис - самостоятельный микросервис со своей точкой входа
- **Разделение ответственности**: UI, API Gateway и бизнес-логика разделены
- **Коммуникация через API**: Взаимодействие только через HTTP/gRPC, без прямых зависимостей
- **Масштабируемость**: Каждый сервис может масштабироваться независимо

### gRPC Микросервисы (Services/)

#### WagonService, TrainService, StationService
- `Program.cs` — регистрация gRPC, DI и подключения к PostgreSQL
- `Infrastructure/*Repository` — выполнение SQL через Dapper
- `Grpc/*ServiceGrpc` — gRPC слой, маппинг DTO в protobuf
- `Models/*Dto` — модели данных

#### AuthService
- JWT аутентификация и авторизация
- `Services/JwtTokenService` — генерация JWT токенов
- `Infrastructure/UserRepository` — работа с пользователями
- Использует BCrypt для хеширования паролей

### Api (HTTP API Gateway)

- Minimal API с эндпоинтами и Swagger
- `Endpoints/` — определение REST эндпоинтов
- `Services/GrpcWagonGateway` — gRPC-клиент для взаимодействия с микросервисами
- `Application/` — бизнес-логика и запросы
- Не содержит прямого доступа к БД, только маршрутизация к gRPC сервисам

### Web (UI Microservice)

- ASP.NET Core MVC с Razor Views
- `Controllers/` — обработка пользовательских запросов
- `Services/*ApiClient` — HTTP клиенты для вызова Api
- `Models/` — ViewModels для UI
- `Middleware/AuthenticationMiddleware` — проверка авторизации
- Не содержит бизнес-логики, только UI-логика и валидация форм

Все службы используют `ILogger` и конфигурацию из `appsettings.*.json` + переменные среды.

## Проверка решения

```bash
dotnet build RailwayLogistics.sln
```

Сборка должна завершиться успешно на .NET 9 SDK без дополнительных настроек.
