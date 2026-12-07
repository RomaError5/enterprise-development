using FitnessClub.Contracts.Generation;
using FitnessClub.Contracts.Interfaces;
using FitnessClub.Domain.Entities;
using FitnessClub.Infrastructure.PostgreSql.Data;
using Microsoft.EntityFrameworkCore;

namespace FitnessClub.Infrastructure.PostgreSql.Generation;

/// <summary>
/// Атомарный импорт пакета сгенерированных данных в PostgreSQL
/// </summary>
/// <param name="context">Контекст базы данных</param>
/// <param name="clients">Сервис клиентов</param>
/// <param name="trainers">Сервис тренеров</param>
/// <param name="lessons">Сервис занятий</param>
public sealed class PostgreSqlGeneratedDataImporter(
    FitnessClubDbContext context,
    IClientService clients,
    ITrainerService trainers,
    ILessonService lessons) : IGeneratedDataImporter
{
    /// <summary>
    /// Валидирует и сохраняет пакет
    /// </summary>
    public async Task<BatchImportResult> ImportAsync(GeneratedDataBatch batch, CancellationToken cancellationToken = default)
    {
        GeneratedDataValidator.Validate(batch);

        return await context.Database.CreateExecutionStrategy()
            .ExecuteAsync(() => ImportCoreAsync(batch, cancellationToken));
    }

    private async Task<BatchImportResult> ImportCoreAsync(GeneratedDataBatch batch, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ProcessedGenerationBatches" ("Id", "ProcessedAt")
            VALUES ({Guid.Parse(batch.MessageId)}, {DateTime.SpecifyKind(DateTime.UtcNow, DateTimeKind.Unspecified)})
            ON CONFLICT ("Id") DO NOTHING
            """, cancellationToken);
        if (inserted == 0)
        {
            return BatchImportResult.Skipped;
        }

        var specializationsAdded = 0;
        var specializationIds = new List<int>(batch.Specializations.Count);
        foreach (var dto in batch.Specializations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var specialization = await context.Specializations
                .SingleOrDefaultAsync(item => item.Name == dto.Name, cancellationToken);
            if (specialization is null)
            {
                specialization = new Specialization { Name = dto.Name };
                context.Specializations.Add(specialization);
                await context.SaveChangesAsync(cancellationToken);
                specializationsAdded++;
            }
            specializationIds.Add(specialization.Id);
        }

        var clientsAdded = 0;
        var clientIds = new List<int>(batch.Clients.Count);
        foreach (var dto in batch.Clients)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var created = await clients.Create(dto.ToEditDto());
            clientIds.Add(created.Id);
            clientsAdded++;
        }

        var trainersAdded = 0;
        var trainerIds = new List<int>(batch.Trainers.Count);
        foreach (var dto in batch.Trainers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var created = await trainers.Create(dto.ToEditDto(specializationIds[dto.SpecializationIndex]));
            trainerIds.Add(created.Id);
            trainersAdded++;
        }

        var lessonsAdded = 0;
        foreach (var dto in batch.Lessons)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await lessons.Create(dto.ToEditDto(clientIds[dto.ClientIndex], trainerIds[dto.TrainerIndex]));
            lessonsAdded++;
        }

        await transaction.CommitAsync(cancellationToken);
        return new BatchImportResult(true, specializationsAdded, clientsAdded, trainersAdded, lessonsAdded);
    }
}
