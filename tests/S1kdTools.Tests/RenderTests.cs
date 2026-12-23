// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

public class FoRendererTests
{
    internal const string MinimalFo =
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>" +
        "<fo:root xmlns:fo=\"http://www.w3.org/1999/XSL/Format\">" +
        "<fo:layout-master-set><fo:simple-page-master master-name=\"A4\" page-width=\"210mm\" page-height=\"297mm\" margin=\"20mm\">" +
        "<fo:region-body/></fo:simple-page-master></fo:layout-master-set>" +
        "<fo:page-sequence master-reference=\"A4\"><fo:flow flow-name=\"xsl-region-body\">" +
        "<fo:block font-size=\"18pt\" font-weight=\"bold\">Alpha heading</fo:block>" +
        "<fo:block>First body paragraph.</fo:block>" +
        "</fo:flow></fo:page-sequence></fo:root>";

    private static string Text(byte[] b) => new UTF8Encoding(false).GetString(b);

    [Fact]
    public void Pdf_and_native_pdf_start_with_the_header()
    {
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(FoRenderer.Render(MinimalFo, RenderFormat.Pdf)));
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(FoRenderer.Render(MinimalFo, RenderFormat.Pdf, native: true)));
    }

    [Fact]
    public void An_internal_link_goes_to_the_page_of_its_target()
    {
        string fo = MinimalFo.Replace("<fo:block>First body paragraph.</fo:block>",
            "<fo:block><fo:basic-link internal-destination=\"far\">Go</fo:basic-link></fo:block>" +
            "<fo:block break-before=\"page\">Between</fo:block><fo:block break-before=\"page\" id=\"far\">Target</fo:block>");
        var engine = new XRay.Pdf.PdfEngine(new XRay.Pdf.PdfOptions());
        using var pdf = engine.Open(FoRenderer.Render(fo, RenderFormat.Pdf));
        var link = Assert.Single(pdf.Pages[0].Annotations.OfType<XRay.Pdf.Annotations.PdfLinkAnnotation>());
        var target = link.Destination ?? ((XRay.Pdf.PdfGoToAction)link.Action!).Destination;
        Assert.Equal(2, Assert.IsType<XRay.Pdf.PdfExplicitDestination>(target).PageIndex);
    }

    [Fact]
    public void Text_formats_carry_the_content()
    {
        Assert.Contains("First body paragraph.", Text(FoRenderer.Render(MinimalFo, RenderFormat.Text)));
        Assert.Contains("## Alpha heading", Text(FoRenderer.Render(MinimalFo, RenderFormat.Markdown)));
        string html = Text(FoRenderer.Render(MinimalFo, RenderFormat.Html));
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<p>First body paragraph.</p>", html);
    }

    [Fact]
    public void Stream_render_leaves_the_callers_stream_open()
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(MinimalFo));
        using var output = new MemoryStream();
        FoRenderer.Render(input, output, RenderFormat.Text);
        Assert.True(output.CanWrite);
        Assert.True(output.Length > 0);
    }

    [Fact]
    public void Null_arguments_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => FoRenderer.Render(null!, new MemoryStream(), RenderFormat.Text));
        Assert.Throws<ArgumentNullException>(() => FoRenderer.Render(new MemoryStream(), null!, RenderFormat.Text));
        Assert.Throws<ArgumentNullException>(() => FoRenderer.Render((string)null!, RenderFormat.Text));
        Assert.Throws<ArgumentNullException>(() => FoRenderer.MergeFo(null!));
        Assert.Throws<ArgumentException>(() => FoRenderer.MergeFo([]));
    }

    [Fact]
    public void A_missing_font_directory_is_ignored()
    {
        var pdf = FoRenderer.Render(MinimalFo, RenderFormat.Pdf, fontDirs: ["/nonexistent/fonts/dir"]);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdf));
    }

    private static XmlDocument Fo(string masters, string heading)
    {
        var doc = new XmlDocument { PreserveWhitespace = true };
        doc.LoadXml("<fo:root xmlns:fo=\"http://www.w3.org/1999/XSL/Format\"><fo:layout-master-set>" + masters +
                    "</fo:layout-master-set><fo:page-sequence master-reference=\"p\"><fo:flow flow-name=\"xsl-region-body\"><fo:block>" +
                    heading + "</fo:block></fo:flow></fo:page-sequence></fo:root>");
        return doc;
    }

    private const string MasterP = "<fo:simple-page-master master-name=\"p\"><fo:region-body/></fo:simple-page-master>";
    private const string MasterLetter = "<fo:simple-page-master master-name=\"Letter\"><fo:region-body/></fo:simple-page-master>";

    [Fact]
    public void MergeFo_dedupes_masters_and_concatenates_page_sequences()
    {
        var a = Fo(MasterP, "First");
        var b = Fo(MasterP + MasterLetter, "Second");
        var merged = FoRenderer.MergeFo([a, b]);
        Assert.Same(a, merged);
        var ns = new XmlNamespaceManager(merged.NameTable);
        ns.AddNamespace("fo", FoRenderer.FoNamespace);
        Assert.Single(merged.SelectNodes("/fo:root/fo:layout-master-set", ns)!.Cast<XmlNode>());
        var masters = merged.SelectNodes("/fo:root/fo:layout-master-set/fo:simple-page-master/@master-name", ns)!.Cast<XmlNode>().Select(n => n.Value).ToList();
        Assert.Equal(["p", "Letter"], masters);
        var seqs = merged.SelectNodes("/fo:root/fo:page-sequence", ns)!.Cast<XmlNode>().Select(n => n.InnerText).ToList();
        Assert.Equal(["First", "Second"], seqs);
    }

    [Fact]
    public void MergeFo_of_one_document_is_that_document()
    {
        var a = Fo(MasterP, "Only");
        Assert.Same(a, FoRenderer.MergeFo([a]));
    }

    [Fact]
    public void Merged_markdown_holds_both_headings_in_order()
    {
        var a = new XmlDocument { PreserveWhitespace = true };
        a.LoadXml(MinimalFo);
        var b = new XmlDocument { PreserveWhitespace = true };
        b.LoadXml(MinimalFo.Replace("Alpha heading", "Bravo heading"));
        using var fo = FoRenderer.SerializeFo(FoRenderer.MergeFo([a, b]));
        using var output = new MemoryStream();
        FoRenderer.Render(fo, output, RenderFormat.Markdown);
        string md = Text(output.ToArray());
        int ia = md.IndexOf("Alpha heading", StringComparison.Ordinal), ib = md.IndexOf("Bravo heading", StringComparison.Ordinal);
        Assert.True(ia >= 0 && ib > ia);
    }

    private sealed class BytesResolver(string name, byte[] bytes) : IResourceResolver
    {
        public int Opened;
        public Stream? Open(string n)
        {
            if (n != name) return null;
            Opened++;
            return new MemoryStream(bytes);
        }
    }

    [Fact]
    public void Resources_supply_an_illustration_that_is_only_bytes()
    {
        string png = TestUtil.Sample("samples", "editor", "csdb", "ICN-AE100-A-278100-A-U8025-00001-A-001-01.PNG");
        var resolver = new BytesResolver("s1kd-icn:ICN-X", File.ReadAllBytes(png));
        string fo = MinimalFo.Replace("<fo:block>First body paragraph.</fo:block>",
            "<fo:block><fo:external-graphic src=\"s1kd-icn:ICN-X\" content-width=\"50mm\"/></fo:block>");
        string dir = TestUtil.TempDir();
        string path = Path.Combine(dir, "img.pdf");
        File.WriteAllBytes(path, FoRenderer.Render(fo, RenderFormat.Pdf, resources: resolver));
        Assert.True(resolver.Opened > 0);
        var doc = Pdf.PdfExtractor.Load(TestUtil.Disk, path);
        Assert.Contains(doc.Pages[0].Graphics, g => g.Kind == Pdf.MarkKind.Image);
    }
}

