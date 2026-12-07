using Npgsql;

namespace FitnessClub.Tests.Infrastructure;

/// <summary>
/// Серверные операции с базами данных PostgreSQL для тестовой инфраструктуры
/// </summary>
internal static class PostgreSqlDatabase
{
    /// <summary>
    /// Создаёт пустую базу данных, если её ещё нет
    /// </summary>
    /// <param name="serverConnectionString">Строка подключения к серверу (к служебной базе postgres)</param>
    /// <param name="databaseName">Имя создаваемой базы</param>
    public static async Task EnsureCreatedAsync(string serverConnectionString, string databaseName)
    {
        await using var connection = new NpgsqlConnection(serverConnectionString);
        await connection.OpenAsync();

        var exists = await new NpgsqlCommand(
                "SELECT EXISTS (SELECT 1 FROM pg_database WHERE datname = @databaseName)", connection)
            {
                Parameters = { new("databaseName", databaseName) },
            }
            .ExecuteScalarAsync();
        if (exists is true)
        {
            return;
        }

        await new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", connection).ExecuteNonQueryAsync();
    }
}
