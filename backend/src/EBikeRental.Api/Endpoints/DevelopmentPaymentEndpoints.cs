using System.Globalization;
using System.Net;
using EBikeRental.Application.Rentals;

namespace EBikeRental.Api.Endpoints;

/// <summary>
/// Development-only acquiring emulator. T-Bank sandbox is not available locally, so the
/// payment link issued by <c>TBankClient</c> points to this page: it shows the deal and
/// confirms the payment with one click. Never mapped outside Development.
/// </summary>
public static class DevelopmentPaymentEndpoints
{
    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    public static IEndpointRouteBuilder MapDevelopmentPaymentEndpoints(
        this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/dev/payments")
            .WithTags("Development: payments emulator");

        group.MapGet("/{orderId}", async (
            string orderId,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryParseOrderId(orderId, out var paymentId))
            {
                return Results.NotFound();
            }

            var deal = await service.GetByPaymentIdAsync(paymentId, cancellationToken);
            return deal is null
                ? Results.NotFound()
                : Html(RenderPage(orderId, deal, paid: false));
        })
        .WithName("DevelopmentPaymentPage")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/{orderId}/pay", async (
            string orderId,
            IRentalDealService service,
            CancellationToken cancellationToken) =>
        {
            if (!TryParseOrderId(orderId, out var paymentId))
            {
                return Results.NotFound();
            }

            var deal = await service.ConfirmPaymentByPaymentIdAsync(
                paymentId,
                cancellationToken);

            return deal is null
                ? Results.NotFound()
                : Html(RenderPage(orderId, deal, paid: true));
        })
        .WithName("DevelopmentPaymentConfirm")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    private static bool TryParseOrderId(string orderId, out Guid paymentId)
        => Guid.TryParseExact(orderId, "N", out paymentId);

    private static IResult Html(string html)
        => Results.Content(html, "text/html; charset=utf-8");

    private static string RenderPage(string orderId, RentalDealView deal, bool paid)
    {
        var amount = (deal.AmountKop / 100m).ToString("N2", RuCulture);
        var status = paid ? "Оплачено" : PaymentStatusLabel(deal.PaymentStatus);
        var period = $"{deal.PeriodStart:dd.MM.yyyy} — {deal.PeriodEnd:dd.MM.yyyy}";

        var action = paid
            ? """
              <p class="ok">
                Оплата подтверждена. Вернитесь на сайт: статус сделки обновится после
                нажатия «Обновить статус» или при фоновом опросе платежей.
              </p>
              """
            : $"""
               <form method="post" action="/api/dev/payments/{WebUtility.HtmlEncode(orderId)}/pay">
                 <button type="submit">Подтвердить оплату</button>
               </form>
               """;

        return $$"""
            <!doctype html>
            <html lang="ru">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Тестовая оплата</title>
              <style>
                :root { color-scheme: light; }
                * { box-sizing: border-box; }
                body {
                  margin: 0;
                  min-height: 100vh;
                  display: grid;
                  place-items: center;
                  padding: 1.5rem;
                  font-family: Inter, system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif;
                  color: #17202a;
                  background: #f6f7f9;
                }
                .card {
                  width: min(32rem, 100%);
                  display: grid;
                  gap: 1rem;
                  padding: 1.75rem;
                  border: 1px solid #d9dee7;
                  border-radius: 1rem;
                  background: #fff;
                  box-shadow: 0 12px 30px rgba(23, 32, 42, 0.08);
                }
                h1 { margin: 0; font-size: 1.35rem; }
                p { margin: 0; line-height: 1.5; }
                .badge {
                  width: fit-content;
                  padding: 0.2rem 0.6rem;
                  border-radius: 999px;
                  font-size: 0.8rem;
                  color: #0b5f59;
                  background: #d9f3ef;
                }
                .muted { color: #667085; font-size: 0.9rem; }
                dl {
                  display: grid;
                  gap: 0.5rem;
                  margin: 0;
                  padding: 0.9rem;
                  border-radius: 0.75rem;
                  background: #eef1f5;
                }
                dl div { display: flex; justify-content: space-between; gap: 1rem; }
                dt { color: #667085; }
                dd { margin: 0; text-align: right; }
                .ok { color: #067647; font-weight: 600; }
                button {
                  width: 100%;
                  padding: 0.75rem 1rem;
                  border: 0;
                  border-radius: 0.6rem;
                  font: inherit;
                  font-weight: 600;
                  color: #fff;
                  background: #0f766e;
                  cursor: pointer;
                }
                button:hover { background: #0b5f59; }
              </style>
            </head>
            <body>
              <main class="card">
                <p class="badge">Development · эмулятор Т-Банка</p>
                <h1>Тестовая оплата аренды</h1>
                <p class="muted">
                  Реальный платёж не создаётся. Страница нужна, чтобы локально проверить
                  ссылку на оплату и подтверждение сделки.
                </p>
                <dl>
                  <div><dt>Велосипед</dt><dd>{{WebUtility.HtmlEncode(deal.BikeName)}}</dd></div>
                  <div><dt>Инв. №</dt><dd>{{WebUtility.HtmlEncode(deal.BikeInventoryNo)}}</dd></div>
                  <div><dt>Период</dt><dd>{{WebUtility.HtmlEncode(period)}}</dd></div>
                  <div><dt>Сумма</dt><dd>{{WebUtility.HtmlEncode(amount)}} ₽</dd></div>
                  <div><dt>Статус</dt><dd>{{WebUtility.HtmlEncode(status)}}</dd></div>
                </dl>
                {{action}}
              </main>
            </body>
            </html>
            """;
    }

    private static string PaymentStatusLabel(string status) => status switch
    {
        "succeeded" => "Оплачен",
        "pending" => "Ожидает оплаты",
        "failed" => "Ошибка оплаты",
        "refunded" => "Возврат",
        _ => status
    };
}
