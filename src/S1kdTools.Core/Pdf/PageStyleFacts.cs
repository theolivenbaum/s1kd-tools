// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;

namespace S1kdTools.Pdf;

/// <summary>A text style and how much of the page (or document) is set in it.</summary>
public sealed class FontUsage
{
    public required string Font { get; init; }
    public required double Size { get; init; }
    public required bool Bold { get; init; }
    public required bool Italic { get; init; }
    public required string Color { get; init; }
    public required int Glyphs { get; init; }
    public required int Lines { get; init; }
    public required string Sample { get; init; }

    /// <summary><c>{Font} {Size:F1}pt[ bold][ italic][ {Color} unless black]</c>.</summary>
    public string Key =>
        string.Create(CultureInfo.InvariantCulture, $"{Font} {Size:F1}pt") +
        (Bold ? " bold" : "") + (Italic ? " italic" : "") + (Color != "#000000" ? " " + Color : "");
}

/// <summary>A line-start position and how many lines start there.</summary>
public readonly record struct IndentStop(double X, int Lines);

/// <summary>Layout facts measured off one page.</summary>
public sealed class PageStyleFacts
{
    public required int PageNumber { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
    public required string PaperName { get; init; }
    public required Rect? ContentBounds { get; init; }
    public required double MarginLeft { get; init; }
    public required double MarginTop { get; init; }
    public required double MarginRight { get; init; }
    public required double MarginBottom { get; init; }
    public required FontUsage? Body { get; init; }
    public required IReadOnlyList<FontUsage> Fonts { get; init; }
    public required double Leading { get; init; }
    public required double LineHeightRatio { get; init; }
    public required IReadOnlyList<IndentStop> IndentStops { get; init; }
    public required IReadOnlyList<TextLine> HeaderLines { get; init; }
    public required IReadOnlyList<TextLine> FooterLines { get; init; }
    public required IReadOnlyList<GraphicMark> Rules { get; init; }
    public required IReadOnlyList<GraphicMark> Fills { get; init; }
    public required IReadOnlyList<GraphicMark> Images { get; init; }
    public required int LineCount { get; init; }
    public required int WordCount { get; init; }
}

/// <summary>Layout facts measured off a whole document.</summary>
public sealed class DocumentStyleFacts
{
    public required IReadOnlyList<PageStyleFacts> Pages { get; init; }
    public required string PaperName { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
    public required double MarginLeft { get; init; }
    public required double MarginRight { get; init; }
    public required double MarginTop { get; init; }
    public required double MarginBottom { get; init; }
    public required FontUsage? Body { get; init; }
    public required IReadOnlyList<FontUsage> Fonts { get; init; }
    public required double Leading { get; init; }
    public required double LineHeightRatio { get; init; }
    public required IReadOnlyList<IndentStop> IndentStops { get; init; }
    public required IReadOnlyList<string> RunningHeader { get; init; }
    public required IReadOnlyList<string> RunningFooter { get; init; }
    public required int RuleCount { get; init; }
    public required int FillCount { get; init; }
    public required int ImageCount { get; init; }
}

/// <summary>Derives the layout a stylesheet must have set from the page model.</summary>
public static class StyleAnalyser
{
    private static readonly (string Name, double W, double H)[] Papers =
    [
        ("A3", 841.89, 1190.55),
        ("A4", 595.28, 841.89),
        ("A5", 419.53, 595.28),
        ("US Letter", 612.0, 792.0),
        ("US Legal", 612.0, 1008.0),
        ("US Tabloid", 792.0, 1224.0),
    ];

    public static double ToMillimetres(double points) => points * 25.4 / 72;

    public static string PaperName(double width, double height)
    {
        static bool Close(double a, double b) => Math.Abs(a - b) < 2.0;
        foreach (var (name, w, h) in Papers)
        {
            if (Close(width, w) && Close(height, h)) return name;
            if (Close(width, h) && Close(height, w)) return name + " landscape";
        }
        return string.Create(CultureInfo.InvariantCulture, $"{width:F1}x{height:F1}pt");
    }

