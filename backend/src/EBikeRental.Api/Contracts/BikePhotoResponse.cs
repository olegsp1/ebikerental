using EBikeRental.Domain.Entities;

namespace EBikeRental.Api.Contracts;

public sealed record BikePhotoResponse(
    Guid Id,
    string Url,
    short SortOrder,
    string ContentType)
{
    public static BikePhotoResponse FromEntity(BikePhoto photo, Guid bikeId) => new(
        photo.Id,
        $"/api/bikes/{bikeId}/photos/{photo.Id}",
        photo.SortOrder,
        photo.ContentType);
}
