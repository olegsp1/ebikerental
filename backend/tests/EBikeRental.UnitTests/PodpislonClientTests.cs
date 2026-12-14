using System.Net;
using System.Text;
using EBikeRental.Application.Abstractions;
using EBikeRental.Infrastructure.Podpislon;

namespace EBikeRental.UnitTests;

public sealed class PodpislonClientTests
{
    [Fact]
    public async Task RequestSigningAsync_SendsDocumentAndParsesId()
    {
        string? body = null;

        var client = CreateClient(async request =>
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal(
                "https://podpislon.test/integration/add-document",
                request.RequestUri!.ToString());
            Assert.Equal("test-key", request.Headers.GetValues("X-Api-Key").Single());

            body = await request.Content!.ReadAsStringAsync();

            return JsonResponse("{\"status\":true,\"result\":123}");
        });

        var result = await client.RequestSigningAsync(new PodpislonSigningRequest(
            Guid.NewGuid(),
            "contract.pdf",
            [1, 2, 3],
            "+79990000000",
            "Иван",
            "Иванов",
            null));

        Assert.Equal("123", result.ExternalDocumentId);
        Assert.Contains("\"fileName\":[\"contract.pdf\"]", body);
        Assert.Contains("\"agreement\":\"Y\"", body);
        Assert.DoesNotContain("second_name", body);
    }

    [Fact]
    public async Task GetDocumentAsync_ParsesProviderStatus()
    {
        var client = CreateClient(_ => Task.FromResult(JsonResponse(
            "[{\"id\":123,\"status\":\"30\",\"status_text\":\"Подписан\"}]")));

        var state = await client.GetDocumentAsync("123");

        Assert.NotNull(state);
        Assert.Equal("30", state!.Status);
        Assert.Contains("\"status\":\"30\"", state.ProviderPayload);
    }

    [Fact]
    public async Task GetDocumentFileAsync_DecodesBase64File()
    {
        var client = CreateClient(async request =>
        {
            Assert.Equal(
                "https://podpislon.test/integration/get-file",
                request.RequestUri!.ToString());
            Assert.Equal("id=123", await request.Content!.ReadAsStringAsync());

            return JsonResponse("{\"status\":true,\"result\":\"AQID\"}");
        });

        var file = await client.GetDocumentFileAsync("123");

        Assert.NotNull(file);
        Assert.Equal("application/pdf", file!.ContentType);
        Assert.Equal(new byte[] { 1, 2, 3 }, file.Content);
    }

    [Fact]
    public async Task RequestSigningAsync_ThrowsWhenApiKeyIsMissing()
    {
        var client = new PodpislonClient(
            new HttpClient(new StubHttpMessageHandler(_ =>
                Task.FromResult(JsonResponse("{}")))),
            new PodpislonOptions { ApiKey = string.Empty });

        await Assert.ThrowsAsync<PodpislonException>(() =>
            client.RequestSigningAsync(new PodpislonSigningRequest(
                Guid.NewGuid(),
                "contract.pdf",
                [1],
                "+79990000000",
                "Иван",
                "Иванов",
                null)));
    }

    private static PodpislonClient CreateClient(
        Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        => new(
            new HttpClient(new StubHttpMessageHandler(handler)),
            new PodpislonOptions
            {
                BaseUrl = "https://podpislon.test/integration",
                ApiKey = "test-key"
            });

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
