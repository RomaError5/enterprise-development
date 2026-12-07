// FitnessClub.Api — точка сборки REST-приложения (ASP.NET Core)
// При старте: ServiceDefaults (телеметрия, health-checks), подключение PostgreSQL через
// Aspire-интеграцию, регистрация репозиториев и сервисов, Swagger с XML-комментариями
// всех сборок решения, автоматическое применение миграций с seed-данными,
// а также gRPC-сервис приёма сгенерированных контрактов (лаба №4)

using FitnessClub.Api.Grpc;
using FitnessClub.Api.Infrastructure;
using FitnessClub.Application;
using FitnessClub.Contracts.Interfaces;
using FitnessClub.Infrastructure.PostgreSql;
using FitnessClub.Infrastructure.PostgreSql.Data;
using FitnessClub.Infrastructure.PostgreSql.Generation;
using FitnessClub.ServiceDefaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Npgsql;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddNpgsqlDbContext<FitnessClubDbContext>("fitnessclub");
builder.Services.AddPostgreSqlRepositories();

// CRUD- и аналитические сервисы
builder.Services.AddApplicationServices();

// gRPC-сервер и атомарный импортер пакетов
builder.Services.AddScoped<IGeneratedDataImporter, PostgreSqlGeneratedDataImporter>();
builder.Services.AddGrpc();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

// Swagger с XML-комментариями всех сборок решения
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "FitnessClub API",
        Version = "v1",
        Description = "REST API фитнес-клуба: CRUD-операции и аналитика",
    });

    foreach (var xmlFile in Directory.GetFiles(AppContext.BaseDirectory, "*.xml"))
    {
        options.IncludeXmlComments(xmlFile);
    }
});

// Глобальный обработчик ошибок
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Заполнение БД тестовыми данными
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FitnessClubDbContext>();
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            break;
        }
        catch (NpgsqlException) when (attempt < 3)
        {
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.MapControllers();
app.MapGrpcService<GenerationIngestionService>();
app.MapDefaultEndpoints();
app.Run();
