using EBikeRental.Application.Rentals;

namespace EBikeRental.Application.Abstractions;

public interface IContractDocumentGenerator
{
    /// <summary>
    /// Renders the rental contract template with the deal data overlaid.
    /// </summary>
    byte[] Render(ContractDocumentData data);
}