public class RenderToolTests
{
    private static string Fixture(string dir, string name, string content)
    {
        string path = Path.Combine(dir, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static TestUtil.Result Run(string dir, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(new RenderTool(), "", args));

    [Fact]
    public void Help_and_version()
    {
        var h = TestUtil.RunTool(new RenderTool(), "", "-h");
        Assert.Equal(0, h.Exit);
        Assert.Equal(RenderTool.HelpText, h.Out);
        var v = TestUtil.RunTool(new RenderTool(), "", "--version");
        Assert.Equal("s1kd-render (s1kd-tools) 1.0.0\n", v.Out);
    }

    [Theory]
    [InlineData(new[] { "a.xml" }, "s1kd-render: ERROR: A presentation stylesheet is required (-s), or pass -F for XSL-FO input.\n")]
    [InlineData(new[] { "-F", "-t", "docx", "a.fo" }, "s1kd-render: ERROR: Unknown format: docx\n")]
    [InlineData(new[] { "-F", "-o" }, "s1kd-render: ERROR: -o requires an argument.\n")]
    [InlineData(new[] { "-s", "s.xsl", "-p", "banner", "dm.xml" }, "s1kd-render: ERROR: Invalid parameter (expected name=value): banner\n")]
    [InlineData(new[] { "-F", "--bogus", "a.fo" }, "s1kd-render: ERROR: Unknown option: --bogus\n")]
    [InlineData(new[] { "-Fx", "a.fo" }, "s1kd-render: ERROR: Unknown option: -Fx\n")]
    [InlineData(new[] { "-q", "--bogus" }, "")]
    public void Usage_errors_exit_2(string[] args, string stderr)
    {
        var r = TestUtil.RunTool(new RenderTool(), "", args);
        Assert.Equal(2, r.Exit);
        Assert.Equal(stderr, r.Err);
        Assert.Equal("", r.Out);
    }

    [Fact]
    public void Fo_to_text_derives_the_output_name()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "a.fo", FoRendererTests.MinimalFo);
        var r = Run(dir, "-F", "-t", "text", "a.fo");
        Assert.Equal(0, r.Exit);
        Assert.Contains("First body paragraph.", File.ReadAllText(Path.Combine(dir, "a.txt")));
    }

