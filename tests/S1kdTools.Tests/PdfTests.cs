// SPDX-License-Identifier: MIT

using S1kdTools.Pdf;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

public class PdfLibraryTests
{
    private static string Ex(string tool, string dir, string file) => TestUtil.Sample("specs", "examples", tool, dir, file);
    private static string Diff(string dir, string file) => Ex("pdfdiff", dir, file);

    private static PdfComparison Compare(string dir, PdfCompareOptions? options = null) =>
        PdfComparer.Compare(TestUtil.Disk, Diff(dir, "rendered.pdf"), Diff(dir, "reference.pdf"), options);

    [Fact]
    public void Extracts_the_base_fixture()
    {
        var doc = PdfExtractor.Load(TestUtil.Disk, Diff("03-identical-md", "reference.pdf"));
        Assert.Equal(1, doc.PageCount);
        var page = doc.Pages[0];
        Assert.Equal(595.3, page.Width, 1);
        var line = page.Lines.First(l => l.Text.Contains("Alpha", StringComparison.Ordinal));
        Assert.Equal(10.0, line.FontSize);
        Assert.Equal("#000000", line.Color);
        Assert.Equal(56.7, line.Bounds.Left, 1);
        Assert.Equal(78.1, line.Baseline, 1);
        Assert.Equal("Liberation Serif 10.0pt #000000", line.StyleKey);
    }

    [Fact]
    public void Font_names_lose_their_subset_tag()
    {
        Assert.Equal("Liberation Serif", PdfExtractor.NormaliseFontName("VDMHZV+Liberation Serif"));
        Assert.Equal("Times", PdfExtractor.NormaliseFontName("Times"));
        Assert.Equal("(unknown)", PdfExtractor.NormaliseFontName(null));
    }

    [Fact]
    public void Darkness_of_colours()
    {
        Assert.Equal(1.0, PdfExtractor.DarknessOf("#000000"));
        Assert.Equal(0.0, PdfExtractor.DarknessOf("#ffffff"), 6);
        Assert.Equal(1.0, PdfExtractor.DarknessOf("(image)"));
    }

    [Fact]
    public void Two_cells_on_one_baseline_are_two_lines()
    {
        var page = PdfExtractor.Load(TestUtil.Disk, Ex("pdfdump", "14-columns", "columns.pdf")).Pages[0];
        var left = page.Lines.Single(l => l.Text == "LeftCell");
        var right = page.Lines.Single(l => l.Text == "RightCell");
        Assert.True(right.Bounds.Left - left.Bounds.Left >= 100);
        Assert.Equal(left.Baseline, right.Baseline, 1);
    }

    [Fact]
    public void Rect_basics()
    {
        var r = Rect.FromEdges(10, 20, 30, 60);
        Assert.Equal(new Rect(10, 20, 20, 40), r);
        Assert.Equal(800, r.Area);
        Assert.Equal("(10.0,20.0) 20.0x40.0pt", r.ToString());
        Assert.Equal(Rect.FromEdges(0, 0, 30, 60), r.Union(new Rect(0, 0, 5, 5)));
        Assert.False(r.Intersects(new Rect(30, 20, 5, 5)));
        Assert.Equal(25, r.IntersectionArea(new Rect(25, 55, 10, 10)));
    }

    [Theory]
    [InlineData("Page 1 of 12", "Page # of #")]
    [InlineData("DMC-S1KD-A-00", "DMC-S#KD-A-#")]
    [InlineData("no digits", "no digits")]
    public void MaskDigits(string text, string expected) => Assert.Equal(expected, StyleAnalyser.MaskDigits(text));

    [Theory]
    [InlineData(595.28, 841.89, "A4")]
    [InlineData(841.89, 595.28, "A4 landscape")]
    [InlineData(612, 792, "US Letter")]
    [InlineData(400, 400, "400.0x400.0pt")]
    public void PaperName(double w, double h, string expected) => Assert.Equal(expected, StyleAnalyser.PaperName(w, h));

    [Fact]
    public void SequenceSimilarity_cases()
    {
        Assert.Equal(1.0, StructureDiff.SequenceSimilarity(["a", "b"], ["a", "b"]));
        Assert.Equal(1.0, StructureDiff.SequenceSimilarity([], []));
        Assert.Equal(0.0, StructureDiff.SequenceSimilarity([], ["a"]));
        Assert.Equal(0.5, StructureDiff.SequenceSimilarity(["alpha", "charlie"], ["alpha", "bravo", "charlie", "delta"]));
        Assert.True(StructureDiff.SequenceSimilarity(["a", "b", "c"], ["c", "b", "a"]) < 1.0);
        Assert.Equal("a b c", StructureDiff.Normalise("  A \t b\n\nC  "));
    }

