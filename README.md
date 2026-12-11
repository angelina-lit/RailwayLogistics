# Система управления железнодорожной логистикой

> **Тема дипломной работы:** Управление разработкой высокопроизводительной микросервисной архитектуры для обработки данных железнодорожной логистики на C# с использованием gRPC

## Содержание

- [Обзор системы](#обзор-системы)
- [Архитектура](#архитектура)
- [Технологический стек](#технологический-стек)
- [Структура решения](#структура-решения)
- [Сервисы](#сервисы)
- [База данных](#база-данных)
- [Поток данных](#поток-данных)
- [gRPC-коммуникация](#grpc-коммуникация)
- [Аутентификация и авторизация](#аутентификация-и-авторизация)
- [Развёртывание](#развёртывание)
- [Запуск](#запуск)

---

## Обзор системы

Система предназначена для мониторинга и управления движением грузовых вагонов на железнодорожных станциях. Она обрабатывает события прибытия и отправления вагонов, формирует составы поездов, предоставляет статистику по станциям и реализует ролевую систему доступа.

### Ключевые возможности

- Мониторинг вагонов в реальном времени по периодам, станциям и направлениям
- Управление составами поездов (формирование, редактирование, удаление)
- Статистика по станциям с детализацией по дням 
- JWT-аутентификация с ролями (`Admin`, `User`)
- Поддержка часовых поясов (IANA)
- REST API с документацией Swagger
- Веб-интерфейс на ASP.NET Core MVC

---

## Архитектура

Система построена на принципах **микросервисной архитектуры** с разделением ответственности между независимыми сервисами. Внутренняя коммуникация осуществляется по протоколу **gRPC (HTTP/2)**, внешняя — через **REST HTTP API Gateway**.

```mermaid
graph TB
    subgraph Client["Клиент"]
        B[Браузер]
    end

    subgraph WebTier["Уровень представления"]
        WEB["Web UI\nASP.NET Core MVC\n:5041"]
    end

    subgraph GatewayTier["API Gateway"]
        API["HTTP REST API\nMinimal API + Swagger\n:8080"]
    end

    subgraph ServiceTier["Микросервисы (gRPC)"]
        WS["WagonService\n:5001"]
        TS["TrainService\n:5002"]
        SS["StationService\n:5003"]
        AS["AuthService\n:5004"]
    end

    subgraph DataTier["Уровень данных"]
        PG[("PostgreSQL 16\nscheduler DB\n:5432")]
    end

    B -->|HTTP| WEB
    WEB -->|HTTP REST| API
    API -->|gRPC| WS
    API -->|gRPC| TS
    API -->|gRPC| SS
    API -->|gRPC| AS
    WS -->|Dapper + Npgsql| PG
    TS -->|Dapper + Npgsql| PG
    SS -->|Dapper + Npgsql| PG
    AS -->|Dapper + Npgsql| PG
```

### Принципы архитектуры

| Принцип | Реализация |
|---------|-----------|
| **Single Responsibility** | Каждый микросервис отвечает за одну предметную область |
| **API Gateway** | Единая точка входа для внешних клиентов |
| **Repository Pattern** | Все сервисы работают через изолированные репозитории |
| **Contract-first** | gRPC-контракты определены в `.proto`-файлах до реализации |
| **Stateless** | JWT-токены обеспечивают аутентификацию без хранения состояния |

---

## Технологический стек

| Компонент | Технология | Версия |
|-----------|-----------|--------|
| Платформа | .NET | 9.0 |
| Язык | C# | 13 |
| REST API | ASP.NET Core Minimal API | 9.0 |
| Web UI | ASP.NET Core MVC | 9.0 |
| Межсервисная коммуникация | gRPC | 2.62.0 |
| Сериализация | Protocol Buffers | 3.27.4 |
| ORM | Dapper | 2.1.35 |
| Драйвер БД | Npgsql | 8.0.3 |
| СУБД | PostgreSQL | 16 |
| Аутентификация | JWT (System.IdentityModel.Tokens.Jwt) | 7.5.1 |
| Хеширование паролей | BCrypt.Net-Next | 4.0.3 |
| API-документация | Swashbuckle (Swagger) | 6.5.0 |
| Работа с часовыми поясами | TimeZoneConverter | 6.0.1 |
| Контейнеризация | Docker / Docker Compose | — |

---

## Структура решения

```
RailwayLogistics/
├── Api/                          # HTTP REST API Gateway
│   ├── Endpoints/                # Минимальные API-эндпоинты (16 шт.)
│   ├── Application/              # Запросы и интерфейсы
│   ├── Services/                 # gRPC-клиентские шлюзы
│   ├── Domain/                   # Доменные модели
│   └── Contracts/                # HTTP-контракты ответов
│
├── Web/                          # Веб-интерфейс (MVC)
│   ├── Controllers/              # AccountController, TrainsController, WagonsController, StationsController
│   ├── Models/                   # ViewModel-классы
│   ├── Services/                 # HTTP-клиенты для API
│   ├── Middleware/               # AuthenticationMiddleware
│   └── Views/                    # Razor-шаблоны
│
├── Services/
│   ├── WagonService/             # Управление вагонами (gRPC :5001)
│   │   ├── Grpc/                 # Реализация gRPC-сервиса
│   │   ├── Infrastructure/       # Репозиторий + интерфейс
│   │   └── Models/               # DTO
│   ├── TrainService/             # Управление поездами (gRPC :5002)
│   ├── StationService/           # Управление станциями (gRPC :5003)
│   └── AuthService/              # Аутентификация (gRPC :5004)
│       └── Services/             # JwtTokenService
│
├── Proto/                        # gRPC-контракты
│   ├── WagonService.proto
│   ├── TrainService.proto
│   ├── StationService.proto
│   └── AuthService.proto
│
├── Docker/                       # Docker-конфигурация
│   ├── docker-compose.standalone.yml
│   ├── initdb/
│   │   └── Backup.sql
│   └── push.sh
│
└── RailwayLogistics.sln
```

---

## Сервисы

### Порты и маршруты

| Сервис | Протокол | Порт | Назначение |
|--------|---------|------|-----------|
| Web UI | HTTP | 5041 | Веб-интерфейс для пользователей |
| API Gateway | HTTP REST | 8080 | Внешний REST API + Swagger |
| WagonService | gRPC (HTTP/2) | 5001 | Операции с вагонами |
| TrainService | gRPC (HTTP/2) | 5002 | Операции с поездами |
| StationService | gRPC (HTTP/2) | 5003 | Операции со станциями |
| AuthService | gRPC (HTTP/2) | 5004 | Аутентификация и авторизация |
| PostgreSQL | TCP | 5432 | База данных |

### Краткое описание сервисов

**[WagonService](Services/WagonService/README.md)** — обрабатывает запросы на получение списков вагонов с фильтрацией по периоду, станции, направлению и поезду. Реализует CRUD-операции для вагонов, управляет привязкой вагонов к составам.

**[TrainService](Services/TrainService/README.md)** — управляет данными о поездах: создание, обновление, поиск по номеру/станции/периоду. Возвращает полный состав поезда с позициями вагонов.

**[StationService](Services/StationService/README.md)** — предоставляет справочник станций и детальную статистику (количество отправлений, прибытий, поездов, вагонов) с разбивкой по дням.

**[AuthService](Services/AuthService/README.md)** — реализует регистрацию и вход пользователей. Генерирует JWT access-токены (60 мин) и refresh-токены (7 дней). Хранит пароли в хешированном виде (BCrypt).

**[API Gateway](Api/README.md)** — единая точка REST-доступа. Принимает HTTP-запросы от Web UI, транслирует их в gRPC-вызовы к соответствующим сервисам. Предоставляет Swagger-документацию.

**[Web UI](Web/README.md)** — браузерный интерфейс на ASP.NET Core MVC. Реализует страницы управления вагонами, поездами, станциями и аутентификацию.

---

## База данных

### Схема базы данных

```mermaid
erDiagram
    Epc {
        int Id PK
        varchar Number "Инвентарный номер вагона"
        int Type "0=Считыватель 1=Вагон"
    }

    EpcEvent {
        int Id PK
        int IdEpc FK
        int IdPath FK
        int Type "0=Прибытие 1=Отправление"
        timestamp Time
        int NumberInOrder
    }

    Path {
        int Id PK
        int IdStation FK
    }

    Station {
        int Id PK
        varchar Name "Название станции"
    }

    Train {
        int Id PK
        varchar Number "Номер поезда"
        int StationId FK
        timestamp DepartureTimeUtc
        timestamp ArrivalTimeUtc
        int Status "0=Ожидание 1=Активный 2=Завершён"
    }

    TrainWagon {
        int Id PK
        int TrainId FK
        int EpcId FK
        int PositionInTrain
    }

    Users {
        int Id PK
        varchar Username
        varchar PasswordHash
        varchar Email
        varchar FullName
        varchar Role "Admin User"
        timestamp CreatedAt
        bool IsActive
    }

    RefreshTokens {
        int Id PK
        int UserId FK
        varchar Token
        timestamp ExpiresAt
        bool IsRevoked
    }

    Epc ||--o{ EpcEvent : "имеет события"
    Epc ||--o{ TrainWagon : "входит в состав"
    EpcEvent }o--|| Path : "произошло на пути"
    Path }o--|| Station : "относится к станции"
    Train ||--o{ TrainWagon : "состоит из вагонов"
    Train }o--|| Station : "отправляется со станции"
    Users ||--o{ RefreshTokens : "имеет токены"
```

### Рекомендуемые индексы

```sql
-- Ускорение выборки событий отправления по времени
CREATE INDEX idx_epcevent_departure_time
  ON public."EpcEvent" USING btree ("Time")
  WHERE ("Type" = 1);

-- Ускорение поиска событий прибытия по вагону
CREATE INDEX idx_epcevent_arrival_epc
  ON public."EpcEvent" USING btree ("IdEpc", "Time")
  WHERE ("Type" = 0);
```

---

## Поток данных

### Пример: получение списка вагонов

```mermaid
sequenceDiagram
    actor User as Пользователь
    participant Web as Web UI :5041
    participant API as API Gateway :8080
    participant WS as WagonService :5001
    participant DB as PostgreSQL :5432

    User->>Web: GET /Wagons?start=...&end=...&tz=Asia/Yekaterinburg
    Web->>API: HTTP GET /api/wagons?start=...&end=...&tz=...
    API->>API: Разбор часового пояса (TimeZoneConverter)
    API->>WS: gRPC GetWagons(PeriodRequest)
    WS->>DB: SQL запрос через Dapper
    DB-->>WS: Список WagonDto
    WS-->>API: WagonList (protobuf)
    API-->>Web: JSON массив вагонов
    Web-->>User: HTML-страница с таблицей вагонов
```

### Поток аутентификации

```mermaid
sequenceDiagram
    actor User as Пользователь
    participant Web as Web UI
    participant API as API Gateway
    participant Auth as AuthService
    participant DB as PostgreSQL

    User->>Web: POST /Account/Login
    Web->>API: POST /api/auth/login
    API->>Auth: gRPC Login(LoginRequest)
    Auth->>DB: SELECT * FROM Users WHERE Username = ?
    DB-->>Auth: UserDto
    Auth->>Auth: BCrypt.Verify(password, hash)
    Auth->>Auth: Генерация JWT (60 мин)
    Auth->>Auth: Генерация Refresh Token (7 дней)
    Auth->>DB: INSERT INTO RefreshTokens
    Auth-->>API: LoginResponse
    API-->>Web: JSON с токенами
    Web->>Web: Сохранение в HttpOnly cookies
    Web-->>User: Redirect на главную страницу
```

---

## gRPC-коммуникация

### Структура proto-контрактов

```mermaid
graph LR
    subgraph Proto["Proto/"]
        WP["WagonService.proto"]
        TP["TrainService.proto"]
        SP["StationService.proto"]
        AP["AuthService.proto"]
    end

    subgraph Services["Серверная сторона"]
        WS["WagonService\n:5001"]
        TS["TrainService\n:5002"]
        SS["StationService\n:5003"]
        AS["AuthService\n:5004"]
    end

    subgraph Gateway["API Gateway (клиент)"]
        WC["WagonServiceClient"]
        TC["TrainServiceClient"]
        SC["StationServiceClient"]
        AC["AuthServiceClient"]
    end

    WP -->|кодогенерация| WS
    WP -->|кодогенерация| WC
    TP -->|кодогенерация| TS
    TP -->|кодогенерация| TC
    SP -->|кодогенерация| SS
    SP -->|кодогенерация| SC
    AP -->|кодогенерация| AS
    AP -->|кодогенерация| AC
```

### Преимущества gRPC в данной системе

| Критерий | gRPC | REST/JSON |
|---------|------|----------|
| Сериализация | Protocol Buffers (бинарный) | JSON (текстовый) |
| Размер сообщений | ~5x меньше | Базовый |
| Типобезопасность | Строгая (кодогенерация) | Ручная |
| Протокол | HTTP/2 | HTTP/1.1 |
| Streaming | Поддерживается | Ограниченно |

---

## Аутентификация и авторизация

```mermaid
flowchart TD
    A[Запрос к защищённой странице] --> B{Есть cookie AccessToken?}
    B -->|Нет| C[Redirect на страницу входа]
    B -->|Есть| D[Передать токен в заголовке запроса к API]
    D --> E{Токен валиден?}
    E -->|Нет| C
    E -->|Да| F{Достаточно прав?}
    F -->|Нет| G[403 Forbidden]
    F -->|Да| H[Выполнить запрос и вернуть данные]
```

| Роль | Возможности |
|------|------------|
| `User` | Просмотр вагонов, поездов, станций |
| `Admin` | Все операции: создание, редактирование, удаление |

---

## Развёртывание

### Docker-архитектура

```mermaid
graph TB
    subgraph DockerNetwork["Docker Network: railwaylogistics"]
        PG[("Postgres\npostgres:16-alpine\n:5432")]
        WS["WagonService\nkonstantmk/wagon-service\n:5001"]
        TS["TrainService\nkonstantmk/train-service\n:5002"]
        SS["StationService\nkonstantmk/station-service\n:5003"]
        AS["AuthService\nkonstantmk/auth-service\n:5004"]
        API["Api\nkonstantmk/api\n:8080"]
        WEB["Web\nkonstantmk/web\n:5041"]
    end

    Host["Хост"] -->|":5041"| WEB
    Host -->|":8080"| API
    WEB --> API
    API --> WS
    API --> TS
    API --> SS
    API --> AS
    WS --> PG
    TS --> PG
    SS --> PG
    AS --> PG
```

### Многоэтапная сборка (Multi-stage Docker build)

```dockerfile
# Этап 1: Сборка
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY RailwayLogistics.sln ./
COPY Proto/ ./Proto/
COPY Services/WagonService/ ./Services/WagonService/
RUN dotnet restore
RUN dotnet publish -c Release -o /app/publish

# Этап 2: Минимальный runtime-образ
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish ./
EXPOSE 5001
ENTRYPOINT ["dotnet", "WagonService.dll"]
```

---

## Запуск

### Требования

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) 4.x+

### Быстрый старт

```bash
cd Docker
docker compose -f docker-compose.standalone.yml up -d
```

### Доступ к приложению

| Интерфейс | URL |
|-----------|-----|
| Веб-приложение | http://localhost:5041 |
| Swagger API | http://localhost:8080/swagger |
| PostgreSQL | localhost:5432 |

### Переменные окружения

| Переменная | По умолчанию | Описание |
|-----------|-------------|---------|
| `POSTGRES_PASSWORD` | `postgres` | Пароль PostgreSQL |
| `JWT_SECRET_KEY` | встроенный | Секрет для подписи JWT-токенов |
| `CONNECTIONSTRINGS__PG` | `Host=postgres;...` | Строка подключения к БД |
