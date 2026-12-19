// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;

namespace S1kdTools.Pdf;

/// <summary>How a reference line fared in the rendering.</summary>
public enum LineChange { Same, Moved, Restyled, Retexted, Missing, Extra }

/// <summary>One line of the line-by-line comparison.</summary>
public sealed class LineDiffEntry
{
    public required LineChange Change { get; init; }
    public TextLine? Actual { get; init; }
    public TextLine? Reference { get; init; }
    public double DeltaX { get; init; }
    public double DeltaY { get; init; }
    public double ResidualY { get; init; }
    public IReadOnlyList<string> StyleChanges { get; init; } = [];

    /// <summary>The reference text if there is one, else ours.</summary>
    public string Text => Reference?.Text ?? Actual?.Text ?? "";
}

/// <summary>The structural comparison of one page pair.</summary>
public sealed class PageStructureDiff
{
    public required IReadOnlyList<LineDiffEntry> Entries { get; init; }
    public required double PageShiftPt { get; init; }
    public required double PageShiftXPt { get; init; }
    public required double TextSimilarity { get; init; }
    public required bool Rewrapped { get; init; }
    public int Missing => Entries.Count(e => e.Change == LineChange.Missing);
    public int Extra => Entries.Count(e => e.Change == LineChange.Extra);
    public int Moved => Entries.Count(e => e.Change == LineChange.Moved);
    public int Restyled => Entries.Count(e => e.Change == LineChange.Restyled);
    public int Retexted => Entries.Count(e => e.Change == LineChange.Retexted);
    public int Same => Entries.Count(e => e.Change == LineChange.Same);
    public bool HasDifference => Entries.Any(e => e.Change != LineChange.Same);
}

/// <summary>Aligns two pages' text lines (LCS, then a fuzzy pass) and classifies each.</summary>
public static class StructureDiff
{
    public const double DefaultToleranceP = 0.75;