    [Fact]
    public void Identical_documents_match()
    {
        var c = Compare("03-identical-md");
        Assert.True(c.Identical);
        Assert.Null(c.FirstDivergentPage);
        Assert.Equal(100.0, c.ParityScore);
        Assert.Equal(1.0, c.InkPlacementAgreement);
        Assert.StartsWith("MATCH", c.Pages[0].Verdict, StringComparison.Ordinal);
        Assert.StartsWith("parity=100.0 pages=1/1", c.ProgressLine, StringComparison.Ordinal);
        Assert.Contains("agree on every page", MarkdownReport.Write(c, new PdfCompareOptions()));
    }

    [Fact]
    public void Body_size_is_a_structural_finding()
    {
        var c = Compare("11-body-font-size");
        var f = c.StyleFindings.Single(f => f.Property == "body.font-size");
        Assert.Equal(StyleSeverity.Structural, f.Severity);
        Assert.Equal("12.0pt", f.Actual);
        Assert.Equal("10.0pt", f.Reference);
        Assert.Contains("font-size", f.FoHint);
        Assert.Equal(1.0, c.TextAgreement);
        Assert.True(c.InkPlacementAgreement < 0.95);
    }

    [Fact]
    public void Margins_are_reported_in_mm()
    {
        var f = Compare("12-margins-json").StyleFindings.Single(f => f.Property == "page.margin-left");
        Assert.Contains("mm", f.Actual);
        Assert.Contains("simple-page-master", f.FoHint);
        Assert.StartsWith("+28", f.Delta);
    }

    [Fact]
    public void Space_before_is_a_reflow_cascade()
    {
        var p = Compare("13-reflow-cascade").Pages[0];
        Assert.StartsWith("REFLOW CASCADE", p.Verdict, StringComparison.Ordinal);
        Assert.Equal(40, p.Structure!.PageShiftPt, 0);
        Assert.Equal(0, p.Structure.Missing + p.Structure.Extra);
        Assert.True(p.Structure.Moved >= 1);
    }

    [Fact]
    public void A_missing_line_is_listed_with_its_style()
    {
        var e = Compare("14-missing-line").Pages[0].Structure!.Entries.Single(e => e.Change == LineChange.Missing);
        Assert.Equal("Kilo Lima Mike", e.Text);
        Assert.Equal(14.0, e.Reference!.FontSize);
        Assert.True(e.Reference.Bold);
    }

    [Fact]
    public void Missing_rule_and_fill_regions()
    {
        var rule = Compare("15-missing-rule-json").Pages[0].Ink!.Regions.Single(r => r.Kind == InkRegionKind.MissingRule);
        Assert.Contains("rule or border", rule.Summary);
        Assert.True(rule.Bounds.Width > 10 * rule.Bounds.Height);

        var shade = Compare("16-missing-fill-json").Pages[0].Ink!;
        Assert.Contains(shade.Regions, r => r.Kind == InkRegionKind.MissingFill);
        Assert.True(shade.InkRatio < 1);
    }

    [Fact]
    public void Fewer_pages()
    {
        var c = Compare("17-fewer-pages");
        Assert.Equal(3, c.Pages.Count);
        Assert.Equal(2.0 / 3, c.PageCountAgreement, 6);
        Assert.False(c.Pages[2].InActual);
        Assert.Equal(0, c.Pages[2].Score);
        Assert.StartsWith("PAGE MISSING", c.Pages[2].Verdict, StringComparison.Ordinal);
        Assert.Contains("| pages | 2 | 3 | -1 |", MarkdownReport.Write(c, new PdfCompareOptions()));
    }

    [Fact]
    public void Only_the_first_divergent_page_is_detailed_by_default()
    {
        var options = new PdfCompareOptions();
        var c = Compare("19-default-detail-two-pages", options);
        Assert.Equal([1], c.Pages.Where(p => p.Detailed).Select(p => p.Number));
        string md = MarkdownReport.Write(c, options);
        Assert.Contains("## Page 1 \u2014 first divergence, in detail", md);
        Assert.DoesNotContain("## Page 2 \u2014", md);
        Assert.Contains("further page(s) differ", md);
        Assert.Contains("| 2 |", md);

        var all = Compare("19-default-detail-two-pages", new PdfCompareOptions { DetailPages = 0 });
        Assert.Equal([1, 2], all.Pages.Where(p => p.Detailed).Select(p => p.Number));
    }

    [Fact]
    public void Blank_pages_report_the_documented_shift_quirk()
    {
        var c = Compare("27-blank-pages-json");
        Assert.True(c.Identical);
        Assert.Equal(40, c.Pages[0].Ink!.VerticalShiftPt);
        Assert.True(c.Pages[0].Ink!.RegionsShiftCompensated);
    }

