// SPDX-License-Identifier: MIT

using S1kdTools.Tools;
using Xunit;

namespace S1kdTools.Tests;

/// <summary>In-process tests of instance, aspp, flatten and fmgen over the captured example fixtures.</summary>
public class InstanceGroupToolTests
{
    private static string Ex(string tool, string name) => TestUtil.Sample("specs", "examples", tool, name);

    private static string Expected(string tool, string name, string file = "expected.stdout") =>
        File.ReadAllText(Path.Combine(Ex(tool, name), file));

    private static TestUtil.Result RunIn(string dir, Tool tool, params string[] args) =>
        TestUtil.InDirectory(dir, () => TestUtil.RunTool(tool, null, args));

    private const string Dm = "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML";

    [Fact]
    public void InstanceHelpAndVersion()
    {
        var help = TestUtil.RunTool(new InstanceTool(), null, "-h");
        Assert.Equal(0, help.Exit);
        Assert.Equal(Expected("instance", "01-help"), help.Out);
        var version = TestUtil.RunTool(new InstanceTool(), null, "--version");
        Assert.Equal("s1kd-instance (s1kd-tools) 14.0.0\n", version.Out);
    }

    [Theory]
    [InlineData("03-filter-default", new[] { "-s", "version:prodattr=A" })]
    [InlineData("04-reduce", new[] { "-s", "version:prodattr=A", "-a" })]
    [InlineData("05-simplify", new[] { "-s", "version:prodattr=A", "-A" })]
    [InlineData("06-simplify-clean-disptext", new[] { "-s", "version:prodattr=A", "-A", "-J" })]
    [InlineData("07-prune", new[] { "-s", "version:prodattr=A", "-9", "-A" })]
    [InlineData("10-remove-duplicates", new[] { "-s", "version:prodattr=A", "-#" })]
    [InlineData("13-condition-simplify", new[] { "-s", "climate:condition=cold", "-A" })]
    [InlineData("19-update-applic", new[] { "-s", "version:prodattr=A", "-s", "climate:condition=hot", "-y" })]
    public void InstanceFiltersLikeTheOracle(string name, string[] args)
    {
        var r = RunIn(Ex("instance", name), new InstanceTool(), [.. args, Dm]);
        Assert.Equal(0, r.Exit);
        Assert.Equal(Expected("instance", name), r.Out);
    }

    [Fact]
    public void InstanceErrors()
    {
        var dir = Ex("instance", "26-errors");
        var bad = RunIn(dir, new InstanceTool(), "-s", "a:foo=x", Dm);
        Assert.Equal(4, bad.Exit);
        Assert.StartsWith("s1kd-instance: ERROR: Malformed applicability definition", bad.Err);
        Assert.Equal(8, RunIn(dir, new InstanceTool(), "-I", "2026-1-1", Dm).Exit);
        Assert.Equal(7, RunIn(dir, new InstanceTool(), "-aT", Dm).Exit);
        Assert.Equal(1, RunIn(dir, new InstanceTool(), "-s").Exit);
        var missing = RunIn(dir, new InstanceTool(), "missing.xml");
        Assert.Equal(2, missing.Exit);
        Assert.Equal("instance: ERROR: Could not read source object: missing.xml\n", missing.Err);
        Assert.Equal(7, RunIn(dir, new InstanceTool(), "-D", "noSuchRepository").Exit);
        Assert.Equal(0, RunIn(dir, new InstanceTool(), "-D", "zoneRepository").Exit);
    }

    [Fact]
    public void InstanceCommentAfterDeclarationInsteadOfCrashing()
    {
        var r = RunIn(Ex("instance", "03-filter-default"), new InstanceTool(), "-C", "hello", Dm);
        Assert.Equal(0, r.Exit);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><!--hello-->", r.Out);
        var bad = RunIn(Ex("instance", "03-filter-default"), new InstanceTool(), "-C", "x", "-X", "bad[", Dm);
        Assert.Equal(7, bad.Exit);
        Assert.Equal("instance: ERROR: Invalid XPath expression: bad[\n", bad.Err);
    }

    [Fact]
    public void InstanceResolvesCirs()
    {
        var dir = Ex("instance", "28-cir-resolve-all");
        string[] cirs = ["00EA", "00GA", "00KA", "00LA", "00NA", "0A4A", "0A5A"];
        var args = cirs.SelectMany(c => new[] { "-R", $"DMC-TEST-A-00-00-00-00A-{c}-D_000-01_EN-US.XML" }).ToList();
        args.Add("DMC-TEST-A-00-00-00-00A-100A-D_000-01_EN-US.XML");
        var r = RunIn(dir, new InstanceTool(), [.. args]);
        Assert.Equal(Expected("instance", "28-cir-resolve-all"), r.Out);
    }

    [Fact]
    public void InstanceListsProperties()
    {
        var r = RunIn(Ex("instance", "42-list-properties-applic"), new InstanceTool(), "-H", "applic", Dm);
        Assert.Equal(Expected("instance", "42-list-properties-applic"), r.Out);
    }

