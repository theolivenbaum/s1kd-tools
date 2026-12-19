// SPDX-License-Identifier: MIT

using System.Globalization;

namespace S1kdTools.Pdf;

/// <summary>How much a style finding matters.</summary>
public enum StyleSeverity { Structural, Significant, Minor }

/// <summary>A document-wide property that differs, stated as what a stylesheet sets.</summary>
public sealed class StyleFinding
{
    public required string Property { get; init; }
    public required string Actual { get; init; }
    public required string Reference { get; init; }
    public string Delta { get; init; } = "";
    public required string FoHint { get; init; }
    public required StyleSeverity Severity { get; init; }
}

/// <summary>Compares two documents' layout facts.</summary>
public static class StyleDelta
{
    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    public static IReadOnlyList<StyleFinding> Compare(DocumentStyleFacts actual, DocumentStyleFacts reference)
    {
        var findings = new List<StyleFinding>();

        void AddLength(string property, double a, double r, double tolerance, bool mm, string hint, StyleSeverity severity)
        {
            double delta = a - r;
            if (Math.Abs(delta) <= tolerance) return;
            string Len(double v) => mm ? Inv($"{v:F1}pt ({StyleAnalyser.ToMillimetres(v):F1}mm)") : Inv($"{v:F1}pt");
            string d = mm
                ? delta.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "pt (" +
                  StyleAnalyser.ToMillimetres(delta).ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "mm)"
                : delta.ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "pt";
            findings.Add(new StyleFinding { Property = property, Actual = Len(a), Reference = Len(r), Delta = d, FoHint = hint, Severity = severity });
        }

        void AddCount(string property, int a, int r, string hint)
        {
            if (a == r) return;
            findings.Add(new StyleFinding
            {
                Property = property,
                Actual = a.ToString(CultureInfo.InvariantCulture),
                Reference = r.ToString(CultureInfo.InvariantCulture),
                Delta = (a - r).ToString("+0;-0", CultureInfo.InvariantCulture),
                FoHint = hint,
                Severity = StyleSeverity.Significant,
            });
        }

        if (!string.Equals(actual.PaperName, reference.PaperName, StringComparison.Ordinal))
            findings.Add(new StyleFinding
            {
                Property = "page.size",
                Actual = Inv($"{actual.PaperName} ({actual.Width:F1}x{actual.Height:F1}pt)"),
                Reference = Inv($"{reference.PaperName} ({reference.Width:F1}x{reference.Height:F1}pt)"),
                FoHint = "fo:simple-page-master/@page-width, @page-height",
                Severity = StyleSeverity.Structural,
            });

        AddLength("page.margin-left", actual.MarginLeft, reference.MarginLeft, 1.0, true, "fo:simple-page-master/@margin-left", StyleSeverity.Structural);
        AddLength("page.margin-right", actual.MarginRight, reference.MarginRight, 1.0, true, "fo:simple-page-master/@margin-right", StyleSeverity.Structural);
        AddLength("page.margin-top", actual.MarginTop, reference.MarginTop, 1.0, true, "fo:simple-page-master/@margin-top (or region-before/@extent)", StyleSeverity.Structural);
        AddLength("page.margin-bottom", actual.MarginBottom, reference.MarginBottom, 1.0, true, "fo:simple-page-master/@margin-bottom (or region-after/@extent)", StyleSeverity.Structural);

        if (actual.Body is { } ab && reference.Body is { } rb)
        {
            if (!string.Equals(ab.Font, rb.Font, StringComparison.Ordinal))
                findings.Add(new StyleFinding
                {
                    Property = "body.font-family", Actual = ab.Font, Reference = rb.Font,
                    FoHint = "fo:flow or the root fo:block/@font-family", Severity = StyleSeverity.Structural,
                });
            AddLength("body.font-size", ab.Size, rb.Size, 0.05, false, "fo:block/@font-size", StyleSeverity.Structural);
        }
        else if (actual.Body is null != (reference.Body is null))
        {
            findings.Add(new StyleFinding
            {
                Property = "body.text",
                Actual = actual.Body?.Key ?? "no text at all",
                Reference = reference.Body?.Key ?? "no text at all",
                FoHint = "fo:flow content",
                Severity = StyleSeverity.Structural,
            });
        }

        AddLength("body.line-height", actual.Leading, reference.Leading, 0.2, false, "fo:block/@line-height", StyleSeverity.Significant);
        if (actual.LineHeightRatio > 0 && reference.LineHeightRatio > 0 && Math.Abs(actual.LineHeightRatio - reference.LineHeightRatio) > 0.03)
            findings.Add(new StyleFinding
            {
                Property = "body.line-height (relative)",
                Actual = Inv($"{actual.LineHeightRatio:F2}\u00d7 font size"),
                Reference = Inv($"{reference.LineHeightRatio:F2}\u00d7 font size"),
                Delta = (actual.LineHeightRatio - reference.LineHeightRatio).ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + "\u00d7",
                FoHint = "fo:block/@line-height as a multiplier",
                Severity = StyleSeverity.Significant,
            });

        FontRoles(actual, reference, findings);

        RunningText("page.running-header", actual.RunningHeader, reference.RunningHeader, "fo:static-content flow-name=\"xsl-region-before\"", findings);
        RunningText("page.running-footer", actual.RunningFooter, reference.RunningFooter, "fo:static-content flow-name=\"xsl-region-after\"", findings);

        AddCount("graphics.rules", actual.RuleCount, reference.RuleCount, "fo:block/@border-*, fo:leader, or table borders");
        AddCount("graphics.fills", actual.FillCount, reference.FillCount, "@background-color on fo:block / fo:table-cell");
        AddCount("graphics.images", actual.ImageCount, reference.ImageCount, "fo:external-graphic");

        IndentStops(actual, reference, findings);

        return findings.OrderBy(f => f.Severity).ThenBy(f => f.Property, StringComparer.Ordinal).ToList();
    }

