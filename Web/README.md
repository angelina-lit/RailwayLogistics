# Web UI

Веб-интерфейс системы управления железнодорожной логистикой. Реализован на ASP.NET Core MVC (.NET 9) и предоставляет браузерный доступ ко всем функциям системы.

## Содержание

- [Назначение](#назначение)
- [Архитектура](#архитектура)
- [Страницы и маршруты](#страницы-и-маршруты)
- [Аутентификация](#аутентификация)
- [HTTP-клиенты](#http-клиенты)
- [Конфигурация](#конфигурация)
- [Запуск](#запуск)

---

## Назначение

Web UI отвечает за:

- Отображение списков и карточек вагонов, поездов, станций
- Формы создания и редактирования данных
- Аутентификацию пользователей (вход / регистрация)
- Управление сессиями через HttpOnly cookies с JWT-токенами
- Перенаправление неавторизованных запросов на страницу входа

**Порт:** `5041`

---

## Архитектура

```mermaid
graph TD
    subgraph WebApp["Web UI :5041"]
        MW["AuthenticationMiddleware"]
        AC["AccountController"]
        TC["TrainsController"]
        WC["WagonsController"]
        SC["StationsController"]
        HC["HomeController"]
        WS["WagonApiClient"]
        TS["TrainApiClient"]
        AS["AuthApiClient"]
        V["Views (Razor)"]
    end

    subgraph API["API Gateway :8080"]
        REST["REST Endpoints"]
    end

    Browser["Браузер"] -->|HTTP запрос| MW
    MW -->|Проверка cookie AccessToken| AC & TC & WC & SC & HC
    TC -->|HTTP| TS
    WC -->|HTTP| WS
    SC -->|HTTP| WS
    AC -->|HTTP| AS
    TS & WS & AS -->|HTTP REST| REST
    TC & WC & SC & AC & HC -->|Razor| V
    V -->|HTML| Browser
```

### MVC-структура

```mermaid
graph LR
    subgraph Controllers["Контроллеры"]
        ACC["AccountController\nLogin / Register / Logout"]
        TC["TrainsController\nIndex / Details / Create / Edit"]
        WC["WagonsController\nIndex / Details / Create / Edit"]
        SC["StationsController\nIndex / Details"]
        HC["HomeController\nIndex"]
    end

    subgraph Models["Модели (ViewModels)"]
        LVM["LoginViewModel"]
        RVM["RegisterViewModel"]
        TSM["TrainSearchViewModel"]
        WSM["WagonSearchViewModel"]
        WLM["WagonListViewModel"]
        EM["ErrorViewModel"]
    end

    subgraph Views["Представления"]
        AV["Account/\nLogin, Register"]
        TV["Trains/\nIndex, Details, Create"]
        WV["Wagons/\nIndex, Details, Edit, Create"]
        SV["Stations/\nIndex, Details"]
        LA["Shared/_Layout.cshtml"]
    end

    ACC --> LVM & RVM --> AV
    TC --> TSM --> TV
    WC --> WSM & WLM --> WV
    SC --> SV
    LA -.->|обёртка| AV & TV & WV & SV
```

---

## Страницы и маршруты

| Маршрут | Контроллер | Действие | Описание |
|---------|-----------|---------|---------|
| `/` | Trains | Index | Главная — список поездов |
| `/Trains` | Trains | Index | Список поездов с фильтрами |
| `/Trains/{id}` | Trains | Details | Детали поезда с составом |
| `/Trains/Create` | Trains | Create | Форма создания поезда |
| `/Wagons` | Wagons | Index | Список вагонов с фильтрами |
| `/Wagons/{number}` | Wagons | Details | Карточка вагона |
| `/Wagons/{number}/Edit` | Wagons | Edit | Редактирование вагона |
| `/Wagons/Create` | Wagons | Create | Форма создания вагона |
| `/Stations` | Stations | Index | Список станций |
| `/Stations/{id}` | Stations | Details | Статистика станции |
| `/Account/Login` | Account | Login | Страница входа |
| `/Account/Register` | Account | Register | Страница регистрации |
| `/Account/Logout` | Account | Logout | Выход из системы |

---

## Аутентификация

### Middleware

Кастомный `AuthenticationMiddleware` проверяет наличие JWT-токена в cookies перед каждым запросом:

```csharp
private static readonly string[] AllowedPaths =
{
    "/account/login",
    "/account/register",
    "/css/",
    "/js/",
    "/lib/",
    "/favicon.ico"
};

public async Task InvokeAsync(HttpContext context)
{
    var path = context.Request.Path.Value?.ToLower() ?? "";

    // Открытые маршруты пропускаем без проверки
    if (IsAllowedPath(path))
    {
        await _next(context);
        return;
    }

    // Для остальных — проверяем cookie
    if (!context.Request.Cookies.ContainsKey("AccessToken"))
    {
        var returnUrl = Uri.EscapeDataString(context.Request.Path + context.Request.QueryString);
        context.Response.Redirect($"/Account/Login?returnUrl={returnUrl}");
        return;
    }

    await _next(context);
}
```

### Хранение токенов

После успешного входа токены сохраняются в cookies:

```csharp
// AccessToken — HttpOnly, защита от XSS
context.Response.Cookies.Append("AccessToken", accessToken, new CookieOptions
{
    HttpOnly = true,
    Secure   = false,    // true в production с HTTPS
    SameSite = SameSiteMode.Strict,
    Expires  = DateTimeOffset.UtcNow.AddDays(7)
});

// Username — доступен из JavaScript для UI
context.Response.Cookies.Append("Username", username, new CookieOptions
{
    HttpOnly = false,
    Expires  = DateTimeOffset.UtcNow.AddDays(7)
});
```

### Поток аутентификации

```mermaid
sequenceDiagram
    actor User as Пользователь
    participant Web as Web UI
    participant MW as Middleware
    participant AC as AccountController
    participant API as API Gateway

    User->>Web: GET /Trains (без cookie)
    Web->>MW: Проверка cookies
    MW->>MW: AccessToken отсутствует
    MW-->>User: Redirect /Account/Login?returnUrl=/Trains

    User->>Web: POST /Account/Login
    Web->>AC: Login(LoginViewModel)
    AC->>API: POST /api/auth/login
    API-->>AC: access_token, refresh_token, role
    AC->>AC: Установить cookies
    AC-->>User: Redirect /Trains

    User->>Web: GET /Trains (с cookie)
    Web->>MW: Проверка cookies
    MW->>MW: AccessToken найден
    MW->>Web: Продолжить обработку
    Web-->>User: HTML-страница поездов
```

---

## HTTP-клиенты

### Паттерн

Каждый домен имеет свой интерфейс и реализацию HTTP-клиента:

```csharp
public interface IWagonApiClient
{
    Task<WagonApiResponse> GetWagonsAsync(
        DateTime start, DateTime end, string timeZone,
        int? stationId, int direction, int? trainId = null,
        CancellationToken ct = default);

    Task<WagonDetailResponse?> GetWagonAsync(string inventoryNumber, CancellationToken ct = default);
    Task<bool> UpdateWagonAsync(string inventoryNumber, UpdateWagonRequest request, CancellationToken ct = default);
    Task<bool> DeleteWagonAsync(string inventoryNumber, CancellationToken ct = default);
    Task<bool> CreateWagonAsync(CreateWagonRequest request, CancellationToken ct = default);
    Task<bool> RemoveFromTrainAsync(string inventoryNumber, CancellationToken ct = default);
}
```

### Регистрация в `Program.cs`

```csharp
var apiBaseUrl = builder.Configuration["ApiClient:BaseUrl"] ?? "http://localhost:8080";

builder.Services
    .AddHttpClient<IWagonApiClient, WagonApiClient>(c => c.BaseAddress = new Uri(apiBaseUrl));
builder.Services
    .AddHttpClient<ITrainApiClient, TrainApiClient>(c => c.BaseAddress = new Uri(apiBaseUrl));
builder.Services
    .AddHttpClient<IAuthApiClient, AuthApiClient>(c => c.BaseAddress = new Uri(apiBaseUrl));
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
  "ApiClient": {
    "BaseUrl": "http://localhost:8080",
    "TimeoutSeconds": 30
  }
}
```

### Переменные окружения (Docker)

| Переменная | Описание |
|-----------|---------|
| `ApiClient__BaseUrl` | URL API Gateway |
| `ASPNETCORE_ENVIRONMENT` | `Production` / `Development` |
| `ASPNETCORE_URLS` | Адрес привязки (`http://0.0.0.0:5041`) |

---

## Зависимости

Все зависимости поставляются из метапакета `Microsoft.AspNetCore.App` (ASP.NET Core MVC, Razor, HttpClient).

---

## Запуск

### Локально

```bash
cd Web
dotnet run
```

Приложение: http://localhost:5041

### Docker

```bash
docker build -t konstantmk/web:latest -f Web/Dockerfile .
docker run -p 5041:5041 \
  -e ApiClient__BaseUrl="http://host.docker.internal:8080" \
  -e ASPNETCORE_URLS="http://0.0.0.0:5041" \
  konstantmk/web:latest
```

### Через Docker Compose (рекомендуется)

```bash
cd Docker
docker compose -f docker-compose.standalone.yml up -d
```

Приложение: http://localhost:5041
