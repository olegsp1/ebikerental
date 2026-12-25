using EBikeRental.Application.Rentals;

namespace EBikeRental.Application.Abstractions;

public interface IContractDocumentGenerator
{
    /// <summary>
    /// Renders the framework rental agreement and converts it to PDF.
    /// </summary>
    Task<byte[]> RenderFrameworkContractAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renders the handover act and converts it to PDF.
    /// </summary>
    Task<byte[]> RenderHandoverActAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renders the return act and converts it to PDF.
    /// </summary>
    Task<byte[]> RenderReturnActAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default);
}
