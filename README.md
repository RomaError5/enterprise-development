# Лабораторная работа №5 — «Клиент»

В рамках пятой лабораторной работы в конфигурацию .NET Aspire добавлен запуск клиентского приложения для написанного ранее сервера. Клиент реализован на Blazor Web Assembly и состоит из двух проектов: `FitnessClub.Client` — само приложение (страницы, формы, обращение к REST API) и `FitnessClub.ClientHost` — ASP.NET Core хост, который раздаёт файлы WebAssembly и проксирует запросы `/api/**` в REST API через YARP. Браузер работает с единственным origin, поэтому CORS на сервере не нужен.

Вариант: 53

## Архитектура решения

| Проект | Назначение |
| --- | --- |
| `FitnessClub.Domain` | Сущности, enum, интерфейсы репозиториев |
| `FitnessClub.Contracts` | Read/Edit-DTO + интерфейсы сервисов; клиент переиспользует те же DTO и правила валидации |
| `FitnessClub.Application` | Реализация сервисов: маппинг сущностей в DTO, бизнес-логика, аналитические запросы |
| `FitnessClub.Infrastructure.PostgreSql` | `FitnessClubDbContext`, EF-репозитории, миграции, импортёр пакетов генератора |
| `FitnessClub.Api` | ASP.NET Core Web API: контроллеры, HTTP-маршруты, gRPC-сервис приёма пакетов |
| `FitnessClub.Generator` | Генератор данных (Bogus), отправитель gRPC-потока, воркер, опции |
| `FitnessClub.Client` | Клиентское приложение Blazor WebAssembly: страницы, формы, типизированная обёртка REST API |
| `FitnessClub.ClientHost` | ASP.NET Core хост клиента: раздача WebAssembly, YARP-прокси `/api/**`, health-эндпоинт |
| `FitnessClub.ServiceDefaults` | Телеметрия Aspire: OpenTelemetry, health-checks, service discovery |
| `FitnessClub.AppHost` | Оркестратор Aspire: PostgreSQL, REST API, генератор и клиент с контролем порядка запуска |
| `FitnessClub.Tests` | Интеграционные тесты, включая тесты клиентского хоста и проксирования |

## Клиентское приложение

`FitnessClub.Client` собирается SDK `Microsoft.NET.Sdk.BlazorWebAssembly` и ссылается **только на `FitnessClub.Contracts`**: серверные проекты (Application, Infrastructure, Domain-инфраструктура) клиенту недоступны — он оперирует контрактами предметной области. Корневой компонент монтируется в `#app` (index.html), маршрутизация — стандартный `Router` Blazor.

Функциональность по страницам:

- **Главная** — сводка по клубу: число специализаций, клиентов, тренеров и занятий (загружается через API);
- **Специализации, Клиенты, Тренеры** — справочники с поиском (ФИО, паспорт, телефон, специализация), созданием, редактированием и удалением;
- **Расписание** — запись клиента к тренеру: выбор клиента и тренера из списков, зал, время начала и окончания, флаг пробного занятия;
- **Отчёты** — пять аналитических запросов варианта 53: тренеры со стажем не менее заданного, клиенты с просроченным абонементом, доступность зала в указанный момент, занятия текущего месяца в выбранном зале, топ популярных тренеров.

Формы построены на `EditForm` с `DataAnnotationsValidator` и переиспользуют Edit-DTO из контрактов, поэтому клиентская валидация совпадает с серверной: формат паспорта «1234 567890», длины строк, обязательные поля, диапазоны. Для дат со временем написан компонент `InputDateTime` (нативный `datetime-local`, инвариантный формат значения). Ошибки сервера (включая `ValidationProblemDetails` — например, дубликат паспорта или несуществующую специализацию) разбираются и показываются баннером рядом с формой.

`ClubApiClient` — типизированная обёртка над `HttpClient`: методы CRUD и пяти запросов аналитики, сериализация с `JsonStringEnumConverter` (сервер отдаёт enum-ы строками). `HttpClient` настроен на origin хоста (`HostEnvironment.BaseAddress`), запросы относительные — их перехватывает прокси.

## Хост клиента и проксирование

`FitnessClub.ClientHost` решает две задачи:

1. **раздача приложения**: хост ссылается на проект клиента как на статические ресурсы — `index.html`, `_framework/*` (сборки, рантайм, PDB-файлы отладочных сборок и ICU-данные); SPA-маршрут возвращает `index.html` на любой неизвестный путь;
2. **проксирование API**: запросы `/api/{**catch-all}` уходят в кластер `api` через YARP — браузер и клиентский код не знают адрес сервера напрямую.

Схема «same-origin через обратный прокси» избавляет от настройки CORS: `FitnessClub.Api` не меняется. Хост читает адрес сервера из переменной окружения `ApiEndpoint` (её передаёт AppHost), при запуске без оркестратора — из `appsettings.json`. Health-эндпоинт `/health` (через ServiceDefaults в Development) позволяет оркестратору следить за готовностью клиента.

## Оркестрация Aspire

В `AppHost` добавлен ресурс `client`:

```csharp
builder.AddDotnetProject("client", Path.Combine("..", "FitnessClub.ClientHost", "FitnessClub.ClientHost.csproj"))
    .WithEnvironment("ApiEndpoint", api.GetEndpoint("http"))
    .WaitFor(api)
    .WithHttpHealthCheck("/health");
```

Клиент стартует только после готовности API (`WaitFor`), получает HTTP-эндпоинт API переменной `ApiEndpoint` и проверяется health-чеком `/health`. Полная топология запуска: `postgres` → `fitnessclub` (база) → `api` → `generator` и `client`.

## Запуск

Требуется установленный Docker Desktop: PostgreSQL запускается в контейнере.

```bash
dotnet run --project FitnessClub.AppHost
```

Запуск через Visual Studio:

1. Откройте `FitnessClub.slnx` в Visual Studio 2022 (2026) и соберите решение (нужен SDK .NET 10 и запущенный Docker Desktop).
2. Назначьте `FitnessClub.AppHost` стартовым проектом и нажмите **F5** — откроется дашборд Aspire с ресурсами `postgres`, `fitnessclub`, `api`, `generator`, `client`.
3. Дождитесь, пока ресурс `client` станет зелёным, и откройте его HTTP-ссылку — загрузится клиентское приложение. Данные в нём — seed-записи плюс пакеты генератора.

Ресурсы после запуска четвёртой лабораторной:

<img width="1852" height="887" alt="Снимок экрана 2026-12-19 212950" src="https://github.com/user-attachments/assets/31b3c28a-a843-434d-ab49-decf95358f40" />

<img width="1856" height="872" alt="Снимок экрана 2026-12-19 212934" src="https://github.com/user-attachments/assets/59c8603c-7249-4be0-a185-267b81d69dfe" />


## Тесты

Фикстура интеграционных тестов (`PostgresFixture`) поднимает AppHost целиком и теперь дожидается health-чеков и API, и клиента. Новые тесты `ClientProxyTests` проверяют клиентский хост так же, как его видит браузер:

- корневой запрос возвращает `index.html` приложения;
- статические файлы фреймворка Blazor WebAssembly доступны (`/_framework/blazor.webassembly.js`);
- `/health` отвечает успешно;
- запросы `GET`/`POST` `/api/**` проксируются в REST API и возвращают данные (seed-специализации не пусты, создание через прокси возвращает 201).
