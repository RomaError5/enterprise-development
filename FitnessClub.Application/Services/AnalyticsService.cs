using FitnessClub.Application.Mapping;
using FitnessClub.Contracts.Dto;
using FitnessClub.Contracts.Interfaces;
using FitnessClub.Domain.Interfaces;

namespace FitnessClub.Application.Services;

/// <summary>
/// Аналитические запросы фитнес-клуба
/// </summary>
/// <param name="analyticsRepository">Репозиторий аналитических запросов</param>
public class AnalyticsService(IAnalyticsRepository analyticsRepository) : IAnalyticsService
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<TrainerDto>> GetTrainersWithExperienceAsync(int minYears = 5) =>
        [.. (await analyticsRepository.GetTrainersWithExperienceAsync(minYears))
            .Select(t => t.ToDto())];

    /// <inheritdoc />
    public async Task<IReadOnlyList<ClientDto>> GetClientsWithExpiredSubscriptionAsync() =>
        [.. (await analyticsRepository.GetClientsWithExpiredSubscriptionAsync(DateTime.Today))
            .Select(c => c.ToDto())];

    /// <inheritdoc />
    public async Task<HallAvailabilityDto> CheckHallAvailabilityAsync(string hall, DateTime time)
    {
        var isAvailable = await analyticsRepository.IsHallAvailableAsync(hall, time);

        return new HallAvailabilityDto { Hall = hall, CheckedTime = time, IsAvailable = isAvailable };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LessonDto>> GetHallLessonsForCurrentMonthAsync(string hall)
    {
        var today = DateTime.Today;

        return [.. (await analyticsRepository.GetHallLessonsForMonthAsync(hall, today.Year, today.Month))
            .Select(l => l.ToDto())];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PopularTrainerDto>> GetTopPopularTrainersAsync(int count = 5) =>
        [.. (await analyticsRepository.GetTopPopularTrainersAsync(count))
            .Select(row => new PopularTrainerDto
            {
                TrainerId = row.TrainerId,
                FullName = row.FullName,
                LessonsCount = row.LessonsCount,
            })];
}
