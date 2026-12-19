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
    /// Семафор, гарантирующий единственный запуск инициализации при параллельном старте тестовых классов
    /// </summary>
    private readonly SemaphoreSlim _initGate = new(1, 1);

    /// <summary>
    /// Строка подключения к тестовой базе fitnessclub_tests
    /// </summary>
    public string ConnectionString { get; private set; } = string.Empty;

    /// <summary>
    /// Гарантирует, что фикстура инициализирована, и возвращает строку подключения к fitnessclub_tests
    /// </summary>
    public async Task<string> GetConnectionStringAsync()
    {
        await EnsureInitializedAsync();
        return ConnectionString;
    }

    /// <summary>
    /// Возвращает HTTP-адрес клиентского приложения (ресурс "client" из AppHost)
    /// </summary>
    public async Task<Uri> GetClientAddressAsync()
    {
        await EnsureInitializedAsync();
        return _app!.GetEndpoint("client", "http");
    }

    /// <summary>
    /// Открывает DI-область
    /// </summary>
    /// <returns>DI-область с DbContext, репозиториями и сервисами</returns>
    public async Task<IServiceScope> CreateScopeAsync()
    {
        await EnsureInitializedAsync();

        return _services!.CreateScope();
    }

    /// <summary>
    /// Запускает инициализацию однократно и дожидается её завершения
    /// </summary>
    private async Task EnsureInitializedAsync()
    {
        if (_initTask is not null)
        {
            await _initTask;
            return;
        }

        await _initGate.WaitAsync();
        try
        {
            _initTask ??= InitializeCoreAsync();
        }
        finally
        {
            _initGate.Release();
        }

        await _initTask;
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

        await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("api")
            .WaitAsync(_startupTimeout);

        await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("client")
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

        var serverConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = "postgres",
        }.ConnectionString;

        await using (var db = new FitnessClubDbContext(options))
        {
            await db.Database.EnsureDeletedAsync();
            await PostgreSqlDatabase.EnsureCreatedAsync(serverConnectionString, TestsDatabaseName);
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
