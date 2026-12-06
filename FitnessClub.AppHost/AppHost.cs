var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();

var db = postgres.AddDatabase("fitnessclub");

builder.AddDotnetProject("api", Path.Combine("..", "FitnessClub.Api", "FitnessClub.Api.csproj"))
    .WithReference(db)
    .WaitFor(db);

builder.Build().Run();
