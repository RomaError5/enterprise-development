namespace FitnessClub.Domain.Models;

/// <summary>
/// Строка агрегированного отчёта - результат группировки занятий по тренеру
/// </summary>
/// <param name="TrainerId">Идентификатор тренера</param>
/// <param name="FullName">ФИО тренера</param>
/// <param name="LessonsCount">Число занятий тренера</param>
public sealed record PopularTrainerRow(int TrainerId, string FullName, int LessonsCount);
