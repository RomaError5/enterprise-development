using Microsoft.Extensions.Options;

namespace FitnessClub.Generator;

/// <summary>
/// Цикл генерации: создаёт пакеты и отправляет их серверу, после отправки заданного числа пакетов останавливает приложение
/// </summary>
/// <param name="generator">Генератор данных</param>
/// <param name="publisher">gRPC-отправитель пакетов</param>
/// <param name="options">Настройки генерации</param>
/// <param name="lifetime">Управление временем жизни приложения</param>
public sealed class GeneratorWorker(
    ClubDataGenerator generator,
    GrpcBatchPublisher publisher,
    IOptions<GeneratorOptions> options,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    /// <summary>
    /// Отправка пакетов
    /// </summary>
    /// <param name="stoppingToken">Токен остановки приложения</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        try
        {
            if (settings.BatchCount > 0)
            {
                var batches = Enumerable.Range(0, settings.BatchCount)
                    .Select(_ => generator.CreateBatch(settings.BatchSize, DateTime.Now))
                    .ToList();

                await publisher.IngestAsync(batches, TimeSpan.FromSeconds(settings.IntervalSeconds), stoppingToken);
            }
            else
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    var batch = generator.CreateBatch(settings.BatchSize, DateTime.Now);
                    await publisher.IngestAsync([batch], TimeSpan.Zero, stoppingToken);
                    await Task.Delay(TimeSpan.FromSeconds(settings.IntervalSeconds), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            lifetime.StopApplication();
        }
    }
}
