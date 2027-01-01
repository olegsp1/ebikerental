using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Batteries;
using EBikeRental.Domain.Entities;

namespace EBikeRental.UnitTests;

public sealed class BatteryServiceTests
{
    [Fact]
    public async Task CreateAsync_PersistsLossPenalty()
    {
        var repository = new FakeBatteryRepository();
        var service = new BatteryService(repository);

        var battery = await service.CreateAsync(new BatteryCommand(
            "  Elvira ",
            " 48V 12Ah ",
            " Elvira City 26 ",
            10_000,
            1_500_000,
            2_000_000,
            Number: " AB-001 ",
            Type: " Li-ion "));

        Assert.Equal("Elvira", battery.Brand);
        Assert.Equal("48V 12Ah", battery.Name);
        Assert.Equal("AB-001", battery.Number);
        Assert.Equal("Li-ion", battery.Type);
        Assert.Equal("Elvira City 26", battery.CompatibleModels);
        Assert.Equal(10_000, battery.DailyPriceKop);
        Assert.Equal(1_500_000, battery.ValueKop);
        Assert.Equal(2_000_000, battery.LossPenaltyKop);
        Assert.Same(battery, repository.Added);
        Assert.True(repository.Saved);
    }

    [Fact]
    public async Task CreateAsync_RejectsNegativeLossPenalty()
    {
        var service = new BatteryService(new FakeBatteryRepository());

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            service.CreateAsync(new BatteryCommand(
                "Elvira",
                "48V 12Ah",
                "Elvira City 26",
                10_000,
                1_500_000,
                -1)));
    }

    private sealed class FakeBatteryRepository : IBatteryRepository
    {
        public Battery? Added { get; private set; }
        public bool Saved { get; private set; }

        public Task<IReadOnlyList<Battery>> GetAllAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>([]);

        public Task<IReadOnlyList<Battery>> GetActiveAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>([]);

        public Task<Battery?> GetByIdAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Battery?>(null);

        public Task<Battery?> GetByIdForUpdateAsync(
            Guid id,
            CancellationToken cancellationToken = default)
            => Task.FromResult<Battery?>(null);

        public Task<IReadOnlyList<Battery>> GetByIdsAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Battery>>([]);

        public Task AddAsync(
            Battery battery,
            CancellationToken cancellationToken = default)
        {
            Added = battery;
            return Task.CompletedTask;
        }

        public void Remove(Battery battery)
        {
        }

        public Task<bool> HasRentalsAsync(
            Guid batteryId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.CompletedTask;
        }
    }
}