    [Fact]
    public void Several_inputs_with_out_merge_and_say_so_verbosely()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "a.fo", FoRendererTests.MinimalFo);
        Fixture(dir, "b.fo", FoRendererTests.MinimalFo.Replace("Alpha", "Bravo"));
        var r = Run(dir, "-F", "-v", "-o", "out.md", "a.fo", "b.fo");
        Assert.Equal(0, r.Exit);
        Assert.Equal("s1kd-render: INFO: Rendered 2 objects to out.md (Markdown).\n", r.Err);
        string md = File.ReadAllText(Path.Combine(dir, "out.md"));
        Assert.True(md.IndexOf("Alpha", StringComparison.Ordinal) < md.IndexOf("Bravo", StringComparison.Ordinal));
    }

    [Fact]
    public void Stdin_renders_to_stdout()
    {
        var r = TestUtil.RunTool(new RenderTool(), FoRendererTests.MinimalFo, "-F", "-t", "html");
        Assert.Equal(0, r.Exit);
        Assert.StartsWith("<!DOCTYPE html>", r.Out);
    }

    [Fact]
    public void Stylesheet_parameters_last_value_wins()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "dm.xml", "<dmodule><title>T</title></dmodule>");
        Fixture(dir, "sheet.xsl",
            "<xsl:stylesheet version=\"1.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:fo=\"http://www.w3.org/1999/XSL/Format\">" +
            "<xsl:param name=\"banner\">DEFAULT</xsl:param>" +
            "<xsl:template match=\"/\"><fo:root><fo:layout-master-set><fo:simple-page-master master-name=\"p\"><fo:region-body/></fo:simple-page-master></fo:layout-master-set>" +
            "<fo:page-sequence master-reference=\"p\"><fo:flow flow-name=\"xsl-region-body\"><fo:block><xsl:value-of select=\"$banner\"/></fo:block></fo:flow></fo:page-sequence></fo:root></xsl:template>" +
            "</xsl:stylesheet>");
        var r = Run(dir, "-s", "sheet.xsl", "-p", "banner=FIRST", "-p", "banner=SECOND", "-t", "text", "dm.xml");
        Assert.Equal(0, r.Exit);
        Assert.Contains("SECOND", File.ReadAllText(Path.Combine(dir, "dm.txt")));
        r = Run(dir, "-v", "-s", "sheet.xsl", "-t", "md", "dm.xml");
        Assert.Equal("s1kd-render: INFO: Rendered dm.xml to dm.md (Markdown).\n", r.Err);
        Assert.Contains("DEFAULT", File.ReadAllText(Path.Combine(dir, "dm.md")));
    }

    [Fact]
    public void A_missing_input_does_not_stop_the_others_but_aborts_a_merge()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "a.fo", FoRendererTests.MinimalFo);
        Fixture(dir, "b.fo", FoRendererTests.MinimalFo);
        var r = Run(dir, "-F", "-t", "text", "a.fo", "nofile.fo", "b.fo");
        Assert.Equal(1, r.Exit);
        Assert.StartsWith("s1kd-render: ERROR: Could not process nofile.fo: Could not find file", r.Err);
        Assert.True(File.Exists(Path.Combine(dir, "a.txt")) && File.Exists(Path.Combine(dir, "b.txt")));

        r = Run(dir, "-F", "-o", "merged.txt", "a.fo", "nofile.fo");
        Assert.Equal(1, r.Exit);
        Assert.False(File.Exists(Path.Combine(dir, "merged.txt")));
    }

    [Fact]
    public void Not_fo_leaves_an_empty_file()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "bad.fo", "<notfo/>");
        var r = Run(dir, "-F", "-o", "bad.pdf", "bad.fo");
        Assert.Equal(1, r.Exit);
        Assert.Equal("s1kd-render: ERROR: Failed to render to bad.pdf: Document does not contain an fo:root element.\n", r.Err);
        Assert.Equal(0, new FileInfo(Path.Combine(dir, "bad.pdf")).Length);
    }

    [Fact]
    public void A_missing_stylesheet_fails_unless_fo_is_given()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "a.fo", FoRendererTests.MinimalFo);
        var r = Run(dir, "-s", "nosheet.xsl", "a.fo");
        Assert.Equal(1, r.Exit);
        Assert.StartsWith("s1kd-render: ERROR: Could not load stylesheet nosheet.xsl: Could not find file", r.Err);
        r = Run(dir, "-F", "-s", "nosheet.xsl", "-t", "text", "a.fo");
        Assert.Equal(0, r.Exit);
    }

    [Fact]
    public void Out_dash_is_a_file_and_pdf_is_the_default()
    {
        string dir = TestUtil.TempDir();
        Fixture(dir, "a.fo", FoRendererTests.MinimalFo);
        Assert.Equal(0, Run(dir, "-F", "-t", "text", "-o", "-", "a.fo").Exit);
        Assert.True(File.Exists(Path.Combine(dir, "-")));
        Assert.Equal(0, Run(dir, "-F", "a.fo").Exit);
        Assert.StartsWith("%PDF-", File.ReadAllText(Path.Combine(dir, "a.pdf")));
        Assert.Equal(0, Run(dir, "-F", "-o", "x.pdf", "a.fo", "a.fo").Exit);
        Assert.Equal(2, Pdf.PdfExtractor.Load(TestUtil.Disk, Path.Combine(dir, "x.pdf")).PageCount);
    }

    [Theory]
    [InlineData("out.TXT", RenderFormat.Text)]
    [InlineData("out.markdown", RenderFormat.Markdown)]
    [InlineData("out.htm", RenderFormat.Html)]
    [InlineData("out", RenderFormat.Pdf)]
    [InlineData("out.docx", RenderFormat.Pdf)]
    public void Format_from_extension(string path, RenderFormat format) =>
        Assert.Equal(format, RenderTool.FormatFromExtension(path));

    [Fact]
    public void Derived_target_replaces_the_last_extension()
    {
        Assert.Equal(Path.Combine("dir", "DMC-X.pdf"), RenderTool.DerivedTarget(Path.Combine("dir", "DMC-X.XML"), RenderFormat.Pdf));
        Assert.Equal("a.b.md", RenderTool.DerivedTarget("a.b.c", RenderFormat.Markdown));
        Assert.Equal("noext.txt", RenderTool.DerivedTarget("noext", RenderFormat.Text));
    }
}
