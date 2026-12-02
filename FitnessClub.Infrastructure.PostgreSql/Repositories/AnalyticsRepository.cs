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
            .Include(t => t.Specialization)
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
            .Join(context.Trainers,
                l => l.TrainerId,
                t => t.Id,
                (l, t) => new { t.Id, t.FullName })
            .GroupBy(x => new { x.Id, x.FullName })
            .OrderByDescending(g => g.Count())
            .ThenBy(g => g.Key.FullName)
            .Take(count)
            .Select(g => new PopularTrainerRow(g.Key.Id, g.Key.FullName, g.Count()))
            .ToListAsync();
}
