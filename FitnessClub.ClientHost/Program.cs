// FitnessClub.ClientHost — ASP.NET Core хост клиентского приложения Blazor WebAssembly.
// Раздаёт статические файлы клиента (index.html, _framework/*) и проксирует запросы /api/*
// в REST API через YARP: браузер общается с одним origin, CORS не нужен.
// Адрес API приходит переменной окружения ApiEndpoint из AppHost; при запуске без
// оркестратора используется настройка из appsettings.json (ApiEndpoint по умолчанию — http://localhost:5297).

using FitnessClub.ServiceDefaults;
using Microsoft.AspNetCore.StaticFiles;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

var apiEndpoint = builder.Configuration["ApiEndpoint"]
    ?? throw new InvalidOperationException(
        "Не задан адрес API: запустите ClientHost через AppHost (Aspire передаёт ApiEndpoint) "
        + "или укажите 'ApiEndpoint' в appsettings.json.");

var routes = new[]
{
    new RouteConfig
    {
        RouteId = "api",
        ClusterId = "api",
        Match = new RouteMatch { Path = "/api/{**catch-all}" },
    },
};

var clusters = new[]
{
    new ClusterConfig
    {
        ClusterId = "api",
        Destinations = new Dictionary<string, DestinationConfig>
        {
            ["api"] = new DestinationConfig { Address = apiEndpoint },
        },
    },
};

builder.Services.AddReverseProxy().LoadFromMemory(routes, clusters);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}

var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".pdb"] = "application/octet-stream";
contentTypeProvider.Mappings[".dat"] = "application/octet-stream";

app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = contentTypeProvider });

app.MapReverseProxy();

if (!app.Environment.IsDevelopment())
{
    app.MapGet("/health", () => Results.Text("Healthy", "text/plain"));
}
app.MapDefaultEndpoints();

app.MapFallbackToFile("index.html");

app.Run();
