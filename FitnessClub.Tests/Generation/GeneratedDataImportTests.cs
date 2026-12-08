using FitnessClub.Contracts.Generation;
using FitnessClub.Contracts.Interfaces;
using FitnessClub.Generator;
using FitnessClub.Infrastructure.PostgreSql.Data;
using FitnessClub.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitnessClub.Tests.Generation;

/// <summary>
/// Интеграционные тесты импорта сгенерированных пакетов
/// </summary>
[Collection("PostgreSql")]
public class GeneratedDataImportTests(PostgresFixture postgres)
{
    /// <summary>
    /// Проверка: ссылки пакета ремапятся на идентификаторы базы, параллельная доставка одного пакета сохраняет данные один раз
    /// </summary>
    [Fact]
    public async Task ImportShouldRemapReferencesAndDeduplicateConcurrentDeliveries()
    {
        await using var database = await GenerationTestDatabase.CreateAsync(await postgres.GetConnectionStringAsync());
        var token = TestContext.Current.CancellationToken;

        List<string> existingSpecializationNames;
        await using (var context = database.CreateContext())
        {
            existingSpecializationNames = await context.Specializations
                .Select(s => s.Name).ToListAsync(token);
        }

        var batch = new ClubDataGenerator(53).CreateBatch(3, SeedData.SeedDate.Date);

        await using var first = database.Services.CreateAsyncScope();
        await using var second = database.Services.CreateAsyncScope();
        var results = await Task.WhenAll(
            first.ServiceProvider.GetRequiredService<IGeneratedDataImporter>().ImportAsync(batch, token),
            second.ServiceProvider.GetRequiredService<IGeneratedDataImporter>().ImportAsync(batch, token));

        Assert.Single(results, imported => imported.Imported);
        Assert.Single(results, imported => !imported.Imported);

        await using var verification = database.CreateContext();
        Assert.Equal(existingSpecializationNames.Union(batch.Specializations.Select(s => s.Name)).Count(),
            await verification.Specializations.CountAsync(token));
        Assert.Equal(13, await verification.Clients.CountAsync(token));
        Assert.Equal(13, await verification.Trainers.CountAsync(token));
        Assert.Equal(22, await verification.Lessons.CountAsync(token));
        Assert.Equal(Guid.Parse(batch.MessageId),
            (await verification.ProcessedGenerationBatches.SingleAsync(token)).Id);

        var passports = batch.Clients.Select(c => c.PassportNumber).ToList();
        var stored = await verification.Lessons
            .Include(l => l.Client)
            .Include(l => l.Trainer).ThenInclude(t => t.Specialization)
            .Where(l => passports.Contains(l.Client.PassportNumber))
            .ToListAsync(token);
        Assert.Equal(batch.Lessons.Count, stored.Count);
        foreach (var lesson in stored)
        {
            var batchLesson = Assert.Single(batch.Lessons, l =>
                batch.Clients[l.ClientIndex].PassportNumber == lesson.Client.PassportNumber
                && batch.Trainers[l.TrainerIndex].PassportNumber == lesson.Trainer.PassportNumber
                && l.DateStart.ToUnspecifiedDateTime() == lesson.DateStart
                && l.DateEnd.ToUnspecifiedDateTime() == lesson.DateEnd);
            Assert.Equal(
                batch.Specializations[batch.Trainers[batchLesson.TrainerIndex].SpecializationIndex].Name,
                lesson.Trainer.Specialization.Name);
        }
    }

    /// <summary>
    /// Проверка: тот же набор записей с новым MessageId отклоняется уникальными ключами базы и откатывается целиком
    /// </summary>
    [Fact]
    public async Task ReusedPassportInNewMessageShouldRollBackWithoutChangingExistingData()
    {
        await using var database = await GenerationTestDatabase.CreateAsync(await postgres.GetConnectionStringAsync());
        var token = TestContext.Current.CancellationToken;
        var batch = new ClubDataGenerator(53).CreateBatch(2, SeedData.SeedDate.Date);

        await using (var first = database.Services.CreateAsyncScope())
        {
            var result = await first.ServiceProvider.GetRequiredService<IGeneratedDataImporter>()
                .ImportAsync(batch, token);
            Assert.True(result.Imported);
        }

        var conflicting = CloneWithNewMessageId(batch);
        await using (var second = database.Services.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => second.ServiceProvider
                .GetRequiredService<IGeneratedDataImporter>().ImportAsync(conflicting, token));
        }

        await using var context = database.CreateContext();
        Assert.Equal(12, await context.Clients.CountAsync(token));
        Assert.Equal(12, await context.Trainers.CountAsync(token));
        Assert.Equal(20, await context.Lessons.CountAsync(token));
        Assert.Equal(Guid.Parse(batch.MessageId),
            (await context.ProcessedGenerationBatches.SingleAsync(token)).Id);
    }

    /// <summary>
    /// Проверка: сбой на середине пакета откатывает всю транзакцию и позволяет повторить импорт после устранения проблемы
    /// </summary>
    [Fact]
    public async Task DatabaseFailureShouldRollBackWholeBatchAndAllowRetry()
    {
        await using var database = await GenerationTestDatabase.CreateAsync(await postgres.GetConnectionStringAsync());
        var token = TestContext.Current.CancellationToken;
        await using var context = database.CreateContext();
        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Lessons" ADD CONSTRAINT "RejectGeneratedTestData" CHECK ("Id" < 100)
            """, token);

        await context.Database.ExecuteSqlRawAsync("""
            SELECT setval(pg_get_serial_sequence('"Lessons"', 'Id'), 100, false)
            """, token);

        var batch = new ClubDataGenerator(53).CreateBatch(2, SeedData.SeedDate.Date);
        await using (var failed = database.Services.CreateAsyncScope())
        {
            await Assert.ThrowsAsync<Microsoft.EntityFrameworkCore.DbUpdateException>(() => failed.ServiceProvider
                .GetRequiredService<IGeneratedDataImporter>().ImportAsync(batch, token));
        }

        Assert.Equal(10, await context.Clients.CountAsync(token));
        Assert.Equal(10, await context.Trainers.CountAsync(token));
        Assert.Equal(16, await context.Lessons.CountAsync(token));
        Assert.Empty(await context.ProcessedGenerationBatches.ToListAsync(token));

        await context.Database.ExecuteSqlRawAsync("""
            ALTER TABLE "Lessons" DROP CONSTRAINT "RejectGeneratedTestData"
            """, token);

        await using var retry = database.Services.CreateAsyncScope();
        var result = await retry.ServiceProvider.GetRequiredService<IGeneratedDataImporter>()
            .ImportAsync(batch, token);
        Assert.True(result.Imported);
        Assert.Equal(12, await context.Clients.CountAsync(token));
        Assert.Equal(20, await context.Lessons.CountAsync(token));
    }

    private static GeneratedDataBatch CloneWithNewMessageId(GeneratedDataBatch batch)
    {
        var clone = new GeneratedDataBatch
        {
            MessageId = Guid.NewGuid().ToString(),
            Version = batch.Version,
        };
        clone.Specializations.AddRange(batch.Specializations);
        clone.Clients.AddRange(batch.Clients);
        clone.Trainers.AddRange(batch.Trainers);
        clone.Lessons.AddRange(batch.Lessons);
        return clone;
    }
}
