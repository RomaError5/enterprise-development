namespace FitnessClub.Contracts.Generation;

/// <summary>
/// Результат импорта одного пакета
/// </summary>
/// <param name="Imported">Пакет сохранён; false — пакет с таким MessageId уже обработан</param>
/// <param name="SpecializationsAdded">Создано специализаций</param>
/// <param name="ClientsAdded">Создано клиентов</param>
/// <param name="TrainersAdded">Создано тренеров</param>
/// <param name="LessonsAdded">Создано занятий</param>
public sealed record BatchImportResult(
    bool Imported,
    int SpecializationsAdded,
    int ClientsAdded,
    int TrainersAdded,
    int LessonsAdded)
{
    /// <summary>
    /// Результат для пакета, пропущенного как уже обработанный
    /// </summary>
    public static readonly BatchImportResult Skipped = new(false, 0, 0, 0, 0);
}
