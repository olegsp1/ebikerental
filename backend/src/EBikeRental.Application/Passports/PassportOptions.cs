namespace EBikeRental.Application.Passports;

public sealed class PassportOptions
{
    public const string SectionName = "Passport";

    /// <summary>
    /// Base64-encoded (or hex) 32-byte AES-256 key. Set via
    /// <c>Passport__EncryptionKey</c> outside Development.
    /// </summary>
    public string EncryptionKey { get; set; } = string.Empty;

    public static byte[] ParseKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "Passport:EncryptionKey is not configured. " +
                "Set Passport__EncryptionKey to a base64-encoded 32-byte key.");
        }

        var trimmed = value.Trim();
        byte[] key;

        if (trimmed.Length == 64 && trimmed.All(Uri.IsHexDigit))
        {
            key = Convert.FromHexString(trimmed);
        }
        else
        {
            try
            {
                key = Convert.FromBase64String(trimmed);
            }
            catch (FormatException)
            {
                throw new InvalidOperationException(
                    "Passport:EncryptionKey must be base64 or 64 hex characters.");
            }
        }

        if (key.Length != 32)
        {
            throw new InvalidOperationException(
                "Passport:EncryptionKey must decode to exactly 32 bytes (256 bits).");
        }

        return key;
    }
}
