using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FitnessClub.Infrastructure.PostgreSql.Data;

/// <summary>
/// Design-time фабрика контекста
/// </summary>
public class FitnessClubDbContextFactory : IDesignTimeDbContextFactory<FitnessClubDbContext>
{
    /// <summary>
    /// Создаёт контекст для генерации миграций
    /// </summary>
    /// <param name="args">Аргументы командной строки</param>
    /// <returns>Контекст базы данных</returns>
    /// <exception cref="InvalidOperationException">Переменная окружения не задана</exception>
    public FitnessClubDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("FITNESSCLUB_DB_CONNECTION")
            ?? throw new InvalidOperationException(
                "Строка подключения не задана: укажите переменную окружения 'FITNESSCLUB_DB_CONNECTION'");

        var options = new DbContextOptionsBuilder<FitnessClubDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new FitnessClubDbContext(options);
    }
}