    /// <summary>Every maximal run of digits replaced by one <c>#</c>.</summary>
    public static string MaskDigits(string text)
    {
        var sb = new StringBuilder(text.Length);
        bool inDigits = false;
        foreach (char c in text)
        {
            if (char.IsDigit(c))
            {
                if (!inDigits) sb.Append('#');
                inDigits = true;
            }
            else
            {
                sb.Append(c);
                inDigits = false;
            }
        }
        return sb.ToString();
    }

    internal static List<FontUsage> FontList(IEnumerable<TextLine> lines)
    {
        var groups = new List<(string Font, double Size, bool Bold, bool Italic, string Color, List<TextLine> Lines)>();
        var index = new Dictionary<(string, double, bool, bool, string), int>();
        foreach (var l in lines)
        {
            var key = (l.FontName, l.FontSize, l.Bold, l.Italic, l.Color);
            if (!index.TryGetValue(key, out int i))
            {
                i = groups.Count;
                index[key] = i;
                groups.Add((l.FontName, l.FontSize, l.Bold, l.Italic, l.Color, new List<TextLine>()));
            }
            groups[i].Lines.Add(l);
        }
        return groups.Select(g =>
        {
            var longest = g.Lines[0];
            foreach (var l in g.Lines) if (l.Text.Length > longest.Text.Length) longest = l;
            return new FontUsage
            {
                Font = g.Font, Size = g.Size, Bold = g.Bold, Italic = g.Italic, Color = g.Color,
                Glyphs = g.Lines.Sum(l => l.GlyphCount), Lines = g.Lines.Count,
                Sample = PdfMath.Truncate(longest.Text, 60),
            };
        }).OrderByDescending(f => f.Glyphs).ToList();
    }

    private static List<(double X, int Count)> GroupLefts(IEnumerable<TextLine> lines)
    {
        var order = new List<double>();
        var counts = new Dictionary<double, int>();
        foreach (var l in lines)
        {
            double x = Math.Round(l.Bounds.Left, 0);
            if (counts.TryGetValue(x, out int c)) counts[x] = c + 1;
            else { counts[x] = 1; order.Add(x); }
        }
        return order.Select(x => (x, counts[x])).ToList();
    }

    private static double PageLeading(PdfPageModel page, FontUsage? body)
    {
        if (body is null || body.Size <= 0) return 0;
        var baselines = page.Lines.Where(l => l.FontName == body.Font && Math.Abs(l.FontSize - body.Size) < 0.05)
            .Select(l => l.Baseline).OrderBy(b => b).ToList();
        var gaps = new List<double>();
        for (int i = 1; i < baselines.Count; i++)
        {
            double gap = baselines[i] - baselines[i - 1];
            if (gap > 0.1 && gap < 3 * body.Size) gaps.Add(gap);
        }
        return PdfMath.Median(gaps);
    }