    [Fact]
    public void Paper_size_difference()
    {
        var c = Compare("28-paper-size-differs");
        Assert.StartsWith("PAGE GEOMETRY DIFFERS \u2014 612x792pt against 595x842pt.", c.Pages[0].Verdict, StringComparison.Ordinal);
        Assert.Contains(c.StyleFindings, f => f.Property == "page.size");
    }

    [Fact]
    public void Demo_scores_reproduce()
    {
        var b = PdfComparer.Compare(TestUtil.Disk, Diff("05-demo-baseline-md", "baseline.pdf"), Diff("05-demo-baseline-md", "reference.pdf"));
        Assert.Equal("parity=47.1 pages=2/3 words=601/644 text=0.932 pagetext=0.182 ink=0.217 place=0.062 firstdiff=1", b.ProgressLine);
        var i = PdfComparer.Compare(TestUtil.Disk, Diff("08-demo-summary", "improved.pdf"), Diff("08-demo-summary", "reference.pdf"));
        Assert.Equal("parity=81.5 pages=3/3 words=638/644 text=0.991 pagetext=0.992 ink=0.872 place=0.438 firstdiff=1", i.ProgressLine);
        Assert.True(i.ParityScore > b.ParityScore);
    }

    [Fact]
    public void Demo_reference_layout_facts()
    {
        var facts = StyleAnalyser.Analyse(PdfExtractor.Load(TestUtil.Disk, Ex("pdfdump", "03-default-reference", "reference.pdf")));
        Assert.Equal("A4", facts.PaperName);
        Assert.InRange(facts.MarginLeft, 69, 72);
        Assert.Equal("Liberation Serif", facts.Body!.Font);
        Assert.Equal(10.0, facts.Body.Size);
        Assert.Equal(12.5, facts.Leading, 6);
        Assert.Equal(1.25, facts.LineHeightRatio, 6);
        Assert.Equal(["AIRCRAFT MAINTENANCE MANUAL", "DMC-S#KDPDF-A-#-#-#-#A-#AD"], facts.RunningHeader);
        Assert.Contains("Page #", facts.RunningFooter);
        Assert.Equal(61, facts.RuleCount);
        Assert.Equal(5, facts.FillCount);
    }

    [Fact]
    public void Raster_size_at_144_dpi()
    {
        var page = PdfExtractor.Load(TestUtil.Disk, Diff("03-identical-md", "reference.pdf")).Pages[0];
        var raster = InkRaster.Render(page);
        Assert.Equal(1191, raster.Width);
        Assert.Equal(1684, raster.Height);
        Assert.True(raster.InkCoverage() > 0);
    }

    [Fact]
    public void Images_are_three_pngs()
    {
        string dir = Path.Combine(TestUtil.TempDir(), "img");
        Compare("20-images", new PdfCompareOptions { ImageDirectory = dir });
        foreach (var name in new[] { "actual", "reference", "diff" })
        {
            var bytes = File.ReadAllBytes(Path.Combine(dir, $"page-001-{name}.png"));
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes[..8]);
            Assert.Equal(1191, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)));
            Assert.Equal(1684, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20)));
            Assert.Equal(name == "diff" ? 2 : 0, bytes[25]);
        }
    }

    [Fact]
    public void Json_report_shape()
    {
        string json = JsonReport.Write(Compare("15-missing-rule-json"));
        Assert.StartsWith("{\n  \"schema\": \"s1kd-pdfdiff/1\",", json);
        Assert.Contains("\"kind\": \"MissingRule\"", json);
        Assert.EndsWith("}", json);
    }
}

public class PdfToolTests
{
    private static string Ex(string tool, string dir, string file) => TestUtil.Sample("specs", "examples", tool, dir, file);

    [Fact]
    public void Pdfdiff_usage_errors()
    {
        var r = TestUtil.RunTool(new PdfDiffTool(), "", "a.pdf");
        Assert.Equal(2, r.Exit);
        Assert.Equal("s1kd-pdfdiff: ERROR: Expected exactly two PDFs: <rendered.pdf> <reference.pdf>.\nRun 's1kd-pdfdiff --help' for usage.\n", r.Err);
        Assert.Equal("s1kd-pdfdiff: ERROR: Unknown option: -qa\n", TestUtil.RunTool(new PdfDiffTool(), "", "-qa", "a", "b").Err);
        Assert.Equal("s1kd-pdfdiff: ERROR: -t expects a whole number, got: 2.5\n", TestUtil.RunTool(new PdfDiffTool(), "", "-t", "2.5", "a", "b").Err);
        Assert.Equal("s1kd-pdfdiff: ERROR: -d expects a number, got: twelve\n", TestUtil.RunTool(new PdfDiffTool(), "", "-d", "twelve", "a", "b").Err);
        Assert.Equal("s1kd-pdfdiff: ERROR: No such file: -\n", TestUtil.RunTool(new PdfDiffTool(), "", "-", "b").Err);
    }

