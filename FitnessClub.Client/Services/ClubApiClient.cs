using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FitnessClub.Contracts.Dto;

namespace FitnessClub.Client.Services;

/// <summary>
/// Типизированная обёртка REST API фитнес-клуба: CRUD-операции и аналитические запросы.
/// Запросы идут на относительные пути того же origin — их проксирует ClientHost (YARP).
/// Ошибки сервера (ProblemDetails) превращаются в <see cref="ApiException"/> с понятным текстом.
/// </summary>
public sealed class ClubApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        // API сериализует enum-ы строками (JsonStringEnumConverter на сервере)
        Converters = { new JsonStringEnumConverter() },
    };

    // ─── Специализации ───

    public Task<IReadOnlyList<SpecializationDto>> GetSpecializationsAsync() =>
        GetAsync<IReadOnlyList<SpecializationDto>>("api/specializations");

    public Task<SpecializationDto> CreateSpecializationAsync(SpecializationEditDto dto) =>
        SendAsync<SpecializationDto>(HttpMethod.Post, "api/specializations", dto);

    public Task<SpecializationDto> UpdateSpecializationAsync(int id, SpecializationEditDto dto) =>
        SendAsync<SpecializationDto>(HttpMethod.Put, $"api/specializations/{id}", dto);

    public Task DeleteSpecializationAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"api/specializations/{id}");

    // ─── Клиенты ───

    public Task<IReadOnlyList<ClientDto>> GetClientsAsync() =>
        GetAsync<IReadOnlyList<ClientDto>>("api/clients");

    public Task<ClientDto> CreateClientAsync(ClientEditDto dto) =>
        SendAsync<ClientDto>(HttpMethod.Post, "api/clients", dto);

    public Task<ClientDto> UpdateClientAsync(int id, ClientEditDto dto) =>
        SendAsync<ClientDto>(HttpMethod.Put, $"api/clients/{id}", dto);

    public Task DeleteClientAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"api/clients/{id}");

    // ─── Тренеры ───

    public Task<IReadOnlyList<TrainerDto>> GetTrainersAsync() =>
        GetAsync<IReadOnlyList<TrainerDto>>("api/trainers");

    public Task<TrainerDto> CreateTrainerAsync(TrainerEditDto dto) =>
        SendAsync<TrainerDto>(HttpMethod.Post, "api/trainers", dto);

    public Task<TrainerDto> UpdateTrainerAsync(int id, TrainerEditDto dto) =>
        SendAsync<TrainerDto>(HttpMethod.Put, $"api/trainers/{id}", dto);

    public Task DeleteTrainerAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"api/trainers/{id}");

    // ─── Занятия ───

    public Task<IReadOnlyList<LessonDto>> GetLessonsAsync() =>
        GetAsync<IReadOnlyList<LessonDto>>("api/lessons");

    public Task<LessonDto> CreateLessonAsync(LessonEditDto dto) =>
        SendAsync<LessonDto>(HttpMethod.Post, "api/lessons", dto);

    public Task<LessonDto> UpdateLessonAsync(int id, LessonEditDto dto) =>
        SendAsync<LessonDto>(HttpMethod.Put, $"api/lessons/{id}", dto);

    public Task DeleteLessonAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"api/lessons/{id}");

    // ─── Аналитика (вариант 53) ───

    public Task<IReadOnlyList<TrainerDto>> GetExperiencedTrainersAsync(int minYears) =>
        GetAsync<IReadOnlyList<TrainerDto>>($"api/analytics/trainers/experienced?minYears={minYears}");

    public Task<IReadOnlyList<ClientDto>> GetClientsWithExpiredSubscriptionAsync() =>
        GetAsync<IReadOnlyList<ClientDto>>("api/analytics/clients/expired-subscription");

    public Task<HallAvailabilityDto> CheckHallAvailabilityAsync(string hall, DateTime time) =>
        GetAsync<HallAvailabilityDto>($"api/analytics/halls/availability?hall={Uri.EscapeDataString(hall)}&time={Uri.EscapeDataString(time.ToString("O"))}");

    public Task<IReadOnlyList<LessonDto>> GetHallLessonsAsync(string hall) =>
        GetAsync<IReadOnlyList<LessonDto>>($"api/analytics/halls/lessons?hall={Uri.EscapeDataString(hall)}");

    public Task<IReadOnlyList<PopularTrainerDto>> GetTopTrainersAsync(int count) =>
        GetAsync<IReadOnlyList<PopularTrainerDto>>($"api/analytics/trainers/top?count={count}");

    // ─── Транспорт ───

    private async Task<T> GetAsync<T>(string requestUri)
    {
        using var response = await http.GetAsync(requestUri, HttpCompletionOption.ResponseHeadersRead);
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string requestUri, object dto)
    {
        using var response = await http.SendAsync(new HttpRequestMessage(method, requestUri)
        {
            Content = JsonContent.Create(dto, options: JsonOptions),
        });
        await EnsureSuccessAsync(response);
        return (await response.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    private async Task SendAsync(HttpMethod method, string requestUri)
    {
        using var response = await http.SendAsync(new HttpRequestMessage(method, requestUri));
        await EnsureSuccessAsync(response);
    }

    /// <summary>
    /// Превращает неуспешный ответ в ApiException с текстом из ProblemDetails
    /// </summary>
    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = await TryReadProblemDetailsAsync(response)
            ?? $"Сервер вернул {(int)response.StatusCode} {response.StatusCode}.";

        throw new ApiException(message, (int)response.StatusCode);
    }

    private static async Task<string?> TryReadProblemDetailsAsync(HttpResponseMessage response)
    {
        try
        {
            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var root = document.RootElement;

            var parts = new List<string>();

            if (root.TryGetProperty("title", out var title)
                && title.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(title.GetString()))
            {
                parts.Add(title.GetString()!);
            }

            if (root.TryGetProperty("errors", out var errors)
                && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in errors.EnumerateObject())
                {
                    if (field.Value.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (var item in field.Value.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(item.GetString())
                            && !parts.Contains(item.GetString()))
                        {
                            parts.Add(item.GetString()!);
                        }
                    }
                }
            }

            return parts.Count > 0 ? string.Join("; ", parts) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