    /// <summary>Lower-cased, trimmed, whitespace runs collapsed to one space.</summary>
    public static string Normalise(string text)
    {
        var sb = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (char c in text.ToLowerInvariant())
        {
            if (char.IsWhiteSpace(c))
            {
                pendingSpace = sb.Length > 0;
                continue;
            }
            if (pendingSpace) sb.Append(' ');
            pendingSpace = false;
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static double SequenceSimilarity(IReadOnlyList<string> actual, IReadOnlyList<string> reference)
    {
        if (actual.Count == 0 && reference.Count == 0) return 1.0;
        if (actual.Count == 0 || reference.Count == 0) return 0.0;
        int max = Math.Max(actual.Count, reference.Count);
        if ((long)actual.Count * reference.Count > 25_000_000)
        {
            var bag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var w in reference) bag[w] = bag.GetValueOrDefault(w) + 1;
            int shared = 0;
            foreach (var w in actual)
                if (bag.TryGetValue(w, out int c) && c > 0) { bag[w] = c - 1; shared++; }
            return (double)shared / max;
        }
        var a = actual.Select(w => w.ToLowerInvariant()).ToArray();
        var b = reference.Select(w => w.ToLowerInvariant()).ToArray();
        return (double)LcsLength(a, b) / max;
    }

    private static int LcsLength(string[] a, string[] b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
                cur[j] = string.Equals(a[i - 1], b[j - 1], StringComparison.Ordinal) ? prev[j - 1] + 1 : Math.Max(prev[j], cur[j - 1]);
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    private static double TokenOverlap(string a, string b)
    {
        var ta = a.Split(' ').Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var tb = b.Split(' ').Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        ta.Remove("");
        tb.Remove("");
        if (ta.Count == 0 || tb.Count == 0) return 0;
        int shared = ta.Count(tb.Contains);
        return (double)shared / Math.Max(ta.Count, tb.Count);
    }

    public static PageStructureDiff Compare(PdfPageModel actual, PdfPageModel reference, double tolerancePt = DefaultToleranceP)
    {
        var A = actual.Lines;
        var R = reference.Lines;
        var na = A.Select(l => Normalise(l.Text)).ToArray();
        var nr = R.Select(l => Normalise(l.Text)).ToArray();
        int n = na.Length, m = nr.Length;

        var T = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                T[i, j] = na[i] == nr[j] ? T[i + 1, j + 1] + 1 : Math.Max(T[i + 1, j], T[i, j + 1]);

        var pairOfActual = new int[n];
        var pairOfReference = new int[m];
        Array.Fill(pairOfActual, -1);
        Array.Fill(pairOfReference, -1);
        var pairs = new List<(int A, int R)>();
        {
            int i = 0, j = 0;
            while (i < n && j < m)
            {
                if (na[i] == nr[j])
                {
                    pairs.Add((i, j));
                    pairOfActual[i] = j;
                    pairOfReference[j] = i;
                    i++;
                    j++;
                }
                else if (T[i + 1, j] >= T[i, j + 1]) i++;
                else j++;
            }
        }

        var candidates = new List<(int A, int R, double Score)>();
        for (int i = 0; i < n; i++)
        {
            if (pairOfActual[i] >= 0) continue;
            for (int j = 0; j < m; j++)
            {
                if (pairOfReference[j] >= 0) continue;
                double score = TokenOverlap(na[i], nr[j]);
                if (score >= 0.5) candidates.Add((i, j, score));
            }
        }
        foreach (var (i, j, _) in candidates.OrderByDescending(c => c.Score))
        {
            if (pairOfActual[i] >= 0 || pairOfReference[j] >= 0) continue;
            pairOfActual[i] = j;
            pairOfReference[j] = i;
            pairs.Add((i, j));
        }

        double shift = PdfMath.Median(pairs.Select(p => A[p.A].Baseline - R[p.R].Baseline));
        double shiftX = PdfMath.Median(pairs.Select(p => A[p.A].Bounds.Left - R[p.R].Bounds.Left));

        var entries = new List<LineDiffEntry>();
        for (int j = 0; j < m; j++)
        {
            var r = R[j];
            if (pairOfReference[j] < 0)
            {
                entries.Add(new LineDiffEntry { Change = LineChange.Missing, Reference = r });
                continue;
            }
            int i = pairOfReference[j];
            var a = A[i];
            double dx = a.Bounds.Left - r.Bounds.Left, dy = a.Baseline - r.Baseline, residual = dy - shift;
            var styles = StyleChanges(r, a);
            var change = na[i] != nr[j] ? LineChange.Retexted
                : styles.Count > 0 ? LineChange.Restyled
                : Math.Abs(dx) > tolerancePt || Math.Abs(residual) > tolerancePt ? LineChange.Moved
                : LineChange.Same;
            entries.Add(new LineDiffEntry
            {
                Change = change, Actual = a, Reference = r, DeltaX = dx, DeltaY = dy, ResidualY = residual, StyleChanges = styles,
            });
        }
        for (int i = 0; i < n; i++)
            if (pairOfActual[i] < 0)
                entries.Add(new LineDiffEntry { Change = LineChange.Extra, Actual = A[i] });

        var sorted = entries
            .OrderBy(e => (e.Reference ?? e.Actual)!.Baseline)
            .ThenBy(e => (e.Reference ?? e.Actual)!.Bounds.Left)
            .ToList();

        double similarity = SequenceSimilarity(actual.Words, reference.Words);
        bool rewrapped = similarity > 0.9 && (double)pairs.Count / Math.Max(1, Math.Max(n, m)) < 0.7;

        return new PageStructureDiff
        {
            Entries = sorted,
            PageShiftPt = shift,
            PageShiftXPt = shiftX,
            TextSimilarity = similarity,
            Rewrapped = rewrapped,
        };
    }

    private static List<string> StyleChanges(TextLine reference, TextLine ours)
    {
        var changes = new List<string>();
        static string Weight(bool bold) => bold ? "bold" : "normal";
        static string Style(bool italic) => italic ? "italic" : "normal";
        if (!string.Equals(reference.FontName, ours.FontName, StringComparison.Ordinal))
            changes.Add($"font-family {reference.FontName} \u2192 {ours.FontName}");
        if (Math.Abs(reference.FontSize - ours.FontSize) > 0.05)
            changes.Add(string.Create(CultureInfo.InvariantCulture, $"font-size {reference.FontSize:F1}pt \u2192 {ours.FontSize:F1}pt"));
        if (reference.Bold != ours.Bold)
            changes.Add($"font-weight {Weight(reference.Bold)} \u2192 {Weight(ours.Bold)}");
        if (reference.Italic != ours.Italic)
            changes.Add($"font-style {Style(reference.Italic)} \u2192 {Style(ours.Italic)}");
        if (!string.Equals(reference.Color, ours.Color, StringComparison.Ordinal))
            changes.Add($"color {reference.Color} \u2192 {ours.Color}");
        return changes;
    }
}
