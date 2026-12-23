using EBikeRental.Application.Abstractions;
using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Bikes;

public enum BikeModelDeleteResult
{
    Deleted,
    NotFound,
    HasBikes
}

public sealed record BikeModelCommand(string Name);

public interface IBikeModelService
{
    Task<IReadOnlyList<BikeModel>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<BikeModel> CreateAsync(BikeModelCommand command, CancellationToken cancellationToken = default);
    Task<BikeModel?> UpdateAsync(
        Guid id,
        BikeModelCommand command,
        CancellationToken cancellationToken = default);
    Task<BikeModelDeleteResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

public sealed class BikeModelService(IBikeModelRepository models) : IBikeModelService
{
    public Task<IReadOnlyList<BikeModel>> GetAllAsync(CancellationToken cancellationToken = default)
        => models.GetAllAsync(cancellationToken);

    public Task<BikeModel?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => models.GetByIdAsync(id, cancellationToken);

    public async Task<BikeModel> CreateAsync(
        BikeModelCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);

        var model = new BikeModel
        {
            Id = Guid.NewGuid(),
            Name = command.Name.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        await models.AddAsync(model, cancellationToken);
        await models.SaveChangesAsync(cancellationToken);

        return model;
    }

    public async Task<BikeModel?> UpdateAsync(
        Guid id,
        BikeModelCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);

        var model = await models.GetByIdForUpdateAsync(id, cancellationToken);
        if (model is null)
        {
            return null;
        }

        model.Name = command.Name.Trim();
        await models.SaveChangesAsync(cancellationToken);

        return model;
    }

    public async Task<BikeModelDeleteResult> DeleteAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var model = await models.GetByIdForUpdateAsync(id, cancellationToken);
        if (model is null)
        {
            return BikeModelDeleteResult.NotFound;
        }

        if (await models.HasBikesAsync(id, cancellationToken))
        {
            return BikeModelDeleteResult.HasBikes;
        }

        models.Remove(model);
        await models.SaveChangesAsync(cancellationToken);

        return BikeModelDeleteResult.Deleted;
    }
}
