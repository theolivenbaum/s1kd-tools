// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace S1kdTools.Pdf;

/// <summary>The machine-readable pdfdiff report (<c>s1kd-pdfdiff/1</c>), and the page outline pdfdump shares.</summary>
public static class JsonReport
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>Serialises an ordered tree of dictionaries, lists and scalars as the reports do.</summary>
    public static string Serialize(object? value) => JsonSerializer.Serialize(value, Options);

    /// <summary><c>Math.Round(v, d)</c> for finite values, 0 otherwise.</summary>
    internal static double R(double v, int d) => double.IsFinite(v) ? Math.Round(v, d) : 0;

    /// <summary>The whole comparison as <c>s1kd-pdfdiff/1</c> JSON (indented, no trailing newline).</summary>
    public static string Write(PdfComparison c) => Serialize(new Dictionary<string, object?>
    {
        ["schema"] = "s1kd-pdfdiff/1",
        ["actual"] = Document(c.Actual, c.ActualStyle),
        ["reference"] = Document(c.Reference, c.ReferenceStyle),
        ["score"] = new Dictionary<string, object?>
        {
            ["parity"] = R(c.ParityScore, 2),
            ["pageCountAgreement"] = R(c.PageCountAgreement, 4),
            ["textAgreement"] = R(c.TextAgreement, 4),
            ["pageTextAgreement"] = R(c.PageTextAgreement, 4),
            ["inkAmountAgreement"] = R(c.InkAmountAgreement, 4),
            ["inkPlacementAgreement"] = R(c.InkPlacementAgreement, 4),
        },
        ["firstDivergentPage"] = c.FirstDivergentPage,
        ["identical"] = c.Identical,
        ["progressLine"] = c.ProgressLine,
        ["styleFindings"] = c.StyleFindings.Select(f => (object?)new Dictionary<string, object?>
        {
            ["property"] = f.Property,
            ["actual"] = f.Actual,
            ["reference"] = f.Reference,
            ["delta"] = f.Delta,
            ["foHint"] = f.FoHint,
            ["severity"] = f.Severity.ToString().ToLowerInvariant(),
        }).ToList(),
        ["pages"] = c.Pages.Select(p => (object?)Page(c, p)).ToList(),
    });

    private static Dictionary<string, object?> Document(PdfDocumentModel d, DocumentStyleFacts f) => new()
    {
        ["path"] = d.Path,
        ["pages"] = d.PageCount,
        ["words"] = d.WordCount,
        ["paper"] = f.PaperName,
        ["pageWidthPt"] = R(f.Width, 2),
        ["pageHeightPt"] = R(f.Height, 2),
        ["marginsPt"] = new Dictionary<string, object?>
        {
            ["left"] = R(f.MarginLeft, 2),
            ["right"] = R(f.MarginRight, 2),
            ["top"] = R(f.MarginTop, 2),
            ["bottom"] = R(f.MarginBottom, 2),
        },
        ["bodyStyle"] = f.Body?.Key,
        ["leadingPt"] = R(f.Leading, 2),
        ["lineHeightRatio"] = R(f.LineHeightRatio, 3),
        ["fonts"] = FontList(f.Fonts, 12),
        ["runningHeader"] = f.RunningHeader.ToList(),
        ["runningFooter"] = f.RunningFooter.ToList(),
        ["rules"] = f.RuleCount,
        ["fills"] = f.FillCount,
        ["images"] = f.ImageCount,
    };

    private static Dictionary<string, object?> Page(PdfComparison c, PageComparison p)
    {
        var page = new Dictionary<string, object?>
        {
            ["number"] = p.Number,
            ["inActual"] = p.InActual,
            ["inReference"] = p.InReference,
            ["actualWords"] = p.ActualWords,
            ["referenceWords"] = p.ReferenceWords,
            ["score"] = R(p.Score, 4),
            ["hasDifference"] = p.HasDifference,
            ["detailed"] = p.Detailed,
            ["verdict"] = p.Verdict,
        };
        if (p.Ink is not { } ink || p.Structure is not { } s) return page;

        page["ink"] = new Dictionary<string, object?>
        {
            ["geometryMatches"] = ink.GeometryMatches,
            ["actualCoverage"] = R(ink.ActualInkCoverage, 5),
            ["referenceCoverage"] = R(ink.ReferenceInkCoverage, 5),
            ["ratio"] = double.IsInfinity(ink.InkRatio) ? null : R(ink.InkRatio, 4),
            ["iou"] = R(ink.InkIoU, 4),
            ["differingFraction"] = R(ink.DifferingFraction, 5),
            ["meanAbsError"] = R(ink.MeanAbsError, 5),
            ["verticalShiftPt"] = R(ink.VerticalShiftPt, 2),
            ["totalRegions"] = ink.TotalRegions,
            ["regions"] = ink.Regions.Select(r => (object?)new Dictionary<string, object?>
            {
                ["kind"] = r.Kind.ToString(),
                ["where"] = r.Where,
                ["boundsPt"] = Box(r.Bounds),
                ["pageFraction"] = R(r.PageFraction, 5),
                ["actualInk"] = R(r.ActualInk, 4),
                ["referenceInk"] = R(r.ReferenceInk, 4),
                ["summary"] = r.Summary,
                ["referenceText"] = r.ReferenceText.ToList(),
                ["actualText"] = r.ActualText.ToList(),
            }).ToList(),
        };

        var structure = new Dictionary<string, object?>
        {
            ["pageShiftPt"] = R(s.PageShiftPt, 2),
            ["pageShiftXPt"] = R(s.PageShiftXPt, 2),
            ["textSimilarity"] = R(s.TextSimilarity, 4),
            ["rewrapped"] = s.Rewrapped,
            ["counts"] = new Dictionary<string, object?>
            {
                ["same"] = s.Same,
                ["moved"] = s.Moved,
                ["restyled"] = s.Restyled,
                ["retexted"] = s.Retexted,
                ["missing"] = s.Missing,
                ["extra"] = s.Extra,
            },
        };
        if (p.Detailed)
            structure["changes"] = s.Entries.Where(e => e.Change != LineChange.Same).Select(e =>
            {
                bool both = e.Actual is not null && e.Reference is not null;
                return (object?)new Dictionary<string, object?>
                {
                    ["change"] = e.Change.ToString().ToLowerInvariant(),
                    ["text"] = e.Text,
                    ["actualText"] = e.Actual?.Text,
                    ["referenceText"] = e.Reference?.Text,
                    ["deltaXPt"] = both ? R(e.DeltaX, 2) : null,
                    ["deltaYPt"] = both ? R(e.DeltaY, 2) : null,
                    ["residualYPt"] = both ? R(e.ResidualY, 2) : null,
                    ["styleChanges"] = e.StyleChanges.ToList(),
                    ["referenceStyle"] = e.Reference?.StyleKey,
                    ["actualStyle"] = e.Actual?.StyleKey,
                    ["referenceAt"] = e.Reference is { } r ? new List<double> { R(r.Bounds.Left, 1), R(r.Baseline, 1) } : null,
                    ["actualAt"] = e.Actual is { } a ? new List<double> { R(a.Bounds.Left, 1), R(a.Baseline, 1) } : null,
                };
            }).ToList();
        page["structure"] = structure;

        if (p.Detailed)
        {
            page["referenceOutline"] = Outline(c.Reference.Pages[p.Number - 1]);
            page["actualOutline"] = Outline(c.Actual.Pages[p.Number - 1]);
        }
        return page;
    }

    /// <summary>A page's lines and graphics, in model order.</summary>
    public static Dictionary<string, object?> Outline(PdfPageModel page) => new()
    {
        ["widthPt"] = R(page.Width, 2),
        ["heightPt"] = R(page.Height, 2),
        ["lines"] = page.Lines.Select(l => (object?)new Dictionary<string, object?>
        {
            ["text"] = l.Text,
            ["xPt"] = R(l.Bounds.Left, 1),
            ["baselinePt"] = R(l.Baseline, 1),
            ["widthPt"] = R(l.Bounds.Width, 1),
            ["font"] = l.FontName,
            ["sizePt"] = l.FontSize,
            ["bold"] = l.Bold,
            ["italic"] = l.Italic,
            ["color"] = l.Color,
        }).ToList(),
        ["graphics"] = page.Graphics.Select(g => (object?)new Dictionary<string, object?>
        {
            ["kind"] = g.Kind.ToString().ToLowerInvariant(),
            ["boundsPt"] = Box(g.Bounds),
            ["color"] = g.Color,
        }).ToList(),
    };

    internal static List<double> Box(Rect r) => [R(r.X, 1), R(r.Y, 1), R(r.Width, 1), R(r.Height, 1)];

    internal static List<object?> FontList(IEnumerable<FontUsage> fonts, int count) => fonts.Take(count).Select(f => (object?)new Dictionary<string, object?>
    {
        ["font"] = f.Font,
        ["sizePt"] = f.Size,
        ["bold"] = f.Bold,
        ["italic"] = f.Italic,
        ["color"] = f.Color,
        ["glyphs"] = f.Glyphs,
        ["lines"] = f.Lines,
        ["sample"] = f.Sample,
    }).ToList();
}
