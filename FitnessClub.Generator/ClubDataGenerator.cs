using Bogus;
using FitnessClub.Contracts.Generation;

namespace FitnessClub.Generator;

/// <summary>
/// Генерирует пакеты контрактов без доступа к API, доменным классам и базе данных
/// </summary>
public sealed class ClubDataGenerator
{
    private readonly Faker _faker;
    private readonly HashSet<string> _passportNumbers = [];

    /// <summary>
    /// Создаёт генератор; seed делает данные воспроизводимыми
    /// </summary>
    /// <param name="seed">Seed генератора случайных чисел</param>
    public ClubDataGenerator(int? seed = null)
    {
        _faker = new Faker("ru");
        if (seed is { } value)
        {
            _faker.Random = new Randomizer(value);
        }
    }

    /// <summary>
    /// Собирает пакет: ссылки внутри пакета - индексы списков, идентификаторы базы назначает только сервер
    /// </summary>
    /// <param name="size">Число записей каждой сущности</param>
    /// <param name="now">Опорная дата для дат рождения, абонементов и занятий</param>
    /// <returns>Пакет сгенерированных контрактов</returns>
    public GeneratedDataBatch CreateBatch(int size, DateTime now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, GenerationContract.MinBatchSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(size, GenerationContract.MaxBatchSize);

        var today = DateOnly.FromDateTime(now);
        string[] activities = ["Йога", "Пилатес", "Бокс", "Плавание", "Стретчинг", "Кроссфит"];

        var batch = new GeneratedDataBatch
        {
            MessageId = Guid.NewGuid().ToString(),
            Version = GenerationContract.CurrentVersion,
        };

        for (var index = 0; index < size; index++)
        {
            batch.Specializations.Add(new UpsertSpecialization { Name = _faker.PickRandom(activities) });

            var clientGender = _faker.PickRandom<Gender>();
            var subscriptionStart = today.AddDays(-_faker.Random.Int(1, 30));
            batch.Clients.Add(new UpsertClient
            {
                PassportNumber = CreatePassportNumber(),
                FullName = CreateName(clientGender),
                Gender = clientGender,
                BirthDate = ToTimestamp(today.AddYears(-_faker.Random.Int(18, 70)).AddDays(-_faker.Random.Int(0, 364)).ToDateTime(TimeOnly.MinValue)),
                Phone = _faker.Phone.PhoneNumber("+7 (9##) ###-##-##"),
                SubscriptionStart = ToTimestamp(subscriptionStart.ToDateTime(TimeOnly.MinValue)),
                SubscriptionEnd = ToTimestamp(subscriptionStart
                    .AddDays(_faker.Random.Int(31, 365))
                    .ToDateTime(TimeOnly.MinValue)),
            });

            var trainerGender = _faker.PickRandom<Gender>();
            var age = _faker.Random.Int(23, 65);
            batch.Trainers.Add(new UpsertTrainer
            {
                PassportNumber = CreatePassportNumber(),
                FullName = CreateName(trainerGender),
                Gender = trainerGender,
                BirthDate = ToTimestamp(today.AddYears(-age).AddDays(-_faker.Random.Int(0, 364)).ToDateTime(TimeOnly.MinValue)),
                SpecializationIndex = index,
                ExperienceYears = _faker.Random.Int(1, age - 18),
            });

            for (var lesson = 0; lesson < 2; lesson++)
            {
                var start = today.AddDays(_faker.Random.Int(1, 30))
                    .ToDateTime(new TimeOnly(_faker.Random.Int(8, 20), 0));
                batch.Lessons.Add(new UpsertLesson
                {
                    ClientIndex = index,
                    TrainerIndex = index,
                    DateStart = ToTimestamp(start),
                    DateEnd = ToTimestamp(start.AddHours(1)),
                    Hall = $"Зал {_faker.Random.Int(1, 5)}",
                    IsTrial = _faker.Random.Bool(),
                });
            }
        }

        return batch;
    }

    private string CreatePassportNumber()
    {
        string passport;
        do
        {
            passport = _faker.Random.ReplaceNumbers("#### ######");
        }
        while (!_passportNumbers.Add(passport));
        return passport;
    }

    private string CreateName(Gender gender)
    {
        var nameGender = gender == Gender.Male
            ? Bogus.DataSets.Name.Gender.Male
            : Bogus.DataSets.Name.Gender.Female;
        return $"{_faker.Name.LastName(nameGender)} {_faker.Name.FirstName(nameGender)}";
    }

    private static Google.Protobuf.WellKnownTypes.Timestamp ToTimestamp(DateTime value) => value.ToTimestamp();
}
