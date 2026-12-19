using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.Json;
using FitnessClub.Contracts.Dto;
using FitnessClub.Tests.Infrastructure;

namespace FitnessClub.Tests.ClientHost;

/// <summary>
/// Интеграционные тесты клиентского приложения
/// </summary>
[Collection("PostgreSql")]
public class ClientProxyTests(PostgresFixture postgres)
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Корневой запрос возвращает index.html клиентского приложения
    /// </summary>
    [Fact]
    public async Task ClientHost_ServesBlazorApplication()
    {
        using var http = CreateClient();

        using var response = await http.GetAsync("", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.MediaType);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("FitnessClub", html);
        Assert.Contains("blazor.webassembly.js", html);
    }

    /// <summary>
    /// Статические файлы фреймворка Blazor WebAssembly доступны через ClientHost
    /// </summary>
    [Fact]
    public async Task ClientHost_ServesWasmFrameworkFiles()
    {
        using var http = CreateClient();

        using var response = await http.GetAsync("_framework/blazor.webassembly.js", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Health-эндпоинт оркестратора отвечает на /health
    /// </summary>
    [Fact]
    public async Task ClientHost_HealthEndpoint_RespondsHealthy()
    {
        using var http = CreateClient();

        using var response = await http.GetAsync("health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Healthy", body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Запросы /api/** проксируются в REST API: возвращаются seed-специализации
    /// </summary>
    [Fact]
    public async Task ClientHost_ProxiesApiRequests_ToRestApi()
    {
        using var http = CreateClient();

        var specializations = await http.GetFromJsonAsync<List<SpecializationDto>>("api/specializations", _jsonOptions, cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(specializations);
        Assert.NotEmpty(specializations);
        Assert.All(specializations, s => Assert.False(string.IsNullOrWhiteSpace(s.Name)));
    }

    /// <summary>
    /// Прокси передаёт POST в API: создание специализации через клиентский origin
    /// </summary>
    [Fact]
    public async Task ClientHost_ProxiesApiPostRequests_ToRestApi()
    {
        using var http = CreateClient();

        var name = $"Тест специализации {Guid.NewGuid():N}";
        using var response = await http.PostAsJsonAsync("api/specializations", new SpecializationEditDto { Name = name }, _jsonOptions, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SpecializationDto>(_jsonOptions, cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(created);
        Assert.Equal(name, created!.Name);
    }

    private HttpClient CreateClient()
    {
        var address = postgres.GetClientAddressAsync().GetAwaiter().GetResult();
        return new HttpClient { BaseAddress = address };
    }
}
