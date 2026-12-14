using EBikeRental.Domain.Entities;

namespace EBikeRental.Application.Bikes;

public interface IBikeCatalogService
{
    Task<IReadOnlyList<Bike>> GetAvailableAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Bike>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Bike?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Bike> CreateAsync(CreateBikeCommand command, CancellationToken cancellationToken = default);
    Task<Bike?> UpdateAsync(Guid id, CreateBikeCommand command, CancellationToken cancellationToken = default);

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
