// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using System.Xml;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// appcheck, ref, neutralize, addicn in-process: every captured example whose <c>cmd</c> is one plain
/// <c>s1kd &lt;tool&gt; …</c> invocation is replayed exactly, plus targeted tests.
/// </summary>
public class ParserToolsTests
{
    private static readonly string[] Tools = ["appcheck", "ref", "neutralize", "addicn"];

    private static string CopyCase(string tool, string name)
    {
        string work = Path.Combine(TestUtil.TempDir(), "examples", tool, name);
        CopyDir(TestUtil.Sample("specs", "examples", tool, name), work);
        return work;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            string name = Path.GetFileName(f);
            if (name == "cmd" || name.StartsWith("expected.", StringComparison.Ordinal)) continue;
            File.Copy(f, Path.Combine(to, name));
        }
        foreach (var d in Directory.GetDirectories(from))
            if (Path.GetFileName(d) != "expected-files") CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    private static List<string>? SimpleCommand(string cmd)
    {
        cmd = cmd.Trim();
        if (cmd.Contains('\n') || Regex.IsMatch(cmd, @"[;|<>&$`(){}*]")) return null;
        var words = new List<string>();
        foreach (Match m in Regex.Matches(cmd, @"'([^']*)'|""([^""]*)""|(\S+)"))
            words.Add(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Success ? m.Groups[2].Value : m.Groups[3].Value);
        return words.Count >= 2 && words[0] == "s1kd" ? words : null;
    }

    public static IEnumerable<object[]> SimpleExamples()
    {
        foreach (var tool in Tools)
        {
            foreach (var dir in Directory.GetDirectories(TestUtil.Sample("specs", "examples", tool)).Order(StringComparer.Ordinal))
            {
                string cmdFile = Path.Combine(dir, "cmd");
                if (File.Exists(cmdFile) && SimpleCommand(File.ReadAllText(cmdFile)) is { } words && words[1] == tool)
                    yield return [tool, Path.GetFileName(dir)];
            }
        }
    }

    private static string Expected(string dir, string name)
    {
        string p = Path.Combine(dir, name);
        return File.Exists(p) ? File.ReadAllText(p).Replace("s1kd-original", "s1kd") : "";
    }

    [Theory]
    [MemberData(nameof(SimpleExamples))]
    public void ReplaysExample(string tool, string name)
    {
        string spec = TestUtil.Sample("specs", "examples", tool, name);
        if (TestUtil.IsDeliberateDeviation(tool, name)) return; // differs on purpose; covered by its own test
        var words = SimpleCommand(File.ReadAllText(Path.Combine(spec, "cmd")))!;
        string work = CopyCase(tool, name);
        string? stdin = File.Exists(Path.Combine(spec, "stdin")) ? File.ReadAllText(Path.Combine(spec, "stdin")) : null;

        var r = TestUtil.InDirectory(work, () => TestUtil.RunTool(ToolRegistry.Find(tool)!, stdin, words.Skip(2).ToArray()));
        if (tool == "appcheck") r = r with { Out = TestUtil.ZeroAppcheckLines(r.Out), Err = TestUtil.ZeroAppcheckLines(r.Err) };

        Assert.Equal(Expected(spec, "expected.stdout").Replace("<cwd>", work), r.Out);
        if (Expected(spec, "expected.stderr").Replace("<cwd>", work) != r.Err) Assert.Fail("stderr differs:\n" + r.Err);
        Assert.Equal(int.Parse(Expected(spec, "expected.exit").Trim()), r.Exit);

        string files = Path.Combine(spec, "expected-files");
        if (Directory.Exists(files))
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
                Assert.Equal(File.ReadAllText(f), File.ReadAllText(Path.Combine(work, Path.GetRelativePath(files, f))));
    }

    [Fact]
    public void AllFourAreRegistered()
    {
        foreach (var t in Tools) Assert.True(ToolRegistry.Find(t) is not null, t);
        Assert.Contains(SimpleExamples(), e => (string)e[0] == "appcheck");
        Assert.Contains(SimpleExamples(), e => (string)e[0] == "ref");
        Assert.Equal("ref (3.8.1)\n", TestUtil.RunTool(ToolRegistry.Find("ref")!, null, "--version").Out);
    }

    // ---- addicn ----

    private const string Dm = "<?xml version=\"1.0\"?>\n<dmodule><content/></dmodule>\n";

