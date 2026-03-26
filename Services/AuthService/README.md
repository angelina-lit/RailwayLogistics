# AuthService

Микросервис аутентификации и авторизации. Реализует gRPC-сервер для регистрации пользователей, входа в систему, генерации JWT-токенов и управления сессиями через refresh-токены.

## Содержание

- [Назначение](#назначение)
- [Архитектура сервиса](#архитектура-сервиса)
- [gRPC API](#grpc-api)
- [Безопасность](#безопасность)
- [JWT-токены](#jwt-токены)
- [Модели данных](#модели-данных)
- [База данных](#база-данных)
- [Конфигурация](#конфигурация)
- [Запуск](#запуск)

---

## Назначение

AuthService отвечает за:

- Регистрацию новых пользователей (с хешированием пароля через BCrypt)
- Аутентификацию пользователей по логину и паролю
- Генерацию и выдачу JWT access-токенов (срок действия 60 минут)
- Генерацию refresh-токенов (срок действия 7 дней)
- Обновление access-токена по действующему refresh-токену
- Валидацию токенов для защищённых маршрутов

**Порт:** `5004` (gRPC / HTTP/2)

---

## Архитектура сервиса

```mermaid
graph TD
    subgraph AuthService["AuthService :5004"]
        GS["AuthServiceGrpc\nGrpc/AuthServiceGrpc.cs"]
        JWT["JwtTokenService\nServices/JwtTokenService.cs"]
        IR["IUserRepository\nInfrastructure/IUserRepository.cs"]
        R["UserRepository\nInfrastructure/UserRepository.cs"]
        UD["UserDto\nModels/UserDto.cs"]
        RTD["RefreshTokenDto\nModels/RefreshTokenDto.cs"]
    end

    subgraph External["Внешние зависимости"]
        PG[("PostgreSQL\nUsers + RefreshTokens")]
        API["API Gateway\n(gRPC-клиент)"]
    end

    API -->|gRPC Login / Register| GS
    GS -->|генерация токена| JWT
    GS -->|работа с пользователями| IR
    IR -.->|реализация| R
    R -->|SQL через Dapper| PG
    JWT -->|HMAC-SHA256| GS
```

### Компоненты

| Файл | Описание |
|------|---------|
| `Grpc/AuthServiceGrpc.cs` | Реализация gRPC-сервиса |
| `Services/JwtTokenService.cs` | Генерация и валидация JWT |
| `Infrastructure/IUserRepository.cs` | Интерфейс репозитория пользователей |
| `Infrastructure/UserRepository.cs` | Работа с таблицами Users и RefreshTokens |
| `Models/UserDto.cs` | DTO пользователя |
| `Models/RefreshTokenDto.cs` | DTO refresh-токена |
| `Program.cs` | Настройка DI, Kestrel, gRPC |

---

## gRPC API

### Контракт (`Proto/AuthService.proto`)

```protobuf
service AuthService {
  rpc Login(LoginRequest)           returns (LoginResponse);
  rpc Register(RegisterRequest)     returns (RegisterResponse);
  rpc ValidateToken(ValidateTokenRequest)   returns (ValidateTokenResponse);
  rpc RefreshToken(RefreshTokenRequest)     returns (RefreshTokenResponse);
}
```

### Методы

#### `Login` — вход в систему

**Запрос:**

```protobuf
message LoginRequest {
  string username = 1;
  string password = 2;
}
```

**Ответ:**

```protobuf
message LoginResponse {
  bool success         = 1;
  string message       = 2;
  string access_token  = 3;   // JWT, срок действия 60 мин
  string refresh_token = 4;   // 7 дней
  int32 user_id        = 5;
  string username      = 6;
  string role          = 7;   // "Admin" | "User"
}
```

#### `Register` — регистрация нового пользователя

```protobuf
message RegisterRequest {
  string username  = 1;
  string password  = 2;
  string email     = 3;
  string full_name = 4;
}

message RegisterResponse {
  bool success   = 1;
  string message = 2;
  int32 user_id  = 3;
}
```

#### `ValidateToken` — проверка токена

```protobuf
message ValidateTokenRequest {
  string access_token = 1;
}

message ValidateTokenResponse {
  bool is_valid   = 1;
  int32 user_id   = 2;
  string username = 3;
  string role     = 4;
}
```

#### `RefreshToken` — обновление access-токена

```protobuf
message RefreshTokenRequest {
  string refresh_token = 1;
}

message RefreshTokenResponse {
  bool success         = 1;
  string message       = 2;
  string access_token  = 3;
  string refresh_token = 4;   // Новый refresh-токен (ротация)
}
```

---

## Безопасность

### Хеширование паролей (BCrypt)

Пароли никогда не хранятся в открытом виде. При регистрации применяется адаптивная хеш-функция BCrypt:

```csharp
// Регистрация — хеширование
string passwordHash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);

// Вход — проверка
bool isValid = BCrypt.Net.BCrypt.Verify(plainPassword, storedHash);
```

**Свойства BCrypt:**
- Адаптивный work factor (стойкость увеличивается с ростом вычислительной мощности)
- Встроенная соль (salt) в каждый хеш
- Одинаковые пароли дают разные хеши

### Защита от атак

| Угроза | Защита |
|--------|--------|
| Перебор паролей | BCrypt с work factor 12 (~300 мс на хеш) |
| Кража токена | Короткий TTL access-токена (60 мин) |
| Replay-атака | Ротация refresh-токенов при каждом обновлении |
| Подделка токена | HMAC-SHA256 подпись с секретным ключом |

---

## JWT-токены

### Структура токена

```
Header.Payload.Signature
```

**Header:**
```json
{
  "alg": "HS256",
  "typ": "JWT"
}
```

**Payload (claims):**
```json
{
  "sub": "42",
  "username": "ivan",
  "role": "Admin",
  "iss": "RailwayLogistics",
  "aud": "RailwayLogisticsUsers",
  "exp": 1700000000,
  "iat": 1699996400
}
```

**Signature:** `HMAC-SHA256(base64(header) + "." + base64(payload), secretKey)`

### Жизненный цикл токена

```mermaid
sequenceDiagram
    actor User as Пользователь
    participant Web as Web UI
    participant Auth as AuthService
    participant DB as PostgreSQL

    User->>Web: Вход (логин + пароль)
    Web->>Auth: gRPC Login(LoginRequest)
    Auth->>DB: Получить пользователя по username
    Auth->>Auth: BCrypt.Verify(password, hash)
    Auth->>Auth: Создать JWT (60 мин)
    Auth->>Auth: Создать Refresh Token (случайный, 256 бит)
    Auth->>DB: Сохранить Refresh Token
    Auth-->>Web: access_token + refresh_token

    Note over Web: Хранит токены в HttpOnly cookies

    User->>Web: Запрос данных (access_token в заголовке)
    Web->>Auth: gRPC ValidateToken(access_token)
    Auth-->>Web: is_valid=true, user_id, role

    Note over User,Web: Через 60 минут access_token истекает

    Web->>Auth: gRPC RefreshToken(refresh_token)
    Auth->>DB: Проверить refresh_token (не истёк, не отозван)
    Auth->>Auth: Создать новый JWT
    Auth->>Auth: Ротация refresh_token
    Auth->>DB: Обновить refresh_token
    Auth-->>Web: Новый access_token + refresh_token
```

---

## Модели данных

### UserDto

```csharp
public sealed record UserDto(
    int Id,
    string Username,
    string PasswordHash,
    string Email,
    string FullName,
    string Role,      // "Admin" | "User"
    DateTime CreatedAt,
    bool IsActive);
```

### RefreshTokenDto

```csharp
public sealed record RefreshTokenDto(
    int Id,
    int UserId,
    string Token,
    DateTime ExpiresAt,
    DateTime CreatedAt,
    bool IsRevoked);
```

---

## База данных

### Таблицы

```sql
CREATE TABLE "Users" (
  "Id"           SERIAL PRIMARY KEY,
  "Username"     VARCHAR(50)  UNIQUE NOT NULL,
  "PasswordHash" VARCHAR(255) NOT NULL,
  "Email"        VARCHAR(100) NOT NULL,
  "FullName"     VARCHAR(100) NOT NULL,
  "Role"         VARCHAR(20)  DEFAULT 'User',  -- "Admin" | "User"
  "CreatedAt"    TIMESTAMP    DEFAULT NOW(),
  "IsActive"     BOOLEAN      DEFAULT true
);

CREATE TABLE "RefreshTokens" (
  "Id"        SERIAL PRIMARY KEY,
  "UserId"    INTEGER      NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
  "Token"     VARCHAR(255) UNIQUE NOT NULL,
  "ExpiresAt" TIMESTAMP    NOT NULL,
  "CreatedAt" TIMESTAMP    DEFAULT NOW(),
  "IsRevoked" BOOLEAN      DEFAULT false
);

-- Индексы для производительности
CREATE INDEX "idx_users_username"          ON "Users"("Username");
CREATE INDEX "idx_refresh_tokens_token"    ON "RefreshTokens"("Token");
CREATE INDEX "idx_refresh_tokens_user_id"  ON "RefreshTokens"("UserId");
```

### ER-диаграмма

```mermaid
erDiagram
    Users {
        int Id PK
        varchar Username "UNIQUE NOT NULL"
        varchar PasswordHash "BCrypt hash"
        varchar Email
        varchar FullName
        varchar Role "Admin или User"
        timestamp CreatedAt
        bool IsActive
    }
    RefreshTokens {
        int Id PK
        int UserId FK
        varchar Token "256-битный случайный"
        timestamp ExpiresAt "CreatedAt + 7 дней"
        timestamp CreatedAt
        bool IsRevoked
    }

    Users ||--o{ RefreshTokens : "владеет"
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
  "JwtSettings": {
    "SecretKey": "YourSuperSecretKeyForJWTTokenGeneration2024!",
    "Issuer": "RailwayLogistics",
    "Audience": "RailwayLogisticsUsers",
    "AccessTokenExpirationMinutes": 60,
    "RefreshTokenExpirationDays": 7
  },
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://0.0.0.0:5004",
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
| `JwtSettings__SecretKey` | Секретный ключ для подписи JWT |
| `ASPNETCORE_ENVIRONMENT` | `Production` / `Development` |

> **Важно:** В производственной среде `JwtSettings__SecretKey` следует передавать через переменную окружения `JWT_SECRET_KEY`, а не хранить в конфигурационных файлах.

---

## Зависимости

```xml
<PackageReference Include="Grpc.AspNetCore" Version="2.62.0" />
<PackageReference Include="Grpc.Tools" Version="2.62.0" />
<PackageReference Include="Google.Protobuf" Version="3.27.4" />
<PackageReference Include="Dapper" Version="2.1.35" />
<PackageReference Include="Npgsql" Version="8.0.3" />
<PackageReference Include="BCrypt.Net-Next" Version="4.0.3" />
<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="7.5.1" />
<PackageReference Include="Microsoft.IdentityModel.Tokens" Version="7.5.1" />
```

---

## Запуск

### Локально

```bash
cd Services/AuthService
dotnet run
```

### Docker

```bash
docker build -t konstantmk/auth-service:latest \
  -f Services/AuthService/Dockerfile .
docker run -p 5004:5004 \
  -e ConnectionStrings__DefaultConnection="Host=host.docker.internal;..." \
  -e JwtSettings__SecretKey="your-secret-key" \
  konstantmk/auth-service:latest
```
