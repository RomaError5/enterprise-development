using FitnessClub.Contracts.Dto;
using Google.Protobuf.WellKnownTypes;

namespace FitnessClub.Contracts.Generation;

/// <summary>
/// Преобразования между сообщениями gRPC-протокола генерации и edit-DTO сервера
/// </summary>
public static class ProtoMappingExtensions
{
    /// <summary>
    /// Дата без часового пояса - protobuf Timestamp
    /// </summary>
    public static Timestamp ToTimestamp(this DateTime value) =>
        Timestamp.FromDateTime(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    /// <summary>
    /// protobuf Timestamp - дата без часового пояса
    /// </summary>
    public static DateTime ToUnspecifiedDateTime(this Timestamp value) =>
        DateTime.SpecifyKind(value.ToDateTime(), DateTimeKind.Unspecified);

    /// <summary>
    /// Маппинг пола протокола в доменный enum
    /// </summary>
    public static FitnessClub.Domain.Enums.Gender ToDomainGender(this Gender gender) => gender switch
    {
        Gender.Male => FitnessClub.Domain.Enums.Gender.Male,
        Gender.Female => FitnessClub.Domain.Enums.Gender.Female,
        _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, "Неизвестное значение пола"),
    };

    /// <summary>
    /// Клиент пакета - edit-DTO
    /// </summary>
    public static ClientEditDto ToEditDto(this UpsertClient client) => new()
    {
        PassportNumber = client.PassportNumber,
        FullName = client.FullName,
        Gender = client.Gender.ToDomainGender(),
        BirthDate = RequiredTime(client.BirthDate, "дата рождения"),
        Phone = client.Phone,
        SubscriptionStart = RequiredTime(client.SubscriptionStart, "дата начала абонемента"),
        SubscriptionEnd = RequiredTime(client.SubscriptionEnd, "дата окончания абонемента"),
    };

    /// <summary>
    /// Тренер пакета - edit-DTO с уже сопоставленным идентификатором специализации
    /// </summary>
    public static TrainerEditDto ToEditDto(this UpsertTrainer trainer, int specializationId) => new()
    {
        PassportNumber = trainer.PassportNumber,
        FullName = trainer.FullName,
        Gender = trainer.Gender.ToDomainGender(),
        BirthDate = RequiredTime(trainer.BirthDate, "дата рождения"),
        SpecializationId = specializationId,
        ExperienceYears = trainer.ExperienceYears,
    };

    /// <summary>
    /// Занятие пакета - edit-DTO с уже сопоставленными идентификаторами клиента и тренера
    /// </summary>
    public static LessonEditDto ToEditDto(this UpsertLesson lesson, int clientId, int trainerId) => new()
    {
        ClientId = clientId,
        TrainerId = trainerId,
        DateStart = RequiredTime(lesson.DateStart, "дата и время начала"),
        DateEnd = RequiredTime(lesson.DateEnd, "дата и время окончания"),
        Hall = string.IsNullOrEmpty(lesson.Hall) ? null : lesson.Hall,
        IsTrial = lesson.IsTrial,
    };

    private static DateTime RequiredTime(Timestamp? value, string field) =>
        value is { } timestamp
            ? timestamp.ToUnspecifiedDateTime()
            : throw new InvalidOperationException($"Не заполнено поле пакета: {field}");
}
