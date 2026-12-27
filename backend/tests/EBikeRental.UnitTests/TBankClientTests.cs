using System.Net;
using System.Text;
using EBikeRental.Infrastructure.Payments;

namespace EBikeRental.UnitTests;

public sealed class TBankClientTests
{
    [Fact]
    public async Task GetStateAsync_ParsesConfirmedPaymentWithoutCardMask()
    {
        var client = CreateClient("""
        {
          "Success": true,
          "ErrorCode": "0",
          "Message": "OK",
          "TerminalKey": "TBankTest",
          "Status": "CONFIRMED",
          "PaymentId": "13660",
          "OrderId": "21050",
          "Amount": 1230,
          "RebillId": "21813157"
        }
        """);

        var state = await client.GetStateAsync("13660");

        Assert.NotNull(state);
        Assert.Equal("13660", state!.PaymentId);
        Assert.Equal("CONFIRMED", state.Status);
        Assert.True(state.Confirmed);
        Assert.False(state.Failed);
        Assert.Equal("21813157", state.RebillId);
        Assert.Null(state.CardMask);
    }

    [Fact]
    public void Compute_MatchesDocumentedTBankExample()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["TerminalKey"] = "MerchantTerminalKey",
            ["Amount"] = 19200,
            ["OrderId"] = "00000",
            ["Description"] = "Подарочная карта на 1000 рублей"
        };

        var token = TBankToken.Compute(parameters, "11111111111111");

        Assert.Equal(
            "72dd466f8ace0a37a1f740ce5fb78101712bc0665d91a8108c7c8a0ccd426db2",
            token);
    }

    [Fact]
    public async Task GetCardsAsync_ParsesSavedCardList()
    {
        var client = CreateClient("""
        [
          {
            "CardId": "881900",
            "Pan": "2200******1234",
            "Status": "A",
            "RebillId": "6155312073",
            "CardType": 0,
            "ExpDate": "1230"
          },
          {
            "CardId": "881901",
            "Pan": "1111******0000",
            "Status": "D",
            "RebillId": "6155312074",
            "CardType": 0
          }
        ]
        """);

        var cards = await client.GetCardsAsync("customer-1");

        Assert.Equal(2, cards.Count);
        Assert.Equal("881900", cards[0].CardId);
        Assert.Equal("2200******1234", cards[0].Pan);
        Assert.Equal("A", cards[0].Status);
        Assert.Equal("6155312073", cards[0].RebillId);
        Assert.Equal("0", cards[0].CardType);
        Assert.Equal("D", cards[1].Status);
    }

    [Fact]
    public void VerifyNotificationToken_AcceptsValidSignatureAndRejectsTampering()
    {
        var client = CreateClient("{}");
        var parameters = new Dictionary<string, object?>
        {
            ["TerminalKey"] = "TBankTest",
            ["OrderId"] = "000000",
            ["Success"] = true,
            ["Status"] = "AUTHORIZED",
            ["PaymentId"] = "0000000",
            ["ErrorCode"] = "0",
            ["Amount"] = "1111",
            ["CardId"] = "000000",
            ["Pan"] = "200000******0000",
            ["ExpDate"] = "1111",
            ["RebillId"] = "000000"
        };
        parameters["Token"] = TBankToken.Compute(parameters, "secret");

        Assert.True(client.VerifyNotificationToken(parameters));

        parameters["Status"] = "CONFIRMED";
        Assert.False(client.VerifyNotificationToken(parameters));
    }

    [Fact]
    public void VerifyNotificationToken_IgnoresNestedDataAndReceipt()
    {
        var client = CreateClient("{}");
        var parameters = new Dictionary<string, object?>
        {
            ["TerminalKey"] = "TBankTest",
            ["OrderId"] = "000000",
            ["Success"] = true,
            ["Status"] = "CONFIRMED",
            ["PaymentId"] = "0000000",
            ["ErrorCode"] = "0",
            ["Amount"] = "1111"
        };
        parameters["Token"] = TBankToken.Compute(parameters, "secret");
        parameters["Data"] = new Dictionary<string, object?> { ["Phone"] = "+79000000000" };
        parameters["Receipt"] = new Dictionary<string, object?> { ["items"] = "[]" };

        Assert.True(client.VerifyNotificationToken(parameters));
    }

    [Fact]
    public async Task GetCardsAsync_ParsesSingleCardObject()
    {
        var client = CreateClient("""
        {
          "CardId": "881900",
          "Pan": "518223******0036",
          "Status": "A",
          "RebillId": "6155312073",
          "CardType": 0,
          "ExpDate": "1122"
        }
        """);

        var cards = await client.GetCardsAsync("customer-1");

        var card = Assert.Single(cards);
        Assert.Equal("881900", card.CardId);
        Assert.Equal("6155312073", card.RebillId);
        Assert.Equal("518223******0036", card.Pan);
        Assert.Equal("0", card.CardType);
    }

    private static TBankClient CreateClient(string responseJson)
    {
        var handler = new StubHttpMessageHandler(() =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    responseJson,
                    Encoding.UTF8,
                    "application/json")
            });
        var options = new TBankOptions
        {
            TerminalKey = "TBankTest",
            Password = "secret"
        };
        return new TBankClient(new HttpClient(handler), options);
    }

    private sealed class StubHttpMessageHandler(Func<HttpResponseMessage> response)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
            => Task.FromResult(response());
    }
}
