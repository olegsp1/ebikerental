using System.Security.Cryptography;
using System.Text;

namespace EBikeRental.Application.Auth;

public static class LoginCodeHasher
{
    public static string Hash(string phone, string code)
        => Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes($"{phone}:{code}")))
            .ToLowerInvariant();

    public static bool Matches(string phone, string code, string expectedHash)
    {
        var actual = Encoding.ASCII.GetBytes(Hash(phone, code));
        var expected = Encoding.ASCII.GetBytes(expectedHash);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
