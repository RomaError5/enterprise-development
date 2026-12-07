using FitnessClub.Contracts.Generation;
using FitnessClub.Contracts.Interfaces;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace FitnessClub.Api.Grpc;

/// <summary>
/// gRPC-приём сгенерированных контрактов
/// </summary>
/// <param name="importer">Импортер пакетов сгенерированных данных</param>
/// <param name="logger">Логгер</param>
public sealed class GenerationIngestionService(
    IGeneratedDataImporter importer,
    ILogger<GenerationIngestionService> logger)
    : GenerationIngestion.GenerationIngestionBase
{
    /// <summary>
    /// Обработка потока пакетов
    /// </summary>
    /// <param name="requestStream">Поток пакетов от генератора</param>
    /// <param name="context">Контекст вызова</param>
    /// <returns>Сводка по принятому потоку</returns>
    public override async Task<IngestionSummary> IngestBatches(
        IAsyncStreamReader<GeneratedDataBatch> requestStream, ServerCallContext context)
    {
        var summary = new IngestionSummary();

        await foreach (var batch in requestStream.ReadAllAsync(context.CancellationToken))
        {
            summary.BatchesReceived++;
            try
            {
                var result = await importer.ImportAsync(batch, context.CancellationToken);
                if (result.Imported)
                {
                    summary.BatchesImported++;
                    summary.SpecializationsAdded += result.SpecializationsAdded;
                    summary.ClientsAdded += result.ClientsAdded;
                    summary.TrainersAdded += result.TrainersAdded;
                    summary.LessonsAdded += result.LessonsAdded;
                    logger.LogInformation(
                        "Пакет {MessageId} сохранён: специализаций {Specializations}, клиентов {Clients}, тренеров {Trainers}, занятий {Lessons}.",
                        batch.MessageId, result.SpecializationsAdded, result.ClientsAdded,
                        result.TrainersAdded, result.LessonsAdded);
                }
                else
                {
                    summary.BatchesSkipped++;
                    logger.LogInformation("Пакет {MessageId} уже обработан, пропуск.", batch.MessageId);
                }
            }
            catch (Exception exception) when (exception is ValidationException
                or ArgumentException
                or InvalidOperationException
                or KeyNotFoundException
                or DbUpdateException)
            {
                summary.BatchesFailed++;
                logger.LogWarning(exception, "Пакет {MessageId} отклонён: {ErrorType}.",
                    batch.MessageId, exception.GetType().Name);
            }
        }

        return summary;
    }
}
