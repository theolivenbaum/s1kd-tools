// SPDX-License-Identifier: MIT

using S1kdTools.Tools;

namespace S1kdTools.Tests;

/// <summary>The three option-parser classes of specs/cli.md §7.2.</summary>
public class OptionParserTests
{
    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('a', "--all").Flag('v').Arg('c', "--reason").Arg('o').Long("--version", false, "--version");

    private static string Show(IEnumerable<ParsedArg> parsed) => string.Join(" ", parsed.Select(p => p.Kind switch
    {
        ParsedKind.Option => p.Value is null ? p.Name : $"{p.Name}={p.Value}",
        ParsedKind.Operand => $"[{p.Name}]",
        ParsedKind.Unknown => $"?{p.Name}",
        _ => $"!{p.Name}({p.Spelling})",
    }));

    [Fact]
    public void LiteralMatchesWholeArguments()
    {
        Assert.Equal("-a -c=-v [x] -c=y", Show(Spec.ParseLiteral(["-a", "-c", "-v", "x", "--reason", "y"])));
        Assert.Equal("?-av ?-cx ?--reason=x ?-- [-]", Show(Spec.ParseLiteral(["-av", "-cx", "--reason=x", "--", "-"])));
        Assert.Equal("!-c(--reason)", Show(Spec.ParseLiteral(["--reason"])));
    }

    [Fact]
    public void GetoptBundlesAndAttachedArguments()
    {
        Assert.Equal("-a -v", Show(Spec.ParseGetopt(["-av"])));
        Assert.Equal("-a -c=Text", Show(Spec.ParseGetopt(["-acText"])));
        Assert.Equal("-a -c=next [f]", Show(Spec.ParseGetopt(["-ac", "next", "f"])));
        Assert.Equal("-a ?-x -v", Show(Spec.ParseGetopt(["-axv"])));
        Assert.Equal("?--bogus ?--reason=x ?--", Show(Spec.ParseGetopt(["--bogus", "--reason=x", "--"])));
        Assert.Equal("-c=r [-]", Show(Spec.ParseGetopt(["--reason", "r", "-"])));
        Assert.Equal("!-c(-c)", Show(Spec.ParseGetopt(["-c"])));
        Assert.Equal("!-c(--reason)", Show(Spec.ParseGetopt(["--reason"])));
    }

    [Fact]
    public void FlagClusterOnlyForArgumentlessFlags()
    {
        Assert.Equal("-a -v", Show(Spec.ParseFlagCluster(["-av"])));
        Assert.Equal("?-ac ?-az", Show(Spec.ParseFlagCluster(["-ac", "-az"])));
        Assert.Equal("-c=x [f]", Show(Spec.ParseFlagCluster(["-c", "x", "f"])));
        Assert.Equal("?-cx", Show(Spec.ParseFlagCluster(["-cx"])));
    }
}
