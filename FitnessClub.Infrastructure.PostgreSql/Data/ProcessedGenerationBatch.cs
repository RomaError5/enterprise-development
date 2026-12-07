namespace FitnessClub.Infrastructure.PostgreSql.Data;

/// <summary>
/// Пакет сгенерированных данных, уже обработанный сервером
/// </summary>
public class ProcessedGenerationBatch
{
    /// <summary>
    /// Идентификатор пакета из протокола генерации
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Момент обработки пакета
    /// </summary>
    public DateTime ProcessedAt { get; set; }
}
