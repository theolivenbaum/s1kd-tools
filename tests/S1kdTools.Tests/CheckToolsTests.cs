// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>
/// ls, brexcheck, validate, repcheck, upissue in-process. Every captured example whose <c>cmd</c> is one
/// plain <c>s1kd &lt;tool&gt; …</c> invocation is replayed exactly; the rest are covered by the targeted
/// tests below and by tools/run-examples.py.
/// </summary>
public class CheckToolsTests
{
    private static readonly string[] Tools = ["ls", "brexcheck", "validate", "repcheck", "upissue"];

    /// <summary>A copy of an example case at &lt;tmp&gt;/examples/&lt;tool&gt;/&lt;case&gt;, beside a link to specs/s1000d.</summary>
    private static string CopyCase(string tool, string name)
    {
        string scratch = TestUtil.TempDir();
        Directory.CreateSymbolicLink(Path.Combine(scratch, "s1000d"), TestUtil.Sample("specs", "s1000d"));
        string work = Path.Combine(scratch, "examples", tool, name);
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

    /// <summary>Splits a simple shell command line (words, single and double quotes); null if it uses anything else.</summary>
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

        var r = TestUtil.InDirectory(work, () => TestUtil.RunTool(ToolRegistry.Find(tool)!, null, words.Skip(2).ToArray()));

        Assert.Equal(Expected(spec, "expected.stdout"), r.Out);
        if (Expected(spec, "expected.stderr") != r.Err) Assert.Fail("stderr differs:\n" + r.Err);
        Assert.Equal(int.Parse(Expected(spec, "expected.exit").Trim()), r.Exit);

        string files = Path.Combine(spec, "expected-files");
        if (Directory.Exists(files))
            foreach (var f in Directory.GetFiles(files, "*", SearchOption.AllDirectories))
                Assert.Equal(File.ReadAllText(f), File.ReadAllText(Path.Combine(work, Path.GetRelativePath(files, f))));
    }

    [Fact]
    public void ThereAreSimpleExamplesForEveryTool()
    {
        var tools = SimpleExamples().Select(e => (string)e[0]).Distinct().ToList();
        Assert.Contains("brexcheck", tools);
        Assert.Contains("validate", tools);
        Assert.Contains("repcheck", tools);
        Assert.Contains("upissue", tools);
    }

    [Fact]
    public void AllFiveAreRegistered()
    {
        foreach (var t in Tools) Assert.True(ToolRegistry.Find(t) is not null, t);
        Assert.Equal("brexcheck (s1kd-tools) 6.0.0\n", TestUtil.RunTool(ToolRegistry.Find("brexcheck")!, null, "--version").Out);
        Assert.Equal("s1kd-upissue (s1kd-tools) 5.0.1\n", TestUtil.RunTool(ToolRegistry.Find("upissue")!, null, "--version").Out);
    }

    // ---- ls ----

    [Fact]
    public void LsListingModes()
    {
        string work = CopyCase("ls", "01-listing-modes");
        var ls = new LsTool();
        TestUtil.InDirectory(work, () =>
        {
            Assert.Equal("DMC-EX-A-00-00-00-00A-040A-D_002-01_EN-CA.XML\nDMC-EX-A-00-00-00-00A-041A-D_000-01_EN-CA.XML\n",
                TestUtil.RunTool(ls, null, "-l", "-I", "-D").Out);
            Assert.Equal("ICN-EX-A-000000-A-12345-00001-A-001-01.PNG\n", TestUtil.RunTool(ls, null, "-G", "-o").Out);
            Assert.Equal("sub/DMC-EX-A-00-00-00-00A-050A-D_001-00_EN-CA.XML\n", TestUtil.RunTool(ls, null, "-D", "sub/").Out);
            Assert.Equal("dmc-lower.xml\nlist\nsub/notes.txt\nreadme.txt\n", TestUtil.RunTool(ls, null, "-n", "-r").Out);
            var bundled = TestUtil.RunTool(ls, null, "-lD", ".");
            Assert.Equal((2, "ls: ERROR: Unknown option: -lD\n"), (bundled.Exit, bundled.Err));
            Assert.Equal("sub/notes.txt\nreadme.txt\n", TestUtil.RunTool(ls, "sub\nreadme.txt\tx\n", "-7", "-n").Out);
            return 0;
        });
    }

