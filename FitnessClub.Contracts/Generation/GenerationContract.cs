namespace FitnessClub.Contracts.Generation;

/// <summary>
/// Константы протокола генерации данных, общие для независимых отправителя и получателя
/// </summary>
public static class GenerationContract
{
    /// <summary>
    /// Версия формата пакета, поддерживаемая сервером
    /// </summary>
    public const int CurrentVersion = 1;

    /// <summary>
    /// Минимальный размер пакета генератора
    /// </summary>
    public const int MinBatchSize = 1;

    /// <summary>
    /// Максимальный размер пакета генератора
    /// </summary>
    public const int MaxBatchSize = 100;

    /// <summary>
    /// Максимальное число записей в одной коллекции пакета
    /// </summary>
    public const int MaxItemsPerCollection = 1000;
}
