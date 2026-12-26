using System.Text;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Passports;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;
using EBikeRental.Infrastructure.Passports;

namespace EBikeRental.UnitTests;

public sealed class PassportDataServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Key =
        Enumerable.Range(1, 32).Select(value => (byte)value).ToArray();

    private static readonly PassportData SamplePassport = new(
        "1234",
        "567890",
        "ОВД района Тверское",
        new DateOnly(2015, 3, 1),
        "770-001");

    [Fact]
    public void Protector_RoundTripsWithRandomNonceAndBindsUser()
    {
        var protector = CreateProtector();
        var userId = Guid.NewGuid();

        var first = protector.Protect(userId, SamplePassport);
        var second = protector.Protect(userId, SamplePassport);

        Assert.NotEqual(first, second);
        Assert.DoesNotContain(
            "567890",
            Encoding.UTF8.GetString(first),
            StringComparison.Ordinal);

        var restored = protector.Unprotect(userId, first);
        Assert.Equal(SamplePassport, restored);

        Assert.Throws<PassportDataException>(
            () => protector.Unprotect(Guid.NewGuid(), first));
    }

    [Fact]
    public void Protector_RejectsTamperedCiphertext()
    {
        var protector = CreateProtector();
        var userId = Guid.NewGuid();
        var protectedData = protector.Protect(userId, SamplePassport);
        protectedData[^1] ^= 0x01;

        var exception = Assert.Throws<PassportDataException>(
            () => protector.Unprotect(userId, protectedData));

        Assert.Equal("passport_decryption_failed", exception.Code);
        Assert.Equal(500, exception.StatusCode);
    }

    [Fact]
    public void PassportOptions_ParsesBase64AndHexKeys()
    {
        var base64 = Convert.ToBase64String(Key);
        Assert.Equal(Key, PassportOptions.ParseKey(base64));
        Assert.Equal(Key, PassportOptions.ParseKey(Convert.ToHexString(Key)));
        Assert.Throws<InvalidOperationException>(() => PassportOptions.ParseKey(null));
        Assert.Throws<InvalidOperationException>(
            () => PassportOptions.ParseKey(Convert.ToBase64String(new byte[31])));
    }

    [Fact]
    public async Task SaveAsync_NormalizesEncryptsAndStoresRetention()
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        var service = CreateService(repository);

        var result = await service.SaveAsync(
            user.Id,
            new PassportDataInput(
                " 1234 ",
                " 567890 ",
                " ОВД района Тверское ",
                new DateOnly(2015, 3, 1),
                "770001",
                new DateOnly(1990, 5, 12)));

        Assert.NotNull(result);
        Assert.Equal("1234", result!.Passport!.Series);
        Assert.Equal("567890", result.Passport.Number);
        Assert.Equal("ОВД района Тверское", result.Passport.IssuedBy);
        Assert.Equal("770-001", result.Passport.DepartmentCode);
        Assert.Equal(new DateOnly(1990, 5, 12), result.BirthDate);
        Assert.Equal(new DateOnly(1990, 5, 12), user.BirthDate);

        var sensitive = Assert.Single(repository.Sensitives);
        Assert.NotNull(sensitive.PassportEnc);
        Assert.DoesNotContain(
            "567890",
            Encoding.UTF8.GetString(sensitive.PassportEnc!),
            StringComparison.Ordinal);
        Assert.Equal(new DateOnly(2029, 12, 20), sensitive.RetentionUntil);

        var stored = await service.GetAsync(user.Id);
        Assert.NotNull(stored);
        Assert.Equal(SamplePassport, stored!.Passport);
        Assert.Equal(new DateOnly(1990, 5, 12), stored.BirthDate);
    }

    [Fact]
    public async Task SaveAsync_UpdatesExistingWithoutShorteningRetention()
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        repository.Sensitives.Add(new UserSensitive
        {
            UserId = user.Id,
            PassportEnc = [1, 2, 3],
            RetentionUntil = new DateOnly(2035, 1, 1)
        });
        var service = CreateService(repository);

        await service.SaveAsync(
            user.Id,
            new PassportDataInput(
                "4321",
                "098765",
                "ОВД",
                new DateOnly(2016, 1, 1),
                "770-002",
                new DateOnly(1991, 6, 15)));

        var sensitive = Assert.Single(repository.Sensitives);
        Assert.Equal(new DateOnly(2035, 1, 1), sensitive.RetentionUntil);
        Assert.False(sensitive.PassportEnc!.SequenceEqual(new byte[] { 1, 2, 3 }));
        Assert.Equal(1, repository.SaveCalls);
        Assert.Equal(new DateOnly(1991, 6, 15), user.BirthDate);
        Assert.Equal(Now, user.UpdatedAt);
    }

    [Theory]
    [InlineData("12", "567890", "ОВД", "770-001", "series")]
    [InlineData("1234", "123", "ОВД", "770-001", "number")]
    [InlineData("1234", "567890", " ", "770-001", "issuedBy")]
    [InlineData("1234", "567890", "ОВД", "77001", "departmentCode")]
    public async Task SaveAsync_ValidatesFields(
        string series,
        string number,
        string issuedBy,
        string departmentCode,
        string expectedField)
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<PassportDataException>(() =>
            service.SaveAsync(
                user.Id,
                new PassportDataInput(
                    series,
                    number,
                    issuedBy,
                    new DateOnly(2015, 3, 1),
                    departmentCode,
                    new DateOnly(1990, 5, 12))));

        Assert.Equal(expectedField, exception.Field);
        Assert.Equal(400, exception.StatusCode);
        Assert.Empty(repository.Sensitives);
    }

    [Fact]
    public async Task SaveAsync_RejectsFutureIssueDate()
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        var service = CreateService(repository);

        var exception = await Assert.ThrowsAsync<PassportDataException>(() =>
            service.SaveAsync(
                user.Id,
                new PassportDataInput(
                    "1234",
                    "567890",
                    "ОВД",
                    new DateOnly(2026, 12, 21),
                    "770-001",
                    new DateOnly(1990, 5, 12))));

        Assert.Equal("issueDate", exception.Field);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1899-12-31")]
    [InlineData("2026-12-21")]
    public async Task SaveAsync_RejectsMissingOrInvalidBirthDate(string? birthDateValue)
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        var service = CreateService(repository);
        DateOnly? birthDate = birthDateValue is null ? null : DateOnly.Parse(birthDateValue);

        var exception = await Assert.ThrowsAsync<PassportDataException>(() =>
            service.SaveAsync(
                user.Id,
                new PassportDataInput(
                    "1234",
                    "567890",
                    "ОВД",
                    new DateOnly(2015, 3, 1),
                    "770-001",
                    birthDate)));

        Assert.Equal("birthDate", exception.Field);
        Assert.Empty(repository.Sensitives);
    }

    [Fact]
    public async Task GetAsync_ReturnsProfileWithoutPassportAndNullForUnknownUser()
    {
        var user = CreateUser();
        var repository = new FakePassportRepository();
        repository.Users.Add(user);
        var service = CreateService(repository);

        var profile = await service.GetAsync(user.Id);
        Assert.NotNull(profile);
        Assert.Null(profile!.Passport);
        Assert.Equal("Иванов Иван Иванович", profile.FullName);
        Assert.Equal(new DateOnly(1990, 1, 1), profile.BirthDate);

        Assert.Null(await service.GetAsync(Guid.NewGuid()));
        Assert.Null(await service.SaveAsync(
            Guid.NewGuid(),
            new PassportDataInput(
                "1234",
                "567890",
                "ОВД",
                new DateOnly(2015, 3, 1),
                "770-001",
                new DateOnly(1990, 5, 12))));
    }

    private static AesGcmPassportDataProtector CreateProtector()
        => new(new PassportOptions
        {
            EncryptionKey = Convert.ToBase64String(Key)
        });

    private static PassportDataService CreateService(FakePassportRepository repository)
        => new(repository, CreateProtector(), new FixedTimeProvider(Now));

    private static User CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        Phone = "+79990000000",
        Email = "ivan@example.com",
        LastName = "Иванов",
        FirstName = "Иван",
        MiddleName = "Иванович",
        BirthDate = new DateOnly(1990, 1, 1),
        Status = UserStatus.Active,
        CreatedAt = Now,
        UpdatedAt = Now
    };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakePassportRepository : IPassportRepository
    {
        public List<User> Users { get; } = [];
        public List<UserSensitive> Sensitives { get; } = [];
        public int SaveCalls { get; private set; }

        public Task<User?> GetUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

        public Task<UserSensitive?> GetSensitiveAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                Sensitives.FirstOrDefault(sensitive => sensitive.UserId == userId));

        public Task AddSensitiveAsync(
            UserSensitive sensitive,
            CancellationToken cancellationToken = default)
        {
            Sensitives.Add(sensitive);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            return Task.CompletedTask;
        }
    }
}
