# Лабораторная работа №4 — «Инфраструктура»

В рамках четвёртой лабораторной работы для предметной области реализовано независимое приложение-генератор, создающий контракты предметной области «Фитнес-клуб» при помощи Bogus и передающий их серверу потоково через **gRPC** (клиентский поток, без брокера сообщений); сервер проверяет пакеты и атомарно сохраняет их в PostgreSQL. Оркестрация остаётся .NET Aspire.

Вариант: 53

## Архитектура решения

| Проект | Назначение |
| --- | --- |
| `FitnessClub.Domain` | Сущности, enum, интерфейсы репозиториев |
| `FitnessClub.Contracts` | Read/Edit-DTO + интерфейсы сервисов |
| `FitnessClub.Contracts/Generation` | Константы протокола, расширения маппинга `Timestamp`, валидатор пакетов, результат импорта |
| `FitnessClub.Generator` | Генератор данных, отправитель gRPC, воркер, опции |
| `FitnessClub.Application` | Реализация сервисов: маппинг сущностей в DTO, бизнес-логика, аналитические запросы |
| `FitnessClub.Infrastructure.PostgreSql` | `FitnessClubDbContext`, конфигурация модели, EF-репозитории, design-time фабрика, миграции |
| `FitnessClub.Api` | ASP.NET Core Web API: контроллеры, HTTP-маршруты и конфигурация приложения, регистрация gRPC-сервисов |
| `FitnessClub.ServiceDefaults` | Телеметрия Aspire: OpenTelemetry, health-checks, service discovery |
| `FitnessClub.AppHost` | оркестратор Aspire: поднимает PostgreSQL и API |
| `FitnessClub.Tests` | Юнит-тесты, адаптированные под новое хранилище |

## Генератор

`FitnessClub.Generator` — Worker-сервис (`Microsoft.NET.Sdk.Worker`). Из серверных проектов он ссылается только на `FitnessClub.Contracts`: доменные сущности, сервисы, репозитории и EF-инфраструктура генератору недоступны — он оперирует исключительно контрактами протокола.

- `ClubDataGenerator` — собирает пакеты контрактов (Bogus, локаль `ru`). Номера паспортов уникальны в течение жизни процесса (`HashSet`), даты согласованы: абонемент начинается 1–30 дней назад и действует 31–365 дней, занятия — в ближайшие 1–30 дней с 8:00 до 20:00 длительностью час в залах «Зал 1»–«Зал 5». Заданный `Seed` делает данные воспроизводимыми.
- `GrpcBatchPublisher` — открывает gRPC-канал и клиентский поток, записывает пакеты с паузой между ними и дожидается сводки сервера; при любой ошибке повторяет поток с нарастающей задержкой.
- `GeneratorWorker` — цикл генерации. При `BatchCount > 0` отправляет заданное число пакетов одним потоком и останавливает приложение; при `BatchCount = 0` работает непрерывно (пакет → пауза). Опции проверяются на старте (`ValidateDataAnnotations` + `ValidateOnStart`).

Пакет самодостаточен: `size` специализаций (случайные из шести видов активности), `size` клиентов, `size` тренеров и `2 × size` занятий. Тренер ссылается на специализацию индексом `SpecializationIndex = index`, занятие — индексами клиента и тренера своего ряда.

## Протокол генерации

`.proto`-файл лежит в библиотеке контрактов — обе стороны собирают его из одного источника через `Grpc.Tools`, рассинхронизация форматов исключена.

```protobuf
service GenerationIngestion {
  rpc IngestBatches(stream GeneratedDataBatch) returns (IngestionSummary);
}

message GeneratedDataBatch {
  string message_id = 1;     // GUID для идемпотентности
  int32 version = 2;         // версия формата, сервер поддерживает CurrentVersion = 1
  repeated UpsertSpecialization specializations = 3;
  repeated UpsertClient clients = 4;
  repeated UpsertTrainer trainers = 5;
  repeated UpsertLesson lessons = 6;
}
```

Ключевые решения:

- Cсылки — индексы, не идентификаторы: внутри пакета тренер указывает индекс специализации, занятие — индексы клиента и тренера (с нуля). Идентификаторы базы назначает только сервер, пакет не знает ничего о хранении;
- Клиентский поток: генератор записывает пакеты в поток, сервер отвечает одной сводкой `IngestionSummary` после его завершения — счётчики `batches_received / imported / skipped / failed` и числа созданных записей каждого типа;
- Каждая дата — `google.protobuf.Timestamp`: преобразования выполняют расширения `ProtoMappingExtensions` — дата без часового пояса уходит в Timestamp как UTC и возвращается как дата без пояса, значения не смещаются;
- Лимиты заданы константами `GenerationContract`: версия протокола 1, размер пакета генератора 1–100 записей, коллекции пакета 1–1000 записей.

## Запуск

Требуется установленный Docker Desktop: PostgreSQL запускается в контейнере.

```bash
dotnet run --project FitnessClub.AppHost
```

В дашборде Aspire видны ресурсы `postgres`, `fitnessclub`, `api`, `generator` с их логами и статусами. Генератор подключается к API, отправляет пакет и печатает сводку.

<img width="1849" height="894" alt="изображение" src="https://github.com/user-attachments/assets/4659e610-f9da-4ec0-a2e3-6465dd47babf" />

При запуске вне Aspire достаточно задать `Api:GrpcAddress` (например, `https://localhost:7075`) в конфигурации генератора.

Настройки генерации — секция `Generator` в `FitnessClub.Generator/appsettings.json`:

| Параметр | По умолчанию | Описание |
| --- | --- | --- |
| `BatchSize` | 10 | Число записей каждой сущности в пакете (1–100) |
| `BatchCount` | 1 | Число пакетов; 0 — непрерывная генерация |
| `IntervalSeconds` | 5 | Пауза между пакетами в потоке |
| `Seed` | null | Seed для воспроизводимых данных |

## Тесты генерации

`GeneratedDataImportTests` выполняются на PostgreSQL (fixture Testcontainers), каждый тест поднимает отдельную логическую базу (`GenerationTestDatabase`), чтобы импорт не влиял на данные тестов аналитики и CRUD.

1. `ImportShouldRemapReferencesAndDeduplicateConcurrentDeliveries` — один и тот же пакет доставляется параллельно дважды: сохраняется ровно один раз, занятия ссылаются на созданных клиентов и тренеров, тренеры — на специализацию с ожидаемым названием;
2. `ReusedPassportInNewMessageShouldRollBackWithoutChangingExistingData` — тот же набор записей с новым `MessageId` отклоняется уникальными ключами и откатывается целиком: база остаётся без изменений;
3. `DatabaseFailureShouldRollBackWholeBatchAndAllowRetry` — сбой на середине пакета откатывает транзакцию (в базе нет ни одной записи пакета, `ProcessedGenerationBatches` пуст), после устранения проблемы импорт повторяется успешно.

