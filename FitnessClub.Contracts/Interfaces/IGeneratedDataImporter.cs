using FitnessClub.Contracts.Generation;

namespace FitnessClub.Contracts.Interfaces;

/// <summary>
/// Атомарное сохранение пакета сгенерированных данных
/// </summary>
public interface IGeneratedDataImporter
{
    /// <summary>
    /// Импортирует пакет
    /// </summary>
    /// <param name="batch">Пакет сгенерированных контрактов</param>
    /// <param name="cancellationToken">Токен отмены</param>
    /// <returns>Результат импорта пакета</returns>
    public Task<BatchImportResult> ImportAsync(GeneratedDataBatch batch, CancellationToken cancellationToken = default);
}
