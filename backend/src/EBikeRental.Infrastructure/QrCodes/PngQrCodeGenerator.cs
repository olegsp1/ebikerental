using EBikeRental.Application.Abstractions;
using QRCoder;

namespace EBikeRental.Infrastructure.QrCodes;

public sealed class PngQrCodeGenerator : IQrCodeGenerator
{
    public string CreatePngDataUrl(string content)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(8);

        return $"data:image/png;base64,{Convert.ToBase64String(png)}";
    }
}
