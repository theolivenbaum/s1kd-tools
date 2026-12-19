// SPDX-License-Identifier: MIT

using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>The metadata tool, in-process, against behaviour observed from the oracle (specs/examples/metadata).</summary>
public class MetadataToolTests
{
    private static readonly MetadataTool Tool = new();

    private static string Small => File.ReadAllText(TestUtil.Sample("specs", "examples", "metadata", "02-show-keys", "small.XML"));

    private static (string Dir, string File) Workspace()
    {
        string dir = TestUtil.TempDir();
        string file = Path.Combine(dir, "small.XML");
        File.WriteAllText(file, Small);
        return (dir, file);
    }

    [Fact]
    public void ShowKeys()
    {
        var (_, f) = Workspace();
        Assert.Equal("001\nExample\n", TestUtil.RunTool(Tool, null, "-n", "issueNumber", "-n", "techName", f).Out);
        Assert.Equal("001\tExample\t\n", TestUtil.RunTool(Tool, null, "-t", "-n", "issueNumber", "-n", "techName", f).Out);
        Assert.Equal("25/06/2026\n", TestUtil.RunTool(Tool, null, "-n", "issueDate", "-d", "%d/%m/%Y", f).Out);
    }

    [Fact]
    public void ReadsStdinWithoutOperands()
    {
        var r = TestUtil.RunTool(Tool, Small, "-n", "code");
        Assert.Equal("EX-A-00-00-00-00A-040A-D\n", r.Out);
        Assert.Equal("-\n\n", TestUtil.RunTool(Tool, Small, "-n", "path", "-n", "format", "-").Out);
    }

    [Fact]
    public void ShowAllFormats()
    {
        var (_, f) = Workspace();
        var r = TestUtil.RunTool(Tool, null, f);
        Assert.StartsWith("assyCode                       00\ncode                           EX-A-00-00-00-00A-040A-D\n", r.Out);
        Assert.StartsWith("assyCode\t00\n", TestUtil.RunTool(Tool, null, "-T", f).Out);
        Assert.EndsWith("\tExample\tExample\tdmodule\t\n", TestUtil.RunTool(Tool, null, "-t", f).Out);
    }

    [Fact]
    public void Errors()
    {
        var (_, f) = Workspace();
        var bogus = TestUtil.RunTool(Tool, null, "-n", "bogus", f);
        Assert.Equal((1, "\n\n", "s1kd-metadata: ERROR: Invalid metadata name: bogus\n"), (bogus.Exit, bogus.Out, bogus.Err));
        Assert.Equal(4, TestUtil.RunTool(Tool, null, "-n", "skillLevelCode", f).Exit);
        Assert.Equal(2, TestUtil.RunTool(Tool, null, "-n", "issueDate", "-v", "bad", f).Exit);
        var quiet = TestUtil.RunTool(Tool, null, "-q", "-n", "issueDate", "-v", "bad", f);
        Assert.Equal((2, ""), (quiet.Exit, quiet.Err));
        Assert.Equal(5, TestUtil.RunTool(Tool, null, "-n", "type", "-v", "x", f).Exit);
        Assert.Equal(1, TestUtil.RunTool(Tool, null, "-n", "bogus", "-v", "x", f).Exit);
        var missingArg = TestUtil.RunTool(Tool, null, "-n");
        Assert.Equal((2, "s1kd-metadata: ERROR: -n requires an argument\n"), (missingArg.Exit, missingArg.Err));
        Assert.Equal(0, TestUtil.RunTool(Tool, null, "--name=issueNumber", f).Exit);
        Assert.StartsWith("Usage: s1kd-metadata", TestUtil.RunTool(Tool, null, "-nissueNumber", f).Out);
        Assert.Equal(14, TestUtil.RunTool(Tool, null, f + ".missing", f + ".missing").Exit);
    }

    [Fact]
    public void Conditions()
    {
        var (_, f) = Workspace();
        Assert.Equal(8, TestUtil.RunTool(Tool, null, "-w", "issueType", "-v", "new", "-n", "code", f).Exit);
        Assert.Equal(0, TestUtil.RunTool(Tool, null, "-w", "issueType", "-n", "code", f).Exit);
        Assert.Equal(0, TestUtil.RunTool(Tool, null, "-w", "techName", "-m", "Ex.*", "-n", "code", f).Exit);
        Assert.Equal(8, TestUtil.RunTool(Tool, null, "-w", "techName", "-m", "xam", "-n", "code", f).Exit);
        Assert.Equal(16, TestUtil.RunTool(Tool, null, "-w", "issueType", "-v", "changed", f, f).Exit);
    }

    [Fact]
    public void EditToStdoutAndOverwrite()
    {
        var (_, f) = Workspace();
        var r = TestUtil.RunTool(Tool, null, "-n", "issueNumber", "-v", "002", "-n", "techName", f);
        Assert.StartsWith("Example<?xml version=\"1.0\" encoding=\"utf-8\"?>\n", r.Out);
        Assert.Contains("issueNumber=\"002\"", r.Out);
        Assert.EndsWith("</dmodule>\n\n", r.Out); // the source's own newline, then the one stdout adds

        Assert.Equal(0, TestUtil.RunTool(Tool, null, "-f", "-n", "issueNumber", "-v", "003", f).Exit);
        string written = File.ReadAllText(f);
        Assert.Contains("issueNumber=\"003\"", written);
        // The file keeps the source's trailing newline and gains none (unlike stdout).
        Assert.EndsWith("</dmodule>" + (Small.EndsWith('\n') ? "\n" : ""), written);
    }

    [Fact]
    public void FormatAndSetFile()
    {
        var (dir, f) = Workspace();
        var r = TestUtil.RunTool(Tool, null, "-F", "%code%_%issueNumber%-%inWork% 100%% \\t|\\x|%bogus%", f);
        Assert.Equal("EX-A-00-00-00-00A-040A-D_001-01 100% \t|\\x|\n", r.Out);
        Assert.Equal(0, r.Exit);

        string defs = Path.Combine(dir, "defs.txt");
        File.WriteAllText(defs, "issueNumber 004\ninWork  02\nbogus x\nnovalue\n");
        var set = TestUtil.RunTool(Tool, null, "-c", defs, f);
        Assert.Equal(0, set.Exit);
        Assert.Contains("issueNumber=\"004\" inWork=\"02\"", set.Out);
    }

    [Fact]
    public void Info()
    {
        var r = TestUtil.RunTool(Tool, null, "-H", "-T", "-n", "issueNumber", "-n", "code");
        Assert.Equal("code\tCSDB object code\nissueNumber\tIssue number (NNN)\n", r.Out);
        Assert.Equal(61, TestUtil.RunTool(Tool, null, "-H", "-E").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void Icn()
    {
        string dir = TestUtil.TempDir();
        string icn = Path.Combine(dir, "ICN-EX-A-000000-A-12345-00001-A-001-01.PNG");
        File.WriteAllText(icn, "");
        Assert.Equal("001\n\n\nPNG\n", TestUtil.RunTool(Tool, null, "-n", "issueNumber", "-n", "bogus", "-n", "format", icn).Out);
        Assert.Equal(5, TestUtil.RunTool(Tool, null, "-n", "techName", "-v", "x", icn).Exit);
    }
}
