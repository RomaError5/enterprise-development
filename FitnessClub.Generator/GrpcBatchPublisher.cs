using FitnessClub.Contracts.Generation;
using Grpc.Net.Client;

namespace FitnessClub.Generator;

/// <summary>
/// Отправляет пакеты серверу клиентским gRPC-потоком
/// </summary>
/// <param name="endpoint">Адрес gRPC-сервера (HTTP/2)</param>
/// <param name="logger">Логгер</param>
public sealed class GrpcBatchPublisher(string endpoint, ILogger<GrpcBatchPublisher> logger) : IAsyncDisposable
{
    private GrpcChannel? _channel;

    /// <summary>
    /// Открывает клиентский поток, записывает пакеты с паузой interval между ними и ждёт сводку сервера
    /// </summary>
    /// <param name="batches">Пакеты для отправки</param>
    /// <param name="interval">Пауза между пакетами в потоке</param>
    /// <param name="cancellationToken">Токен отмены</param>
    /// <returns>Сводка сервера по потоку пакетов</returns>
    public async Task<IngestionSummary> IngestAsync(
        IReadOnlyList<GeneratedDataBatch> batches, TimeSpan interval, CancellationToken cancellationToken)
    {
        var retrySeconds = 1;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (_channel is null)
                {
                    _channel = GrpcChannel.ForAddress(endpoint);
                    logger.LogInformation("Подключение к gRPC-серверу {Endpoint}.", endpoint);
                }

                var client = new GenerationIngestion.GenerationIngestionClient(_channel);
                var call = client.IngestBatches(cancellationToken: cancellationToken);

                for (var index = 0; index < batches.Count; index++)
                {
                    if (index > 0 && interval > TimeSpan.Zero)
                    {
                        await Task.Delay(interval, cancellationToken);
                    }
                    await call.RequestStream.WriteAsync(batches[index], cancellationToken);
                }
                await call.RequestStream.CompleteAsync();

                var summary = await call;
                logger.LogInformation(
                    "Сервер обработал поток: получено {Received}, сохранено {Imported}, пропущено {Skipped}, отклонено {Failed}.",
                    summary.BatchesReceived, summary.BatchesImported, summary.BatchesSkipped, summary.BatchesFailed);
                return summary;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Отправка потока не завершена ({ErrorType}); повтор через {Seconds} с.",
                    exception.GetType().Name, retrySeconds);
                await DisposeAsync();
                await Task.Delay(TimeSpan.FromSeconds(retrySeconds), cancellationToken);
                retrySeconds = Math.Min(retrySeconds * 2, 30);
            }
        }
    }

    /// <summary>
    /// Закрывает канал gRPC
    /// </summary>
    public ValueTask DisposeAsync()
    {
        _channel?.Dispose();
        _channel = null;
        return ValueTask.CompletedTask;
    }
}
