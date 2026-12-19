namespace FitnessClub.Client.Services;

/// <summary>
/// Ошибка обращения к REST API: HTTP-статус и сообщение из ProblemDetails
/// </summary>
public sealed class ApiException(string message, int statusCode) : Exception(message)
{
    /// <summary>
    /// HTTP-статус ответа сервера
    /// </summary>
    public int StatusCode { get; } = statusCode;
}
