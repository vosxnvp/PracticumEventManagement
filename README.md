# PracticumEventManagement

Учебный проект ASP.NET Core Web API для управления мероприятиями и бронированиями.

Проект выполнен в рамках курса «Продвинутая разработка на C# и .NET».

В проекте реализованы CRUD-операции для мероприятий, фильтрация и пагинация, создание и получение бронирований, ограничение количества мест, защита от овербукинга в рамках одного процесса, параллельная фоновая обработка заявок и глобальная обработка ошибок. Приложение разделено на **Domain, Application, Infrastructure и Presentation** по принципам Clean Architecture. Данные хранятся в PostgreSQL через Entity Framework Core; схема управляется миграциями, а работа с PostgreSQL проверяется интеграционными тестами через Testcontainers.

## Технологии

- C#, .NET 10 и ASP.NET Core Web API
- Entity Framework Core 10, провайдер Npgsql для PostgreSQL
- PostgreSQL 16 в Docker Compose
- Fluent API (`IEntityTypeConfiguration<T>`) для схемы таблиц и связей
- Swagger / OpenAPI
- LINQ и асинхронные запросы к базе данных
- `BackgroundService`, `IServiceScopeFactory`, `Task.WhenAll`
- `SemaphoreSlim` для синхронизации бронирований внутри одного процесса
- Clean Architecture, паттерн Repository и внедрение зависимостей (DI)
- Миграции EF Core (`MigrateAsync()`)
- xUnit и EF Core InMemory для юнит-тестов
- Testcontainers.PostgreSql и PostgreSQL для интеграционных тестов

## Структура solution

Solution-файл `PracticumEventManagement.slnx` находится в корне репозитория и включает **шесть проектов**: четыре проекта приложения и два тестовых проекта.

```text
PracticumEventManagement.Domain/             # Сущности, перечисления, доменные исключения
PracticumEventManagement.Application/        # Сервисы, DTO, интерфейсы репозиториев
PracticumEventManagement.Infrastructure/     # EF Core, PostgreSQL, репозитории, миграции
PracticumEventManagement/                    # Presentation: ASP.NET Core Web API
PracticumEventManagement.Tests/              # Модульные тесты, EF Core InMemory
PracticumEventManagement.IntegrationTests/   # Интеграционные тесты, PostgreSQL, Testcontainers
```

## Архитектура Clean Architecture

**Domain** (`PracticumEventManagement.Domain`) не зависит от других проектов решения. Содержит сущности `Event`, `Booking`, перечисление `BookingStatus`, доменные исключения и методы `TryReserveSeats()`, `ReleaseSeats()`, `Confirm()`, `Reject()`.

**Application** (`PracticumEventManagement.Application`) зависит только от Domain. Содержит `EventService`, `BookingService`, `BookingProcessor`, контракты `IEventRepository`, `IBookingRepository`, `IBookingProcessor` и DTO для запросов/ответов (`CreateEventRequest`, `UpdateEventRequest`, `EventResponse`, `BookingInfo`, `PaginatedResult<T>`). Здесь находятся прикладные правила, но нет зависимостей от EF Core или PostgreSQL.

**Infrastructure** (`PracticumEventManagement.Infrastructure`) зависит от Application и Domain. Реализует репозитории на EF Core, `AppDbContext`, конфигурации сущностей, миграции и регистрацию инфраструктурных сервисов.

**Presentation** (`PracticumEventManagement`) — ASP.NET Core Web API. Зависит от Application и Infrastructure: содержит контроллеры, обработчик исключений, фоновый `BookingProcessingService` и точку сборки зависимостей (`Program.cs`). Контроллеры работают через сервисы Application, а в HTTP-ответах используется DTO вместо прямой сериализации графа доменных сущностей.

Направления зависимостей между проектами:

```text
Presentation ------> Application ------> Domain
       |                  ^
       v                  |
Infrastructure -----------+
       |
       +-------------------------------> Domain
```

`Program.cs` вызывает `AddApplicationServices()` и `AddInfrastructureServices(builder.Configuration)`. Прикладные сервисы и репозитории регистрируются как `Scoped`, а фоновый hosted service управляет собственными scope. Вызов миграций БД выполняется на старте приложения.

