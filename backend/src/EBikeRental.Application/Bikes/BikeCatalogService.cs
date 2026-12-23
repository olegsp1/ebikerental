using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Bikes;

public sealed class BikeCatalogService(
    IBikeRepository bikes,
    IPhotoStorage photos,
    IBikeModelRepository models) : IBikeCatalogService
{
    public Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default)
        => bikes.GetAvailableAsync(cancellationToken);

    public Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default)
        => bikes.GetAllAsync(cancellationToken);

    public Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => bikes.GetByIdAsync(id, cancellationToken);

    public async Task<Bike> CreateAsync(CreateBikeCommand command, CancellationToken cancellationToken = default)
    {
        Validate(command);
        await EnsureModelExistsAsync(command.ModelId, cancellationToken);

        var bike = new Bike
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        Apply(bike, command);

        await bikes.AddAsync(bike, cancellationToken);
        await bikes.SaveChangesAsync(cancellationToken);

        return bike;
    }

    public async Task<Bike?> UpdateAsync(
        Guid id,
        CreateBikeCommand command,
        CancellationToken cancellationToken = default)
    {
        Validate(command);
        await EnsureModelExistsAsync(command.ModelId, cancellationToken);

        var bike = await bikes.GetByIdForUpdateAsync(id, cancellationToken);
        if (bike is null)
        {
            return null;
        }

        Apply(bike, command);
        await bikes.SaveChangesAsync(cancellationToken);

        return bike;
    }

    public async Task<Bike?> UpdateStatusAsync(
        Guid id,
        BikeStatus status,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        var bike = await bikes.GetByIdForUpdateAsync(id, cancellationToken);
        if (bike is null)
        {
            return null;
        }

        bike.Status = status;
        await bikes.SaveChangesAsync(cancellationToken);

        return bike;
    }

    public async Task<BikeDeleteResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var bike = await bikes.GetByIdForUpdateAsync(id, cancellationToken);
        if (bike is null)
        {
            return BikeDeleteResult.NotFound;
        }

        if (await bikes.HasRentalsAsync(id, cancellationToken))
        {
            return BikeDeleteResult.HasRentals;
        }

        var photoKeys = bike.Photos.Select(photo => photo.FileKey).ToList();

        bikes.Remove(bike);
        await bikes.SaveChangesAsync(cancellationToken);

        foreach (var photoKey in photoKeys)
        {
            await photos.DeleteAsync(photoKey, cancellationToken);
        }

        return BikeDeleteResult.Deleted;
    }

    public async Task<BikePhoto?> AddPhotoAsync(
        Guid bikeId,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var bike = await bikes.GetByIdAsync(bikeId, cancellationToken);
        if (bike is null)
        {
            return null;
        }

        var fileKey = await photos.SaveAsync(content, contentType, cancellationToken);

        try
        {
            var photo = new BikePhoto
            {
                Id = Guid.NewGuid(),
                BikeId = bikeId,
                FileKey = fileKey,
                ContentType = contentType,
                SortOrder = await bikes.GetNextPhotoSortOrderAsync(bikeId, cancellationToken),
                CreatedAt = DateTimeOffset.UtcNow
            };

            await bikes.AddPhotoAsync(photo, cancellationToken);
            await bikes.SaveChangesAsync(cancellationToken);

            return photo;
        }
        catch
        {
            await photos.DeleteAsync(fileKey, cancellationToken);
            throw;
        }
    }

    public async Task<bool> DeletePhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default)
    {
        var photo = await bikes.GetPhotoAsync(bikeId, photoId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        bikes.RemovePhoto(photo);
        await bikes.SaveChangesAsync(cancellationToken);
        await photos.DeleteAsync(photo.FileKey, cancellationToken);

        return true;
    }

    public async Task<BikePhotoContent?> OpenPhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default)
    {
        var photo = await bikes.GetPhotoAsync(bikeId, photoId, cancellationToken);
        if (photo is null)
        {
            return null;
        }

        var content = await photos.OpenReadAsync(photo.FileKey, cancellationToken);
        return content is null ? null : new BikePhotoContent(content, photo.ContentType);
    }

    private async Task EnsureModelExistsAsync(Guid modelId, CancellationToken cancellationToken)
    {
        if (modelId == Guid.Empty || !await models.ExistsAsync(modelId, cancellationToken))
        {
            throw new ArgumentException("Unknown bike model folder.", nameof(modelId));
        }
    }

    private static void Validate(CreateBikeCommand command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.InventoryNo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(command.DailyPriceKop);
        if (command.DailyPriceWithoutDiscountKop is { } priceWithoutDiscount &&
            priceWithoutDiscount <= command.DailyPriceKop)
        {
            throw new ArgumentOutOfRangeException(
                nameof(command.DailyPriceWithoutDiscountKop),
                "Price without discount must be greater than the daily price.");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(command.DepositKop);
        ArgumentOutOfRangeException.ThrowIfNegative(command.ChargerValueKop);
        ArgumentOutOfRangeException.ThrowIfNegative(command.ValueKop);
        ArgumentOutOfRangeException.ThrowIfNegative(command.LossPenaltyKop);

        if (!Enum.IsDefined(command.Status))
        {
            throw new ArgumentOutOfRangeException(nameof(command.Status));
        }
    }

    private static void Apply(Bike bike, CreateBikeCommand command)
    {
        bike.ModelId = command.ModelId;
        bike.Name = command.Name.Trim();
        bike.InventoryNo = command.InventoryNo.Trim();
        bike.SerialNo = TrimOrNull(command.SerialNo);
        bike.WheelSizeIn = command.WheelSizeIn;
        bike.Brakes = TrimOrNull(command.Brakes);
        bike.Drive = TrimOrNull(command.Drive);
        bike.MaxSpeedKmh = command.MaxSpeedKmh;
        bike.Battery = TrimOrNull(command.Battery);
        bike.BatteryCells = TrimOrNull(command.BatteryCells);
        bike.FullChargeHours = command.FullChargeHours;
        bike.RangeTwoBatteriesKm = command.RangeTwoBatteriesKm;
        bike.WeightWithoutBatteryKg = command.WeightWithoutBatteryKg;
        bike.WeightWithBatteryKg = command.WeightWithBatteryKg;
        bike.MaxLoadKg = command.MaxLoadKg;
        bike.IngressProtection = TrimOrNull(command.IngressProtection);
        bike.StandType = TrimOrNull(command.StandType);
        bike.Charger = TrimOrNull(command.Charger);
        bike.ChargerValueKop = command.ChargerValueKop;
        bike.ValueKop = command.ValueKop;
        bike.LossPenaltyKop = command.LossPenaltyKop;
        bike.Description = TrimOrNull(command.Description);
        bike.CountryOfOrigin = TrimOrNull(command.CountryOfOrigin);
        bike.WarrantyInfo = TrimOrNull(command.WarrantyInfo);
        bike.ServiceLife = TrimOrNull(command.ServiceLife);
        bike.SafetyRules = TrimOrNull(command.SafetyRules);
        bike.DailyPriceKop = command.DailyPriceKop;
        bike.DailyPriceWithoutDiscountKop = command.DailyPriceWithoutDiscountKop;
        bike.DepositKop = command.DepositKop;
        bike.Status = command.Status;
    }

    private static string? TrimOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