    // ---- brexcheck ----

    [Fact]
    public void BrexcheckFilenamesAndVerbose()
    {
        string work = CopyCase("brexcheck", "04-filenames");
        var t = new BrexcheckTool();
        TestUtil.InDirectory(work, () =>
        {
            Assert.Equal("bad.xml\n", TestUtil.RunTool(t, null, "-b", "brex.xml", "-f", "bad.xml", "good.xml").Out);
            Assert.Equal("good.xml\n", TestUtil.RunTool(t, null, "-b", "brex.xml", "-F", "bad.xml", "good.xml").Out);
            var v = TestUtil.RunTool(t, null, "-b", "brex.xml", "-v", "good.xml", "bad.xml");
            Assert.Equal(1, v.Exit);
            Assert.StartsWith("brexcheck: SUCCESS: good.xml validated successfully against BREX brex.xml.\n"
                + "brexcheck: ERROR: bad.xml: BREX brex.xml\n", v.Err);
            Assert.EndsWith("brexcheck: FAILED: bad.xml failed to validate against BREX brex.xml.\n", v.Err);
            var stdin = TestUtil.RunTool(t, File.ReadAllText("bad.xml"), "-b", "brex.xml", "-x");
            Assert.Contains("<document path=\"-\">", stdin.Out);
            Assert.Equal((4, ""), (TestUtil.RunTool(t, null, "-q", "-X", "2.0").Exit, TestUtil.RunTool(t, null, "-q", "-X", "2.0").Err));
            Assert.Equal("brexcheck: ERROR: -b requires an argument\n", TestUtil.RunTool(t, null, "--brex").Err);
            return 0;
        });
    }

    // ---- validate ----

    [Fact]
    public void ValidateSummaryAndList()
    {
        string work = CopyCase("validate", "06-summary");
        var t = new ValidateTool();
        TestUtil.InDirectory(work, () =>
        {
            var r = TestUtil.RunTool(t, null, "-T", "-q", "--allow-unavailable-schema", "ok.xml", "noschema.xml", "junk.xml");
            Assert.Equal(1, r.Exit);
            Assert.EndsWith("Percentage passed: 33%\nPercentage failed: 67%\n", r.Err);
            // An unavailable schema is not a pass (REVIEW-samples B3), also in the statistics.
            var strict = TestUtil.RunTool(t, null, "-T", "-q", "ok.xml", "noschema.xml", "junk.xml");
            Assert.EndsWith("Percentage passed: 0%\nPercentage failed: 100%\n", strict.Err);
            Assert.Equal("Total documents checked: 0\n", TestUtil.RunTool(t, null, "-T", "-e", "junk.xml").Err);
            var l = TestUtil.RunTool(t, "ok.xml\n\n", "-l", "-F", "-q", "--allow-unavailable-schema");
            Assert.Equal("ok.xml\n", l.Out);
            Assert.Equal("", TestUtil.RunTool(t, "ok.xml\n\n", "-l", "-F", "-q").Out);
            return 0;
        });
    }

    // ---- repcheck ----

    [Fact]
    public void RepcheckListsAndChecks()
    {
        string work = CopyCase("repcheck", "05-xml-report");
        var t = new RepcheckTool();
        TestUtil.InDirectory(work, () =>
        {
            var list = TestUtil.RunTool(t, null, "-A", "-L", "obj.xml");
            Assert.Contains("obj.xml:5:Part 12345/ABC\n", list.Out);
            Assert.Equal(0, list.Exit);
            var check = TestUtil.RunTool(t, null, "-R", "*", "-t", "warn", "obj.xml");
            Assert.Equal(1, check.Exit);
            Assert.Equal("s1kd-repcheck: ERROR: obj.xml (9): Warning W2 not found.\n", check.Err);
            Assert.Equal(0, TestUtil.RunTool(t, null, "-bogus").Exit);
            Assert.Contains("<xsl:stylesheet", TestUtil.RunTool(t, null, "-D").Out);
            Assert.Contains("identNumber", TestUtil.RunTool(t, null, "-A", "-D").Out);
            return 0;
        });
    }