    public static PageStyleFacts Analyse(PdfPageModel page)
    {
        var content = page.ContentBounds;
        var fonts = FontList(page.Lines);
        var body = fonts.Count > 0 ? fonts[0] : null;
        double leading = PageLeading(page, body);
        var stops = GroupLefts(page.Lines).OrderByDescending(s => s.Count).Take(6).OrderBy(s => s.X)
            .Select(s => new IndentStop(s.X, s.Count)).ToList();
        double headerLimit = 0.15 * page.Height;
        double footerLimit = page.Height * (1 - 0.15);
        return new PageStyleFacts
        {
            PageNumber = page.Number,
            Width = page.Width,
            Height = page.Height,
            PaperName = PaperName(page.Width, page.Height),
            ContentBounds = content,
            MarginLeft = content is { } c1 ? c1.Left : 0,
            MarginTop = content is { } c2 ? c2.Top : 0,
            MarginRight = content is { } c3 ? page.Width - c3.Right : 0,
            MarginBottom = content is { } c4 ? page.Height - c4.Bottom : 0,
            Fonts = fonts,
            Body = body,
            Leading = leading,
            LineHeightRatio = body is { Size: > 0 } ? leading / body.Size : 0,
            IndentStops = stops,
            HeaderLines = page.Lines.Where(l => l.Baseline <= headerLimit).ToList(),
            FooterLines = page.Lines.Where(l => l.Baseline >= footerLimit).ToList(),
            Rules = page.Graphics.Where(g => g.Kind == MarkKind.Rule).ToList(),
            Fills = page.Graphics.Where(g => g.Kind is MarkKind.Fill or MarkKind.Stroke).ToList(),
            Images = page.Graphics.Where(g => g.Kind == MarkKind.Image).ToList(),
            LineCount = page.Lines.Count,
            WordCount = page.WordCount,
        };
    }

    public static DocumentStyleFacts Analyse(PdfDocumentModel document)
    {
        var pages = document.Pages.Select(Analyse).ToList();
        var withContent = pages.Where(p => p.ContentBounds is not null).ToList();
        double Min(Func<PageStyleFacts, double> f) => withContent.Count == 0 ? 0 : withContent.Min(f);

        var allLines = document.Pages.SelectMany(p => p.Lines).ToList();
        var fonts = FontList(allLines);
        var body = fonts.Count > 0 ? fonts[0] : null;
        double leading = PdfMath.Median(pages.Select(p => p.Leading).Where(l => l > 0));
        var stops = GroupLefts(allLines).Where(s => s.Count >= 2).OrderByDescending(s => s.Count).Take(8).OrderBy(s => s.X)
            .Select(s => new IndentStop(s.X, s.Count)).ToList();

        return new DocumentStyleFacts
        {
            Pages = pages,
            PaperName = pages.Count > 0 ? pages[0].PaperName : "(none)",
            Width = pages.Count > 0 ? pages[0].Width : 0,
            Height = pages.Count > 0 ? pages[0].Height : 0,
            MarginLeft = Min(p => p.MarginLeft),
            MarginRight = Min(p => p.MarginRight),
            MarginTop = Min(p => p.MarginTop),
            MarginBottom = Min(p => p.MarginBottom),
            Fonts = fonts,
            Body = body,
            Leading = leading,
            LineHeightRatio = body is { Size: > 0 } ? leading / body.Size : 0,
            IndentStops = stops,
            RunningHeader = RunningText(document, pages, header: true),
            RunningFooter = RunningText(document, pages, header: false),
            RuleCount = pages.Sum(p => p.Rules.Count),
            FillCount = pages.Sum(p => p.Fills.Count),
            ImageCount = pages.Sum(p => p.Images.Count),
        };
    }

    private static List<string> RunningText(PdfDocumentModel document, List<PageStyleFacts> pages, bool header)
    {
        if (pages.Count == 0) return [];
        bool single = pages.Count == 1;
        int quorum = single ? 1 : 2;
        var counts = new Dictionary<string, int>();
        var order = new List<string>();
        foreach (var p in pages)
        {
            IEnumerable<TextLine> band = header ? p.HeaderLines : p.FooterLines;
            if (single)
                band = header
                    ? band.Where(l => l.Baseline <= 0.08 * p.Height)
                    : band.Where(l => l.Baseline >= p.Height - 0.08 * p.Height);
            var seen = new HashSet<string>();
            foreach (var l in band)
            {
                string masked = MaskDigits(l.Text);
                if (!seen.Add(masked)) continue;
                if (counts.TryGetValue(masked, out int c)) counts[masked] = c + 1;
                else { counts[masked] = 1; order.Add(masked); }
            }
        }
        return order.Where(t => counts[t] >= quorum).OrderByDescending(t => counts[t]).Take(6).ToList();
    }
}
