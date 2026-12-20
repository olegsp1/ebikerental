using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EBikeRental.Application.Passports;

namespace EBikeRental.Infrastructure.Passports;

/// <summary>
/// Encrypts passport data with AES-256-GCM. The stored blob layout is:
/// <c>[version:1][nonce:12][tag:16][ciphertext:N]</c>. The user id is bound as
/// associated data so a ciphertext cannot be moved to another customer.
/// </summary>
public sealed class AesGcmPassportDataProtector : IPassportDataProtector
{
    private const byte FormatVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int HeaderSize = 1 + NonceSize + TagSize;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly byte[] _key;

    public AesGcmPassportDataProtector(PassportOptions options)
    {
        _key = PassportOptions.ParseKey(options.EncryptionKey);
    }

    public byte[] Protect(Guid userId, PassportData data)
    {
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(data, JsonOptions);
        var result = new byte[HeaderSize + plaintext.Length];

        try
        {
            result[0] = FormatVersion;
            var nonce = result.AsSpan(1, NonceSize);
            RandomNumberGenerator.Fill(nonce);
            var tag = result.AsSpan(1 + NonceSize, TagSize);
            var ciphertext = result.AsSpan(HeaderSize);

            using var aes = new AesGcm(_key, TagSize);
            aes.Encrypt(nonce, plaintext, ciphertext, tag, BuildAssociatedData(userId));

            return result;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    public PassportData Unprotect(Guid userId, byte[] protectedData)
    {
        if (protectedData.Length < HeaderSize || protectedData[0] != FormatVersion)
        {
            throw InvalidStoredData();
        }

        var nonce = protectedData.AsSpan(1, NonceSize);
        var tag = protectedData.AsSpan(1 + NonceSize, TagSize);
        var ciphertext = protectedData.AsSpan(HeaderSize);
        var plaintext = new byte[ciphertext.Length];

        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(nonce, ciphertext, tag, plaintext, BuildAssociatedData(userId));

            return JsonSerializer.Deserialize<PassportData>(plaintext, JsonOptions)
                ?? throw InvalidStoredData();
        }
        catch (CryptographicException)
        {
            throw InvalidStoredData();
        }
        catch (JsonException)
        {
            throw InvalidStoredData();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plaintext);
        }
    }

    private static byte[] BuildAssociatedData(Guid userId)
        => Encoding.UTF8.GetBytes($"ebikerental:passport:v1:{userId:N}");

    private static PassportDataException InvalidStoredData()
        => new(
            "passport_decryption_failed",
            "Не удалось расшифровать сохранённые паспортные данные. Проверьте ключ шифрования.",
            statusCode: 500);
}