    [Fact]
    public void AddicnDeclaresANotationOnceAndReplacesEntities()
    {
        string dir = TestUtil.TempDir();
        File.WriteAllText(Path.Combine(dir, "DM.XML"), Dm);
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(new AddicnTool(), null, "-s", "DM.XML", "ICN-A.PNG", "ICN-B.PNG", "x/ICN-A.PNG"));
        Assert.Equal(0, r.Exit);
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<!DOCTYPE dmodule [\n<!NOTATION PNG SYSTEM \"PNG\">\n" +
            "<!ENTITY ICN-B SYSTEM \"ICN-B.PNG\" NDATA PNG>\n<!ENTITY ICN-A SYSTEM \"ICN-A.PNG\" NDATA PNG>\n]>\n<dmodule><content /></dmodule>\n",
            r.Out);
    }

    [Fact]
    public void AddicnClustersAndErrors()
    {
        var addicn = new AddicnTool();
        Assert.Equal((2, "s1kd-addicn: ERROR: Unknown option: -fx\n"), Pair(TestUtil.RunTool(addicn, null, "-fx")));
        Assert.Equal((2, "s1kd-addicn: ERROR: -s requires an argument.\n"), Pair(TestUtil.RunTool(addicn, null, "-fs")));
        Assert.StartsWith("Usage: s1kd-addicn", TestUtil.RunTool(addicn, null, "-fh").Out);
        // Stdin source, value attached in the cluster for -o.
        string dir = TestUtil.TempDir();
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(addicn, Dm, "-oout.xml", "ICN-C"));
        Assert.Equal(0, r.Exit);
        Assert.EndsWith("<!ENTITY ICN-C SYSTEM \"ICN-C\">\n]>\n<dmodule><content /></dmodule>", File.ReadAllText(Path.Combine(dir, "out.xml")));
        // An ICN name that is not an XML name: a clean error (the original crashes).
        var bad = TestUtil.RunTool(addicn, Dm, "-");
        Assert.Equal(2, bad.Exit);
        Assert.StartsWith("s1kd-addicn: ERROR: Could not add ICN -:", bad.Err);
    }

    private static (int, string) Pair(TestUtil.Result r) => (r.Exit, r.Err);

    // ---- neutralize ----

    [Fact]
    public void NeutralizeEmptyModuleAndRoundTrip()
    {
        var n = TestUtil.RunTool(new NeutralizeTool(), "<dmodule><content/></dmodule>");
        Assert.Equal(
            "<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule><rdf:Description xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\" " +
            "xmlns:dc=\"http://www.purl.org/dc/elements/1.1/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\"><dc:title /><dc:creator />" +
            "<dc:subject /><dc:publisher /><dc:contributor /><dc:date /><dc:type>text</dc:type><dc:format>text/xml</dc:format><dc:identifier />" +
            "<dc:language /><dc:rights></dc:rights></rdf:Description><content /></dmodule>\n", n.Out);

        var doc = XmlUtils.ReadMem("<a><internalRef internalRefId=\"x\">T</internalRef><dmRef/></a>");
        var neutral = Neutralizer.Neutralize(doc);
        Assert.Equal("<a><internalRef xlink:type=\"simple\" xlink:href=\"#x\" xlink:title=\"T\" xlink:show=\"replace\" internalRefId=\"x\" " +
                     "xmlns:xlink=\"http://www.w3.org/1999/xlink\">T</internalRef><dmRef xlink:actuate=\"onRequest\" xlink:href=\"\" " +
                     "xlink:show=\"replace\" xlink:type=\"simple\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" /></a>",
            neutral.DocumentElement!.OuterXml);
        var back = Neutralizer.RemoveNeutralMetadata(neutral);
        Assert.Null(back.DocumentElement!.SelectSingleNode("//@*[namespace-uri()='http://www.w3.org/1999/xlink']"));
        Assert.Equal("x", ((XmlElement)back.DocumentElement.FirstChild!).GetAttribute("internalRefId"));
    }

    [Fact]
    public void NeutralizeClusterStopsAtTheUnknownLetter()
    {
        var tool = new NeutralizeTool();
        Assert.Equal((2, ""), Pair(TestUtil.RunTool(tool, null, "-qx")));
        Assert.Equal((2, "s1kd-neutralize: ERROR: Unknown option: -xq\n"), Pair(TestUtil.RunTool(tool, null, "-xq")));
        Assert.Equal((2, "s1kd-neutralize: ERROR: Unknown option: -fo\n"), Pair(TestUtil.RunTool(tool, null, "-fo")));
    }

    // ---- appcheck ----

    private static string AppcheckCase(string name) => CopyCase("appcheck", name);

    private const string Dm040 = "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML";
    private const string Dm041 = "DMC-EX-A-00-00-00-00A-041A-D_001-00_EN-CA.XML";

    [Fact]
    public void AppcheckStandaloneCombinations()
    {
        string work = AppcheckCase("03-standalone");
        // The sample objects are not valid against the official schema (which validate now has); the
        // applicability logic is what is tested here, so the schemas are left out.
        var r = TestUtil.InDirectory(work, () => TestUtil.RunToolWith(new AppcheckTool(), TestUtil.NoSchemas, null, "-x", Dm040));
        Assert.Equal(1, r.Exit);
        var report = XmlUtils.ReadMem(r.Out);
        var combos = report.SelectNodes("//asserts")!.OfType<XmlElement>()
            .Select(a => string.Join(",", a.SelectNodes("assign/@applicPropertyValue")!.OfType<XmlAttribute>().Select(v => v.Value)) + ":" + a.GetAttribute("valid"))
            .ToList();
        Assert.Equal(["A,cold:no", "B,cold:yes"], combos);
    }

    [Fact]
    public void AppcheckBundledShortOptionsAndValues()
    {
        string work = AppcheckCase("10-nested");
        var tool = new AppcheckTool();
        TestUtil.InDirectory(work, () =>
        {
            var bundled = TestUtil.RunTool(tool, null, "-cnRD", "-x", Dm041);
            var separate = TestUtil.RunTool(tool, null, "-c", "-n", "-R", "-D", "-x", Dm041);
            Assert.Equal(separate.Out, bundled.Out);
            Assert.Equal(separate.Err, bundled.Err);
            Assert.Equal((1, "s1kd-appcheck: ERROR: Unknown option: -Z\n"), Pair(TestUtil.RunTool(tool, null, "-cZ")));
            Assert.Equal((1, "s1kd-appcheck: ERROR: --act requires an argument\n"), Pair(TestUtil.RunTool(tool, null, "--act")));
            // -d takes the rest of its cluster.
            var found = TestUtil.RunTool(tool, null, "-ad.", "-x", Dm040);
            Assert.Contains("<act path=\"" + Path.Combine(work, "DMC-EX-A-00-00-00-00A-00WA-D_001-00_EN-CA.XML") + "\" />", found.Out);
            return 0;
        });
    }

    [Fact]
    public void AppcheckDuplicatesArePairedInOrder()
    {
        string dir = TestUtil.TempDir();
        string a = "<assert applicPropertyIdent=\"v\" applicPropertyType=\"prodattr\" applicPropertyValues=\"A\"/>";
        File.WriteAllText(Path.Combine(dir, "D.XML"),
            $"<dmodule><content><referencedApplicGroup><applic id=\"a\">{a}</applic><applic id=\"b\">{a}</applic><applic id=\"c\">{a}</applic></referencedApplicGroup></content></dmodule>");
        var r = TestUtil.InDirectory(dir, () => TestUtil.RunTool(new AppcheckTool(), null, "-c", "-D", "-x", "D.XML"));
        var pairs = XmlUtils.ReadMem(r.Out).SelectNodes("//duplicateApplicError")!.OfType<XmlElement>()
            .Select(e => e.GetAttribute("duplicateOfXPath")[^2] + "" + e.GetAttribute("xpath")[^2]).ToList();
        Assert.Equal(["12", "13", "23"], pairs);
        Assert.Equal(3, Regex.Matches(r.Err, "is a duplicate").Count);
    }

    [Fact]
    public void AppcheckReadErrorStopsWithoutReport()
    {
        string work = AppcheckCase("03-standalone");
        var r = TestUtil.InDirectory(work, () => TestUtil.RunTool(new AppcheckTool(), null, "-c", "-x", "-T", "DMC-EX-A-00-00-00-00A-00PA-D_001-00_EN-CA.XML", "none.xml"));
        Assert.Equal((2, "", "s1kd-appcheck: ERROR: Could not read object: none.xml\n"), (r.Exit, r.Out, r.Err));
    }

    // ---- ref ----

    private static TestUtil.Result Ref(params string[] args) => TestUtil.RunTool(new RefTool(), null, args);

    [Fact]
    public void RefIssueAndLanguageFromCodeSuffixes()
    {
        Assert.Contains("<issueInfo issueNumber=\"00X\" inWork=\"00\" /><language languageIsoCode=\"e\" countryIsoCode=\"CA\" />",
            Ref("-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_00X-00_E-CAN").Out);
        var silent = Ref("-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_001-0_EN-CA");
        Assert.DoesNotContain("issueInfo", silent.Out);
        Assert.Equal("", silent.Err);
        Assert.Equal("ref: WARNING: Could not read language from data module: DMC-EX-A-00-00-00-00A-040A-D_1\n",
            Ref("-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_1").Err);
    }

    [Fact]
    public void RefOptionParsing()
    {
        Assert.Equal((2, ""), Pair(Ref("-o")));
        Assert.Equal((2, "ref: ERROR: Unknown option: -iq\n"), Pair(Ref("-iq")));
        Assert.Equal((2, ""), Pair(Ref("-q", "-iq")));
        Assert.Equal((3, "ref: ERROR: Unsupported issue: 1.0\n"), Pair(Ref("-$", "1.0", "X")));
        Assert.Equal(Ref("-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA").Out, Ref("-il", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA").Out);
    }

    [Fact]
    public void RefUrnWithOptionsIsACodeWithoutFile()
    {
        var r = Ref("-i", "URN:S1000D:DMC-EX-A-00-00-00-00A-040A-D_001-00");
        Assert.Equal(0, r.Exit);
        Assert.Contains("<issueInfo issueNumber=\"001\" inWork=\"00\" />", r.Out);
    }

    [Fact]
    public void RefIssueAndLanguageMatchingFromCode()
    {
        // Q-700 item 8: the issue may contain '_', the in-work part '-'; a failed language match
        // warns only for comments and SCORM content packages.
        var r = Ref("-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_0_1-00_EN-CA");
        Assert.Contains("<issueInfo issueNumber=\"0_1\" inWork=\"00\" /><language languageIsoCode=\"1\" countryIsoCode=\"00\" />", r.Out);
        Assert.Contains("<issueInfo issueNumber=\"1\" inWork=\"-0\" />", Ref("-i", "DMC-EX-A-00-00-00-00A-040A-D_1--0").Out);
        Assert.Equal("", Ref("-l", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-C").Err);
        Assert.Equal("ref: WARNING: Could not read language from comment: COM-EX-12345-2020-00001-Q_001-00_EN-C\n",
            Ref("-l", "COM-EX-12345-2020-00001-Q_001-00_EN-C").Err);
    }

    [Fact]
    public void RefDowngradeCrashesBecomeErrors()
    {
        Assert.Equal((2, "ref: ERROR: scormContentPackageRef cannot be converted to issue 3.0.\n"), Pair(Ref("-$", "3.0", "SMC-EX-12345-00001-00")));
        // Q-700 item 6: a DME- reference does not crash; its identExtension is dropped.
        var dme = Ref("-$", "2.1", "-i", "-l", "DME-12345-XYZ-EX-A-00-00-00-00A-040A-D_001-00_EN-CA");
        Assert.Equal(0, dme.Exit);
        Assert.Equal(Ref("-$", "2.1", "-i", "-l", "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA").Out, dme.Out);
        Assert.DoesNotContain("identExtension", dme.Out);
        // Q-701: a learn code at <= 3.0 crashes the oracle; here it is a clean error.
        Assert.Equal((2, "ref: ERROR: dmRef with a learn code cannot be converted to issue 3.0.\n"), Pair(Ref("-$", "3.0", "DMC-EX-A-00-00-01-00A-040A-D-T-C01")));
        Assert.Equal(0, Ref("-$", "4.0", "DMC-EX-A-00-00-01-00A-040A-D-T-C01").Exit);
        Assert.Equal("<catalogSeqNumberRef catalogSeqNumberValue=\"00000001 004 \" />\n", Ref("-$", "4.0", "CSN-EX-A-00-00-00-01*-004*-D").Out);
    }

    [Fact]
    public void RefTransformSkipsConflictingPrefixesWhenGuessing()
    {
        var r = TestUtil.RunTool(new RefTool(), "<dmodule><content><para>CSN-EX-A-00-00-00-01A-004A-D and EX-A-00-00-00-00A-040A-D</para></content></dmodule>", "-g", "-T", "D");
        Assert.Contains("<para>CSN-EX-A-00-00-00-01A-004A-D and <dmRef>", r.Out);
        Assert.Single(Regex.Matches(r.Out, "<dmRef>"));
    }
}
