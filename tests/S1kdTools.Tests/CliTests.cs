// SPDX-License-Identifier: MIT

using S1kdTools.Tools;

namespace S1kdTools.Tests;

public class CliHostTests
{
    private static string ExpectedHelp => File.ReadAllText(TestUtil.Sample("specs", "examples", "cli", "2-help", "expected.stdout"));

    [Theory]
    [InlineData]
    [InlineData("help")]
    [InlineData("-h")]
    [InlineData("--help")]
    [InlineData("help", "ls")]
    public void HelpIsPrinted(params string[] args)
    {
        var r = TestUtil.Dispatch("s1kd", args);
        Assert.Equal(0, r.Exit);
        Assert.Equal(ExpectedHelp, r.Out);
        Assert.Equal("", r.Err);
    }

    [Fact]
    public void HostVersion()
    {
        var r = TestUtil.Dispatch("s1kd", "--version", "x");
        Assert.Equal((0, "s1kd-tools (C# port) 0.1.0.0\n"), (r.Exit, r.Out));
    }

    [Theory]
    [InlineData("frobnicate")]
    [InlineData("-v")]
    [InlineData("")]
    [InlineData("LS")]
    [InlineData("-q")]
    public void UnknownTool(string command)
    {
        var r = TestUtil.Dispatch("s1kd", command, "ls");
        Assert.Equal(127, r.Exit);
        Assert.Equal("", r.Out);
        Assert.Equal($"s1kd: unknown tool '{command}'\nRun 's1kd help' for the list of available tools.\n", r.Err);
    }

    [Fact]
    public void PrefixedSubcommand()
    {
        Assert.Equal("s1kd-ls (s1kd-tools) 1.16.0\n", TestUtil.Dispatch("s1kd", "s1kd-ls", "--version").Out);
        Assert.Equal("s1kd-metadata (s1kd-tools) 4.8.0\n", TestUtil.Dispatch("s1kd", "metadata", "--version").Out);
    }

    [Fact]
    public void MultiCallDispatch()
    {
        Assert.Equal("s1kd-metadata (s1kd-tools) 4.8.0\n", TestUtil.Dispatch("s1kd-metadata", "--version").Out);
        // An unknown multi-call name falls through to the host.
        Assert.Equal("s1kd-metadata (s1kd-tools) 4.8.0\n", TestUtil.Dispatch("s1kd-nothing", "metadata", "--version").Out);
        Assert.Equal(ExpectedHelp, TestUtil.Dispatch("s1kd-original").Out);
    }

    [Fact]
    public void EveryToolHasItsVersionLine()
    {
        Assert.Equal(35, ToolRegistry.All.Count);
        var names = ToolRegistry.All.Select(t => t.Name).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal), names);
        foreach (var tool in ToolRegistry.All)
        {
            var r = TestUtil.Dispatch("s1kd", tool.Name, "--version");
            Assert.Equal(0, r.Exit);
            Assert.Equal(tool.VersionLine + "\n", r.Out);
        }
        Assert.Equal("ref (3.8.1)", ToolRegistry.Find("ref")!.VersionLine);
        Assert.Equal("aspp (s1kd-tools) 5.1.0", ToolRegistry.Find("s1kd-aspp")!.VersionLine);
    }

    [Fact]
    public void Prefixes()
    {
        Assert.Equal("ls", ToolRegistry.Find("ls")!.Prefix);
        Assert.Equal("s1kd-metadata", ToolRegistry.Find("metadata")!.Prefix);
        Assert.Equal("upissue", ToolRegistry.Find("upissue")!.Prefix);
        Assert.Equal("s1kd-repcheck", ToolRegistry.Find("repcheck")!.Prefix);
    }

    [Fact]
    public void EveryListedToolIsImplemented()
    {
        string[] expected =
        [
            "acronyms", "addicn", "appcheck", "aspp", "brexcheck", "defaults", "dmrl", "flatten",
            "fmgen", "icncatalog", "index", "instance", "ls", "metadata", "mvref", "neutralize",
            "newcom", "newddn", "newdm", "newdml", "newimf", "newpm", "newsmc", "newupf",
            "pdfdiff", "pdfdump", "ref", "refs", "render", "repcheck", "sns", "syncrefs", "uom",
            "upissue", "validate",
        ];
        Assert.Equal(expected, ToolRegistry.All.Select(t => t.Name));
        foreach (var tool in ToolRegistry.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Description), tool.Name);
            Assert.Same(tool, ToolRegistry.Find("s1kd-" + tool.Name));
        }
    }

    [Fact]
    public void ListFiles()
    {
        var paths = CliCommon.ReadList(new StringReader("a.XML\tx\r\nb.XML\r\n\n\tonly-tab\nc.XML"));
        Assert.Equal(["a.XML", "b.XML", "c.XML"], paths);
    }
}
