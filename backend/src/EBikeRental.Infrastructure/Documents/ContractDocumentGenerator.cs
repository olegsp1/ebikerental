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
    internal const string FrameworkTemplateResource =
        "EBikeRental.Infrastructure.framework-contract-template.html";
    internal const string HandoverTemplateResource =
        "EBikeRental.Infrastructure.handover-act-template.html";
    internal const string ReturnTemplateResource =
        "EBikeRental.Infrastructure.return-act-template.html";
    internal const string ParentalConsentTemplateResource =
        "EBikeRental.Infrastructure.parental-consent-template.html";

    private static readonly Regex PlaceholderPattern = new(
        @"\{\{(?<token>[^{}]+)\}\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Lazy<string> FrameworkTemplate = new(
        () => LoadTemplate(FrameworkTemplateResource));
    private static readonly Lazy<string> HandoverTemplate = new(
        () => LoadTemplate(HandoverTemplateResource));
    private static readonly Lazy<string> ReturnTemplate = new(
        () => LoadTemplate(ReturnTemplateResource));
    private static readonly Lazy<string> ParentalConsentTemplate = new(
        () => LoadTemplate(ParentalConsentTemplateResource));

    public Task<byte[]> RenderFrameworkContractAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default)
        => RenderAsync(
            FrameworkTemplate,
            ContractTokenValues.BuildFramework(data),
            cancellationToken);

    public Task<byte[]> RenderHandoverActAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default)
        => RenderAsync(
            HandoverTemplate,
            ContractTokenValues.BuildHandover(data),
            cancellationToken);

    public Task<byte[]> RenderReturnActAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default)
        => RenderAsync(
            ReturnTemplate,
            ContractTokenValues.BuildReturn(data),
            cancellationToken);

    public Task<byte[]> RenderParentalConsentAsync(
        RentalDocumentData data,
        CancellationToken cancellationToken = default)
        => RenderAsync(
            ParentalConsentTemplate,
            ContractTokenValues.BuildParentalConsent(data),
            cancellationToken);

    internal static string BuildHtml(
        Lazy<string> template,
        IReadOnlyDictionary<string, string> values)
    {
        return PlaceholderPattern.Replace(template.Value, match =>
        {
            var token = match.Groups["token"].Value.Trim();
            if (!values.TryGetValue(token, out var value))
            {
                throw new InvalidOperationException(
                    $"Document template placeholder '{{{{{token}}}}}' has no value.");
            }

            return WebUtility.HtmlEncode(value)
                .Replace("\r\n", "<br>", StringComparison.Ordinal)
                .Replace("\n", "<br>", StringComparison.Ordinal);
        });
    }

    private static async Task<byte[]> RenderAsync(
        Lazy<string> template,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var html = BuildHtml(template, values);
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

    private static string LoadTemplate(string resourceName)
    {
        using var stream = typeof(ContractDocumentGenerator).Assembly
            .GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{resourceName}' was not found.");
        using var reader = new StreamReader(stream, Encoding.UTF8);

        return reader.ReadToEnd();
    }
}