    [Fact]
    public void Pdfdiff_fail_under_gate()
    {
        string a = Ex("pdfdiff", "09-quiet-fail-under-pass", "improved.pdf"), b = Ex("pdfdiff", "09-quiet-fail-under-pass", "reference.pdf");
        var r = TestUtil.RunTool(new PdfDiffTool(), "", "-q", a, b);
        Assert.Equal(1, r.Exit);
        Assert.StartsWith("parity=81.5", r.Out);
        Assert.Equal(0, TestUtil.RunTool(new PdfDiffTool(), "", "-q", "-F", "80", a, b).Exit);
        Assert.Equal(1, TestUtil.RunTool(new PdfDiffTool(), "", "-q", "-F", "90", a, b).Exit);
        Assert.Equal("", TestUtil.RunTool(new PdfDiffTool(), "", "-q", "-f", "summary", a, b).Out);
    }

    [Fact]
    public void Pdfdiff_writes_report_files()
    {
        string dir = TestUtil.TempDir();
        string a = Ex("pdfdiff", "07-demo-improved-out-and-json", "improved.pdf"), b = Ex("pdfdiff", "07-demo-improved-out-and-json", "reference.pdf");
        string md = Path.Combine(dir, "out", "report.md"), json = Path.Combine(dir, "out", "report.json");
        var r = TestUtil.RunTool(new PdfDiffTool(), "", "-o", md, "-j", json, a, b);
        Assert.Equal(1, r.Exit);
        Assert.Equal("", r.Out);
        Assert.StartsWith("# PDF comparison report", File.ReadAllText(md));
        Assert.Contains("s1kd-pdfdiff/1", File.ReadAllText(json));
    }

    [Fact]
    public void Non_pdf_input_is_a_clean_error()
    {
        string dir = TestUtil.TempDir();
        string bad = Path.Combine(dir, "bad.pdf");
        File.WriteAllText(bad, "not a pdf\n");
        var r = TestUtil.RunTool(new PdfDiffTool(), "", bad, bad);
        Assert.Equal(2, r.Exit);
        Assert.StartsWith("s1kd-pdfdiff: ERROR: ", r.Err);
        r = TestUtil.RunTool(new PdfDumpTool(), "", bad);
        Assert.Equal(2, r.Exit);
        Assert.StartsWith("s1kd-pdfdump: ERROR: ", r.Err);
    }

    [Fact]
    public void Pdfdump_modes()
    {
        string pdf = Ex("pdfdump", "03-default-reference", "reference.pdf");
        var d = TestUtil.RunTool(new PdfDumpTool(), "", pdf);
        Assert.Equal(0, d.Exit);
        Assert.Contains("pages          3", d.Out);
        Assert.Contains("## Page 2", d.Out);
        Assert.Contains("MAINTENANCE MANUAL", d.Out);
        var s = TestUtil.RunTool(new PdfDumpTool(), "", "-s", pdf).Out;
        Assert.Contains("leading        12.5pt  (1.25x the body size)", s);
        Assert.DoesNotContain("## Page 1", s);
        var x = TestUtil.RunTool(new PdfDumpTool(), "", "-x", "-s", pdf).Out;
        Assert.StartsWith("=== page 1 ===\n", x);
        Assert.DoesNotContain("body style", x);
        var p = TestUtil.RunTool(new PdfDumpTool(), "", "-p", "3-2", pdf).Out;
        Assert.Contains("## Page 2 \u2014", p);
        Assert.DoesNotContain("## Page 1 \u2014", p);
        var j = TestUtil.RunTool(new PdfDumpTool(), "", "-J", pdf).Out;
        Assert.Contains("\"schema\": \"s1kd-pdfdump/1\"", j);
        Assert.Contains("\"outlines\"", j);
        Assert.Equal("\n", TestUtil.RunTool(new PdfDumpTool(), "", "-x", "-p", ",", pdf).Out);
    }

    [Theory]
    [InlineData("two")]
    [InlineData("1-2-3")]
    [InlineData("-3")]
    public void Bad_page_specs(string spec)
    {
        Assert.Null(PdfDumpTool.ParsePageSpec(spec, out string? bad));
        Assert.Equal(spec, bad);
    }

    [Fact]
    public void Good_page_specs()
    {
        Assert.Equal([1, 4, 5, 6], PdfDumpTool.ParsePageSpec("1,4-6", out _)!.Order());
        Assert.Equal([2, 3], PdfDumpTool.ParsePageSpec(" 3 - 2 ", out _)!.Order());
        Assert.Empty(PdfDumpTool.ParsePageSpec(",", out _)!);
    }
}
