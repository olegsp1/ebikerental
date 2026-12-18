using EBikeRental.Domain.Entities;
using EBikeRental.Domain.Enums;

namespace EBikeRental.Application.Bikes;

public enum BikeDeleteResult
{
    Deleted,
    NotFound,
    HasRentals
}

public interface IBikeCatalogService
{
    Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Bike> CreateAsync(CreateBikeCommand command, CancellationToken cancellationToken = default);
    Task<Bike?> UpdateAsync(Guid id, CreateBikeCommand command, CancellationToken cancellationToken = default);
    Task<Bike?> UpdateStatusAsync(Guid id, BikeStatus status, CancellationToken cancellationToken = default);
    Task<BikeDeleteResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BikePhoto?> AddPhotoAsync(
        Guid bikeId,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<bool> DeletePhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default);

    Task<BikePhotoContent?> OpenPhotoAsync(
        Guid bikeId,
        Guid photoId,
        CancellationToken cancellationToken = default);
}
