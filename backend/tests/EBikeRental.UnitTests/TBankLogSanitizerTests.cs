using EBikeRental.Infrastructure.Payments;

namespace EBikeRental.UnitTests;

public sealed class TBankLogSanitizerTests
{
    [Fact]
    public void Serialize_RedactsSecretsAndPreservesDiagnostics()
    {
        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = "TBankTest",
            ["Token"] = "secret-token-value",
            ["Password"] = "secret-password",
            ["PaymentId"] = "9918050964",
            ["RebillId"] = "1234567890abcdef",
            ["Pan"] = "2200123456781234",
            ["DATA"] = new Dictionary<string, object?>
            {
                ["QR"] = "true",
                ["AccountToken"] = "abcdef1234567890"
            }
        };

        var json = TBankLogSanitizer.Serialize(payload);

        Assert.DoesNotContain("secret-token-value", json);
        Assert.DoesNotContain("secret-password", json);
        Assert.DoesNotContain("1234567890abcdef", json);
        Assert.DoesNotContain("2200123456781234", json);
        Assert.DoesNotContain("abcdef1234567890", json);
        Assert.Contains("\"Token\":\"***\"", json);
        Assert.Contains("\"Password\":\"***\"", json);
        Assert.Contains("\"TerminalKey\":\"TBankTest\"", json);
        Assert.Contains("\"PaymentId\":\"9918050964\"", json);
        Assert.Contains("\"RebillId\":\"1234…cdef\"", json);
        Assert.Contains("\"Pan\":\"2200***1234\"", json);
        Assert.Contains("\"AccountToken\":\"abcd…7890\"", json);
    }

    [Fact]
    public void SanitizeJson_RedactsPaymentLinkAndQrPayload()
    {
        var json = TBankLogSanitizer.SanitizeJson("""
        {
          "Success": true,
          "ErrorCode": "0",
          "PaymentId": "9918050964",
          "PaymentURL": "https://pay.tbank-online.com/secret-link",
          "Data": "https://qr.nspk.ru/secret-qr-payload"
        }
        """);

        Assert.DoesNotContain("secret-link", json);
        Assert.DoesNotContain("secret-qr-payload", json);
        Assert.Contains("\"Success\":true", json);
        Assert.Contains("\"ErrorCode\":\"0\"", json);
        Assert.Contains("\"PaymentId\":\"9918050964\"", json);
    }

    [Fact]
    public void SanitizeJson_RedactsNotificationSecrets()
    {
        var json = TBankLogSanitizer.SanitizeJson("""
        {
          "TerminalKey": "TBankTest",
          "Token": "notification-token",
          "PaymentId": "9918050964",
          "Status": "AUTHORIZED",
          "Pan": "2200******1234",
          "RebillId": "1234567890abcdef",
          "Data": {
            "AccountToken": "abcdef1234567890",
            "RequestKey": "req-1234567890"
          }
        }
        """);

        Assert.DoesNotContain("notification-token", json);
        Assert.DoesNotContain("1234567890abcdef", json);
        Assert.DoesNotContain("abcdef1234567890", json);
        Assert.DoesNotContain("req-1234567890", json);
        Assert.Contains("\"Token\":\"***\"", json);
        Assert.Contains("\"Pan\":\"2200******1234\"", json);
        Assert.Contains("\"RebillId\":\"1234…cdef\"", json);
        Assert.Contains("\"AccountToken\":\"abcd…7890\"", json);
    }
}
