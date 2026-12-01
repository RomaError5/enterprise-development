using FitnessClub.Domain.Entities;
using FitnessClub.Domain.Models;

namespace FitnessClub.Domain.Interfaces;

/// <summary>
/// Репозиторий аналитических запросов
/// </summary>
public interface IAnalyticsRepository
{
    /// <summary>
    /// Тренеры, стаж которых не менее заданного
    /// </summary>
    /// <param name="minYears">Минимальный стаж</param>
    /// <returns>Тренеры</returns>
    public Task<IReadOnlyList<Trainer>> GetTrainersWithExperienceAsync(int minYears);

    /// <summary>
    /// Клиенты с абонементом, истекшим раньше указанной даты
    /// </summary>
    /// <param name="today">Опорная дата: абонемент просрочен, если истёк раньше неё</param>
    /// <returns>Клиенты</returns>
    public Task<IReadOnlyList<Client>> GetClientsWithExpiredSubscriptionAsync(DateTime today);

    /// <summary>
    /// Проверяет, свободен ли зал в указанный момент времени
    /// </summary>
    /// <param name="hall">Название зала</param>
    /// <param name="time">Проверяемый момент времени</param>
    /// <returns>true, если пересекающихся занятий в зале нет</returns>
    public Task<bool> IsHallAvailableAsync(string hall, DateTime time);

    /// <summary>
    /// Занятия в зале за указанный месяц, упорядоченные по дате начала
    /// </summary>
    /// <param name="hall">Название зала</param>
    /// <param name="year">Год</param>
    /// <param name="month">Месяц</param>
    /// <returns>Занятия с загруженными клиентом и тренером</returns>
    public Task<IReadOnlyList<Lesson>> GetHallLessonsForMonthAsync(string hall, int year, int month);

    /// <summary>
    /// Топ тренеров по числу занятий; при равном количестве — по алфавиту ФИО
    /// </summary>
    /// <param name="count">Размер выборки</param>
    /// <returns>Агрегированные строки «популярные тренеры»</returns>
    public Task<IReadOnlyList<PopularTrainerRow>> GetTopPopularTrainersAsync(int count);
}
