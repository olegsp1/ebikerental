namespace EBikeRental.Application.Payments;

/// <summary>
/// Supported receipt file types shared by upload validation, local storage and
/// receipt download/email attachment responses.
/// </summary>
public static class ReceiptFileTypes
{
    private static readonly Dictionary<string, string> ExtensionByContentType =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["application/pdf"] = ".pdf",
            ["image/jpeg"] = ".jpg",
            ["image/jpg"] = ".jpg",
            ["image/pjpeg"] = ".jpg",
            ["image/png"] = ".png",
            ["image/webp"] = ".webp",
            ["image/gif"] = ".gif",
            ["image/bmp"] = ".bmp",
            ["image/heic"] = ".heic",
            ["image/heif"] = ".heif"
        };

    private static readonly Dictionary<string, string> ContentTypeByExtension =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp",
            [".gif"] = "image/gif",
            [".bmp"] = "image/bmp",
            [".heic"] = "image/heic",
            [".heif"] = "image/heif"
        };

    public static bool TryNormalize(
        string? contentType,
        out string normalizedContentType,
        out string extension)
    {
        normalizedContentType = string.Empty;
        extension = string.Empty;

        if (string.IsNullOrWhiteSpace(contentType))
        {
            return false;
        }

        var trimmed = contentType.Split(';', 2)[0].Trim();
        if (!ExtensionByContentType.TryGetValue(trimmed, out var foundExtension))
        {
            return false;
        }

        extension = foundExtension;
        normalizedContentType = ContentTypeByExtension[foundExtension];
        return true;
    }

    public static bool TryNormalize(
        string? contentType,
        string? fileName,
        out string normalizedContentType,
        out string extension)
    {
        if (TryNormalize(contentType, out normalizedContentType, out extension))
        {
            return true;
        }

        normalizedContentType = string.Empty;
        extension = string.Empty;

        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        var fileExtension = Path.GetExtension(fileName);
        if (!ContentTypeByExtension.TryGetValue(fileExtension, out var foundContentType))
        {
            return false;
        }

        extension = fileExtension.ToLowerInvariant();
        normalizedContentType = foundContentType;
        return true;
    }

    public static bool TryGetExtension(string? contentType, out string extension)
        => TryNormalize(contentType, out _, out extension);

    public static string? GetContentType(string? fileKey)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
        {
            return null;
        }

        var extension = Path.GetExtension(fileKey);
        return ContentTypeByExtension.TryGetValue(extension, out var contentType)
            ? contentType
            : null;
    }

    public static string BuildFileName(Guid paymentId, string fileKey)
    {
        var extension = Path.GetExtension(fileKey);
        if (!ContentTypeByExtension.ContainsKey(extension))
        {
            extension = ".bin";
        }

        return $"receipt-{paymentId:N}{extension}";
    }
}
