using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Google.Protobuf.WellKnownTypes;

namespace FitnessClub.Contracts.Generation;

/// <summary>
/// Проверяет пакет сгенерированных данных до записи в базу: версию протокола
/// </summary>
public static partial class GeneratedDataValidator
{
    [GeneratedRegex(@"^\d{4}\s\d{6}$")]
    private static partial Regex PassportRegex();

    /// <summary>
    /// Валидирует пакет целиком; при нарушении выбрасывает <see cref="ValidationException"/>
    /// </summary>
    public static void Validate(GeneratedDataBatch batch)
    {
        if (!Guid.TryParse(batch.MessageId, out var messageId) || messageId == Guid.Empty
            || batch.Version != GenerationContract.CurrentVersion)
        {
            throw new ValidationException("Не указан идентификатор пакета или не поддерживается его версия.");
        }

        ValidateItems(batch.Specializations, "специализации");
        ValidateItems(batch.Clients, "клиенты");
        ValidateItems(batch.Trainers, "тренеры");
        ValidateItems(batch.Lessons, "занятия");

        foreach (var trainer in batch.Trainers)
        {
            ValidateReference(trainer.SpecializationIndex, batch.Specializations.Count, "специализация");
        }
        foreach (var lesson in batch.Lessons)
        {
            ValidateReference(lesson.ClientIndex, batch.Clients.Count, "клиент");
            ValidateReference(lesson.TrainerIndex, batch.Trainers.Count, "тренер");
        }

        foreach (var specialization in batch.Specializations)
        {
            ValidateLength(specialization.Name, "Название специализации", 100);
        }
        foreach (var client in batch.Clients)
        {
            ValidatePerson(client.PassportNumber, client.FullName, client.Phone);
            ValidateRequired(client.BirthDate, "Дата рождения");
            ValidateRequired(client.SubscriptionStart, "Дата начала абонемента");
            if (client.SubscriptionEnd is not { } subscriptionEnd)
            {
                throw new ValidationException("Дата окончания абонемента обязательна");
            }
            if (subscriptionEnd.ToDateTime() <= client.SubscriptionStart.ToDateTime())
            {
                throw new ValidationException("Дата начала абонемента не может быть позже даты окончания");
            }
        }
        foreach (var trainer in batch.Trainers)
        {
            ValidatePerson(trainer.PassportNumber, trainer.FullName, phone: null);
            ValidateRequired(trainer.BirthDate, "Дата рождения");
            if (trainer.ExperienceYears is < 0 or > 100)
            {
                throw new ValidationException("Стаж должен быть в диапазоне от 0 до 100");
            }
        }
        foreach (var lesson in batch.Lessons)
        {
            ValidateRequired(lesson.DateStart, "Дата и время начала занятия");
            if (lesson.DateEnd is not { } dateEnd)
            {
                throw new ValidationException("Дата и время окончания занятия обязательны");
            }
            if (dateEnd.ToDateTime() <= lesson.DateStart.ToDateTime())
            {
                throw new ValidationException("Дата окончания занятия должна быть позже даты начала");
            }
            if (lesson.Hall.Length > 100)
            {
                throw new ValidationException("Название зала не должно превышать 100 символов");
            }
        }
    }

    private static void ValidateItems<T>(Google.Protobuf.Collections.RepeatedField<T> items, string name)
        where T : class
    {
        if (items.Count is < 1 or > GenerationContract.MaxItemsPerCollection)
        {
            throw new ValidationException(
                $"В коллекции «{name}» должно быть от 1 до {GenerationContract.MaxItemsPerCollection} записей.");
        }
    }

    private static void ValidateReference(int index, int count, string name)
    {
        if (index < 0 || index >= count)
        {
            throw new ValidationException($"В пакете не найдена связанная запись: {name}.");
        }
    }

    private static void ValidatePerson(string passportNumber, string fullName, string? phone)
    {
        if (!PassportRegex().IsMatch(passportNumber))
        {
            throw new ValidationException("Номер паспорта должен быть в формате '1234 567890'");
        }
        ValidateLength(fullName, "ФИО", 150);
        if (phone is { } value && value.Length is < 1 or > 20)
        {
            throw new ValidationException("Телефон должен содержать от 1 до 20 символов");
        }
    }

    private static void ValidateLength(string value, string field, int maxLength)
    {
        if (value.Length is < 1)
        {
            throw new ValidationException($"{field} обязательно");
        }
        if (value.Length > maxLength)
        {
            throw new ValidationException($"{field} не должно превышать {maxLength} символов");
        }
    }

    private static void ValidateRequired(Timestamp? value, string field)
    {
        if (value is null)
        {
            throw new ValidationException($"{field} обязательно");
        }
    }
}
