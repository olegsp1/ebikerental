using EBikeRental.Application.Abstractions;
using EBikeRental.Application.Rentals;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace EBikeRental.Infrastructure.Documents;

public sealed class ContractDocumentGenerator : IContractDocumentGenerator
{
    internal const string TemplateResource = "EBikeRental.Infrastructure.contract-template.pdf";
    internal const string LayoutResource = "EBikeRental.Infrastructure.contract-layout.json";
    private const string FontResource = "EBikeRental.Infrastructure.Roboto-Regular.ttf";
    private const string FontFamily = "Roboto";
    private const double MinFontSize = 6.0;

    // Template placeholder slots were captured from the original PDF text
    // bounds padded by 0.6pt on every side. The template uses Calibri, whose
    // glyph box is 0.75em above and 0.25em below the baseline.
    private const double PlaceholderInset = 0.6;
    private const double TemplateDescentRatio = 0.25;

    // Roboto has larger glyphs than Calibri at the same nominal size
    // (cap height 0.711em vs 0.632em), so scale values down to match the
    // surrounding contract text.
    private const double ValueFontScale = 0.89;

    private static readonly Lazy<byte[]> TemplateBytes =
        new(() => ReadResource(TemplateResource));

    private static readonly Lazy<byte[]> FontBytes =
        new(() => ReadResource(FontResource));

    private static readonly object FontResolverLock = new();

    public byte[] Render(ContractDocumentData data)
    {
        EnsureFontResolver();

        var values = ContractTokenValues.Build(data);
        var layout = ContractLayout.Current;

        using var input = new MemoryStream(TemplateBytes.Value, writable: false);
        using var document = PdfReader.Open(input, PdfDocumentOpenMode.Modify);

        foreach (var pageSlots in layout.Slots.GroupBy(slot => slot.Page))
        {
            if (pageSlots.Key < 1 || pageSlots.Key > document.PageCount)
            {
                continue;
            }

            var page = document.Pages[pageSlots.Key - 1];
            using var gfx = XGraphics.FromPdfPage(page, XGraphicsPdfPageOptions.Append);

            foreach (var strip in layout.ClearStrips.Where(item => item.Page == pageSlots.Key))
            {
                gfx.DrawRectangle(
                    XBrushes.White,
                    strip.X0,
                    strip.Y0,
                    strip.Width,
                    strip.Height);
            }

            foreach (var slot in pageSlots)
            {
                var value = ResolveValue(slot, values);
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                if (UsesPlaceholderBox(slot))
                {
                    // Only erase the placeholder glyphs themselves; the clear
                    // fragments include a 0.6pt margin that can clip adjacent
                    // punctuation (e.g. the parenthesis before a value).
                    gfx.DrawRectangle(
                        XBrushes.White,
                        slot.X + PlaceholderInset,
                        slot.Y + PlaceholderInset,
                        slot.Width - 2 * PlaceholderInset,
                        slot.Height - 2 * PlaceholderInset);
                }
                else
                {
                    foreach (var fragment in slot.Fragments)
                    {
                        gfx.DrawRectangle(
                            XBrushes.White,
                            fragment.X0,
                            fragment.Y0,
                            fragment.Width,
                            fragment.Height);
                    }
                }

                DrawValue(gfx, slot, value);
            }
        }

        using var output = new MemoryStream();
        document.Save(output, false);

        return output.ToArray();
    }

    private static string? ResolveValue(
        ContractSlot slot,
        IReadOnlyDictionary<string, string> values)
    {
        // The template repeats the total-days token in both equipment rows.
        // The second row is a filler for extra items and must not show days.
        if (slot.Token == "КОЛ_ВО_СУТОК" && slot.Page == 1 && slot.Y > 590)
        {
            return "—";
        }

        return values.TryGetValue(slot.Token, out var value) ? value : null;
    }

    internal static byte[] ReadResource(string name)
    {
        using var stream = typeof(ContractDocumentGenerator).Assembly
            .GetManifestResourceStream(name)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{name}' was not found.");

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return buffer.ToArray();
    }

    private static void DrawValue(XGraphics gfx, ContractSlot slot, string value)
    {
        var maxWidth = slot.Token == "ИТОГО"
            ? Math.Max(slot.Width, 90)
            : slot.Width;

        if (slot.Token == "АРЕНДОДАТЕЛЬ_РЕКВИЗИТЫ")
        {
            // The requisites block sits in a wide table cell but the placeholder
            // itself is only one line tall; keep it within the cell height.
            var requisitesBaseline = PlaceholderBaseline(slot);
            DrawWrapped(
                gfx,
                slot,
                value,
                Math.Max(1, 228 - PlaceholderInset),
                requisitesBaseline,
                maxLines: 3,
                startSize: Math.Min(slot.FontSize, 9.5));
            return;
        }

        if (UsesPlaceholderBox(slot))
        {
            // Draw on the same baseline and left edge as the replaced template
            // placeholder. The slot rectangle includes the 0.6pt capture padding.
            var x = slot.X + PlaceholderInset;
            var width = Math.Max(1, maxWidth - 2 * PlaceholderInset);
            var fontSize = Math.Min(slot.FontSize * ValueFontScale, slot.FontSize);

            var text = Fit(gfx, value, width, fontSize, out fontSize);

            gfx.DrawString(
                text,
                CreateFont(fontSize),
                XBrushes.Black,
                new XRect(x, PlaceholderBaseline(slot), width, 0),
                XStringFormats.BaseLineLeft);
            return;
        }

        // Manual cell boxes (equipment tables) already start at the cell's text
        // position and are rendered from the top-left corner.
        var cellText = Fit(gfx, value, maxWidth, slot.FontSize, out var cellFontSize);
        var cellY = slot.Y + cellFontSize * 0.12;

        gfx.DrawString(
            cellText,
            CreateFont(cellFontSize),
            XBrushes.Black,
            new XRect(slot.X, cellY, maxWidth, slot.Height),
            XStringFormats.TopLeft);
    }

