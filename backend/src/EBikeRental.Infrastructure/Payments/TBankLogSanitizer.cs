using System.Collections;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace EBikeRental.Infrastructure.Payments;

/// <summary>
/// Serializes T-Bank requests/responses for logs while redacting credentials and
/// payment tokens. Card masks and provider IDs stay readable for diagnostics.
/// </summary>
public static class TBankLogSanitizer
{
    private const int MaxLoggedLength = 16_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly HashSet<string> RedactedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Token",
        "Password",
        "SecretKey",
        "ApiKey",
        "Authorization",
        "AccessToken",
        "RefreshToken",
        "SigningKey"
    };

    private static readonly HashSet<string> TokenKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "RebillId",
        "AccountToken",
        "RequestKey",
        "PaymentURL",
        "PaymentUrl"
    };

    private static readonly HashSet<string> CardKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pan",
        "CardNumber",
        "MaskedCard"
    };

    public static string Serialize(object? value)
        => Truncate(JsonSerializer.Serialize(SanitizeValue(value), JsonOptions));

    public static string Serialize(JsonElement element)
        => Truncate(JsonSerializer.Serialize(SanitizeElement(element), JsonOptions));

    public static string SanitizeJson(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return Serialize(document.RootElement);
        }
        catch (JsonException)
        {
            return Truncate($"<non-json> {body}");
        }
    }

    private static object? SanitizeValue(object? value)
    {
        return value switch
        {
            null => null,
            JsonDocument document => SanitizeElement(document.RootElement),
            JsonElement element => SanitizeElement(element),
            IDictionary dictionary => SanitizeDictionary(dictionary),
            IEnumerable enumerable when value is not string => enumerable
                .Cast<object?>()
                .Select(SanitizeValue)
                .ToList(),
            _ => value
        };
    }

    private static Dictionary<string, object?> SanitizeDictionary(IDictionary dictionary)
    {
        var result = new Dictionary<string, object?>();
        foreach (DictionaryEntry entry in dictionary)
        {
            var key = entry.Key?.ToString() ?? string.Empty;
            result[key] = SanitizeNamedValue(key, entry.Value);
        }

        return result;
    }

    private static object? SanitizeNamedValue(string key, object? value)
    {
        if (RedactedKeys.Contains(key))
        {
            return "***";
        }

        if (TokenKeys.Contains(key))
        {
            return MaskToken(value?.ToString());
        }

        if (CardKeys.Contains(key))
        {
            return MaskCard(value?.ToString());
        }

        // GetQr returns the SBP QR payload in a string "Data" field. Keep
        // structured DATA objects (for example Init's QR/OperationInitiatorType)
        // visible, but never log the payload itself.
        if (string.Equals(key, "Data", StringComparison.OrdinalIgnoreCase) &&
            value is string dataPayload)
        {
            return MaskToken(dataPayload);
        }

        return SanitizeValue(value);
    }

    private static object? SanitizeElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => SanitizeJsonObject(element),
            JsonValueKind.Array => element.EnumerateArray().Select(SanitizeElement).ToList(),
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }

    private static Dictionary<string, object?> SanitizeJsonObject(JsonElement element)
    {
        var result = new Dictionary<string, object?>();
        foreach (var property in element.EnumerateObject())
        {
            result[property.Name] = SanitizeNamedElement(property.Name, property.Value);
        }

        return result;
    }

    private static object? SanitizeNamedElement(string key, JsonElement value)
    {
        if (RedactedKeys.Contains(key))
        {
            return "***";
        }

        if (TokenKeys.Contains(key) && value.ValueKind == JsonValueKind.String)
        {
            return MaskToken(value.GetString());
        }

        if (CardKeys.Contains(key) && value.ValueKind == JsonValueKind.String)
        {
            return MaskCard(value.GetString());
        }

        if (string.Equals(key, "Data", StringComparison.OrdinalIgnoreCase) &&
            value.ValueKind == JsonValueKind.String)
        {
            return MaskToken(value.GetString());
        }

        return SanitizeElement(value);
    }

    private static string MaskToken(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Length <= 8)
        {
            return "***";
        }

        return $"{trimmed[..4]}…{trimmed[^4..]}";
    }

    private static string MaskCard(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var trimmed = value.Trim();
        if (trimmed.Contains('*'))
        {
            return trimmed;
        }

        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        if (digits.Length <= 4)
        {
            return "***";
        }

        var prefix = digits.Length >= 12 ? digits[..4] : string.Empty;
        return $"{prefix}***{digits[^4..]}";
    }

    private static string Truncate(string value)
        => value.Length <= MaxLoggedLength
            ? value
            : $"{value[..MaxLoggedLength]}…<truncated>";
}
