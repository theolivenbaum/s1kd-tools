// SPDX-License-Identifier: MIT

using System.Globalization;

namespace S1kdTools.Pdf;

/// <summary>A rectangle in top-left page points: X to the right, Y downwards.</summary>
public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    public double Left => X;
    public double Top => Y;
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CentreX => X + Width / 2;
    public double CentreY => Y + Height / 2;
    public double Area => Width * Height;
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static Rect FromEdges(double left, double top, double right, double bottom) =>
        new(left, top, right - left, bottom - top);

    /// <summary>The smallest rectangle containing both.</summary>
    public Rect Union(Rect other) => FromEdges(
        Math.Min(Left, other.Left), Math.Min(Top, other.Top),
        Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    /// <summary>Strict overlap on both axes.</summary>
    public bool Intersects(Rect other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    /// <summary>Overlap width × height; 0 when they do not overlap.</summary>
    public double IntersectionArea(Rect other)
    {
        double w = Math.Min(Right, other.Right) - Math.Max(Left, other.Left);
        double h = Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top);
        return w <= 0 || h <= 0 ? 0 : w * h;
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"({X:F1},{Y:F1}) {Width:F1}x{Height:F1}pt");
}

/// <summary>What a mark on a page is.</summary>
public enum MarkKind { Text, Rule, Fill, Stroke, Image }

/// <summary>One word of a text line.</summary>
public sealed class WordBox
{
    public required string Text { get; init; }
    public required Rect Bounds { get; init; }
}

/// <summary>A line of text as it was laid out.</summary>
public sealed class TextLine
{
    public required string Text { get; init; }
    public required Rect Bounds { get; init; }

    /// <summary>Distance of the baseline from the page top, points.</summary>
    public required double Baseline { get; init; }

    /// <summary>The dominant font, subset tag stripped.</summary>
    public required string FontName { get; init; }

    /// <summary>The dominant size, rounded to 0.1pt.</summary>
    public required double FontSize { get; init; }

    public required bool Bold { get; init; }
    public required bool Italic { get; init; }

    /// <summary>The dominant colour, <c>#rrggbb</c>.</summary>
    public required string Color { get; init; }

    public required IReadOnlyList<WordBox> Words { get; init; }

    /// <summary>The number of letters on the line.</summary>
    public required int GlyphCount { get; init; }

    /// <summary><c>{FontName} {FontSize:F1}pt[ bold][ italic] {Color}</c>.</summary>
    public string StyleKey =>
        string.Create(CultureInfo.InvariantCulture, $"{FontName} {FontSize:F1}pt") +
        (Bold ? " bold" : "") + (Italic ? " italic" : "") + " " + Color;
}

/// <summary>A non-text mark: a rule, a fill, a stroked path or an image.</summary>
public sealed class GraphicMark
{
    public required MarkKind Kind { get; init; }
    public required Rect Bounds { get; init; }

    /// <summary><c>#rrggbb</c>, or <c>(image)</c> for an image.</summary>
    public required string Color { get; init; }

    /// <summary>0 (white) .. 1 (black).</summary>
    public required double Darkness { get; init; }
}

/// <summary>One page: its frame, text lines and graphic marks, in top-left points.</summary>
public sealed class PdfPageModel
{
    public required int Number { get; init; }
    public required double Width { get; init; }
    public required double Height { get; init; }
    public int Rotation { get; init; }
    public required IReadOnlyList<TextLine> Lines { get; init; }
    public required IReadOnlyList<GraphicMark> Graphics { get; init; }

    /// <summary>The union of every mark; null when the page is blank.</summary>
    public Rect? ContentBounds
    {
        get
        {
            Rect? box = null;
            foreach (var l in Lines) box = box is { } b ? b.Union(l.Bounds) : l.Bounds;
            foreach (var g in Graphics) box = box is { } b ? b.Union(g.Bounds) : g.Bounds;
            return box;
        }
    }

    /// <summary>Every word of every line, in line order then word order.</summary>
    public IReadOnlyList<string> Words => Lines.SelectMany(l => l.Words.Select(w => w.Text)).ToList();

    public int WordCount => Lines.Sum(l => l.Words.Count);

    /// <summary>The line texts joined with newlines.</summary>
    public string Text => string.Join("\n", Lines.Select(l => l.Text));
}

/// <summary>A whole PDF as pages of lines and marks.</summary>
public sealed class PdfDocumentModel
{
    /// <summary>The path exactly as the caller gave it.</summary>
    public required string Path { get; init; }

    public required IReadOnlyList<PdfPageModel> Pages { get; init; }
    public int PageCount => Pages.Count;
    public int WordCount => Pages.Sum(p => p.WordCount);
    public IReadOnlyList<string> Words => Pages.SelectMany(p => p.Words).ToList();
}

/// <summary>Small shared numeric helpers.</summary>
internal static class PdfMath
{
    public static double Median(IEnumerable<double> values)
    {
        var sorted = values.ToList();
        if (sorted.Count == 0) return 0;
        sorted.Sort();
        int n = sorted.Count;
        return n % 2 == 1 ? sorted[n / 2] : (sorted[n / 2 - 1] + sorted[n / 2]) / 2;
    }

    public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    /// <summary>The first N−1 characters plus an ellipsis when longer than N.</summary>
    public static string Truncate(string text, int n) => text.Length <= n ? text : text[..(n - 1)] + "\u2026";

    /// <summary>The key of the most frequent group, first occurrence winning ties; default when empty.</summary>
    public static TKey? MostFrequent<TKey>(IEnumerable<TKey> keys) where TKey : notnull
    {
        var counts = new Dictionary<TKey, int>();
        var order = new List<TKey>();
        foreach (var k in keys)
        {
            if (counts.TryGetValue(k, out int c)) counts[k] = c + 1;
            else { counts[k] = 1; order.Add(k); }
        }
        TKey? best = default;
        int bestCount = 0;
        foreach (var k in order)
            if (counts[k] > bestCount) { best = k; bestCount = counts[k]; }
        return best;
    }

    public static string F(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);
}
