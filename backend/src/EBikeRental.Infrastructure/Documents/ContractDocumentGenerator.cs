using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Rentals;
using PuppeteerSharp;
using PuppeteerSharp.Media;

namespace EBikeRental.Infrastructure.Documents;

public sealed class ContractDocumentGenerator : IContractDocumentGenerator
{
    internal const string TemplateResource = "EBikeRental.Infrastructure.contract-template.html";

    private static readonly Regex PlaceholderPattern = new(
        @"\{\{(?<token>[^{}]+)\}\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Lazy<string> TemplateHtml = new(LoadTemplate);

    public async Task<byte[]> RenderAsync(
        ContractDocumentData data,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var html = BuildHtml(data);
        var launchOptions = new LaunchOptions
        {
            Headless = true,
            ExecutablePath = BrowserExecutableLocator.Resolve(),
            Args =
            [
                "--no-sandbox",
                "--disable-setuid-sandbox",
                "--disable-dev-shm-usage",
                "--disable-gpu",
                "--font-render-hinting=none"
            ]
        };

        await using var browser = await Puppeteer.LaunchAsync(launchOptions)
            .ConfigureAwait(false);
        await using var page = await browser.NewPageAsync()
            .ConfigureAwait(false);

        await page.SetContentAsync(html, new SetContentOptions
        {
            WaitUntil = [WaitUntilNavigation.Load],
            CancellationToken = cancellationToken
        }).ConfigureAwait(false);

        var pdf = await page.PdfDataAsync(new PdfOptions
        {
            PrintBackground = true,
            PreferCSSPageSize = true,
            DisplayHeaderFooter = false,
            MarginOptions = new MarginOptions
            {
                Top = "0",
                Bottom = "0",
                Left = "0",
                Right = "0"
            }
        }).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();
        return pdf;
    }

    internal static string BuildHtml(ContractDocumentData data)
    {
        var values = ContractTokenValues.Build(data);

        return PlaceholderPattern.Replace(TemplateHtml.Value, match =>
        {
            var token = match.Groups["token"].Value.Trim();
            if (!values.TryGetValue(token, out var value))
            {
                throw new InvalidOperationException(
                    $"Contract template placeholder '{{{{{token}}}}}' has no value.");
            }

            return WebUtility.HtmlEncode(value)
                .Replace("\r\n", "<br>", StringComparison.Ordinal)
                .Replace("\n", "<br>", StringComparison.Ordinal);
        });
    }

    private static string LoadTemplate()
    {
        using var stream = typeof(ContractDocumentGenerator).Assembly
            .GetManifestResourceStream(TemplateResource)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{TemplateResource}' was not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return reader.ReadToEnd();
    }
}
