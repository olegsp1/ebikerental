using System.Collections;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EBikeRental.Infrastructure.Payments;

/// <summary>
/// T-Bank acquiring token: SHA-256 over the sorted top-level string values
/// plus the terminal password. Nested objects and arrays (for example
/// <c>DATA</c> or <c>Receipt</c>) do not participate in the token.
/// </summary>
public static class TBankToken
{
    public static string Compute(
        IReadOnlyDictionary<string, object?> parameters,
        string password)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in parameters)
        {
            if (string.Equals(key, "Token", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var text = ToText(value);
            if (text is not null)
            {
                values[key] = text;
            }
        }

        if (!string.IsNullOrEmpty(password))
        {
            values["Password"] = password;
        }

        var payload = string.Concat(values.Values);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));

        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string? ToText(object? value) => value switch
    {
        null => null,
        string text => text,
        bool flag => flag ? "true" : "false",
        IDictionary => null,
        IEnumerable => null,
        JsonElement element => element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        },
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)
    };
}
