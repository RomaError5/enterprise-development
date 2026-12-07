using Aspire.Hosting;
using Aspire.Hosting.Testing;
using FitnessClub.Application;
using FitnessClub.Contracts.Interfaces;
using FitnessClub.Infrastructure.PostgreSql;
using FitnessClub.Infrastructure.PostgreSql.Data;
using FitnessClub.Infrastructure.PostgreSql.Generation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FitnessClub.Tests.Infrastructure;

/// <summary>
/// Коллекция, в которой выполняются все интеграционные тесты
/// </summary>
[CollectionDefinition("PostgreSql")]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;

/// <summary>
/// Фикстура уровня коллекции
/// </summary>
public sealed class PostgresFixture : IAsyncDisposable
{
    /// <summary>
    /// Таймаут на старт AppHost и ожидание готовности PostgreSQL
    /// </summary>
    private static readonly TimeSpan _startupTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Имя ресурса БД в AppHost (postgres.AddDatabase("fitnessclub"))
    /// </summary>
    private const string DatabaseResourceName = "fitnessclub";

    /// <summary>
    /// Логическая база тестов: отделяет тестовые данные от базы fitnessclub, с которой работает запущенный в AppHost API
    /// </summary>
    private const string TestsDatabaseName = "fitnessclub_tests";

    /// <summary>
    /// Запущенное тестовое приложение (AppHost: PostgreSQL-контейнер и REST API)
    /// </summary>
    private DistributedApplication? _app;

    /// <summary>
    /// DI-контейнер с DbContext, репозиториями и сервисами
    /// </summary>
    private ServiceProvider? _services;

    /// <summary>
    /// Задача однократной инициализации фикстуры
    /// </summary>
    private Task? _initTask;

    /// <summary>
    /// Строка подключения к тестовой базе fitnessclub_tests;
    /// тесты импорта клонируют её, чтобы поднять изолированную логическую базу
    /// </summary>
    public string ConnectionString { get; private set; } = string.Empty;

    /// <summary>
    /// Открывает DI-область
    /// </summary>
    /// <returns>DI-область с DbContext, репозиториями и сервисами</returns>
    public Task<IServiceScope> CreateScopeAsync()
    {
        _initTask ??= InitializeCoreAsync();

        return AwaitReady();

        async Task<IServiceScope> AwaitReady()
        {
            await _initTask;

            return _services!.CreateScope();
        }
    }

    /// <summary>
    /// Поднимает AppHost через DistributedApplicationTestingBuilder
    /// </summary>
    private async Task InitializeCoreAsync()
    {
        var appHost = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.FitnessClub_AppHost>()
            .WaitAsync(_startupTimeout);

        _app = await appHost.BuildAsync().WaitAsync(_startupTimeout);
        await _app.StartAsync().WaitAsync(_startupTimeout);

        await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("postgres")
            .WaitAsync(_startupTimeout);

        var appHostConnectionString = await _app.GetConnectionStringAsync(DatabaseResourceName)
            ?? throw new InvalidOperationException(
                $"Не удалось получить строку подключения для ресурса \"{DatabaseResourceName}\" из AppHost");

        var connectionString = new NpgsqlConnectionStringBuilder(appHostConnectionString)
        {
            Database = TestsDatabaseName,
        }.ConnectionString;
        ConnectionString = connectionString;

        var options = new DbContextOptionsBuilder<FitnessClubDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await using (var db = new FitnessClubDbContext(options))
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        var services = new ServiceCollection();
        services.AddDbContext<FitnessClubDbContext>(o => o.UseNpgsql(connectionString));
        services.AddPostgreSqlRepositories();
        services.AddApplicationServices();
        services.AddScoped<IGeneratedDataImporter, PostgreSqlGeneratedDataImporter>();
        _services = services.BuildServiceProvider();
    }

    /// <summary>
    /// Останавливает DI-контейнер и тестовое приложение
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        if (_services is not null)
        {
            await _services.DisposeAsync();
            _services = null;
        }

        if (_app is not null)
        {
            await _app.DisposeAsync();
            _app = null;
        }
    }
}
