// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using System.Xml;
using S1kdTools.Creation;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// The object-creation tools (newdm, newpm, newcom, newddn, newdml, newimf, newsmc, newupf, defaults,
/// dmrl) in-process, and the creation library under them. Every captured example whose <c>cmd</c> is one
/// plain <c>s1kd &lt;tool&gt; …</c> invocation is replayed exactly; tools/run-examples.py runs all of them.
/// </summary>
public class CreationToolsTests
{
    private static readonly string[] Tools = ["newdm", "newpm", "newcom", "newddn", "newdml", "newimf", "newsmc", "newupf", "defaults", "dmrl"];

    private static string CopyCase(string tool, string name)
    {
        string work = Path.Combine(TestUtil.TempDir(), name);
        CopyDir(TestUtil.Sample("specs", "examples", tool, name), work);
        return work;
    }

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from))
        {
            string name = Path.GetFileName(f);
            if (name is "cmd" or "NOTE" || name.StartsWith("expected.", StringComparison.Ordinal)) continue;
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

    /// <summary>Runs a tool in <paramref name="dir"/> with <c>LANG</c> unset, as the transcripts were captured.</summary>
    private static TestUtil.Result RunIn(string dir, string tool, string? stdin, params string[] args) =>
        TestUtil.InDirectory(dir, () =>
        {
            string? lang = Environment.GetEnvironmentVariable("LANG");
            Environment.SetEnvironmentVariable("LANG", null);
            try { return TestUtil.RunTool(ToolRegistry.Find(tool)!, stdin, args); }
            finally { Environment.SetEnvironmentVariable("LANG", lang); }
        });

    [Theory]
    [MemberData(nameof(SimpleExamples))]
    public void ReplaysExample(string tool, string name)
    {
        string spec = TestUtil.Sample("specs", "examples", tool, name);
        var words = SimpleCommand(File.ReadAllText(Path.Combine(spec, "cmd")))!;
        string work = CopyCase(tool, name);
        if (TestUtil.IsDeliberateDeviation(tool, name)) return;

        var r = RunIn(work, tool, null, words.Skip(2).ToArray());

        Assert.Equal(Expected(spec, "expected.stdout"), r.Out);
        if (!File.Exists(Path.Combine(spec, "NOTE")) && Expected(spec, "expected.stderr") != r.Err) Assert.Fail("stderr differs:\n" + r.Err);
        Assert.Equal(int.Parse(Expected(spec, "expected.exit").Trim()), r.Exit);

        string files = Path.Combine(spec, "expected-files");
        if (Directory.Exists(files))
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
                Assert.Equal(File.ReadAllText(f), File.ReadAllText(Path.Combine(work, Path.GetRelativePath(files, f))));
    }

    [Fact]
    public void AllTenAreRegistered()
    {
        foreach (var t in Tools) Assert.True(ToolRegistry.Find(t) is not null, t);
        Assert.Equal("newdm (s1kd-tools) 6.0.0\n", TestUtil.RunTool(ToolRegistry.Find("newdm")!, null, "--version").Out);
        Assert.Equal("newpm (4.0.0)\n", TestUtil.RunTool(ToolRegistry.Find("newpm")!, null, "--version").Out);
        Assert.Equal("defaults (4.0.0)\n", TestUtil.RunTool(ToolRegistry.Find("defaults")!, null, "--version").Out);
        Assert.Equal("dmrl (1.12.0)\n", TestUtil.RunTool(ToolRegistry.Find("dmrl")!, null, "--version").Out);
    }

    // ---- library ----

    [Theory]
    [InlineData("7", S1000dIssue.Issue70, null)]
    [InlineData("6", S1000dIssue.Issue60, "S1000D-H-04-10-0301-00A-022A-D")]
    [InlineData("4.2", S1000dIssue.Issue42, "S1000D-F-04-10-0301-00A-022A-D")]
    [InlineData("3.0", S1000dIssue.Issue30, "AE-A-04-10-0301-00A-022A-D")]
    [InlineData("2.0", S1000dIssue.Issue20, null)]
    public void IssueNamesAndDefaultBrex(string name, S1000dIssue issue, string? brex)
    {
        Assert.True(S1000dIssues.TryParse(name, out var i));
        Assert.Equal(issue, i);
        Assert.Equal(name, i.Name());
        Assert.Equal(brex, i.DefaultBrex());
    }

    [Theory]
    [InlineData("4.3")]
    [InlineData("5")]
    [InlineData("6.0")]
    [InlineData("")]
    public void UnsupportedIssues(string name) => Assert.False(S1000dIssues.TryParse(name, out _));

    [Fact]
    public void NewdmCodeParser()
    {
        var p = DmCodeParsers.ParseNewdm("DMC-EX-A-00-00-00-00A-040A-D")!;
        Assert.Equal("EX-A-00-00-00-00A-040A-D", p.Format(false));
        var l = DmCodeParsers.ParseNewdm("EX-A-00-00-00-00A-040A-D-H10-A")!;
        Assert.Equal(("H10", "A"), (l.LearnCode, l.LearnEventCode));
        Assert.Null(DmCodeParsers.ParseNewdm("EX-A-00-00-00-00A-040A-D-H10A"));
        Assert.Null(DmCodeParsers.ParseNewdm("EX-A-00-0-00-00A-040A-D"));
        var cut = DmCodeParsers.ParseNewdm("ABCDEFGHIJKLMNOPQ-ABCDE-0000-01-00000-00ABCDE-040AB-DE")!;
        Assert.Equal("ABCDEFGHIJKLMN-ABCD-000-01-0000-00ABC-040A-D", cut.Format(false));
    }

    [Fact]
    public void OtherCodeParsers()
    {
        Assert.Equal(("H10", "A"), (DmCodeParsers.ParseNewpm("dir/DMC-EX-A-00-00-00-00A-022A-D-H10A")!.LearnCode, "A"));
        Assert.Null(DmCodeParsers.ParseNewpm("EX-A-00-00-00-00-022A-D"));
        Assert.Null(DmCodeParsers.ParseNewcom("DMC-EX-A-00-00-00-00A-022A-D"));
        Assert.Equal("H10", DmCodeParsers.ParseNewcom("EX-A-00-00-00-00A-022A-D-H10-A")!.LearnCode);
        var dml = DmCodeParsers.ParseNewdml("EX-A-00-00-00-00A-022A-D-H10A")!;
        Assert.Equal(("00", "A", "022", "A", "H10", "A"), (dml.DisassyCode, dml.DisassyCodeVariant, dml.InfoCode, dml.InfoCodeVariant, dml.LearnCode, dml.LearnEventCode));
        Assert.NotNull(DmCodeParsers.ParseNewimf("EX-A-00-00-00-00A-022A-D_001-00_EN-US.XML"));
        Assert.Null(DmCodeParsers.ParseNewimf("DMC-EX-A-00-00-00-00A-022A-D"));
        Assert.Null(DmCodeParsers.ParseNewimf("EX-A-00-00-00-00A-022A-D-H10"));
        Assert.Equal("ABCDEFGHIJKLMN", DmCodeParsers.ParseNewsmc("ABCDEFGHIJKLMNOP-A-00-00-00-00A-022A-D-H1")!.ModelIdentCode);
    }

    [Fact]
    public void DmTypesKeyMatching()
    {
        var code = DmCodeParsers.ParseNewdm("EX-A-00-00-00-00A-040B-C")!;
        Assert.True(DmTypes.Matches("040", code));
        Assert.True(DmTypes.Matches("040*-*", code));
        Assert.True(DmTypes.Matches("040B-C", code));
        Assert.False(DmTypes.Matches("040A", code));
        Assert.False(DmTypes.Matches("040B-D", code));
        Assert.False(DmTypes.Matches("040-C-H10", code));
        Assert.Equal(580, DmTypes.BuiltIn.Entries.Count);
    }

    [Fact]
    public void LanguageFromEnvironment()
    {
        Assert.Equal(("fr", "CA"), LocaleDefaults.FromLang("fr_CA.UTF-8"));
        Assert.Equal(("C", null), LocaleDefaults.FromLang("C"));
        Assert.Equal((null, null), LocaleDefaults.FromLang(""));
        Assert.Equal(("en", "US"), LocaleDefaults.Resolve("EN", "us"));
    }

    [Fact]
    public void IssueDateParsing()
    {
        Assert.True(IssueDates.TrySplit("20245-1-123x", false, false, out var d));
        Assert.Equal(("2024", "1", "12"), d);
        Assert.False(IssueDates.TrySplit("2024-01", false, false, out _));
        Assert.False(IssueDates.TrySplit("2024-01-02-03", true, false, out _));
        Assert.True(IssueDates.TrySplit("2024--", false, true, out _));
        Assert.True(IssueDates.TryScanf(" 2024-01-02", out d));
        Assert.False(IssueDates.TryScanf("2024-1-2", out _));
        Assert.Equal(("2024", "01", "02"), d);
        Assert.False(IssueDates.TryScanf("not-a-date", out _));
        Assert.False(IssueDates.TryScanf("20240-01-02", out _));
    }

    [Fact]
    public void SnsTechNames()
    {
        var sns = SnsTitles.LoadMaintained("generic")!;
        var code = DmCodeParsers.ParseNewdm("EX-A-05-10-00-00A-040A-D")!;
        Assert.Equal("Time limits", SnsTitles.TechName(sns, code, 1));
        Assert.Equal("Scheduled/unscheduled maintenance - Time limits", SnsTitles.TechName(sns, code, 3));
        Assert.Null(SnsTitles.LoadMaintained("nope"));
        foreach (var n in SnsTitles.MaintainedNames) Assert.NotNull(SnsTitles.LoadMaintained(n.ToUpperInvariant()));
    }

    [Fact]
    public void TextConfigurationFieldWidths()
    {
        var doc = ConfigConvert.ParseText(ConfigKind.DmTypes, "520A-A proced\n040AB-C-H10A descriptx Long schema name\nlone\n"u8.ToArray());
        var types = doc.DocumentElement!.ChildNodes.OfType<XmlElement>().ToList();
        Assert.Equal(2, types.Count);
        Assert.Equal(("520A-", "A", "proced"), (types[0].GetAttribute("infoCode"), types[0].GetAttribute("schema"), types[0].GetAttribute("infoName")));
        Assert.Equal(("040AB", "-C-H10A", "descriptx Long schema name"), (types[1].GetAttribute("infoCode"), types[1].GetAttribute("schema"), types[1].GetAttribute("infoName")));
        Assert.Equal("520A-\tA\tproced\n040AB\t-C-H10A\tdescriptx Long schema name\n", ConfigConvert.ToText(doc, ConfigKind.DmTypes));
    }

    [Fact]
    public void BuiltInDefaultsAndUserValues()
    {
        var doc = ConfigConvert.BuiltInDefaults("en_GB.UTF-8");
        ConfigConvert.ApplyUserDefaults(doc, [("issueNumber", "005"), ("flagOnly", null)]);
        Assert.Equal("countryIsoCode\tGB\ninWork\t01\nissue\t7\nissueNumber\t005\nlanguageIsoCode\ten\nsecurityClassification\t01\nflagOnly\t\n",
            ConfigConvert.ToText(doc, ConfigKind.Defaults));
        Assert.EndsWith("  <default ident=\"flagOnly\" />\n</defaults>\n", ConfigConvert.ToXml(doc));
    }

    [Fact]
    public void DownIssueLosesRenamedAttributeValues()
    {
        var doc = Templates.Load("descript");
        var code = DmCodeParsers.ParseNewdm("EX-A-00-00-00-00A-040A-D")!;
        code.ApplyTo((XmlElement)doc.SelectSingleNode("//dmIdent/dmCode")!);
        var old = DownIssue.Transform(doc, S1000dIssue.Issue30);
        Assert.Equal("http://www.s1000d.org/S1000D_3-0/xml_schema_flat/descript.xsd", old.DocumentElement!.GetAttribute("noNamespaceSchemaLocation", "http://www.w3.org/2001/XMLSchema-instance"));
        Assert.NotNull(old.SelectSingleNode("//idstatus/dmaddres/dmc/avee/modelic"));
        Assert.Equal("", old.SelectSingleNode("//avee/modelic")!.InnerText);
        Assert.NotNull(old.SelectSingleNode("//content/descript"));
    }

    [Fact]
    public void DownIssueOfALearnCodeFailsCleanly()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "newdm", null, "-# EX-A-00-00-00-00A-040A-D-H10-A".Split(' ').Concat(["-$", "3.0", "-I", "2024-01-02"]).ToArray());
        Assert.Equal(134, r.Exit);
        Assert.Equal("newdm: ERROR: Cannot convert a data module with a learn code to issue 3.0.\n", r.Err);
        Assert.Empty(Directory.GetFiles(work));
    }

    // ---- tools ----

    [Fact]
    public void NewdmIssuesAndVerbose()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "newdm", null, "-#", "EX-A-00-00-00-00A-040A-D", "-$", "4.2", "-I", "2024-01-02", "-V", "Var", "-v");
        Assert.Equal((0, "DMC-EX-A-00-00-00-00A-040A-D_000-01_UND-ZZ.XML\n"), (r.Exit, r.Out));
        string xml = File.ReadAllText(Path.Combine(work, "DMC-EX-A-00-00-00-00A-040A-D_000-01_UND-ZZ.XML"));
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><dmodule xsi:noNamespaceSchemaLocation=\"http://www.s1000d.org/S1000D_4-2/", xml);
        Assert.Contains("<dmTitle><techName></techName><infoName>Description, Var</infoName></dmTitle>", xml);
        Assert.Contains("systemDiffCode=\"F\"", xml);
    }

    [Fact]
    public void NewdmEmptyValuesFollowTheReference()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "newdm", null, "-#", "EX-A-00-00-00-00A-040A-D", "-I", "2024-01-02", "-m", "", "-k", "", "-z", "");
        Assert.Equal(0, r.Exit);
        string xml = File.ReadAllText(Path.Combine(work, "DMC-EX-A-00-00-00-00A-040A-D_000-01_UND-ZZ.XML"));
        Assert.Contains("<dmStatus issueType=\"\">", xml);
        Assert.Contains("<skillLevel skillLevelCode=\"\" />", xml);
        Assert.Contains("<remarks><simplePara></simplePara></remarks>", xml);
        Assert.Equal(4, RunIn(work, "newdm", null, "-#", "EX-A-00-00-00-00A-041A-D", "-I", "2024-01-02", "-a", "").Exit);
    }

    [Fact]
    public void NewcomPromptsFromStdin()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "newcom", "\n\nOrg\n", "-p", "-#", "EX-1-2024-00001-Q", "-I", "2024-01-02", "-L", "en", "-C", "US", "-v");
        Assert.Equal("Language ISO code [en]: Country ISO code [US]: Originator enterprise name: Originator city: Originator country: Security classification: Comment priority code: COM-EX-1-2024-00001-Q_EN-US.XML\n", r.Out);
        Assert.Contains("<enterpriseName>Org</enterpriseName>", File.ReadAllText(Path.Combine(work, "COM-EX-1-2024-00001-Q_EN-US.XML")));
    }

    [Fact]
    public void NewdmlSortsAndListsFromStdin()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "newdml", "ICN-B-01.png\nICN-A-02.png\tx\n\n", "-#", "EX-1-P-2024-1", "-I", "2024-01-02", "-l", "-N", "-v");
        Assert.Equal((0, "DML-EX-1-P-2024-1.XML\n"), (r.Exit, r.Out));
        string xml = File.ReadAllText(Path.Combine(work, "DML-EX-1-P-2024-1.XML"));
        Assert.Contains("<dmlContent><dmlEntry><infoEntityRef infoEntityRefIdent=\"ICN-B-01\" /><security securityClassification=\"01\" /><responsiblePartnerCompany /></dmlEntry><dmlEntry><infoEntityRef infoEntityRefIdent=\"ICN-A-02\" />", xml);
    }

    [Fact]
    public void DefaultsInitWritesAllThree()
    {
        string work = TestUtil.TempDir();
        var r = RunIn(work, "defaults", null, "-i", "-t", "-o", "csdb");
        Assert.Equal(0, r.Exit);
        string dir = Path.Combine(work, "csdb");
        Assert.Equal(Templates.DmTypesText, File.ReadAllBytes(Path.Combine(dir, ".dmtypes")));
        Assert.Equal(Templates.FmTypesText, File.ReadAllBytes(Path.Combine(dir, ".fmtypes")));
        Assert.StartsWith("countryIsoCode\tZZ\n", File.ReadAllText(Path.Combine(dir, ".defaults")));
    }

    [Fact]
    public void DmrlPrintsAndRunsCommands()
    {
        string work = CopyCase("dmrl", "07-execute");
        string dml = Directory.GetFiles(work, "*.XML").Select(Path.GetFileName).First(f => f!.StartsWith("DML", StringComparison.Ordinal))!;
        var listing = RunIn(work, "dmrl", null, "-s", dml);
        Assert.Equal(0, listing.Exit);
        Assert.StartsWith("s1kd-new", listing.Out);
        int commands = listing.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
        var run = RunIn(work, "dmrl", null, "-v", dml);
        Assert.Equal(0, run.Exit);
        Assert.Equal(commands, run.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }
}