    [Fact]
    public void RepcheckDumpedStylesheetWorksAsCustomXsl()
    {
        string work = CopyCase("repcheck", "05-xml-report");
        var t = new RepcheckTool();
        TestUtil.InDirectory(work, () =>
        {
            File.WriteAllText("own.xsl", TestUtil.RunTool(t, null, "-A", "-D").Out);
            var builtin = TestUtil.RunTool(t, null, "-A", "-L", "obj.xml").Out;
            var custom = TestUtil.RunTool(t, null, "-A", "-L", "-X", "own.xsl", "obj.xml").Out;
            Assert.Equal(Regex.Replace(builtin, ":\\d+:", ":0:"), custom);
            return 0;
        });
    }

    // ---- upissue ----

    [Fact]
    public void UpissueBundlesAndErrors()
    {
        string work = CopyCase("upissue", "07-files-rename");
        var t = new UpissueTool();
        TestUtil.InDirectory(work, () =>
        {
            const string dm = "DMC-EX-A-00-00-00-00A-040A-D_001-01_EN-CA.XML";
            Assert.Equal("DMC-EX-A-00-00-00-00A-040A-D_001-02_EN-CA.XML\n", TestUtil.RunTool(t, null, "-5ds", dm).Out);
            Assert.Equal("DMC-EX-A-00-00-00-00A-040A-D_002-00_EN-CA.XML\n", TestUtil.RunTool(t, null, "--print", "--dry-run", "--official", dm).Out);
            Assert.False(File.Exists("DMC-EX-A-00-00-00-00A-040A-D_001-02_EN-CA.XML"));
            Assert.Equal((2, "upissue: ERROR: Unknown option: -x\n"), Pair(TestUtil.RunTool(t, null, "-5x", dm)));
            Assert.Equal((2, "upissue: ERROR: --reason requires an argument\n"), Pair(TestUtil.RunTool(t, null, "--reason")));
            Assert.Equal((1, "upissue: ERROR: Could not read file missing_001-00.XML.\n"), Pair(TestUtil.RunTool(t, null, "missing_001-00.XML")));
            Assert.Equal(0, TestUtil.RunTool(t, null, "--huge", "--xml-catalog", "c.xml", "-d", dm).Exit);

            var r = TestUtil.RunTool(t, null, "-s", "-cReason", dm);
            Assert.Equal(0, r.Exit);
            Assert.Contains("<reasonForUpdate><simplePara>Reason</simplePara></reasonForUpdate>", File.ReadAllText("DMC-EX-A-00-00-00-00A-040A-D_001-02_EN-CA.XML"));
            Assert.Equal((2, "upissue: ERROR: DMC-EX-A-00-00-00-00A-040A-D_001-02_EN-CA.XML already exists. Use -f to overwrite.\n"),
                Pair(TestUtil.RunTool(t, null, "-s", dm)));
            Assert.Equal((2, ""), Pair(TestUtil.RunTool(t, null, "-q", "-s", dm)));
            return 0;
        });
    }

    [Fact]
    public void UpissueIcnAndModify()
    {
        string work = CopyCase("upissue", "08-icn-nonxml");
        var t = new UpissueTool();
        TestUtil.InDirectory(work, () =>
        {
            const string icn = "ICN-EX-A-000000-A-12345-00001-A-001-01.PNG";
            Assert.Equal((5, "upissue: ERROR: ICNs cannot have inwork issues.\n"), Pair(TestUtil.RunTool(t, null, icn)));
            Assert.Equal("ICN-EX-A-000000-A-12345-00001-A-002-01.PNG\n", TestUtil.RunTool(t, null, "-i", "-5", icn).Out);
            Assert.Equal(File.ReadAllBytes(icn), File.ReadAllBytes("ICN-EX-A-000000-A-12345-00001-A-002-01.PNG"));
            Assert.Equal(3, TestUtil.RunTool(t, null, "a_1.txt").Exit);
            return 0;
        });

        work = CopyCase("upissue", "06-modify");
        TestUtil.InDirectory(work, () =>
        {
            const string dm = "DMC-EX-A-00-00-00-00A-040A-D_001-01_EN-CA.XML";
            string before = File.ReadAllText(dm);
            var r = TestUtil.RunTool(t, null, "-m", "-z", "changed", dm);
            Assert.Contains("issueType=\"changed\"", r.Out);
            Assert.EndsWith("\n", r.Out);
            Assert.Equal(before, File.ReadAllText(dm));
            return 0;
        });
    }

    private static (int, string) Pair(TestUtil.Result r) => (r.Exit, r.Err);
}
