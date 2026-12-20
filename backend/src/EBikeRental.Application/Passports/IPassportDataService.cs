using EBikeRental.Application.Abstractions;

namespace EBikeRental.Application.Passports;

public interface IPassportDataService
{
    Task<PassportProfile?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<PassportProfile?> SaveAsync(
        Guid userId,
        PassportDataInput input,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns decrypted passport data for internal use (contract rendering), or
    /// <c>null</c> when the customer has no saved passport data.
    /// </summary>
    Task<PassportData?> GetPassportDataAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
