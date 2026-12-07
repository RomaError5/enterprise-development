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
/// Отдельная логическая база для тестов импорта сгенерированных пакетов:
/// изолирует тесты лабы №4 от остальных тестов коллекции, работающих с fitnessclub_tests
/// </summary>
public sealed class GenerationTestDatabase : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    private GenerationTestDatabase(string connectionString, ServiceProvider services)
    {
        ConnectionString = connectionString;
        _services = services;
    }

    /// <summary>
    /// Строка подключения к тестовой базе
    /// </summary>
    public string ConnectionString { get; }

    /// <summary>
    /// Провайдер сервисов: DbContext, репозитории, бизнес-сервисы и импортер пакетов
    /// </summary>
    public IServiceProvider Services => _services;

    /// <summary>
    /// Создаёт базу с применёнными миграциями и seed-данными и DI-контейнер поверх неё
    /// </summary>
    /// <param name="fixtureConnectionString">Строка подключения фикстуры (сервер PostgreSQL)</param>
    /// <returns>Тестовая база с DI-контейнером</returns>
    public static async Task<GenerationTestDatabase> CreateAsync(string fixtureConnectionString)
    {
        var databaseName = $"fitnessclub_gen_{Guid.NewGuid():N}";
        var connectionString = new NpgsqlConnectionStringBuilder(fixtureConnectionString)
        {
            Database = databaseName,
        }.ConnectionString;

        var serverConnectionString = new NpgsqlConnectionStringBuilder(fixtureConnectionString)
        {
            Database = "postgres",
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<FitnessClubDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        await PostgreSqlDatabase.EnsureCreatedAsync(serverConnectionString, databaseName);

        await using (var db = new FitnessClubDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        var services = new ServiceCollection();
        services.AddDbContext<FitnessClubDbContext>(o => o.UseNpgsql(connectionString));
        services.AddPostgreSqlRepositories();
        services.AddApplicationServices();
        services.AddScoped<IGeneratedDataImporter, PostgreSqlGeneratedDataImporter>();

        return new GenerationTestDatabase(connectionString, services.BuildServiceProvider());
    }

    /// <summary>
    /// Создаёт контекст поверх тестовой базы
    /// </summary>
    /// <returns>Новый DbContext</returns>
    public FitnessClubDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<FitnessClubDbContext>().UseNpgsql(ConnectionString).Options);

    /// <summary>
    /// Останавливает DI-контейнер и удаляет тестовую базу
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _services.DisposeAsync();
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}