    private static void RunningText(string property, IReadOnlyList<string> a, IReadOnlyList<string> r, string hint, List<StyleFinding> findings)
    {
        string ja = a.Count == 0 ? "(none)" : string.Join(" \u23d0 ", a);
        string jr = r.Count == 0 ? "(none)" : string.Join(" \u23d0 ", r);
        if (ja == jr) return;
        findings.Add(new StyleFinding
        {
            Property = property, Actual = ja, Reference = jr, FoHint = hint,
            Severity = r.Count > 0 && a.Count == 0 ? StyleSeverity.Structural : StyleSeverity.Significant,
        });
    }

    private static List<FontUsage> Roles(DocumentStyleFacts facts)
    {
        int total = Math.Max(1, facts.Fonts.Sum(f => f.Glyphs));
        var kept = facts.Fonts.Where(f => f.Glyphs >= 0.005 * total);
        var groups = new List<(double Size, FontUsage Best)>();
        foreach (var f in kept)
        {
            double size = Math.Round(f.Size, 1);
            int i = groups.FindIndex(g => g.Size == size);
            if (i < 0) groups.Add((size, f));
            else if (f.Glyphs > groups[i].Best.Glyphs) groups[i] = (size, f);
        }
        return groups.Select(g => g.Best).OrderByDescending(f => f.Size).Take(6).ToList();
    }

    private static void FontRoles(DocumentStyleFacts actual, DocumentStyleFacts reference, List<StyleFinding> findings)
    {
        var ra = Roles(actual);
        var rr = Roles(reference);
        for (int i = 0; i < Math.Max(ra.Count, rr.Count); i++)
        {
            string role = i == 0 ? "text.largest" : $"text.size-rank-{i + 1}";
            if (i >= ra.Count)
            {
                findings.Add(new StyleFinding
                {
                    Property = role, Actual = "(absent)", Reference = rr[i].Key,
                    FoHint = "a text style the reference uses and this rendering never produces", Severity = StyleSeverity.Significant,
                });
                continue;
            }
            if (i >= rr.Count)
            {
                findings.Add(new StyleFinding
                {
                    Property = role, Actual = ra[i].Key, Reference = "(absent)",
                    FoHint = "a text style this rendering produces and the reference does not", Severity = StyleSeverity.Significant,
                });
                continue;
            }
            var a = ra[i];
            var r = rr[i];
            bool sizeDiffers = Math.Abs(a.Size - r.Size) > 0.05;
            if (!sizeDiffers && a.Bold == r.Bold && a.Color == r.Color) continue;
            findings.Add(new StyleFinding
            {
                Property = role,
                Actual = $"{a.Key} \u2014 e.g. \"{a.Sample}\"",
                Reference = $"{r.Key} \u2014 e.g. \"{r.Sample}\"",
                Delta = sizeDiffers ? (a.Size - r.Size).ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + "pt" : "",
                FoHint = "fo:block/@font-size, @font-weight, @color for this role",
                Severity = StyleSeverity.Significant,
            });
        }
    }

    private static void IndentStops(DocumentStyleFacts actual, DocumentStyleFacts reference, List<StyleFinding> findings)
    {
        static SortedSet<double> Stops(DocumentStyleFacts f) => new(f.IndentStops.Where(s => s.Lines >= 3).Select(s => Math.Round(s.X, 0)));
        var a = Stops(actual);
        var r = Stops(reference);
        var missing = r.Where(x => !a.Contains(x)).ToList();
        var extra = a.Where(x => !r.Contains(x)).ToList();
        if (missing.Count == 0 && extra.Count == 0) return;
        static string List(IEnumerable<double> xs)
        {
            var l = xs.Select(x => x.ToString("F0", CultureInfo.InvariantCulture) + "pt").ToList();
            return l.Count == 0 ? "(none)" : string.Join(", ", l);
        }
        string delta = (missing.Count > 0 ? "absent here: " + List(missing) : "") +
                       (missing.Count > 0 && extra.Count > 0 ? "; " : "") +
                       (extra.Count > 0 ? "only here: " + List(extra) : "");
        findings.Add(new StyleFinding
        {
            Property = "text.indent-stops", Actual = List(a), Reference = List(r), Delta = delta,
            FoHint = "fo:block/@start-indent, @text-indent, or list-block label separation", Severity = StyleSeverity.Minor,
        });
    }
}
