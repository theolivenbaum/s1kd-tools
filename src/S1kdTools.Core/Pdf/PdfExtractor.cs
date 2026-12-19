// SPDX-License-Identifier: MIT

using System.Globalization;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Graphics.Colors;

using S1kdTools.IO;

namespace S1kdTools.Pdf;

/// <summary>Reads a PDF (through PdfPig) into the top-left page model. The only place PDF coordinates are seen.</summary>
public static class PdfExtractor
{
    /// <summary>Loads every page of the PDF at <paramref name="path"/> of <paramref name="fileSystem"/>. PdfPig's exceptions propagate.</summary>
    public static PdfDocumentModel Load(IS1kdFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(path);
        return Load(fileSystem.ReadAllBytes(path), path);
    }

    /// <summary>Loads every page of a PDF held in memory; <paramref name="name"/> is recorded as its path. PdfPig's exceptions propagate.</summary>
    public static PdfDocumentModel Load(byte[] pdf, string name = "(memory)")
    {
        ArgumentNullException.ThrowIfNull(pdf);
        string path = name;
        using var document = PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true });
        var pages = new List<PdfPageModel>();
        for (int i = 1; i <= document.NumberOfPages; i++)
            pages.Add(ReadPage(document.GetPage(i)));
        return new PdfDocumentModel { Path = path, Pages = pages };
    }

    /// <summary>Drops a 6-letter subset tag (<c>ABCDEF+</c>); <c>(unknown)</c> for null or empty.</summary>
    public static string NormaliseFontName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "(unknown)";
        if (name.Length > 7 && name[6] == '+') return name[7..];
        return name;
    }

    /// <summary>The darkness of a <c>#rrggbb</c> colour; 1.0 for anything else.</summary>
    public static double DarknessOf(string hex)
    {
        if (hex is null || hex.Length != 7 || hex[0] != '#') return 1.0;
        if (!int.TryParse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r) ||
            !int.TryParse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g) ||
            !int.TryParse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b))
            return 1.0;
        return Darkness(r / 255.0, g / 255.0, b / 255.0);
    }

    internal static double Darkness(double r, double g, double b) =>
        PdfMath.Clamp01(1 - (0.299 * r + 0.587 * g + 0.114 * b));

    internal static double DarknessOf(IColor? color)
    {
        if (color is null) return 1.0;
        var (r, g, b) = color.ToRGBValues();
        return Darkness(PdfMath.Clamp01(r), PdfMath.Clamp01(g), PdfMath.Clamp01(b));
    }

    internal static string HexOf(IColor? color)
    {
        if (color is null) return "#000000";
        var (r, g, b) = color.ToRGBValues();
        static int Channel(double v) => (int)Math.Round(PdfMath.Clamp01(v) * 255);
        return string.Create(CultureInfo.InvariantCulture, $"#{Channel(r):x2}{Channel(g):x2}{Channel(b):x2}");
    }

    private sealed record Frame(double OriginX, double OriginTop)
    {
        public Rect Map(PdfRectangle r) => Rect.FromEdges(r.Left - OriginX, OriginTop - r.Top, r.Right - OriginX, OriginTop - r.Bottom);
    }

    private sealed record WordInfo(string Text, Rect Bounds, double Baseline, IReadOnlyList<Letter> Letters);

    private static PdfPageModel ReadPage(Page page)
    {
        var crop = page.CropBox.Bounds;
        var frame = new Frame(crop.Left, crop.Top);

        var words = new List<WordInfo>();
        foreach (var word in page.GetWords())
        {
            if (string.IsNullOrWhiteSpace(word.Text) || word.Letters.Count == 0) continue;
            double baseline = frame.OriginTop - PdfMath.Median(word.Letters.Select(l => l.StartBaseLine.Y));
            words.Add(new WordInfo(word.Text, frame.Map(word.BoundingBox), baseline, word.Letters.ToList()));
        }
        words = words.OrderBy(w => w.Baseline).ThenBy(w => w.Bounds.Left).ToList();

        var lines = new List<TextLine>();
        var group = new List<WordInfo>();
        foreach (var w in words)
        {
            if (group.Count > 0)
            {
                double size = DominantSize(group.SelectMany(g => g.Letters));
                double tolerance = Math.Max(0.8, 0.35 * size);
                if (w.Baseline - group[^1].Baseline > tolerance)
                {
                    SplitColumns(group, lines);
                    group = new List<WordInfo>();
                }
            }
            group.Add(w);
        }
        if (group.Count > 0) SplitColumns(group, lines);

        var graphics = new List<GraphicMark>();
        foreach (var path in page.Paths)
        {
            var box = path.GetBoundingRectangle();
            if (box is null) continue;
            var color = path.IsFilled ? path.FillColor : path.StrokeColor;
            double darkness = DarknessOf(color);
            if (darkness < 0.04) continue;
            var r = frame.Map(box.Value);
            double w = r.Width, h = r.Height;
            if (w <= 0 && h <= 0) continue;
            double thin = Math.Min(w, h), along = Math.Max(w, h);
            var kind = thin <= 3.0 && along >= 4 * thin ? MarkKind.Rule : path.IsFilled ? MarkKind.Fill : MarkKind.Stroke;
            graphics.Add(new GraphicMark { Kind = kind, Bounds = r, Color = HexOf(color), Darkness = darkness });
        }
        foreach (var image in page.GetImages())
            graphics.Add(new GraphicMark { Kind = MarkKind.Image, Bounds = frame.Map(image.BoundingBox), Color = "(image)", Darkness = 0.5 });

        return new PdfPageModel
        {
            Number = page.Number,
            Width = crop.Width,
            Height = crop.Height,
            Rotation = page.Rotation.Value,
            Lines = lines,
            Graphics = graphics,
        };
    }

    private static double DominantSize(IEnumerable<Letter> letters)
    {
        var any = false;
        var keys = letters.Select(l => { any = true; return Math.Round(l.PointSize, 1); }).ToList();
        return any ? PdfMath.MostFrequent(keys) : 0;
    }

    private static void SplitColumns(List<WordInfo> group, List<TextLine> lines)
    {
        var ordered = group.OrderBy(w => w.Bounds.Left).ToList();
        double size = DominantSize(ordered.SelectMany(w => w.Letters));
        double columnGap = Math.Max(10.0, 2.5 * size);
        var run = new List<WordInfo>();
        foreach (var w in ordered)
        {
            if (run.Count > 0 && w.Bounds.Left - run[^1].Bounds.Right > columnGap)
            {
                lines.Add(BuildLine(run));
                run = new List<WordInfo>();
            }
            run.Add(w);
        }
        if (run.Count > 0) lines.Add(BuildLine(run));
    }

    private static TextLine BuildLine(List<WordInfo> run)
    {
        var words = run.OrderBy(w => w.Bounds.Left).ToList();
        var letters = words.SelectMany(w => w.Letters).ToList();
        var bounds = words[0].Bounds;
        foreach (var w in words.Skip(1)) bounds = bounds.Union(w.Bounds);

        string font = letters.Count == 0 ? "(unknown)" : PdfMath.MostFrequent(letters.Select(l => NormaliseFontName(l.FontDetails?.Name)))!;
        string color = letters.Count == 0 ? "#000000" : PdfMath.MostFrequent(letters.Select(l => HexOf(l.Color)))!;
        bool bold = font.Contains("bold", StringComparison.OrdinalIgnoreCase) || font.Contains("black", StringComparison.OrdinalIgnoreCase) ||
                    letters.Any(l => l.FontDetails is { } d && (d.IsBold || d.Weight >= 600));
        bool italic = font.Contains("italic", StringComparison.OrdinalIgnoreCase) || font.Contains("oblique", StringComparison.OrdinalIgnoreCase) ||
                      letters.Any(l => l.FontDetails is { IsItalic: true });

        return new TextLine
        {
            Text = string.Join(" ", words.Select(w => w.Text)),
            Bounds = bounds,
            Baseline = PdfMath.Median(words.Select(w => w.Baseline)),
            FontName = font,
            FontSize = Math.Round(DominantSize(letters), 1),
            Bold = bold,
            Italic = italic,
            Color = color,
            Words = words.Select(w => new WordBox { Text = w.Text, Bounds = w.Bounds }).ToList(),
            GlyphCount = letters.Count,
        };
    }
}
