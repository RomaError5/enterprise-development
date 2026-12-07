using FitnessClub.Generator;
using Microsoft.Extensions.Options;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddOptions<GeneratorOptions>()
    .BindConfiguration("Generator")
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddSingleton(provider => new ClubDataGenerator(
    provider.GetRequiredService<IOptions<GeneratorOptions>>().Value.Seed));

builder.Services.AddSingleton(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var endpoint = configuration["services:api:https:0"]
        ?? configuration["services:api:http:0"]
        ?? configuration["Api:GrpcAddress"]
        ?? throw new InvalidOperationException(
            "Не найден адрес gRPC-сервера: запустите генератор через AppHost (Aspire передаёт services:api:*) или задайте 'Api:GrpcAddress'.");

    return new GrpcBatchPublisher(endpoint, provider.GetRequiredService<ILogger<GrpcBatchPublisher>>());
});

builder.Services.AddHostedService<GeneratorWorker>();

await builder.Build().RunAsync();
