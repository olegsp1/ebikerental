using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Bikes;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.UnitTests;

public sealed class BikeCatalogServiceTests
{
    private static readonly Guid TestModelId = Guid.NewGuid();

    [Fact]
    public async Task CreateAsync_PersistsBikeAsAvailable()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "  City e-bike  ",
            InventoryNo = " EB-0001 ",
            DailyPriceKop = 350_000,
            DepositKop = 500_000
        });

        Assert.Equal("City e-bike", bike.Name);
        Assert.Equal("EB-0001", bike.InventoryNo);
        Assert.Equal(BikeStatus.Available, bike.Status);
        Assert.Equal(350_000, bike.DailyPriceKop);
        Assert.Same(bike, repository.Added);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task CreateAsync_RejectsUnknownModelFolder()
    {
        var service = new BikeCatalogService(
            new FakeBikeRepository(),
            new FakePhotoStorage(),
            new FakeBikeModelRepository { ModelExists = false });

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0011",
            DailyPriceKop = 350_000
        }));
    }

    [Fact]
    public async Task CreateAsync_PersistsProductCardFields()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0002",
            DailyPriceKop = 350_000,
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
    public async Task CreateAsync_PersistsChargerFields()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0006",
            DailyPriceKop = 350_000,
            Charger = "  Elvira 54.6V 2A  ",
            ChargerValueKop = 150_000
        });

        Assert.Equal("Elvira 54.6V 2A", bike.Charger);
        Assert.Equal(150_000, bike.ChargerValueKop);
    }

    [Fact]
    public async Task CreateAsync_RejectsNegativeChargerValue()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0007",
            DailyPriceKop = 350_000,
            ChargerValueKop = -1
        }));
    }

    [Fact]
    public async Task CreateAsync_PersistsValueAndLossPenalty()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0008",
            DailyPriceKop = 350_000,
            ValueKop = 2_000_000,
            LossPenaltyKop = 1_500_000
        });

        Assert.Equal(2_000_000, bike.ValueKop);
        Assert.Equal(1_500_000, bike.LossPenaltyKop);
    }

    [Fact]
    public async Task CreateAsync_RejectsNegativeValueOrLossPenalty()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0009",
            DailyPriceKop = 350_000,
            ValueKop = -1
        }));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0010",
            DailyPriceKop = 350_000,
            LossPenaltyKop = -1
        }));
    }

    [Fact]
    public async Task CreateAsync_RejectsNonPositiveDailyPrice()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0001",
            DailyPriceKop = 0
        }));
    }

    [Fact]
    public async Task CreateAsync_PersistsDailyPriceWithoutDiscount()
    {
        var repository = new FakeBikeRepository();
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var bike = await service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0003",
            DailyPriceKop = 250_000,
            DailyPriceWithoutDiscountKop = 350_000
        });

        Assert.Equal(250_000, bike.DailyPriceKop);
        Assert.Equal(350_000, bike.DailyPriceWithoutDiscountKop);
    }

    [Fact]
    public async Task CreateAsync_RejectsPriceWithoutDiscountNotGreaterThanDailyPrice()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0004",
            DailyPriceKop = 350_000,
            DailyPriceWithoutDiscountKop = 350_000
        }));
    }

    [Fact]
    public async Task CreateAsync_RejectsNonPositivePriceWithoutDiscount()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.CreateAsync(new CreateBikeCommand
        {
            ModelId = TestModelId,
            Name = "City e-bike",
            InventoryNo = "EB-0005",
            DailyPriceKop = 350_000,
            DailyPriceWithoutDiscountKop = 0
        }));
    }

    [Fact]
    public async Task UpdateStatusAsync_UpdatesExistingBike()
    {
        var bike = new Bike
        {
            Id = Guid.NewGuid(),
            Name = "City e-bike",
            InventoryNo = "EB-0001",
            DailyPriceKop = 350_000
        };
        var repository = new FakeBikeRepository { Existing = bike };
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var updated = await service.UpdateStatusAsync(bike.Id, BikeStatus.Service);

        Assert.Same(bike, updated);
        Assert.Equal(BikeStatus.Service, bike.Status);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task DeleteAsync_RejectsBikeWithRentalHistory()
    {
        var bike = new Bike
        {
            Id = Guid.NewGuid(),
            Name = "City e-bike",
            InventoryNo = "EB-0001"
        };
        var repository = new FakeBikeRepository { Existing = bike, HasRentals = true };
        var service = new BikeCatalogService(repository, new FakePhotoStorage(), new FakeBikeModelRepository());

        var result = await service.DeleteAsync(bike.Id);

        Assert.Equal(BikeDeleteResult.HasRentals, result);
        Assert.Null(repository.Removed);
        Assert.False(repository.Saved);
    }

    [Fact]
    public async Task DeleteAsync_RemovesBikeAndItsPhotos()
    {
        var bike = new Bike
        {
            Id = Guid.NewGuid(),
            Name = "City e-bike",
            InventoryNo = "EB-0001"
        };
        bike.Photos.Add(new BikePhoto
        {
            Id = Guid.NewGuid(),
            BikeId = bike.Id,
            FileKey = "photo.png",
            ContentType = "image/png"
        });
        var repository = new FakeBikeRepository { Existing = bike };
        var photoStorage = new FakePhotoStorage();
        var service = new BikeCatalogService(repository, photoStorage, new FakeBikeModelRepository());

        var result = await service.DeleteAsync(bike.Id);

        Assert.Equal(BikeDeleteResult.Deleted, result);
        Assert.Same(bike, repository.Removed);
        Assert.True(repository.Saved);
        Assert.Contains("photo.png", photoStorage.DeletedKeys);
    }

    [Fact]
    public async Task AddPhotoAsync_ReturnsNullForUnknownBike()
    {
        var service = new BikeCatalogService(new FakeBikeRepository(), new FakePhotoStorage(), new FakeBikeModelRepository());

        var photo = await service.AddPhotoAsync(
            Guid.NewGuid(),
            new MemoryStream([1, 2, 3]),
            "image/png");

        Assert.Null(photo);
    }

    private sealed class FakeBikeRepository : IBikeRepository
    {
        public Bike? Existing { get; set; }
        public bool HasRentals { get; set; }
        public Bike? Added { get; private set; }
        public Bike? Removed { get; private set; }
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Bike>>([]);

        public Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Bike>>([]);

        public Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<Bike?>(null);

        public Task<Bike?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Existing is not null && Existing.Id == id ? Existing : null);

        public Task AddAsync(Bike bike, CancellationToken cancellationToken = default)
        {
            Added = bike;
            return Task.CompletedTask;
        }

        public void Remove(Bike bike)
        {
            Removed = bike;
        }

        public Task<bool> HasRentalsAsync(Guid bikeId, CancellationToken cancellationToken = default)
            => Task.FromResult(HasRentals);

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

    private sealed class FakeBikeModelRepository : IBikeModelRepository
    {
        public bool ModelExists { get; set; } = true;

        public Task<IReadOnlyList<BikeModel>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BikeModel>>([]);

        public Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<BikeModel?>(null);

        public Task<BikeModel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<BikeModel?>(null);

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(ModelExists);

        public Task AddAsync(BikeModel model, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void Remove(BikeModel model)
        {
        }

        public Task<bool> HasBikesAsync(Guid modelId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakePhotoStorage : IPhotoStorage
    {
        public List<string> DeletedKeys { get; } = [];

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
        {
            DeletedKeys.Add(fileKey);
            return Task.CompletedTask;
        }
    }
}
