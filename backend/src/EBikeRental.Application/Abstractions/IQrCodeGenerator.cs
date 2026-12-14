namespace EBikeRental.Application.Abstractions;

public interface IQrCodeGenerator
{
    /// <summary>
    /// Returns a PNG QR code for the given content encoded as a data URL
    /// (<c>data:image/png;base64,...</c>).
    /// </summary>
    string CreatePngDataUrl(string content);
}
