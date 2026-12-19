// FitnessClub.AppHost — оркестратор .NET Aspire: топология запуска описана как код
// Поднимает PostgreSQL в контейнере с постоянным именованным томом (WithDataVolume),
// регистрирует базу fitnessclub и запускает REST API, ожидая готовности БД (WaitFor)
// Запуск (F5 или dotnet run): открывается дашборд Aspire с ресурсами postgres / fitnessclub / api / generator


var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();

var db = postgres.AddDatabase("fitnessclub");

var api = builder.AddDotnetProject("api", Path.Combine("..", "FitnessClub.Api", "FitnessClub.Api.csproj"))
    .WithReference(db)
    .WaitFor(db);

builder.AddDotnetProject("generator", Path.Combine("..", "FitnessClub.Generator", "FitnessClub.Generator.csproj"))
    .WithReference(api)
    .WaitFor(api);

builder.Build().Run();