Сборку и тесты можно запускать из корня репозитория.

## Запуск проекта

Требования: **.NET SDK 10**, **Docker Desktop** с Linux-контейнерами (или Docker Engine и Compose) и свободный порт **5432**.

Клонировать репозиторий и перейти в его корень:

```bash
git clone https://github.com/vosxnvp/PracticumEventManagement.git
cd PracticumEventManagement
```

### Локальный ключ JWT

В ветке `sprint-8` перед первым запуском API выполни из корня проекта в PowerShell

```powershell
.\scripts\Initialize-JwtSecret.ps1
```

Скрипт сохраняет 32 случайных байта в Base64 под именем `Jwt:Secret` в User Secrets веб-проекта. Повторный запуск сохраняет существующий ключ. Профили `http` и `https` загружают User Secrets в окружении Development. Ключ нужен для запуска API. Сборка и модульные тесты не требуют локального секрета.

В секции `Jwt` файла `appsettings.json` заданы издатель, аудитория и срок действия токена в минутах. Поле `Secret` оставь пустым. При запуске приложение проверяет параметры до обращения к базе данных.

User Secrets хранятся вне репозитория в незашифрованном виде и предназначены для разработки. В других окружениях передавай отдельный случайный ключ из хранилища секретов, например через переменную окружения `Jwt__Secret`. Не публикуй значение ключа.

### Запуск PostgreSQL и API

Запустить PostgreSQL из корня репозитория (там расположен `docker-compose.yml`):

```bash
docker compose up -d --wait postgres
docker compose ps
```

Compose запускает PostgreSQL 16 с базой `eventapi`, пользователем `postgres` и портом `5432`. Данные сохраняются в именованном Docker-томе `eventapi_pgdata`.

Строка подключения задаётся в `PracticumEventManagement/appsettings.json`, секция `ConnectionStrings:DefaultConnection`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=eventapi;Username=postgres;Password=postgres"
  }
}
```

Здесь показана только секция подключения — остальные настройки JSON нужно сохранить. Пароль из примера предназначен исключительно для локального учебного окружения; для реальной эксплуатации используйте секреты/переменные окружения и отдельного пользователя БД.

Собрать решение и запустить тесты из корня:

```bash
dotnet build
dotnet test
```

Запустить API:

```bash
dotnet run --project PracticumEventManagement/PracticumEventManagement.csproj
```

В режиме `Development` доступен Swagger UI. Адрес зависит от профиля запуска — проверьте его в выводе `dotnet run`. Например, для запуска через **Windows cmd** на фиксированном HTTP-порту:

```bat
set ASPNETCORE_ENVIRONMENT=Development
dotnet run --project PracticumEventManagement --no-launch-profile --urls http://localhost:5080
```

Swagger UI в таком случае доступен по адресу `http://localhost:5080/swagger`. Для запуска с профилями из `launchSettings.json` URL может отличаться.

