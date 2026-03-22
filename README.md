# Station

Два микросервиса под .NET 9 для получения данных о вагонах, покинувших станцию за указанный период.

- **Server** — gRPC сервис на ASP.NET Core. Читает данные из PostgreSQL через Dapper и возвращает времена в UTC и в выбранной пользователем таймзоне.
- **Client** — HTTP фасад на Minimal API. Вызывает gRPC сервер, интерпретирует `start`/`end` в указанной пользователем таймзоне, предоставляет JSON эндпоинт и Swagger UI.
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
| `ConnectionStrings__Pg` | Строка подключения к PostgreSQL для сервера | `Host=localhost;Port=5433;Database=scheduler;Username=postgres;Password=postgres` |
| `SERVER_URL` | URL gRPC сервера для HTTP клиента | `http://localhost:5296` |
`ASPNETCORE_ENVIRONMENT` позволяет переключать конфигурацию (`Development` / `Production`).

## Локальный запуск без Docker

1. Настройте PostgreSQL и убедитесь, что строка подключения корректна (`Server/appsettings.json`).
2. Запустите gRPC сервер:
   ```bash
   dotnet run --project Server/Server.csproj --launch-profile http
   ```
3. В другом терминале запустите HTTP клиент:
   ```bash
   dotnet run --project Client/Client.csproj --launch-profile http
   ```
4. Swagger UI будет доступен по адресу <http://localhost:8080/swagger>. Эндпоинт:
   - `GET /api/wagons?start=2024-03-01T00:00:00&end=2024-03-02T00:00:00&tz=Europe/Moscow`

Параметры `start` и `end` — обязательные, формат ISO-8601 без суффикса `Z`, время трактуется в указанной таймзоне. `tz` принимает IANA-идентификатор временной зоны (например, `Europe/Moscow`). Если `tz` не указан, используется UTC.

Эквивалентный временной промежуток в UTC, по которому выполняется поиск на сервере:
`start` = '2024-02-29 21:00:28.74'
`end` = '2024-03-02 20:56:34.557'

## Запуск через Docker Compose

```bash
docker compose up --build
```

- gRPC сервер доступен на `http://localhost:5296`
- HTTP фасад — на `http://localhost:8080` (Swagger UI по `/swagger`)

Для изменения строки подключения прокиньте переменную окружения `CONNECTIONSTRINGS__PG`.

## Архитектура

- **Server**
  - `Program.cs` — регистрация gRPC, DI и подключения к PostgreSQL.
  - `Application/GetDepartedWagonsUseCase` — валидация периода и бизнес-логика.
  - `Infrastructure/WagonRepository` — выполнение SQL через Dapper (запрос встроен константой).
  - `Grpc/WagonServiceGrpc` — gRPC слой, маппинг DTO в protobuf.

- **Client**
  - Minimal API с JSON эндпоинтом и Swagger.
  - `Services/GrpcWagonClient` — gRPC-клиент с отключённым прокси и поддержкой HTTP/2 по HTTP.
  - Поддержка временных зон: запросы приводятся к UTC на стороне клиента, SQL возвращает дополнительные поля в выбранной таймзоне и они напрямую отдаются в JSON.

Обе службы используют `ILogger` и конфигурацию из `appsettings.*.json` + переменные среды.

## Проверка решения

```bash
dotnet build Station.sln
```

Сборка должна завершиться успешно на .NET 9 SDK без дополнительных настроек.
