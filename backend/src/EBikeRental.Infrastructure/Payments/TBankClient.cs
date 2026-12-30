using System.Net.Http.Json;
using System.Text.Json;
using EBikeRental.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace EBikeRental.Infrastructure.Payments;

public sealed class TBankClient(
    HttpClient http,
    TBankOptions options,
    ILogger<TBankClient>? logger = null) : ITBankClient
{
    private readonly ILogger<TBankClient> _logger = logger ?? NullLogger<TBankClient>.Instance;

    private static readonly HashSet<string> FailedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "REJECTED",
        "CANCELED",
        "CANCELLED",
        "AUTH_FAIL",
        "DEADLINE_EXPIRED"
    };

    public async Task<TBankPaymentSession> InitAsync(
        TBankInitRequest request,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            var sandboxOrderId = request.OrderId.ToString("N");
            var baseUrl = string.IsNullOrWhiteSpace(options.EmulatorPaymentUrlBase)
                ? "https://pay.tbank.local"
                : options.EmulatorPaymentUrlBase.TrimEnd('/');

            return new TBankPaymentSession(
                sandboxOrderId,
                $"{baseUrl}/{sandboxOrderId}",
                "NEW");
        }

        EnsureConfigured();

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["Amount"] = request.AmountKop,
            ["OrderId"] = request.OrderId.ToString("N"),
            ["Description"] = request.Description,
            ["PayType"] = "O",
            ["Language"] = "ru"
        };

        if (request.Method == TBankPaymentMethod.Sbp)
        {
            // For SBP, Recurrent=Y requests account binding together with the
            // payment; DATA.QR=true asks T-Bank to prepare a dynamic QR. Regular
            // SBP payments and attempts on terminals without SBP autopayments
            // must omit Recurrent.
            if (request.Recurrent)
            {
                payload["Recurrent"] = "Y";
            }

            payload["DATA"] = new Dictionary<string, string>
            {
                ["QR"] = "true"
            };
        }
        else
        {
            if (request.Recurrent)
            {
                payload["Recurrent"] = "Y";
                AddIfSet(payload, "CustomerKey", request.CustomerKey);
            }

            // T-Bank requires OperationInitiatorType inside DATA for card payments.
            // A parent card-capture payment (with Recurrent=Y) is CIT CC ("1"),
            // a regular payment link is "0" and a merchant-initiated renewal is "R".
            var initiatorType = request.OperationInitiatorType
                ?? (request.Recurrent ? "1" : "0");
            payload["DATA"] = new Dictionary<string, string>
            {
                ["OperationInitiatorType"] = initiatorType
            };
        }

        AddIfSet(payload, "NotificationURL", options.NotificationUrl);
        AddIfSet(payload, "SuccessURL", options.SuccessUrl);
        AddIfSet(payload, "FailURL", options.FailUrl);

        try
        {
            return await SendInitAsync(payload, request, cancellationToken);
        }
        catch (TBankException exception) when (
            request.Method == TBankPaymentMethod.Sbp &&
            request.Recurrent &&
            IsSbpAccountBindingUnavailable(exception))
        {
            // T-Bank returns ErrorCode 5 when SBP autopayments/account binding
            // are not enabled on the terminal. Fall back to a regular SBP QR
            // payment so the rental can still be paid manually.
            _logger.LogWarning(
                "T-Bank SBP account binding rejected ({ErrorCode}: {Error}); retrying Init without Recurrent.",
                exception.ProviderErrorCode,
                exception.Message);
            payload.Remove("Recurrent");
            return await SendInitAsync(payload, request, cancellationToken);
        }
    }

    private async Task<TBankPaymentSession> SendInitAsync(
        Dictionary<string, object?> payload,
        TBankInitRequest request,
        CancellationToken cancellationToken)
    {
        using var exchange = await PostAsync("Init", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "Init", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "Init");

        var paymentId = GetString(root, "PaymentId");
        var paymentUrl = GetString(root, "PaymentURL");

        var isMitInit =
            string.Equals(request.OperationInitiatorType, "R", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(request.OperationInitiatorType, "I", StringComparison.OrdinalIgnoreCase);
        var isSbp = request.Method == TBankPaymentMethod.Sbp;
        if (string.IsNullOrWhiteSpace(paymentId) ||
            (!isMitInit && !isSbp && string.IsNullOrWhiteSpace(paymentUrl)))
        {
            throw new TBankException("T-Bank Init response has no PaymentId or PaymentURL.");
        }

        return new TBankPaymentSession(
            paymentId,
            paymentUrl ?? string.Empty,
            GetString(root, "Status") ?? "NEW");
    }

    private static bool IsSbpAccountBindingUnavailable(TBankException exception)
    {
        if (exception.ProviderErrorCode is "5" or "9999")
        {
            return true;
        }

        return exception.Message.Contains(
                   "Обратитесь в поддержку",
                   StringComparison.OrdinalIgnoreCase) ||
               exception.Message.Contains(
                   "Внутренняя ошибка",
                   StringComparison.OrdinalIgnoreCase);
    }

    public async Task<TBankPaymentState?> GetStateAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            return new TBankPaymentState(paymentId, "NEW", Confirmed: false, Failed: false);
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(paymentId))
        {
            return null;
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["PaymentId"] = paymentId
        };

        using var exchange = await PostAsync("GetState", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "GetState", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "GetState");

        var status = GetString(root, "Status");
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return BuildState(
            GetString(root, "PaymentId") ?? paymentId,
            status,
            root);
    }

    public async Task<TBankPaymentState> ChargeAsync(
        TBankChargeRequest request,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            // The emulator has no real card to decline, so a saved sandbox card
            // is charged successfully and the rental is renewed automatically.
            return new TBankPaymentState(
                request.PaymentId,
                "CONFIRMED",
                Confirmed: true,
                Failed: false,
                RebillId: request.RebillId);
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(request.PaymentId) ||
            string.IsNullOrWhiteSpace(request.RebillId))
        {
            throw new TBankException("T-Bank Charge requires PaymentId and RebillId.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["PaymentId"] = request.PaymentId,
            ["RebillId"] = request.RebillId
        };

        using var exchange = await PostAsync("Charge", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "Charge", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "Charge");

        var status = GetString(root, "Status") ?? "CONFIRMED";
        return BuildState(
            GetString(root, "PaymentId") ?? request.PaymentId,
            status,
            root);
    }

    public async Task<TBankQrSession> GetQrAsync(
        string paymentId,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            var baseUrl = string.IsNullOrWhiteSpace(options.EmulatorPaymentUrlBase)
                ? "https://pay.tbank.local"
                : options.EmulatorPaymentUrlBase.TrimEnd('/');
            return new TBankQrSession(
                $"{baseUrl}/{paymentId}",
                $"sandbox-{paymentId}");
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(paymentId))
        {
            throw new TBankException("T-Bank GetQr requires PaymentId.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["PaymentId"] = paymentId,
            ["DataType"] = "PAYLOAD",
            ["PaymentMethod"] = "SBP"
        };

        using var exchange = await PostAsync("GetQr", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "GetQr", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "GetQr");

        var data = GetString(root, "Data");
        if (string.IsNullOrWhiteSpace(data))
        {
            throw new TBankException("T-Bank GetQr response has no QR payload.");
        }

        return new TBankQrSession(data, GetString(root, "RequestKey"));
    }

    public async Task<TBankAccountLinkState?> GetAddAccountQrStateAsync(
        string requestKey,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            if (string.IsNullOrWhiteSpace(requestKey))
            {
                return null;
            }

            return new TBankAccountLinkState(
                "ACTIVE",
                $"sandbox-sbp-{requestKey}",
                "sandbox",
                "СБП");
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(requestKey))
        {
            throw new TBankException("T-Bank GetAddAccountQrState requires RequestKey.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["RequestKey"] = requestKey,
            ["PaymentMethod"] = "SBP"
        };

        using var exchange = await PostAsync("GetAddAccountQrState", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "GetAddAccountQrState", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "GetAddAccountQrState");

        var status = GetString(root, "Status");
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return new TBankAccountLinkState(
            status,
            GetString(root, "AccountToken"),
            GetString(root, "BankMemberId"),
            GetString(root, "BankMemberName"));
    }

    public async Task<TBankPaymentState> ChargeQrAsync(
        TBankChargeQrRequest request,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator)
        {
            return new TBankPaymentState(
                request.PaymentId,
                "CONFIRMED",
                Confirmed: true,
                Failed: false,
                AccountToken: request.AccountToken);
        }

        EnsureConfigured();

        if (string.IsNullOrWhiteSpace(request.PaymentId) ||
            string.IsNullOrWhiteSpace(request.AccountToken))
        {
            throw new TBankException("T-Bank ChargeQr requires PaymentId and AccountToken.");
        }

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["PaymentId"] = request.PaymentId,
            ["AccountToken"] = request.AccountToken,
            ["PaymentMethod"] = "SBP"
        };

        using var exchange = await PostAsync("ChargeQr", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "ChargeQr", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        EnsureProviderSuccess(root, "ChargeQr");

        var status = GetString(root, "Status") ?? "CONFIRMED";
        return BuildState(
            GetString(root, "PaymentId") ?? request.PaymentId,
            status,
            root);
    }

    public async Task<IReadOnlyList<TBankCard>> GetCardsAsync(
        string customerKey,
        CancellationToken cancellationToken = default)
    {
        if (options.SandboxEmulator || string.IsNullOrWhiteSpace(customerKey))
        {
            return [];
        }

        EnsureConfigured();

        var payload = new Dictionary<string, object?>
        {
            ["TerminalKey"] = options.TerminalKey,
            ["CustomerKey"] = customerKey
        };

        using var exchange = await PostAsync("GetCardList", payload, cancellationToken);
        var body = exchange.Body;
        EnsureHttpSuccess(exchange.Response, "GetCardList", body);

        using var json = ParseJson(body);
        var root = json.RootElement;

        if (root.ValueKind == JsonValueKind.Object &&
            TryGetProperty(root, "Success", out var successValue) &&
            successValue.ValueKind == JsonValueKind.False)
        {
            EnsureProviderSuccess(root, "GetCardList");
        }

        var cards = new List<TBankCard>();
        foreach (var item in ExtractCardItems(root))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            cards.Add(new TBankCard(
                CardId: GetString(item, "CardId") ?? string.Empty,
                RebillId: GetString(item, "RebillId"),
                Pan: GetString(item, "Pan"),
                Status: GetString(item, "Status"),
                CardType: GetString(item, "CardType")));
        }

        return cards;
    }

    public bool VerifyNotificationToken(IReadOnlyDictionary<string, object?> parameters)
    {
        if (string.IsNullOrWhiteSpace(options.Password))
        {
            return false;
        }

        var provided = parameters.TryGetValue("Token", out var tokenValue)
            ? Convert.ToString(tokenValue, System.Globalization.CultureInfo.InvariantCulture)
            : null;

        if (string.IsNullOrWhiteSpace(provided))
        {
            return false;
        }

        // T-Bank notification token excludes nested Data/Receipt objects.
        var tokenParameters = parameters
            .Where(pair =>
                !string.Equals(pair.Key, "Data", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(pair.Key, "Receipt", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        var expected = TBankToken.Compute(tokenParameters, options.Password);
        return string.Equals(provided.Trim(), expected, StringComparison.OrdinalIgnoreCase);
    }

    private static IEnumerable<JsonElement> ExtractCardItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray().ToList();
        }

        if (root.ValueKind != JsonValueKind.Object)
        {
            return [];
        }

        if (TryGetProperty(root, "Cards", out var cards) &&
            cards.ValueKind == JsonValueKind.Array)
        {
            return cards.EnumerateArray().ToList();
        }

        if (TryGetProperty(root, "Pan", out _) ||
            TryGetProperty(root, "CardId", out _) ||
            TryGetProperty(root, "RebillId", out _))
        {
            return [root];
        }

        return [];
    }

    private static TBankPaymentState BuildState(
        string paymentId,
        string status,
        JsonElement root)
    {
        return new TBankPaymentState(
            paymentId,
            status,
            Confirmed: string.Equals(status, "CONFIRMED", StringComparison.OrdinalIgnoreCase),
            Failed: FailedStatuses.Contains(status),
            RebillId: GetString(root, "RebillId"),
            CardMask: GetString(root, "Pan") ?? GetString(root, "MaskedCard"),
            CardBrand: GetString(root, "CardType") ?? GetString(root, "CardBrand"),
            CardId: GetString(root, "CardId"),
            AccountToken: GetString(root, "AccountToken") ?? GetNestedString(root, "Data", "AccountToken"),
            RequestKey: GetString(root, "RequestKey") ?? GetNestedString(root, "Data", "RequestKey"));
    }

    private static string? GetNestedString(
        JsonElement root,
        string objectName,
        string propertyName)
    {
        if (!TryGetProperty(root, objectName, out var nested) ||
            nested.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return GetString(nested, propertyName);
    }

    private static void AddIfSet(
        IDictionary<string, object?> payload,
        string key,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            payload[key] = value;
        }
    }

    private async Task<TBankExchange> PostAsync(
        string operation,
        Dictionary<string, object?> payload,
        CancellationToken cancellationToken)
    {
        payload["Token"] = TBankToken.Compute(payload, options.Password);
        _logger.LogInformation(
            "T-Bank outgoing request {Operation}: {RequestPayload}",
            operation,
            TBankLogSanitizer.Serialize(payload));

        HttpResponseMessage? response = null;
        try
        {
            response = await http.PostAsync(
                Url(operation),
                JsonContent.Create(payload),
                cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogInformation(
                "T-Bank incoming response {Operation}: HTTP {StatusCode} {ResponsePayload}",
                operation,
                (int)response.StatusCode,
                TBankLogSanitizer.SanitizeJson(body));

            return new TBankExchange(response, body);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            response?.Dispose();
            _logger.LogWarning("T-Bank request {Operation} was cancelled.", operation);
            throw;
        }
        catch (Exception exception)
        {
            response?.Dispose();
            _logger.LogError(exception, "T-Bank request {Operation} failed.", operation);
            throw;
        }
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(options.TerminalKey) ||
            string.IsNullOrWhiteSpace(options.Password))
        {
            throw new TBankException(
                "T-Bank acquiring is not configured. Set TBank:TerminalKey and TBank:Password.");
        }
    }

    private Uri Url(string path)
        => new($"{options.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}");

    private static JsonDocument ParseJson(string body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException exception)
        {
            throw new TBankException("T-Bank returned invalid JSON.", exception);
        }
    }

    private static void EnsureHttpSuccess(
        HttpResponseMessage response,
        string operation,
        string body)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            throw new TBankException(
                $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
        }

        try
        {
            using var json = JsonDocument.Parse(body);
            EnsureProviderSuccess(json.RootElement, operation);
        }
        catch (JsonException)
        {
            throw new TBankException(
                $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
        }

        throw new TBankException(
            $"T-Bank {operation} failed with HTTP {(int)response.StatusCode}.");
    }

    private static void EnsureProviderSuccess(JsonElement root, string operation)
    {
        var success = TryGetProperty(root, "Success", out var successValue) &&
                      successValue.ValueKind == JsonValueKind.True;

        if (success)
        {
            return;
        }

        var errorCode = GetString(root, "ErrorCode");
        var details = GetString(root, "Details");
        var message = GetString(root, "Message")
            ?? details
            ?? errorCode
            ?? "unknown error";

        throw new TBankException(
            $"T-Bank {operation} failed: {message}",
            providerErrorCode: errorCode,
            providerDetails: details);
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (!TryGetProperty(root, name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static bool TryGetProperty(
        JsonElement root,
        string name,
        out JsonElement value)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out value))
        {
            return true;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private sealed class TBankExchange(HttpResponseMessage response, string body) : IDisposable
    {
        public HttpResponseMessage Response { get; } = response;

        public string Body { get; } = body;

        public void Dispose() => Response.Dispose();
    }
}
