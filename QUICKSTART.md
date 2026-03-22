# Быстрый старт

## Запуск всех микросервисов локально

### Предварительные требования

- .NET 9 SDK установлен
- PostgreSQL запущен и доступен (для Server)
- База данных `scheduler` восстановлена из бэкапа

### Шаг 1: Запустите Server (gRPC Backend)

Откройте терминал 1:

```bash
cd D:\Projects\VS\RailwayLogistics
dotnet run --project Server/Server.csproj --launch-profile http
```

Должно появиться:
```
Now listening on: http://localhost:5296
```

### Шаг 2: Запустите Client (HTTP API)

Откройте терминал 2:

```bash
cd D:\Projects\VS\RailwayLogistics
dotnet run --project Client/Client.csproj --launch-profile http
```

Должно появиться:
```
Now listening on: http://localhost:8080
```

### Шаг 3: Запустите Web (UI)

Откройте терминал 3:

```bash
cd D:\Projects\VS\RailwayLogistics
dotnet run --project Web/Station.Web.csproj
```

Должно появиться:
```
Now listening on: http://localhost:5041
```

### Шаг 4: Откройте браузер

Перейдите на: **http://localhost:5041**

## Использование Web UI

1. На главной странице вы увидите форму поиска вагонов
2. Заполните поля:
   - **Start Date**: например, `2024-03-01 00:00`
   - **End Date**: например, `2024-03-02 00:00`
   - **Time Zone**: выберите `Europe/Moscow` или `UTC`
3. Нажмите кнопку **Search**
4. Результаты отобразятся в таблице ниже

## Альтернатива: Использование API напрямую

Если Web UI недоступен, можно использовать Swagger:

1. Откройте: **http://localhost:8080/swagger**
2. Найдите endpoint `GET /api/wagons`
3. Заполните параметры:
   - `start`: `2024-03-01T00:00:00`
   - `end`: `2024-03-02T00:00:00`
   - `tz`: `Europe/Moscow`
4. Нажмите **Execute**

## Troubleshooting

### "Backend service is unavailable" в Web UI

**Причина**: Client API не запущен или недоступен

**Решение**:
1. Проверьте, что Client запущен на порту 8080
2. Откройте http://localhost:8080/swagger - должен открыться Swagger UI
3. Проверьте логи Web-сервиса

### Client API возвращает ошибку 500

**Причина**: Server (gRPC) не запущен или недоступен

**Решение**:
1. Проверьте, что Server запущен на порту 5296
2. Проверьте логи Server на наличие ошибок подключения к PostgreSQL
3. Убедитесь, что PostgreSQL запущен

### Server не запускается

**Причина**: PostgreSQL недоступен

**Решение**:
1. Проверьте, что PostgreSQL запущен
2. Проверьте строку подключения в `Server/appsettings.json`:
   ```json
   "ConnectionStrings": {
     "Pg": "Host=localhost;Port=5432;Database=scheduler;Username=postgres;Password=postgres"
   }
   ```
3. Убедитесь, что база данных `scheduler` существует

## Порты по умолчанию

| Сервис | Порт | URL |
|--------|------|-----|
| Web UI | 5041 | http://localhost:5041 |
| Client API | 8080 | http://localhost:8080 |
| Server gRPC | 5296 | http://localhost:5296 |
| PostgreSQL | 5432 | localhost:5432 |

## Остановка сервисов

В каждом терминале нажмите `Ctrl+C`

## Архитектура взаимодействия

```
Пользователь
    ↓
Web UI (5041) ──HTTP──> Client API (8080) ──gRPC──> Server (5296) ──SQL──> PostgreSQL
```

Каждый сервис - независимый микросервис, который может работать и масштабироваться отдельно.
