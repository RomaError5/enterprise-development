using FitnessClub.Contracts.Generation;
using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Generator;

/// <summary>
/// Настройки генерации данных
/// </summary>
public sealed class GeneratorOptions
{
    /// <summary>
    /// Число записей каждой сущности в одном пакете
    /// </summary>
    [Range(GenerationContract.MinBatchSize, GenerationContract.MaxBatchSize)]
    public int BatchSize { get; init; } = 10;

    /// <summary>
    /// Число пакетов; 0 - непрерывная генерация
    /// </summary>
    [Range(0, int.MaxValue)]
    public int BatchCount { get; init; } = 1;

    /// <summary>
    /// Пауза между пакетами в потоке, секунд
    /// </summary>
    [Range(0, 86400)]
    public int IntervalSeconds { get; init; } = 5;

    /// <summary>
    /// Seed для воспроизводимых данных; null - случайная генерация
    /// </summary>
    public int? Seed { get; init; }
}
