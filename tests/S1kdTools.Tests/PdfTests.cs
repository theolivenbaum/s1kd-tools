// SPDX-License-Identifier: MIT

using System.Text;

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
        Assert.StartsWith("s1kd-pdfdiff: ERROR: not a PDF file", r.Err);
        r = TestUtil.RunTool(new PdfDumpTool(), "", bad);
        Assert.Equal(2, r.Exit);
        Assert.StartsWith("s1kd-pdfdump: ERROR: not a PDF file", r.Err);
    }

    [Fact]
    public void Password_protected_input_is_a_clean_error()
    {
        string file = Path.Combine(TestUtil.TempDir(), "locked.pdf");
        string zeros = new('0', 64);
        File.WriteAllBytes(file, SyntheticPdf.Page("", trailer: $"/ID[<00><00>]/Encrypt<</Filter/Standard/V 1/R 2/P -4/O<{zeros}>/U<{zeros}>>>"));
        foreach (var (r, name) in new[]
        {
            (TestUtil.RunTool(new PdfDiffTool(), "", file, file), "pdfdiff"),
            (TestUtil.RunTool(new PdfDumpTool(), "", file), "pdfdump"),
        })
        {
            Assert.Equal(2, r.Exit);
            Assert.StartsWith($"s1kd-{name}: ERROR: ", r.Err);
            Assert.Contains("password", r.Err);
        }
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

/// <summary>PDFs written here, for what the FO-rendered fixtures never contain.</summary>
public class PdfExtractorTests
{
    private const string Heading = "BT /F1 12 Tf 60 700 Td (Heading of the page) Tj ET 60 640 200 40 re f";

    private static PdfPageModel Read(string content, string page = "") =>
        Assert.Single(PdfExtractor.Load(SyntheticPdf.Page(content, page)).Pages);

    private static void Near(Rect expected, Rect actual, double tolerance = 0.5)
    {
        Assert.Equal(expected.Left, actual.Left, tolerance);
        Assert.Equal(expected.Top, actual.Top, tolerance);
        Assert.Equal(expected.Right, actual.Right, tolerance);
        Assert.Equal(expected.Bottom, actual.Bottom, tolerance);
    }

    [Fact]
    public void A_line_stands_on_its_baseline()
    {
        var line = Assert.Single(Read(Heading).Lines);
        Assert.Equal("Heading of the page", line.Text);
        Assert.Equal("Helvetica 12.0pt #000000", line.StyleKey);
        Assert.Equal(142, line.Baseline, 3);
        Near(Rect.FromEdges(60, 133.3, 168.1, 142), line.Bounds);
        Assert.Equal(4, line.Words.Count);
        Assert.Equal(16, line.GlyphCount);
    }

    [Fact]
    public void Positions_are_measured_from_the_crop_box()
    {
        var page = Read(Heading, "/CropBox[30 40 500 800]");
        Assert.Equal((470.0, 760.0), (page.Width, page.Height));
        Assert.Equal(100, Assert.Single(page.Lines).Baseline, 3);
        Assert.Equal(30, page.Lines[0].Bounds.Left, 3);
        Near(Rect.FromEdges(30, 120, 230, 160), Assert.Single(page.Graphics).Bounds, 0.01);
    }

    [Theory]
    [InlineData(90, 842, 595, 640, 60, 680, 260)]
    [InlineData(180, 595, 842, 335, 640, 535, 680)]
    [InlineData(270, 842, 595, 162, 335, 202, 535)]
    public void A_turned_page_is_read_as_it_is_displayed(int rotation, double width, double height, double left, double top, double right, double bottom)
    {
        var page = Read(Heading, $"/Rotate {rotation}");
        Assert.Equal((width, height, rotation), (page.Width, page.Height, page.Rotation));
        Assert.Equal("Heading of the page", Assert.Single(page.Lines).Text);
        Near(Rect.FromEdges(left, top, right, bottom), Assert.Single(page.Graphics).Bounds, 0.01);
    }

    [Fact]
    public void Turned_text_is_read_along_its_own_baseline()
    {
        var page = Read("BT /F1 10 Tf 0 1 -1 0 300 400 Tm (Up the side) Tj 1 0 0 1 60 500 Tm (Level) Tj 1 0 0 1 310 450 Tm (Beside) Tj ET");
        Assert.Equal(["Level", "Beside", "Up the side"], page.Lines.Select(l => l.Text));
        var turned = page.Lines[2].Bounds;
        Assert.True(turned.Height > 4 * turned.Width);
        Assert.Equal(442, turned.Bottom, 0.5);
        Assert.Equal(300, turned.Right, 0.5);
    }

    [Theory]
    [InlineData("1 0 0 rg", "#ff0000")]
    [InlineData("0.6 g", "#999999")]
    [InlineData("0 0 0 1 k", "#000000")]
    [InlineData("0.3 0.2 0.1 0.4 k", "#6b7a8a")]
    [InlineData("/Pattern cs /P1 scn", "#000000")]
    public void Colours(string op, string expected)
    {
        var page = Read($"{op} {Heading}");
        Assert.Equal(expected, page.Lines[0].Color);
        Assert.Equal(expected, page.Graphics[0].Color);
    }

    [Fact]
    public void Marks()
    {
        var page = Read("""
            50 700 m 300 700 l S
            q 1 0 0 1 100 100 cm 0 0 m 0 40 100 40 100 0 c S Q
            300 300 50 50 re W n
            1 g 50 500 100 100 re f 0 g
            q 0 80 -40 0 200 200 cm BI /W 1 /H 1 /IM true /BPC 1 ID x EI Q
            """);
        Assert.Equal([MarkKind.Rule, MarkKind.Stroke, MarkKind.Image], page.Graphics.Select(g => g.Kind));
        // The box of a curve is that of what is drawn, not of its control points.
        Near(Rect.FromEdges(100, 712, 200, 742), page.Graphics[1].Bounds, 0.01);
        Near(Rect.FromEdges(160, 562, 200, 642), page.Graphics[2].Bounds, 0.01);
    }

    [Fact]
    public void Words_end_at_visible_gaps()
    {
        Assert.Equal("ab cd", Assert.Single(Read("BT /F1 10 Tf 50 700 Td [(ab)-200(cd)] TJ ET").Lines).Text);
        Assert.Equal("abcd", Assert.Single(Read("BT /F1 10 Tf 50 700 Td [(ab)-100(cd)] TJ ET").Lines).Text);
    }

    [Fact]
    public void An_underscore_hangs_below_the_baseline_only_by_itself()
    {
        Assert.Equal(142, Read("BT /F1 12 Tf 60 700 Td (a_b) Tj ET").Lines[0].Bounds.Bottom, 3);
        Assert.True(Read("BT /F1 12 Tf 60 700 Td (___) Tj ET").Lines[0].Bounds.Bottom > 142.5);
    }

    [Fact]
    public void Damaged_files_are_read_or_refused_but_never_crash()
    {
        byte[] pdf = File.ReadAllBytes(TestUtil.Sample("specs", "examples", "pdfdiff", "03-identical-md", "reference.pdf"));
        var random = new Random(5);
        var damaged = new List<byte[]>();
        for (int i = 0; i < 40; i++) damaged.Add(pdf[..(pdf.Length * i / 40)]);
        for (int i = 0; i < 60; i++)
        {
            byte[] copy = [.. pdf];
            for (int n = 0; n < 1 + i; n++) copy[random.Next(copy.Length)] = (byte)random.Next(256);
            damaged.Add(copy);
        }
        foreach (byte[] file in damaged)
        {
            try
            {
                PdfExtractor.Load(file);
            }
            catch (Exception e) when (PdfToolSupport.IsLoadError(e))
            {
            }
        }
    }
}

/// <summary>Writes a one-page PDF (595 x 842, Helvetica as F1) from a content stream.</summary>
internal static class SyntheticPdf
{
    public static byte[] Page(string content, string page = "", string trailer = "")
    {
        string[] objects =
        [
            "<</Type/Catalog/Pages 2 0 R>>",
            "<</Type/Pages/Kids[3 0 R]/Count 1>>",
            $"<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]{page}/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>/Pattern<</P1 6 0 R>>>>>>",
            $"<</Length {content.Length}>>stream\n{content}\nendstream",
            "<</Type/Font/Subtype/Type1/BaseFont/Helvetica/Encoding/WinAnsiEncoding>>",
            "<</Type/Pattern/PatternType 1/PaintType 1/TilingType 1/BBox[0 0 4 4]/XStep 4/YStep 4/Resources<<>>/Length 23>>stream\n1 0 0 rg 0 0 2 2 re f   \nendstream",
        ];
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (int i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }
        int start = pdf.Length;
        pdf.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        foreach (int offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<</Size {objects.Length + 1}/Root 1 0 R{trailer}>>\nstartxref\n{start}\n%%EOF\n");
        return Encoding.Latin1.GetBytes(pdf.ToString());
    }
}
