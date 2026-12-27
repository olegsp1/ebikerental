using EBikeRental.Application.Abstractions;
using EBikeRental.Application.BikeRequests;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.UnitTests;

public sealed class BikeRequestServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateAsync_PersistsRequestForActiveCustomerAndBike()
    {
        var repository = new FakeBikeRequestRepository();
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var result = await service.CreateAsync(
            new CreateBikeRequestCommand(repository.User.Id, repository.Bike.Id, 5));

        Assert.NotNull(result);
        Assert.Equal(repository.User.Id, result!.UserId);
        Assert.Equal("Иванов Иван Иванович", result.UserFullName);
        Assert.Equal("+79990000000", result.UserPhone);
        Assert.Equal(repository.Bike.Id, result.BikeId);
        Assert.Equal("Elberg A-900", result.BikeName);
        Assert.Equal("INV-001", result.BikeInventoryNo);
        Assert.Equal(50_000, result.BikeDailyPriceKop);
        Assert.Equal(5, result.Days);
        Assert.Equal(Now, result.CreatedAt);

        var saved = Assert.Single(repository.Requests);
        Assert.Equal(repository.User.Id, saved.UserId);
        Assert.Equal(repository.Bike.Id, saved.BikeId);
        Assert.Equal(5, saved.Days);
        Assert.Equal(Now, saved.CreatedAt);
        Assert.True(repository.Saved);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(366)]
    public async Task CreateAsync_RejectsInvalidRentalDays(int days)
    {
        var repository = new FakeBikeRequestRepository();
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var exception = await Assert.ThrowsAsync<BikeRequestException>(() =>
            service.CreateAsync(new CreateBikeRequestCommand(
                repository.User.Id,
                repository.Bike.Id,
                days)));

        Assert.Equal("invalid_days", exception.Code);
        Assert.Equal(400, exception.StatusCode);
        Assert.Empty(repository.Requests);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateRequest()
    {
        var repository = new FakeBikeRequestRepository();
        repository.Requests.Add(new BikeRequest
        {
            Id = Guid.NewGuid(),
            UserId = repository.User.Id,
            BikeId = repository.Bike.Id,
            CreatedAt = Now
        });
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var exception = await Assert.ThrowsAsync<BikeRequestException>(() =>
            service.CreateAsync(new CreateBikeRequestCommand(
                repository.User.Id,
                repository.Bike.Id,
                3)));

        Assert.Equal("already_exists", exception.Code);
        Assert.Equal(409, exception.StatusCode);
        Assert.Single(repository.Requests);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task CreateAsync_ReturnsNullWhenBikeIsMissing()
    {
        var repository = new FakeBikeRequestRepository();
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var result = await service.CreateAsync(
            new CreateBikeRequestCommand(repository.User.Id, Guid.NewGuid(), 3));

        Assert.Null(result);
        Assert.Empty(repository.Requests);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsRequestsWithCustomerAndBikeInfo()
    {
        var repository = new FakeBikeRequestRepository();
        var createdAt = Now.AddHours(-1);
        var request = new BikeRequest
        {
            Id = Guid.NewGuid(),
            UserId = repository.User.Id,
            BikeId = repository.Bike.Id,
            Days = 4,
            CreatedAt = createdAt,
            User = repository.User,
            Bike = repository.Bike
        };
        repository.Requests.Add(request);
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var result = await service.GetAllAsync();

        var item = Assert.Single(result);
        Assert.Equal(request.Id, item.Id);
        Assert.Equal("Иванов Иван Иванович", item.UserFullName);
        Assert.Equal("+79990000000", item.UserPhone);
        Assert.Equal("Elberg A-900", item.BikeName);
        Assert.Equal("INV-001", item.BikeInventoryNo);
        Assert.Equal(50_000, item.BikeDailyPriceKop);
        Assert.Equal(4, item.Days);
        Assert.Equal(createdAt, item.CreatedAt);
    }

    [Fact]
    public async Task DeleteAsync_RemovesExistingRequest()
    {
        var repository = new FakeBikeRequestRepository();
        var request = new BikeRequest
        {
            Id = Guid.NewGuid(),
            UserId = repository.User.Id,
            BikeId = repository.Bike.Id,
            CreatedAt = Now
        };
        repository.Requests.Add(request);
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var deleted = await service.DeleteAsync(request.Id);

        Assert.True(deleted);
        Assert.Empty(repository.Requests);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalseWhenRequestIsMissing()
    {
        var repository = new FakeBikeRequestRepository();
        var service = new BikeRequestService(repository, new FixedTimeProvider(Now));

        var deleted = await service.DeleteAsync(Guid.NewGuid());

        Assert.False(deleted);
        Assert.False(repository.Saved);
    }

    private sealed class FakeBikeRequestRepository : IBikeRequestRepository
    {
        public User User { get; } = new()
        {
            Id = Guid.NewGuid(),
            Phone = "+79990000000",
            LastName = "Иванов",
            FirstName = "Иван",
            MiddleName = "Иванович",
            Status = UserStatus.Active
        };

        public Bike Bike { get; } = new()
        {
            Id = Guid.NewGuid(),
            Name = "Elberg A-900",
            InventoryNo = "INV-001",
            DailyPriceKop = 50_000,
            Status = BikeStatus.Available
        };

        public List<BikeRequest> Requests { get; } = [];

        public bool Saved { get; private set; }

        public Task<User?> GetUserAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<User?>(userId == User.Id ? User : null);

        public Task<Bike?> GetBikeAsync(
            Guid bikeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Bike?>(bikeId == Bike.Id ? Bike : null);

        public Task<bool> ExistsAsync(
            Guid userId,
            Guid bikeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Requests.Any(request =>
                request.UserId == userId && request.BikeId == bikeId));

        public Task<BikeRequest?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Requests.FirstOrDefault(request => request.Id == id));

        public Task AddAsync(
            BikeRequest request,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.CompletedTask;
        }

        public void Remove(BikeRequest request) => Requests.Remove(request);

        public Task<IReadOnlyList<BikeRequest>> GetAllAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BikeRequest>>(
                Requests.OrderByDescending(request => request.CreatedAt).ToList());

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
