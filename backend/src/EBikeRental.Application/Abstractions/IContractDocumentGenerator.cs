using EBikeRental.Application.Rentals;

namespace EBikeRental.Application.Abstractions;

public interface IContractDocumentGenerator
{
    /// <summary>
    /// Renders the HTML rental contract template with the deal data and converts it to PDF.
    /// </summary>
    Task<byte[]> RenderAsync(
        ContractDocumentData data,
        CancellationToken cancellationToken = default);
}
