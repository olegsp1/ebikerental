using System.Net;
using System.Text;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Auth;
using EBikeRental.Infrastructure.SmsRu;
using Microsoft.Extensions.Logging.Abstractions;

namespace EBikeRental.UnitTests;

public sealed class SmsRuCallClientTests
{
    [Fact]
    public async Task StartAsync_ParsesIssuedNumbers()
    {
        string? pathAndQuery = null;

        var client = CreateClient(async request =>
        {
            pathAndQuery = request.RequestUri!.PathAndQuery;
            return JsonResponse("""
                {
                  "status": "OK",
                  "status_code": 100,
                  "check_id": "201737-542",
                  "call_phone": "+78005008275",
                  "call_phone_pretty": "+7 (800) 500-8275",
                  "call_phone2": "+74955008275",
                  "call_phone2_pretty": "+7 (495) 500-8275"
                }
                """);
        });

        var challenge = await client.StartAsync("+79255070602", "203.0.113.7");

        Assert.Equal("201737-542", challenge.CheckId);
        Assert.Equal("+78005008275", challenge.CallPhone);
        Assert.Equal("+7 (800) 500-8275", challenge.CallPhonePretty);
        Assert.Equal("+74955008275", challenge.CallPhone2);
        Assert.Contains("/callcheck/add?", pathAndQuery);
        Assert.Contains("api_id=test-api-id", pathAndQuery);
        Assert.Contains("phone=79255070602", pathAndQuery);
        Assert.Contains("ip=203.0.113.7", pathAndQuery);
        Assert.Contains("json=1", pathAndQuery);
    }

    [Fact]
    public async Task StartAsync_WithoutSpareNumber_LeavesItEmpty()
    {
        var client = CreateClient(_ => Task.FromResult(JsonResponse("""
            {
              "status": "OK",
              "status_code": 100,
              "check_id": "1",
              "call_phone": "+78005008275",
              "call_phone_pretty": "+7 (800) 500-8275"
            }
            """)));

        var challenge = await client.StartAsync("+79255070602", null);

        Assert.Null(challenge.CallPhone2);
        Assert.Null(challenge.CallPhone2Pretty);
        Assert.Equal("+7 (800) 500-8275", challenge.CallPhonePretty);
    }

    [Theory]
    [InlineData("400", PhoneCallState.Pending)]
    [InlineData("401", PhoneCallState.Confirmed)]
    [InlineData("402", PhoneCallState.Expired)]
    public async Task GetStateAsync_MapsCheckStatus(string checkStatus, PhoneCallState expected)
    {
        string? pathAndQuery = null;

        var client = CreateClient(request =>
        {
            pathAndQuery = request.RequestUri!.PathAndQuery;
            return Task.FromResult(JsonResponse($$"""
                {
                  "status": "OK",
                  "status_code": 100,
                  "check_status": "{{checkStatus}}",
                  "check_status_text": "статус"
                }
                """));
        });

        var state = await client.GetStateAsync("201737-542");

        Assert.Equal(expected, state);
        Assert.Contains("/callcheck/status?", pathAndQuery);
        Assert.Contains("check_id=201737-542", pathAndQuery);
    }

    [Fact]
    public async Task GetStateAsync_UnknownCheckId_IsExpired()
    {
        // sms.ru reports a wrong or stale check_id as status_code 402.
        var client = CreateClient(_ => Task.FromResult(JsonResponse("""
            {"status": "ERROR", "status_code": 402, "status_text": "Неверный check_id"}
            """)));

        Assert.Equal(PhoneCallState.Expired, await client.GetStateAsync("unknown"));
    }

    [Fact]
    public async Task StartAsync_RejectedPhone_IsValidationError()
    {
        var client = CreateClient(_ => Task.FromResult(JsonResponse("""
            {"status": "ERROR", "status_code": 202, "status_text": "Неверный номер"}
            """)));

        var exception = await Assert.ThrowsAsync<AuthException>(
            () => client.StartAsync("+79255070602", null));

        Assert.Equal("invalid_phone", exception.Code);
        Assert.Equal(400, exception.StatusCode);
    }

    [Fact]
    public async Task StartAsync_ProviderFailure_IsUnavailable()
    {
        var client = CreateClient(_ => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        var exception = await Assert.ThrowsAsync<AuthException>(
            () => client.StartAsync("+79255070602", null));

        Assert.Equal("verification_unavailable", exception.Code);
        Assert.Equal(503, exception.StatusCode);
    }

    [Fact]
    public async Task GetAccountInfoAsync_ParsesBalance()
    {
        string? pathAndQuery = null;

        var client = CreateClient(request =>
        {
            pathAndQuery = request.RequestUri!.PathAndQuery;
            return Task.FromResult(JsonResponse("""
                {
                  "status": "OK",
                  "status_code": 100,
                  "balance": 4762.58
                }
                """));
        });

        var info = await client.GetAccountInfoAsync();

        Assert.Equal(4762.58m, info.BalanceRubles);
        Assert.Contains("/my/balance?", pathAndQuery);
        Assert.Contains("api_id=test-api-id", pathAndQuery);
        Assert.Contains("json=1", pathAndQuery);
    }

    [Fact]
    public async Task GetAccountInfoAsync_ProviderError_Throws()
    {
        var client = CreateClient(_ => Task.FromResult(JsonResponse("""
            {"status": "ERROR", "status_code": 301, "status_text": "Неправильный api_id"}
            """)));

        var exception = await Assert.ThrowsAsync<SmsRuException>(
            () => client.GetAccountInfoAsync());

        Assert.Contains("status_code 301", exception.Message);
        Assert.DoesNotContain("test-api-id", exception.Message);
    }

    [Fact]
    public async Task GetAccountInfoAsync_Emulator_DoesNotCallProvider()
    {
        var client = new SmsRuCallClient(
            new HttpClient(new StubHttpMessageHandler(_ =>
                throw new InvalidOperationException("HTTP call is not expected"))),
            new SmsRuOptions { Emulator = true },
            NullLogger<SmsRuCallClient>.Instance);

        await Assert.ThrowsAsync<SmsRuException>(() => client.GetAccountInfoAsync());
    }

    [Fact]
    public async Task StartAsync_Emulator_DoesNotCallProvider()
    {
        var client = new SmsRuCallClient(
            new HttpClient(new StubHttpMessageHandler(_ =>
                throw new InvalidOperationException("HTTP call is not expected"))),
            new SmsRuOptions { Emulator = true },
            NullLogger<SmsRuCallClient>.Instance);

        var challenge = await client.StartAsync("+79255070602", null);

        Assert.False(string.IsNullOrWhiteSpace(challenge.CheckId));
        Assert.False(string.IsNullOrWhiteSpace(challenge.CallPhone));
        Assert.Equal(PhoneCallState.Confirmed, await client.GetStateAsync(challenge.CheckId));
    }

    private static SmsRuCallClient CreateClient(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        => new(
            new HttpClient(new StubHttpMessageHandler(handler))
            {
                BaseAddress = new Uri("https://sms.test/")
            },
            new SmsRuOptions { ApiId = "test-api-id" },
            NullLogger<SmsRuCallClient>.Instance);

    private static HttpResponseMessage JsonResponse(string json)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => handler(request);
    }
}
