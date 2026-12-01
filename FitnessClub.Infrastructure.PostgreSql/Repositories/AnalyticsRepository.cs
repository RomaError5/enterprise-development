using FitnessClub.Domain.Entities;
using FitnessClub.Domain.Interfaces;
using FitnessClub.Domain.Models;
using FitnessClub.Infrastructure.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Infrastructure.PostgreSql.Repositories;

/// <summary>
/// EF-репозиторий аналитических запросов
/// </summary>
/// <param name="context">Контекст базы данных</param>
public class AnalyticsRepository(FitnessClubDbContext context) : IAnalyticsRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Trainer>> GetTrainersWithExperienceAsync(int minYears) =>
        await context.Trainers
            .Where(t => t.ExperienceYears >= minYears)
            .OrderBy(t => t.FullName)
            .ToListAsync();

    /// <inheritdoc />
    public async Task<IReadOnlyList<Client>> GetClientsWithExpiredSubscriptionAsync(DateTime today) =>
        await context.Clients
            .Where(c => c.SubscriptionEnd < today)
            .OrderBy(c => c.FullName)
            .ToListAsync();

    /// <inheritdoc />
    public async Task<bool> IsHallAvailableAsync(string hall, DateTime time) =>
        !await context.Lessons.AnyAsync(l =>
            l.Hall == hall &&
            l.DateStart <= time &&
            time < l.DateEnd);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Lesson>> GetHallLessonsForMonthAsync(string hall, int year, int month) =>
        await context.Lessons
            .Include(l => l.Client)
            .Include(l => l.Trainer).ThenInclude(t => t.Specialization)
            .Where(l => l.Hall == hall &&
                        l.DateStart.Year == year &&
                        l.DateStart.Month == month)
            .OrderBy(l => l.DateStart)
            .ToListAsync();

    /// <inheritdoc />
    public async Task<IReadOnlyList<PopularTrainerRow>> GetTopPopularTrainersAsync(int count) =>
        await context.Lessons
            .GroupBy(l => l.TrainerId)
            .Select(g => new PopularTrainerRow(
                g.Key,
                g.First().Trainer.FullName,
                g.Count()))
            .OrderByDescending(row => row.LessonsCount)
            .ThenBy(row => row.FullName)
            .Take(count)
            .ToListAsync();
}
