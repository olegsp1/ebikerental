using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Batteries;

public interface IBatteryService
{
    Task<IReadOnlyList<Battery>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Battery>> GetActiveAsync(CancellationToken cancellationToken = default);
    Task<Battery?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Battery> CreateAsync(BatteryCommand command, CancellationToken cancellationToken = default);
    Task<Battery?> UpdateAsync(
        Guid id,
        BatteryCommand command,
        CancellationToken cancellationToken = default);
    Task<BatteryDeleteResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

public sealed class BatteryService(IBatteryRepository batteries) : IBatteryService
{
    public Task<IReadOnlyList<Battery>> GetAllAsync(CancellationToken cancellationToken = default)
        => batteries.GetAllAsync(cancellationToken);

    public Task<IReadOnlyList<Battery>> GetActiveAsync(CancellationToken cancellationToken = default)
        => batteries.GetActiveAsync(cancellationToken);

    public Task<Battery?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => batteries.GetByIdAsync(id, cancellationToken);

    public async Task<Battery> CreateAsync(
        BatteryCommand command,
        CancellationToken cancellationToken = default)
    {
        Validate(command);

        var battery = new Battery
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        Apply(battery, command);

        await batteries.AddAsync(battery, cancellationToken);
        await batteries.SaveChangesAsync(cancellationToken);

        return battery;
    }

    public async Task<Battery?> UpdateAsync(
        Guid id,
        BatteryCommand command,
        CancellationToken cancellationToken = default)
    {
        Validate(command);

        var battery = await batteries.GetByIdForUpdateAsync(id, cancellationToken);
        if (battery is null)
        {
            return null;
        }

        Apply(battery, command);
        await batteries.SaveChangesAsync(cancellationToken);

        return battery;
    }

    public async Task<BatteryDeleteResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var battery = await batteries.GetByIdForUpdateAsync(id, cancellationToken);
        if (battery is null)
        {
            return BatteryDeleteResult.NotFound;
        }

        if (await batteries.HasRentalsAsync(id, cancellationToken))
        {
            return BatteryDeleteResult.HasRentals;
        }

        batteries.Remove(battery);
        await batteries.SaveChangesAsync(cancellationToken);

        return BatteryDeleteResult.Deleted;
    }

    private static void Validate(BatteryCommand command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Brand);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.CompatibleModels);
        ArgumentOutOfRangeException.ThrowIfNegative(command.DailyPriceKop);
        ArgumentOutOfRangeException.ThrowIfNegative(command.ValueKop);
        ArgumentOutOfRangeException.ThrowIfNegative(command.LossPenaltyKop);
    }

    private static void Apply(Battery battery, BatteryCommand command)
    {
        battery.Brand = command.Brand.Trim();
        battery.Name = command.Name.Trim();
        battery.Number = command.Number.Trim();
        battery.Type = command.Type.Trim();
        battery.CompatibleModels = command.CompatibleModels.Trim();
        battery.DailyPriceKop = command.DailyPriceKop;
        battery.ValueKop = command.ValueKop;
        battery.LossPenaltyKop = command.LossPenaltyKop;
        battery.IsActive = command.IsActive;
    }
}
