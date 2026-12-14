using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.UnitTests;

public sealed class BikeCatalogServiceTests
{
    [Fact]
    public async Task CreateAsync_PersistsBikeAsAvailable()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            Name = "  City e-bike  ",
            InventoryNo = " EB-0001 ",
            WeeklyPriceKop = 350_000,
            DepositKop = 500_000
        });

        Assert.Equal("City e-bike", bike.Name);
        Assert.Equal("EB-0001", bike.InventoryNo);
        Assert.Equal(BikeStatus.Available, bike.Status);
        Assert.Equal(350_000, bike.WeeklyPriceKop);
        Assert.Same(bike, repository.Added);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task CreateAsync_PersistsProductCardFields()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            Name = "City e-bike",
            InventoryNo = "EB-0002",
            WeeklyPriceKop = 350_000,
            Description = "  Городской электровелосипед  ",
            CountryOfOrigin = " Китай ",
            WarrantyInfo = " 12 месяцев на раму ",
            ServiceLife = " 5 лет ",
            SafetyRules = "  Шлем обязателен  "
        });

        Assert.Equal("Городской электровелосипед", bike.Description);
        Assert.Equal("Китай", bike.CountryOfOrigin);
        Assert.Equal("12 месяцев на раму", bike.WarrantyInfo);
        Assert.Equal("5 лет", bike.ServiceLife);
        Assert.Equal("Шлем обязателен", bike.SafetyRules);
    }

    [Fact]
    public async Task CreateAsync_RejectsNonPositiveWeeklyPrice()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            Name = "City e-bike",
            InventoryNo = "EB-0001",
            WeeklyPriceKop = 0
        }));
    }

    [Fact]
    public async Task AddPhotoAsync_ReturnsNullForUnknownBike()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage());

        var photo = await service.AddPhotoAsync(
            Guid.NewGuid(),
            new MemoryStream([1, 2, 3]),
            "image/png");

        Assert.Null(photo);
    }

    private sealed class FakeBikeRepository : IBikeRepository
    {
        public Bike? Added { get; private set; }
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Bike>>([]);

        public Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Bike>>([]);

        public Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<Bike?>(null);

        public Task<Bike?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<Bike?>(null);

        public Task AddAsync(Bike bike, CancellationToken cancellationToken = default)
        {
            Added = bike;
            return Task.CompletedTask;
        }

        public Task<BikePhoto?> GetPhotoAsync(
            Guid bikeId,
            Guid photoId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<BikePhoto?>(null);

        public Task AddPhotoAsync(BikePhoto photo, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void RemovePhoto(BikePhoto photo)
        {
        }

        public Task<short> GetNextPhotoSortOrderAsync(
            Guid bikeId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<short>(0);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePhotoStorage : IPhotoStorage
    {
        public Task<string> SaveAsync(
            Stream content,
            string contentType,
            CancellationToken cancellationToken = default)
            => Task.FromResult("photo.png");

        public Task<Stream?> OpenReadAsync(
            string fileKey,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string fileKey, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