    private static bool UsesPlaceholderBox(ContractSlot slot)
    {
        if (slot.Fragments.Count != 1)
        {
            return false;
        }

        // Placeholder clear boxes coincide with the slot bounds horizontally;
        // manual cell clear boxes are expanded by 1pt on every side.
        var fragment = slot.Fragments[0];

        return Math.Abs(fragment.X0 - slot.X) < 0.05 &&
               Math.Abs(fragment.X1 - (slot.X + slot.Width)) < 0.05;
    }

    private static double PlaceholderBaseline(ContractSlot slot)
        => slot.Y + slot.Height - PlaceholderInset - slot.FontSize * TemplateDescentRatio;

    private static void DrawWrapped(
        XGraphics gfx,
        ContractSlot slot,
        string value,
        double maxWidth,
        double baseline,
        int maxLines = 3,
        double startSize = 0)
    {
        var size = startSize > 0 ? startSize : slot.FontSize;

        var lines = SplitLines(gfx, value, maxWidth, size, maxLines, out var fontSize);
        var lineHeight = fontSize * 1.12;
        var x = slot.X + PlaceholderInset;
        var y = baseline;

        foreach (var line in lines)
        {
            gfx.DrawString(
                line,
                CreateFont(fontSize),
                XBrushes.Black,
                new XRect(x, y, maxWidth, 0),
                XStringFormats.BaseLineLeft);

            y += lineHeight;
        }
    }

    private static List<string> SplitLines(
        XGraphics gfx,
        string value,
        double maxWidth,
        double startSize,
        int maxLines,
        out double fontSize)
    {
        var words = value
            .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            fontSize = startSize;
            return [value];
        }

        fontSize = startSize;
        List<string>? lines = null;

        while (fontSize >= MinFontSize)
        {
            lines = [];
            var current = string.Empty;
            var measuredSize = fontSize;

            foreach (var word in words)
            {
                var candidate = current.Length == 0 ? word : $"{current} {word}";

                if (current.Length > 0 &&
                    gfx.MeasureString(candidate, CreateFont(measuredSize)).Width > maxWidth)
                {
                    lines.Add(current);
                    current = word;
                }
                else
                {
                    current = candidate;
                }
            }

            if (current.Length > 0)
            {
                lines.Add(current);
            }

            if (lines.Count <= maxLines &&
                lines.All(line =>
                    gfx.MeasureString(line, CreateFont(measuredSize)).Width <= maxWidth))
            {
                break;
            }

            fontSize -= 0.5;
        }

        fontSize = Math.Max(fontSize, MinFontSize);
        lines ??= [value];

        if (lines.Count > maxLines)
        {
            lines = lines.Take(maxLines).ToList();
            lines[^1] = Fit(
                gfx,
                $"{lines[^1]}…",
                maxWidth,
                fontSize,
                out fontSize);
        }

        return lines;
    }

    private static string Fit(
        XGraphics gfx,
        string value,
        double maxWidth,
        double startSize,
        out double fontSize)
    {
        fontSize = startSize;
        var font = CreateFont(fontSize);

        while (fontSize > MinFontSize &&
               gfx.MeasureString(value, font).Width > maxWidth)
        {
            fontSize = Math.Max(MinFontSize, fontSize - 0.5);
            font = CreateFont(fontSize);
        }

        if (gfx.MeasureString(value, font).Width <= maxWidth)
        {
            return value;
        }

        var trimmed = value;
        while (trimmed.Length > 1 &&
               gfx.MeasureString($"{trimmed}…", font).Width > maxWidth)
        {
            trimmed = trimmed[..^1];
        }

        return trimmed.Length < value.Length ? $"{trimmed.TrimEnd()}…" : trimmed;
    }

    private static XFont CreateFont(double size)
        => new(FontFamily, size, XFontStyleEx.Regular);

    private static void EnsureFontResolver()
    {
        if (GlobalFontSettings.FontResolver is not null)
        {
            return;
        }

        lock (FontResolverLock)
        {
            GlobalFontSettings.FontResolver ??= new RobotoFontResolver(FontBytes.Value);
        }
    }

    private sealed class RobotoFontResolver(byte[] fontData) : IFontResolver
    {
        private const string FaceName = "Roboto-Regular";

        public string DefaultFontName => FontFamily;

        public byte[]? GetFont(string faceName) => fontData;

        public FontResolverInfo? ResolveTypeface(
            string familyName,
            bool isBold,
            bool isItalic)
            => new(FaceName);
    }
}
