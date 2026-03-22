# Station.Web - Web UI Microservice

Web-интерфейс для системы учета вагонов. Независимый микросервис на ASP.NET Core MVC, который взаимодействует с backend через HTTP API.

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
                                                              │  Port 5432  │
                                                              └─────────────┘
```

## Принципы микросервисной архитектуры

- **Независимость**: Web-сервис - самостоятельный микросервис со своей точкой входа
- **Разделение ответственности**: UI-логика отделена от бизнес-логики
- **HTTP-коммуникация**: Взаимодействие только через HTTP API (Client)
- **Нет прямых зависимостей**: Web НЕ ссылается на Domain/Application других сервисов

## Структура проекта

```
Web/
├── Controllers/          # MVC контроллеры
│   └── WagonsController.cs
├── Models/              # ViewModels для UI
│   ├── WagonSearchViewModel.cs
│   └── WagonListViewModel.cs
├── Services/            # HTTP клиенты для backend API
│   ├── IWagonApiClient.cs
│   ├── WagonApiClient.cs
│   └── ApiClientOptions.cs
├── Views/               # Razor Views
│   ├── Wagons/
│   │   └── Index.cshtml
│   └── Shared/
│       └── _Layout.cshtml
├── Program.cs           # Точка входа и DI
└── appsettings.json     # Конфигурация
```

## Требования

- .NET 9 SDK
- Запущенный Client API (порт 8080)
- Для работы Client API требуется Server (gRPC) и PostgreSQL

## Конфигурация

### appsettings.json

```json
{
  "ApiClient": {
    "BaseUrl": "http://localhost:8080",
    "TimeoutSeconds": 30
  }
}
```

### Переменные окружения

- `API_BASE_URL` - URL Client API (по умолчанию: `http://localhost:8080`)
- `ASPNETCORE_ENVIRONMENT` - окружение (Development/Production)

## Локальный запуск

### Вариант 1: Запуск только Web (для разработки UI)

```bash
dotnet run --project Web/Station.Web.csproj
```

Приложение будет доступно на `http://localhost:5041`

**Примечание**: Для полной работы нужен запущенный Client API на порту 8080.

### Вариант 2: Запуск всех микросервисов

Запустите в отдельных терминалах:

```bash
# Терминал 1: Server (gRPC)
dotnet run --project Server/Server.csproj --launch-profile http

# Терминал 2: Client (HTTP API)
dotnet run --project Client/Client.csproj --launch-profile http

# Терминал 3: Web (UI)
dotnet run --project Web/Station.Web.csproj
```

### Вариант 3: Docker Compose (рекомендуется)

```bash
docker compose up --build
```

Сервисы будут доступны:
- Web UI: `http://localhost:5041`
- Client API: `http://localhost:8080` (Swagger: `/swagger`)
- Server gRPC: `http://localhost:5296`

## Пользовательские сценарии

### 1. Поиск вагонов по периоду

1. Откройте `http://localhost:5041`
2. Заполните форму поиска:
   - **Start Date**: начало периода
   - **End Date**: конец периода
   - **Time Zone**: временная зона (UTC, Europe/Moscow и др.)
3. Нажмите "Search"
4. Просмотрите список найденных вагонов с временами отправления и прибытия

### 2. Просмотр результатов

- Таблица показывает EPC вагонов
- Время отправления в UTC и локальной таймзоне
- Время прибытия в UTC и локальной таймзоне (если есть)

## Обработка ошибок

Web-сервис корректно обрабатывает:

- **Недоступность backend**: "Backend service is unavailable"
- **Ошибки API (4xx, 5xx)**: "API error: {StatusCode}"
- **Timeout**: "Request timeout"
- **Некорректный ответ**: "Invalid API response"
- **Валидация формы**: Проверка дат и обязательных полей

## Зависимости

Проект использует только стандартные пакеты ASP.NET Core:
- Microsoft.NET.Sdk.Web
- Встроенный HttpClient для вызова API

**Нет зависимостей** от других проектов solution - полная независимость микросервиса.

## Масштабирование

Для добавления новых функций:

1. **Новый контроллер**: Создайте в `Controllers/`
2. **Новый API клиент**: Добавьте в `Services/`
3. **Новые ViewModels**: Добавьте в `Models/`
4. **Новые Views**: Добавьте в `Views/`

Пример добавления нового API endpoint:

```csharp
// Services/INewApiClient.cs
public interface INewApiClient
{
    Task<ResponseDto> GetDataAsync(CancellationToken ct = default);
}

// Program.cs
builder.Services.AddHttpClient<INewApiClient, NewApiClient>(...);
```

## Production Deployment

### Docker

```dockerfile
FROM mcr.microsoft.com/dotnet/aspnet:9.0
WORKDIR /app
COPY publish/ .
ENTRYPOINT ["dotnet", "Station.Web.dll"]
```

### Переменные окружения для Production

```bash
ASPNETCORE_ENVIRONMENT=Production
API_BASE_URL=http://client-api:8080
ASPNETCORE_URLS=http://+:5041
```

## Troubleshooting

### "Backend service is unavailable"

- Проверьте, что Client API запущен на порту 8080
- Проверьте конфигурацию `ApiClient:BaseUrl` в appsettings.json
- Проверьте логи Web-сервиса для деталей

### "API error: 500"

- Проверьте, что Server (gRPC) запущен и доступен для Client
- Проверьте, что PostgreSQL запущен и доступен для Server
- Проверьте логи Client и Server

### Ошибки валидации формы

- Убедитесь, что заполнены Start Date и End Date
- Убедитесь, что End Date > Start Date
- Проверьте формат дат в браузере

## Логирование

Web-сервис логирует:
- HTTP запросы к API
- Ошибки вызовов API
- Ошибки валидации
- Детали ModelState при ошибках

Уровень логирования настраивается в `appsettings.json`:

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Station.Web": "Debug"
    }
  }
}
```