    [Fact]
    public void AsppGeneratesDisplayText()
    {
        var dir = Ex("aspp", "06-generate-explicit-tables-format");
        var r = RunIn(dir, new AsppTool(), "-g", "-A", "DMC-EX-A-00-00-00-00A-00WA-D_001-00_EN-CA.XML", "-C",
            "DMC-EX-A-00-00-00-00A-00QA-D_001-00_EN-CA.XML", "-F", "[%name%=%values%]\\t%%", "DMC-EX-A-00-00-00-00A-041A-D_001-00_EN-CA.XML");
        Assert.Equal(Expected("aspp", "06-generate-explicit-tables-format"), r.Out);
        var nest = RunIn(Ex("aspp", "07-operators-nesting"), new AsppTool(), "-g", "nest.xml");
        Assert.Equal(Expected("aspp", "07-operators-nesting"), nest.Out);
    }

    [Fact]
    public void AsppDumpsDispTextAndRefusesXslDump()
    {
        Assert.Equal(Expected("aspp", "03-dump-disptext"), TestUtil.RunTool(new AsppTool(), null, "-.").Out);
        var x = TestUtil.RunTool(new AsppTool(), null, "-,");
        Assert.Equal(0, x.Exit);
        Assert.Equal("aspp: ERROR: --dump-xsl is not supported in this port.\n", x.Err);
    }

    [Fact]
    public void AsppPresentation()
    {
        var r = RunIn(Ex("aspp", "11-presentation"), new AsppTool(), "-p", "pres.xml");
        Assert.StartsWith(Expected("aspp", "11-presentation")[..200], r.Out);
        Assert.Contains("<para applicRefId=\"app-0000\">General again.</para>", r.Out);
    }

    [Fact]
    public void FlattenInlinesReferences()
    {
        var dir = Ex("flatten", "03-default");
        var r = RunIn(dir, new FlattenTool(), "-v", "PMC-EX-12345-00001-00_001-00_EN-CA.XML");
        Assert.Equal(0, r.Exit);
        Assert.Equal(Expected("flatten", "03-default"), r.Out);
        Assert.Equal(Expected("flatten", "03-default", "expected.stderr"), r.Err);
        var x = RunIn(Ex("flatten", "07-xinclude"), new FlattenTool(), "-x", "PMC-EX-12345-00001-00_001-00_EN-CA.XML");
        Assert.Equal(Expected("flatten", "07-xinclude"), x.Out);
    }

    [Fact]
    public void FlattenErrors()
    {
        var r = TestUtil.RunTool(new FlattenTool(), "<pm/>");
        Assert.Equal(1, r.Exit);
        Assert.Equal("flatten: ERROR: Bad publication module: -\n", r.Err);
        Assert.Equal(2, TestUtil.RunTool(new FlattenTool(), null, "-vvv").Exit);
    }

    [Theory]
    [InlineData("06-type-TITLE", "TITLE")]
    [InlineData("07-type-TOC", "TOC")]
    [InlineData("08-type-HIGH", "HIGH")]
    [InlineData("09-type-LOEDM", "LOEDM")]
    [InlineData("10-type-LOA", "LOA")]
    [InlineData("12-type-LOI", "LOI")]
    [InlineData("15-type-LOTBL", "LOTBL")]
    public void FmgenGeneratesEachType(string name, string type)
    {
        var r = RunIn(Ex("fmgen", name), new FmgenTool(), "-P", "FLAT.XML", "-t", type);
        Assert.Equal(0, r.Exit);
        Assert.Equal(Expected("fmgen", name), r.Out);
    }

    [Fact]
    public void FmgenMergesTitlePage()
    {
        var r = RunIn(Ex("fmgen", "16-merge-title-page"), new FmgenTool(), "-P", "FLAT.XML", "-v", "DMC-EX-A-00-00-00-00A-001A-D_002-00_EN-CA.XML");
        Assert.Equal(Expected("fmgen", "16-merge-title-page"), r.Out);
    }

    [Fact]
    public void FmgenFmTypes()
    {
        Assert.Equal(Expected("fmgen", "03-dump-fmtypes"), TestUtil.RunTool(new FmgenTool(), null, "-.").Out);
        Assert.Equal(Expected("fmgen", "04-dump-fmtypes-xml"), TestUtil.RunTool(new FmgenTool(), null, "-,").Out);
        var entries = FrontMatter.ParseFmTypesText("005\tCUSTOM\tsome file.xsl\n00A LOI\n\n0 TOC\nbad\n");
        Assert.Equal(3, entries.Count);
        Assert.Equal("some file.xsl", entries[0].Xsl);
        Assert.Equal("TOC", FrontMatter.FindType(entries, "009A")!.Type);
        Assert.Null(FrontMatter.FindType(entries, "100A"));
    }
}