**Создание и обновление схемы БД.** При запуске приложение вызывает `Database.MigrateAsync()` через `AppDbContext`: EF Core автоматически применяет ещё не выполненные миграции. Миграция `InitialCreate` создаёт таблицы `events`, `bookings`, внешний ключ и индекс по `event_id`. Применённые миграции отслеживаются в таблице `__EFMigrationsHistory`. При повторном запуске уже применённые миграции не выполняются заново. Подробнее — в разделе [«Миграции EF Core»](#миграции-ef-core).

Для остановки API нажмите `Ctrl+C`. PostgreSQL можно остановить командой:

```bash
docker compose down
```

Команда не удаляет данные из тома. Не используйте `docker compose down -v`, если нужно сохранить записи.

## Модель мероприятия

Доменная сущность `Event` (проект `PracticumEventManagement.Domain`) содержит:

- `Id` (`Guid`) — уникальный идентификатор мероприятия;
- `Title` (`string`) — название;
- `Description` (`string?`) — описание;
- `StartAt` (`DateTime`) — дата и время начала;
- `EndAt` (`DateTime`) — дата и время окончания;
- `TotalSeats` (`int`) — общее количество мест;
- `AvailableSeats` (`int`) — текущее количество свободных мест.

При создании мероприятия `AvailableSeats` автоматически устанавливается равным `TotalSeats`.

Значение `TotalSeats` обязательно и должно быть больше нуля. Для `StartAt` и `EndAt` при создании и обновлении мероприятий рекомендуется передавать UTC-время (суффикс `Z`), поскольку PostgreSQL хранит даты в столбцах `timestamp with time zone`.

Доменная сущность также содержит методы:

- `TryReserveSeats(int count = 1)` — пытается зарезервировать указанное количество мест и возвращает `false`, если свободных мест недостаточно;
- `ReleaseSeats(int count = 1)` — возвращает места в пул доступных.

## API мероприятий

### Получить мероприятия

```http
GET /events
```

Метод возвращает `PaginatedResult<EventResponse>`: элементы `items` содержат поля мероприятия без навигационного свойства `Bookings`.

Метод поддерживает фильтрацию и пагинацию с помощью query-параметров:

- `title` — фильтрация по названию мероприятия. Поиск регистронезависимый, поддерживается частичное совпадение;
- `from` — возвращаются мероприятия, которые начинаются не раньше указанной даты;
- `to` — возвращаются мероприятия, которые заканчиваются не позже указанной даты;
- `page` — номер страницы, значение по умолчанию `1`;
- `pageSize` — количество элементов на странице, значение по умолчанию `10`.

Все переданные фильтры применяются совместно. Даты `from` и `to` передаются в запрос к PostgreSQL в UTC: значения без указания часового пояса трактуются как UTC, значения со смещением преобразуются в UTC.

Пример:

```http
GET /events?title=conference&from=2027-03-01T00:00:00Z&to=2027-03-31T23:59:59Z&page=1&pageSize=5
```

Пример ответа:

```json
{
  "totalCount": 1,
  "items": [
    {
      "id": "9f54215f-9acd-4bd8-9efc-c604d098a8fb",
      "title": "CSharp Conference",
      "description": "Конференция по C# и .NET",
      "startAt": "2027-03-10T10:00:00Z",
      "endAt": "2027-03-10T18:00:00Z",
      "totalSeats": 100,
      "availableSeats": 100
    }
  ],
  "page": 1,
  "count": 1
}
```

### Получить мероприятие по идентификатору

```http
GET /events/{id}
```

При успешном запросе возвращается `200 OK` с объектом `EventResponse` (`id`, `title`, `description`, `startAt`, `endAt`, `totalSeats`, `availableSeats`), без списка связанных бронирований.

Если мероприятие не найдено, возвращается:

```text
404 Not Found
```

### Создать мероприятие

```http
POST /events
```

Пример запроса:

```json
{
  "title": "Встреча команды",
  "description": "Обсуждение проекта",
  "startAt": "2027-03-10T10:00:00Z",
  "endAt": "2027-03-10T11:00:00Z",
  "totalSeats": 10
}
```

При успешном создании возвращается `201 Created`, заголовок `Location` со ссылкой на созданное мероприятие и тело типа `EventResponse`:

```text
201 Created
```

Пример ответа:

```json
{
  "id": "55c619ec-971c-4157-bf05-17d86671417f",
  "title": "Встреча команды",
  "description": "Обсуждение проекта",
  "startAt": "2027-03-10T10:00:00Z",
  "endAt": "2027-03-10T11:00:00Z",
  "totalSeats": 10,
  "availableSeats": 10
}
```

### Обновить мероприятие

```http
PUT /events/{id}
```

Пример запроса:

```json
{
  "title": "Обновлённая встреча",
  "description": "Обновлённое описание",
  "startAt": "2027-03-10T12:00:00Z",
  "endAt": "2027-03-10T13:00:00Z"
}
```

При успешном обновлении возвращается:

```text
204 No Content
```

Если мероприятие не найдено:

```text
404 Not Found
```

### Удалить мероприятие

```http
DELETE /events/{id}
```

При успешном удалении возвращается:

```text
204 No Content
```

Если мероприятие не найдено:

```text
404 Not Found
```

## Бронирования

Доменная сущность `Booking` содержит:

- `Id` (`Guid`) — уникальный идентификатор бронирования;
- `EventId` (`Guid`) — идентификатор мероприятия;
- `Status` (`BookingStatus`) — текущий статус бронирования;
- `CreatedAt` (`DateTime`) — дата и время создания;
- `ProcessedAt` (`DateTime?`) — дата и время обработки.

Возможные значения `BookingStatus`:

- `Pending` — бронирование создано и ожидает обработки;
- `Confirmed` — бронирование подтверждено;
- `Rejected` — бронирование отклонено.

API сериализует значения `BookingStatus` как строки `"Pending"`, `"Confirmed"`, `"Rejected"` через `JsonStringEnumConverter<BookingStatus>`. В PostgreSQL статус также хранится строкой благодаря `.HasConversion<string>()`.

### Создать бронирование

```http
POST /events/{id}/book
```

Создаёт бронирование для указанного мероприятия.

При успешном создании:

- проверяется наличие свободного места;
- `AvailableSeats` уменьшается на `1`;
- создаётся бронирование со статусом `Pending`;
- API сразу возвращает `202 Accepted`.

В теле ответа возвращается DTO `BookingInfo`, а в заголовке `Location` — ссылка на ресурс:

```text
Location: /bookings/{bookingId}
```

Пример ответа:

```json
{
  "id": "662a9942-b9a2-4fcd-b1f1-204144810033",
  "eventId": "7a509a49-1916-4956-9e6a-f5ea91e39d35",
  "status": "Pending",
  "createdAt": "2026-09-29T16:10:00Z",
  "processedAt": null
}
```

Если мероприятие не найдено, возвращается:

```text
404 Not Found
```

Если свободных мест больше нет, возвращается:

```text
409 Conflict
```

Пример ответа:

```json
{
  "title": "No available seats",
  "status": 409,
  "detail": "No available seats for this event"
}
```

### Получить бронирование по идентификатору

```http
GET /bookings/{id}
```

При успешном запросе возвращается:

```text
200 OK
```

Если бронирование не найдено, возвращается:

```text
404 Not Found
```

Пример ответа после фоновой обработки:

```json
{
  "id": "662a9942-b9a2-4fcd-b1f1-204144810033",
  "eventId": "7a509a49-1916-4956-9e6a-f5ea91e39d35",
  "status": "Confirmed",
  "createdAt": "2026-09-29T16:10:00Z",
  "processedAt": "2026-09-29T16:10:02Z"
}
```

## Защита от овербукинга

При создании бронирования сервис должен проверить наличие места, уменьшить `AvailableSeats` и создать запись `Booking`.

`BookingService` использует общий для экземпляров сервиса в пределах одного процесса `static SemaphoreSlim`: каждый запрос ожидает входа в критическую секцию через `WaitAsync()` с гарантированным освобождением в `finally`. Это позволяет использовать `await` при обращении к БД и предотвращает одновременное резервирование одного и того же последнего места внутри одного процесса приложения.

`BookingService` обращается к `IEventRepository` и `IBookingRepository`. В рамках одного DI-scope репозитории используют общий `AppDbContext`; один вызов `SaveChangesAsync()` сохраняет изменение доступных мест и новую бронь. При отсутствии мест возвращается `409 Conflict`.

**Ограничение:** `SemaphoreSlim` не синхронизирует несколько экземпляров приложения на разных процессах/серверах. Для промышленной многосерверной системы необходима защита на уровне PostgreSQL (например, транзакции и блокировки строк либо контроль конкурентного обновления).

## Параллельная фоновая обработка бронирований

Обработка разделена между **Presentation** и **Application**:

- `BookingProcessingService` в Presentation наследуется от `BackgroundService`, раз в секунду получает идентификаторы `Pending`-бронирований и запускает параллельные задачи через `Task.WhenAll`. Перед обработкой каждой брони выполняется задержка около двух секунд.
- `IBookingProcessor` и `BookingProcessor` в Application содержат прикладную логику. Методы `GetPendingIdsAsync()`, `ProcessAsync()` и `RejectAfterErrorAsync()` работают через `IBookingRepository` и `IEventRepository` — без прямой зависимости от `AppDbContext`.

`BackgroundService` — singleton, а `BookingProcessor`, репозитории и `AppDbContext` — scoped-зависимости. Поэтому hosted service получает `IServiceScopeFactory` и создаёт отдельный scope для чтения списка бронирований и отдельный scope на каждую параллельную обработку. При ошибке используется свежий scope для попытки восстановления.

Если бронь всё ещё находится в `Pending`, `BookingProcessor` проверяет наличие мероприятия и переводит бронь в `Confirmed` либо `Rejected`, заполняя `ProcessedAt`, после чего сохраняет изменения. При непредвиденной ошибке повторная операция пытается отклонить бронь и освободить место, если событие существует. Отмена работы поддерживается через `CancellationToken`.

**Каскадное удаление:** внешний ключ `bookings.event_id` настроен с `ON DELETE CASCADE`. При удалении мероприятия PostgreSQL удаляет связанные бронирования; они не остаются в состоянии `Rejected`.

## Пример сценария защиты от овербукинга

1. Создать мероприятие через `POST /events` с `"totalSeats": 3`.
2. Скопировать `Id` созданного мероприятия.
3. Выполнить `POST /events/{id}/book` три раза.
4. Все три запроса должны вернуть `202 Accepted`.
5. После трёх успешных бронирований `AvailableSeats` станет равным `0`.
6. Выполнить четвёртый `POST /events/{id}/book`.
7. Сервер вернёт `409 Conflict` с сообщением `No available seats for this event`.
8. Подождать несколько секунд.
9. Выполнить `GET /bookings/{bookingId}` для одной из успешных броней.
10. Статус изменится с `Pending` на `Confirmed`, а `ProcessedAt` будет заполнено.

## Валидация

При создании мероприятия проверяется:

- наличие `Title`;
- наличие `StartAt`;
- наличие `EndAt`;
- наличие `TotalSeats`;
- `EndAt` должен быть позже `StartAt`;
- `TotalSeats` должен быть больше `0`.

При обновлении мероприятия проверяется:

- наличие `Title`;
- наличие `StartAt`;
- наличие `EndAt`;
- `EndAt` должен быть позже `StartAt`.

Для пагинации проверяется:

- `page` должен быть больше или равен `1`;
- `pageSize` должен быть больше или равен `1`.

При ошибках валидации API возвращает `400 Bad Request`. Ошибки привязки и проверки модели представлены в формате `ValidationProblemDetails` со списком ошибок по полям (`errors`).

## Обработка ошибок

В приложении реализован глобальный middleware для централизованной обработки исключений.

Ошибки возвращаются в формате Problem Details.

### Ошибка валидации — 400

При ошибках проверки входной модели возвращается `application/problem+json` с перечислением ошибок по полям, например:

```json
{
  "title": "Validation error",
  "status": 400,
  "errors": {
    "Title": ["The Title field is required."],
    "TotalSeats": ["TotalSeats must be greater than zero."]
  }
}
```

Точный набор ошибок зависит от запроса. Ошибки бизнес-правил, выбрасываемые сервисами как исключения, обрабатываются глобальным middleware и могут иметь другую структуру Problem Details.

### Ресурс не найден — 404

```json
{
  "title": "Resource not found",
  "status": 404,
  "detail": "Event with id 00000000-0000-0000-0000-000000000001 was not found."
}
```

### Нет свободных мест — 409

```json
{
  "title": "No available seats",
  "status": 409,
  "detail": "No available seats for this event"
}
```

### Непредвиденная ошибка — 500

```json
{
  "title": "Internal server error",
  "status": 500,
  "detail": "An unexpected error occurred."
}
```

Непредвиденные ошибки дополнительно логируются с использованием встроенного `ILogger`.

## Тесты

Бизнес-логика покрыта юнит-тестами на xUnit и EF Core InMemory; каждый тест получает изолированную базу с уникальным именем, а параллельные запросы используют отдельные DI-scope. Отдельный проект интеграционных тестов проверяет доступ к данным и миграции на реальной PostgreSQL через Testcontainers. Последний проверенный полный запуск `dotnet test` — **66 успешных тестов**.

Тесты `EventService` проверяют:

- создание мероприятия;
- заполнение `AvailableSeats` значением `TotalSeats` при создании;
- отклонение `TotalSeats <= 0`;
- получение всех мероприятий;
- получение мероприятия по идентификатору;
- обновление и удаление мероприятия;
- обработку несуществующих идентификаторов;
- фильтрацию по названию и датам;
- комбинированную фильтрацию;
- пагинацию;
- обработку некорректных дат и параметров пагинации.

Тесты бронирований проверяют:

- создание бронирования со статусом `Pending`;
- уменьшение `AvailableSeats` на `1`;
- создание нескольких бронирований до лимита мест;
- `NoAvailableSeatsException` после исчерпания мест;
- получение бронирования по `Id`;
- переходы в `Confirmed` и `Rejected`;
- заполнение `ProcessedAt` после `Confirm()` и `Reject()`;
- возврат свободного места при отклонении бронирования через `RejectBookingAsync()`;
- повторное бронирование освобождённого места;
- создание бронирования для несуществующего мероприятия;
- получение только необработанных бронирований со статусом `Pending`;
- защиту от овербукинга при `20` конкурентных запросах к мероприятию на `5` мест: ровно `5` успешных бронирований и `15` отказов;
- уникальность `Id` при `10` конкурентных запросах к мероприятию на `10` мест.

Тесты `BookingProcessor` отдельно от фонового hosted service проверяют подтверждение брони при существующем событии, отклонение при отсутствии события, пропуск уже обработанной брони, а также отклонение и освобождение места при восстановлении после ошибки. Тест `BookingProcessingServiceTests` проверяет выполнение фонового цикла.

Конкурентные юнит-тесты используют `Task.Run` и `Task.WhenAll` с отдельным scope и `AppDbContext` для каждого запроса. Дополнительно проверяется работа контекста и связанных сущностей между разными scope. EF Core InMemory не проверяет реальные ограничения PostgreSQL и особенности SQL — для этого используются интеграционные тесты на PostgreSQL.

Для запуска всех тестов из корня репозитория:

```bash
dotnet test
```

## Хранение данных

Основное хранилище — **PostgreSQL**, а не память процесса ASP.NET Core. Сервисы `EventService` и `BookingService` используют интерфейсы `IEventRepository` и `IBookingRepository`. Запросы EF Core и работа с `AppDbContext` инкапсулированы в `EventRepository` и `BookingRepository`.

Конфигурации `EventConfiguration` и `BookingConfiguration` в `PracticumEventManagement.Infrastructure/DataAccess/Configurations` настраивают таблицы `events` и `bookings`, типы столбцов, первичные ключи (`Guid` генерируется приложением), строковое хранение `BookingStatus` и обязательную связь с каскадным удалением.

Данные остаются доступными после перезапуска API и остановки/повторного запуска контейнера PostgreSQL без удаления именованного тома.

Проверить таблицы можно командой:

```bash
docker compose exec postgres psql -U postgres -d eventapi -c "SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY tablename;"
```

Проверить количество событий и броней:

```bash
docker compose exec postgres psql -U postgres -d eventapi -c "SELECT (SELECT COUNT(*) FROM events) AS events_count, (SELECT COUNT(*) FROM bookings) AS bookings_count;"
```

## Проверенный интеграционный сценарий

1. `POST /events` возвращает `201 Created` и создаёт мероприятие с `AvailableSeats = TotalSeats`.
2. `POST /events/{id}/book` возвращает `202 Accepted`, создаёт `Pending`-бронь и уменьшает число свободных мест.
3. Фоновый обработчик переводит бронь в `Confirmed` и записывает `ProcessedAt`; это видно в `GET /bookings/{id}` и PostgreSQL.
4. При исчерпании мест следующая попытка бронирования возвращает `409 Conflict`, лишняя запись не создаётся.
5. После перезапуска API события и бронирования остаются доступными.
6. `DELETE /events/{id}` возвращает `204 No Content`, после чего запросы удалённого события и связанных броней возвращают `404 Not Found`, а в PostgreSQL обеих записей больше нет.

## Работа с базой данных

Приложение использует PostgreSQL 16 и Entity Framework Core 10.

Для доступа к данным реализован паттерн Repository. Интерфейсы находятся в Application, а их реализации — в Infrastructure:

- `IEventRepository` (Application) / `EventRepository` (Infrastructure) — операции с мероприятиями, фильтрация и пагинация.
- `IBookingRepository` (Application) / `BookingRepository` (Infrastructure) — операции с бронированиями.

Репозитории зарегистрированы в DI-контейнере с временем жизни `Scoped`. Сервисы работают через интерфейсы репозиториев и не обращаются к `AppDbContext` напрямую.

### Миграции EF Core

Схема базы данных управляется миграциями Entity Framework Core. `AppDbContext`, начальная миграция `InitialCreate` и `AppDbContextModelSnapshot` находятся в `PracticumEventManagement.Infrastructure/DataAccess`. Проект `PracticumEventManagement` используется как startup-проект для конфигурации и DI.

Начальная миграция `InitialCreate` создаёт таблицы:

- `events` — мероприятия.
- `bookings` — бронирования.

Между таблицами настроена связь по внешнему ключу `bookings.event_id → events.id` с каскадным удалением.

При запуске приложения миграции автоматически применяются через `Database.MigrateAsync()`.

Для работы с миграциями установите `dotnet-ef` версии, совместимой с EF Core 10 (например, 10.0.13):

```bash
dotnet tool install --global dotnet-ef --version 10.0.13
```

Создание новой миграции из корня решения:

```bash
dotnet ef migrations add MigrationName --project PracticumEventManagement.Infrastructure --startup-project PracticumEventManagement --context AppDbContext --output-dir DataAccess/Migrations
```

Ручное применение миграций:

```bash
dotnet ef database update --project PracticumEventManagement.Infrastructure --startup-project PracticumEventManagement --context AppDbContext
```

Просмотр списка миграций:

```bash
dotnet ef migrations list --project PracticumEventManagement.Infrastructure --startup-project PracticumEventManagement --context AppDbContext
```

Приложение использует `MigrateAsync()` вместо `EnsureCreatedAsync()`, что позволяет управлять дальнейшими изменениями схемы через миграции.

## Интеграционные тесты

Для проверки слоя доступа к данным используется отдельный проект `PracticumEventManagement.IntegrationTests`.

Интеграционные тесты написаны с использованием:

- xUnit;
- Testcontainers.PostgreSql;
- Entity Framework Core;
- PostgreSQL 16.

### Подготовка окружения

Для запуска интеграционных тестов необходим установленный и запущенный Docker Desktop либо совместимый Docker Engine.

Testcontainers автоматически создаёт отдельный контейнер PostgreSQL с динамическим портом. Строка подключения получается через `GetConnectionString()` — фиксированный порт не используется.

Тестовая база данных изолирована от локальной базы разработки.

### Изоляция тестов

Для управления контейнером используется `PostgreSqlFixture`, реализующий `IAsyncLifetime`.

Все интеграционные тесты объединены в общую xUnit-коллекцию `PostgreSQL`, чтобы исключить параллельное выполнение тестов, использующих одну базу.

Перед каждым тестом база приводится к чистому состоянию с помощью `EnsureDeletedAsync()`, после чего схема создаётся через `MigrateAsync()`.

Таким образом, тесты не зависят от порядка выполнения.

### Покрытие тестами

Интеграционные тесты проверяют:

- применение миграции `InitialCreate`;
- наличие таблиц и внешнего ключа;
- CRUD-операции репозитория мероприятий;
- фильтрацию, сортировку и пагинацию мероприятий;
- создание, получение, обновление и удаление бронирований;
- получение ожидающих бронирований;
- ограничения внешнего ключа PostgreSQL;
- каскадное удаление бронирований при удалении мероприятия;
- работу `AsNoTracking()`.

### Запуск тестов

Запуск всех тестов из корня решения:

```bash
dotnet test
```

Запуск только интеграционных тестов:

```bash
dotnet test PracticumEventManagement.IntegrationTests
```

При запуске интеграционных тестов PostgreSQL-контейнер создаётся автоматически и удаляется после завершения тестирования.

После перехода на Clean Architecture полный запуск `dotnet test` успешно проходит **66 тестов** без ошибок. Проверки включают регрессионный тест дат без `DateTimeKind`, повторное отклонение бронирования без двойного возврата мест и четыре сценария нового `BookingProcessor`. Основные HTTP-сценарии и ошибки `400`, `404`, `409` дополнительно проверены вручную через Swagger.