// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;

namespace S1kdTools.Pdf;

/// <summary>The human-readable pdfdiff report.</summary>
public static class MarkdownReport
{
    private const string Signed = "+0.0;-0.0;0.0";
    private const string Signed2 = "+0.0;-0.0";

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
    private static string F(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture);

    private static string Cell(string? text) =>
        string.IsNullOrEmpty(text) ? "\u2014" : text.Replace("|", "\\|").Replace("\n", " ");

    private static string Trim(string text, int n) => PdfMath.Truncate(text.Replace("|", "\\|").Replace("`", "'"), n);

    private static string Short(string verdict)
    {
        int dash = verdict.IndexOf('\u2014');
        string s = dash > 0 ? verdict[..dash].Trim() : verdict;
        return s.Length > 40 ? s[..39] + "\u2026" : s;
    }

    public static string Write(PdfComparison c, PdfCompareOptions options)
    {
        var sb = new StringBuilder();
        void L(string line = "") => sb.Append(line).Append('\n');

        // 1. Header
        L("# PDF comparison report");
        L();
        L(Inv($"- **this rendering** \u2014 `{c.Actual.Path}` \u2014 {c.Actual.PageCount} page(s), {c.Actual.WordCount} words"));
        L(Inv($"- **reference** \u2014 `{c.Reference.Path}` \u2014 {c.Reference.PageCount} page(s), {c.Reference.WordCount} words"));
        L();
        if (c.Identical)
        {
            L("**The two renderings agree on every page.**");
            L();
        }

        // 2. Score
        L(Inv($"## Parity score \u2014 {c.ParityScore:F1} / 100"));
        L();
        L("| component | weight | agreement | points |");
        L("|---|---:|---:|---:|");
        void Component(string name, double weight, double agreement) =>
            L(Inv($"| {name} | {weight:F0} | {agreement:P1} | {weight * agreement:F1} |"));
        Component("page count", PdfComparer.PageCountWeight, c.PageCountAgreement);
        Component("text (document-wide, pagination-blind)", PdfComparer.TextWeight, c.TextAgreement);
        Component("text (per page)", PdfComparer.PageTextWeight, c.PageTextAgreement);
        Component("ink quantity", PdfComparer.InkAmountWeight, c.InkAmountAgreement);
        Component("ink placement (IoU)", PdfComparer.InkPlacementWeight, c.InkPlacementAgreement);
        L();
        L("```");
        L(c.ProgressLine);
        L("```");
        L();
        L("Track the components, not just the total. They fail in a fixed order: text agreement has to reach 1.0 before page count can, and page count before ink placement means anything \u2014 a page compared against the wrong page scores nonsense.");
        L();

        // 3. Document metrics
        L("## Document metrics");
        L();
        L("| metric | this rendering | reference | delta |");
        L("|---|---:|---:|---:|");
        void Numeric(string name, double a, double r, string format)
        {
            string delta = Math.Abs(a - r) < 1e-9 ? "\u2014" : (a > r ? "+" : "") + F(a - r, format);
            L($"| {name} | {F(a, format)} | {F(r, format)} | {delta} |");
        }
        void TextRow(string name, string a, string r) => L($"| {name} | {a} | {r} | {(a == r ? "\u2014" : "differs")} |");

        Numeric("pages", c.Actual.PageCount, c.Reference.PageCount, "F0");
        Numeric("words", c.Actual.WordCount, c.Reference.WordCount, "F0");
        int slotsA = c.Pages.Count(p => p.InActual), slotsR = c.Pages.Count(p => p.InReference);
        Numeric("words per page (mean)", slotsA == 0 ? 0 : (double)c.Actual.WordCount / slotsA,
            slotsR == 0 ? 0 : (double)c.Reference.WordCount / slotsR, "F1");
        Numeric("text lines", c.Actual.Pages.Sum(p => p.Lines.Count), c.Reference.Pages.Sum(p => p.Lines.Count), "F0");
        var inked = c.Pages.Where(p => p.Ink is not null).Select(p => p.Ink!).ToList();
        if (inked.Count > 0)
        {
            Numeric("ink coverage per page (mean %)", inked.Average(i => i.ActualInkCoverage * 100), inked.Average(i => i.ReferenceInkCoverage * 100), "F2");
            L(Inv($"| differing pixels per page (mean %) | {inked.Average(i => i.DifferingFraction * 100):F2} | \u2014 | \u2014 |"));
            double iou = inked.Average(i => i.InkIoU);
            L($"| ink placement IoU (mean) | {F(iou, "F3")} | 1.000 | {F(iou - 1, "+0.000;-0.000")} |");
            L(Inv($"| clustered difference regions | {inked.Sum(i => i.TotalRegions)} | 0 | \u2014 |"));
        }
        TextRow("paper", c.ActualStyle.PaperName, c.ReferenceStyle.PaperName);
        TextRow("body style", c.ActualStyle.Body?.Key ?? "(no text)", c.ReferenceStyle.Body?.Key ?? "(no text)");
        static string M(DocumentStyleFacts f) => Inv($"{f.MarginLeft:F1}/{f.MarginRight:F1}/{f.MarginTop:F1}/{f.MarginBottom:F1}");
        TextRow("margins L/R/T/B (pt)", M(c.ActualStyle), M(c.ReferenceStyle));
        TextRow("leading (pt)", F(c.ActualStyle.Leading, "F1"), F(c.ReferenceStyle.Leading, "F1"));
        L();
        L($"First page that differs: **{(c.FirstDivergentPage is { } fd ? fd.ToString(CultureInfo.InvariantCulture) : "none")}**.");
        L();

        // 4. Per-page metrics
        L("## Per-page metrics");
        L();
        L("`ink%` is the share of the page carrying ink; `IoU` is how much of the combined ink lands in the same place on both sides; `diff%` is the share of pixels that differ; `shift` is the best-fit vertical displacement of the whole page.");
        L();
        L("| page | words | ref words | text | ink% | ref ink% | ink ratio | IoU | diff% | shift | regions | verdict |");
        L("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var p in c.Pages)
        {
            if (p.Ink is not { } ink || p.Structure is not { } s)
            {
                L(Inv($"| {p.Number} | {p.ActualWords} | {p.ReferenceWords} | \u2014 | \u2014 | \u2014 | \u2014 | \u2014 | \u2014 | \u2014 | \u2014 | {Short(p.Verdict)} |"));
                continue;
            }
            string ratio = double.IsInfinity(ink.InkRatio) ? "\u221e" : F(ink.InkRatio, "F3");
            L(Inv($"| {p.Number} | {p.ActualWords} | {p.ReferenceWords} | {s.TextSimilarity:P0} | {ink.ActualInkCoverage * 100:F2} | {ink.ReferenceInkCoverage * 100:F2} | {ratio} | {ink.InkIoU:F3} | {ink.DifferingFraction * 100:F2} | {F(s.PageShiftPt, Signed)}pt | {ink.Regions.Count} | {Short(p.Verdict)} |"));
        }
        L();

        // 5. Style differences
        L("## Style differences");
        L();
        if (c.StyleFindings.Count == 0)
        {
            L("None: paper, margins, fonts, leading, running heads and graphic counts all agree.");
            L();
        }
        else
        {
            L("Measured off the ink of both documents, stated as the property a stylesheet sets. These are document-wide, so one fix here usually removes many page findings.");
            L();
            L("| | property | this rendering | reference | delta | set in |");
            L("|---|---|---|---|---|---|");
            foreach (var f in c.StyleFindings)
            {
                string mark = f.Severity switch { StyleSeverity.Structural => "\u203c", StyleSeverity.Significant => "\u2022", _ => "\u00b7" };
                L($"| {mark} | `{f.Property}` | {Cell(f.Actual)} | {Cell(f.Reference)} | {Cell(f.Delta)} | {Cell(f.FoHint)} |");
            }
            L();
            L("\u203c structural \u00b7 \u2022 significant \u00b7 \u00b7 minor");
            L();
        }

        // 6. Detailed pages
        foreach (var p in c.Pages.Where(p => p.Detailed))
            DetailedPage(sb, c, p, options);

        // 7. Further pages
        int further = c.Pages.Count(p => p.HasDifference && !p.Detailed);
        if (further > 0)
        {
            L(Inv($"> {further} further page(s) differ. They are counted in every metric above but not taken apart here: differences cascade, and the page-1-of-them teardown is almost always the cause of the rest. Pass `--all-pages` once the page above is clean."));
            L();
        }

        // 8. What to change next
        WhatNext(sb, c);
        return sb.ToString();
    }

    private static void DetailedPage(StringBuilder sb, PdfComparison c, PageComparison p, PdfCompareOptions options)
    {
        void L(string line = "") => sb.Append(line).Append('\n');
        L(Inv($"## Page {p.Number} \u2014 first divergence, in detail"));
        L();
        L($"**{p.Verdict}**");
        L();
        if (p.Ink is not { } ink || p.Structure is not { } s)
        {
            L("Only one of the two documents has this page, so there is nothing to lay side by side.");
            L();
            return;
        }
        L(Inv($"- page box \u2014 this rendering {ink.ActualWidth:F1}x{ink.ActualHeight:F1}pt, reference {ink.ReferenceWidth:F1}x{ink.ReferenceHeight:F1}pt"));
        L($"- whole-page vertical shift \u2014 {F(s.PageShiftPt, Signed)}pt (horizontal {F(s.PageShiftXPt, Signed)}pt)");
        L(Inv($"- lines \u2014 {s.Same} unchanged, {s.Moved} moved, {s.Restyled} restyled, {s.Retexted} retexted, {s.Missing} missing, {s.Extra} extra"));
        if (options.ImageDirectory is { } dir)
            L($"- images \u2014 `{Path.Combine(dir, Inv($"page-{p.Number:D3}-diff.png"))}` (reference faded, differing regions boxed in red), plus `-actual.png` and `-reference.png`");
        L();

        // Where the ink differs
        L("### Where the ink differs");
        L();
        if (ink.Regions.Count == 0)
        {
            L("No clustered ink difference: whatever differs on this page is structural rather than visual.");
            L();
        }
        else
        {
            L("Differing pixels, dilated and grouped into connected regions. Regions where one side has ink the other does not come first, then the largest. Boxes are in points from the top-left of the **reference** page.");
            L();
            if (ink.RegionsShiftCompensated)
            {
                L($"*The whole page is displaced by {F(ink.VerticalShiftPt, Signed2)}pt, and that displacement was compensated for before clustering \u2014 otherwise every line on the page would contribute a sliver region saying the same thing. What follows is what differs **beyond** the shift. The metrics above are measured unaligned, so the shift itself still counts against them.*");
                L();
            }
            if (ink.TotalRegions > ink.Regions.Count)
            {
                L(Inv($"*{ink.TotalRegions} regions were found; the {ink.Regions.Count} listed here are the ones that carry the most, and the rest are smaller. This is a cap, not the whole picture.*"));
                L();
            }
            L("| # | where | box (x, y, w\u00d7h pt) | % page | ink here (ours \u2192 ref) | reading |");
            L("|---:|---|---|---:|---|---|");
            for (int i = 0; i < ink.Regions.Count; i++)
            {
                var r = ink.Regions[i];
                L(Inv($"| {i + 1} | {r.Where} | {r.Bounds.X:F1}, {r.Bounds.Y:F1}, {r.Bounds.Width:F1}\u00d7{r.Bounds.Height:F1} | {r.PageFraction * 100:F2} | {r.ActualInk:F3} \u2192 {r.ReferenceInk:F3} | {r.Summary} |"));
            }
            L();
            static string Sample(IReadOnlyList<string> texts) =>
                texts.Count == 0 ? "*(nothing)*" : string.Join(" / ", texts.Select(t => $"`{Trim(t, 70)}`"));
            for (int i = 0; i < Math.Min(8, ink.Regions.Count); i++)
            {
                var r = ink.Regions[i];
                if (r.ReferenceText.Count == 0 && r.ActualText.Count == 0) continue;
                L(Inv($"Region {i + 1} ({r.Where}) contains:"));
                L();
                L("- reference: " + Sample(r.ReferenceText));
                L("- ours: " + Sample(r.ActualText));
                L();
            }
        }

        // What changed, line by line
        L("### What changed, line by line");
        L();
        var entries = s.Entries.Where(e => e.Change != LineChange.Same).ToList();
        if (entries.Count == 0)
        {
            L("Every text line matched in position and style.");
        }
        else
        {
            L("`\u0394x`/`\u0394y` are ours minus the reference, in points. `resid` is `\u0394y` with the whole-page shift removed \u2014 the line where `resid` first jumps is where the cascade started, and everything below it is a consequence.");
            L();
            L("| change | ref y | ref x | \u0394x | \u0394y | resid | style change | text |");
            L("|---|---:|---:|---:|---:|---:|---|---|");
            foreach (var e in entries.Take(options.MaxLineEntries))
            {
                var anchor = (e.Reference ?? e.Actual)!;
                bool oneSided = e.Change is LineChange.Missing or LineChange.Extra;
                string label = e.Change switch
                {
                    LineChange.Missing => "**missing**",
                    LineChange.Extra => "**extra**",
                    _ => e.Change.ToString().ToLowerInvariant(),
                };
                string dx = oneSided ? "\u2014" : F(e.DeltaX, Signed);
                string dy = oneSided ? "\u2014" : F(e.DeltaY, Signed);
                string resid = oneSided ? "\u2014" : F(e.ResidualY, Signed);
                string text = e.Change == LineChange.Retexted
                    ? $"`{Trim(e.Reference!.Text, 45)}` \u2192 `{Trim(e.Actual!.Text, 45)}`"
                    : $"`{Trim(e.Text, 60)}`";
                L($"| {label} | {F(anchor.Baseline, "F1")} | {F(anchor.Bounds.Left, "F1")} | {dx} | {dy} | {resid} | {Cell(string.Join("; ", e.StyleChanges))} | {text} |");
            }
            if (entries.Count > options.MaxLineEntries)
            {
                L();
                L(Inv($"*({entries.Count - options.MaxLineEntries} further changed line(s) not listed; raise `--max-lines` to see them.)*"));
            }
        }
        L();
        var missing = s.Entries.Where(e => e.Change == LineChange.Missing).ToList();
        if (missing.Count > 0)
        {
            L("Lines the reference draws and this rendering never emits, with the style they are set in:");
            L();
            foreach (var e in missing.Take(20))
                L(Inv($"- `{Trim(e.Text, 80)}` \u2014 {e.Reference!.StyleKey}, at x={e.Reference.Bounds.Left:F1} y={e.Reference.Baseline:F1}"));
            L();
        }

        Structure(sb, "the reference", c.Reference.Pages[p.Number - 1]);
        Structure(sb, "this rendering", c.Actual.Pages[p.Number - 1]);
    }

    private static void Structure(StringBuilder sb, string which, PdfPageModel page)
    {
        void L(string line = "") => sb.Append(line).Append('\n');
        L($"### Structure of {which}");
        L();
        L(Inv($"{page.Width:F1}\u00d7{page.Height:F1}pt, {page.Lines.Count} line(s), {page.Graphics.Count} graphic mark(s). Positions are points from the top-left; `y` is the baseline for text and the top edge for graphics."));
        L();
        L("```");
        foreach (var m in Marks(page))
            L(m is TextLine l ? MarkLine(l, Trim(l.Text, 70)) : MarkLine((GraphicMark)m));
        L("```");
        L();
    }

    /// <summary>Lines and graphics merged by y then x, lines first on ties.</summary>
    public static IEnumerable<object> Marks(PdfPageModel page) =>
        page.Lines.Select(l => (Mark: (object)l, Y: l.Baseline, X: l.Bounds.Left))
            .Concat(page.Graphics.Select(g => (Mark: (object)g, Y: g.Bounds.Top, X: g.Bounds.Left)))
            .OrderBy(m => m.Y).ThenBy(m => m.X).Select(m => m.Mark);

    /// <summary>One text line of a structure listing.</summary>
    public static string MarkLine(TextLine l, string quotedText) =>
        Inv($"y={l.Baseline,7:F1} x={l.Bounds.Left,6:F1} w={l.Bounds.Width,6:F1}  {l.FontSize,5:F1}pt {l.FontName}") +
        (l.Bold ? " bold" : "") + (l.Italic ? " italic" : "") + (l.Color != "#000000" ? " " + l.Color : "") +
        $"  \"{quotedText}\"";

    /// <summary>One graphic mark of a structure listing.</summary>
    public static string MarkLine(GraphicMark g) =>
        Inv($"y={g.Bounds.Top,7:F1} x={g.Bounds.Left,6:F1} w={g.Bounds.Width,6:F1}  {g.Kind.ToString().ToLowerInvariant()} h={g.Bounds.Height:F1}pt {g.Color}");

    private static void WhatNext(StringBuilder sb, PdfComparison c)
    {
        void L(string line = "") => sb.Append(line).Append('\n');
        var actions = new List<string>();
        foreach (var f in c.StyleFindings.Where(f => f.Severity == StyleSeverity.Structural))
            actions.Add($"Set `{f.Property}` to match the reference ({f.Reference}, currently {f.Actual}) \u2014 {f.FoHint}.");
        if (c.Actual.PageCount != c.Reference.PageCount)
            actions.Add(Inv($"Pagination differs ({c.Actual.PageCount} against {c.Reference.PageCount}). Page-by-page comparisons below the first divergence compare unrelated pages until this is resolved, so fix the geometry and leading findings before reading them."));

        var first = c.Pages.FirstOrDefault(p => p.Detailed);
        if (first?.Structure is { } s)
        {
            var missing = s.Entries.Where(e => e.Change == LineChange.Missing).ToList();
            if (missing.Count > 0)
                actions.Add(Inv($"Emit the {missing.Count} missing line(s) on page {first.Number}, starting with \"{Trim(missing[0].Text, 60)}\" ({missing[0].Reference!.StyleKey})."));
            if (s.Rewrapped)
                actions.Add("The words agree but the line breaks do not: check the region width and the start/end indents before chasing anything else on the page.");
            if (Math.Abs(s.PageShiftPt) > 1.0)
                actions.Add($"The whole page sits {F(s.PageShiftPt, Signed2)}pt from where the reference puts it. Find the first line whose `resid` is non-zero \u2014 that is where the displacement is introduced.");
        }
        if (first?.Ink is { } ink)
        {
            var groups = new List<(InkRegionKind Kind, List<InkRegion> Regions)>();
            foreach (var r in ink.Regions.Where(r => r.Kind is InkRegionKind.MissingRule or InkRegionKind.MissingFill))
            {
                int i = groups.FindIndex(g => g.Kind == r.Kind);
                if (i < 0) groups.Add((r.Kind, [r]));
                else groups[i].Regions.Add(r);
            }
            foreach (var (kind, regions) in groups)
            {
                string what = kind == InkRegionKind.MissingRule ? "rule/border" : "shaded area";
                string where = string.Join(", ", regions.Take(3).Select(r => Inv($"{r.Where} at y={r.Bounds.Y:F0}pt")));
                actions.Add(Inv($"The reference draws {regions.Count} {what}(s) this rendering does not: {where}. Look for `@border-*`, `fo:leader` or `@background-color` in the reference's styling."));
            }
        }
        if (c.ReferenceStyle.RunningHeader.Count > 0 && c.ActualStyle.RunningHeader.Count == 0)
            actions.Add($"The reference has a running header this rendering has no equivalent of: \"{string.Join(" / ", c.ReferenceStyle.RunningHeader)}\". That needs an `fo:static-content` for `xsl-region-before` and an `@extent` on the region.");
        if (c.ReferenceStyle.RunningFooter.Count > 0 && c.ActualStyle.RunningFooter.Count == 0)
            actions.Add($"The reference has a running footer this rendering has no equivalent of: \"{string.Join(" / ", c.ReferenceStyle.RunningFooter)}\". That needs an `fo:static-content` for `xsl-region-after`.");

        L("## What to change next");
        L();
        if (actions.Count == 0)
        {
            L(c.Identical ? "Nothing: the two renderings agree." : "No structural finding stands out. Work through the line table above.");
            L();
            return;
        }
        L("In the order they should be tackled \u2014 each one can change everything below it, so re-run the comparison after every change rather than batching them.");
        L();
        int n = 0;
        foreach (var a in actions.Take(12))
            L(Inv($"{++n}. {a}"));
        L();
    }
}
