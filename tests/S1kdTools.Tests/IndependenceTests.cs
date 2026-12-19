// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;

namespace S1kdTools.Tests;

/// <summary>
/// The library takes nothing from its surroundings: no environment variable, no current directory,
/// no clock, console or disk of its own. Only the physical file-system implementation touches
/// <c>System.IO.File</c>/<c>Directory</c>; everything else goes through <c>IS1kdFileSystem</c> and
/// <c>S1kdToolsOptions</c>. A scan of the sources (comments excluded) holds the line.
/// </summary>
public class IndependenceTests
{
    private static readonly (string What, Regex Pattern)[] Forbidden =
    [
        ("an environment read", new(@"\bEnvironment\.(GetEnvironmentVariable|CurrentDirectory|GetFolderPath|ExpandEnvironmentVariables|GetEnvironmentVariables)")),
        ("System.IO.File", new(@"(?<![\w.])(System\.IO\.)?File\.[A-Z]")),
        ("System.IO.Directory", new(@"(?<![\w.])(System\.IO\.)?Directory\.[A-Z]")),
        ("FileInfo/DirectoryInfo/DriveInfo", new(@"\b(FileInfo|DirectoryInfo|DriveInfo)\b")),
        ("FileStream", new(@"\bnew\s+FileStream\b")),
        ("a temporary-directory read", new(@"Path\.(GetTempPath|GetTempFileName)")),
        ("Path.GetFullPath (the current directory)", new(@"Path\.GetFullPath\(")),
        ("the system clock", new(@"\bDate(Time|TimeOffset)\.(Now|Today|UtcNow)\b")),
        ("XmlUrlResolver (reads files and the network)", new(@"\bXmlUrlResolver\b")),
        ("the console", new(@"\bConsole\.")),
        ("a path-loading XML API", new(@"XmlReader\.Create\(\s*(path|file|full|fileName)\b|\.Load\(\s*(path|file|full|fileName)\s*[,)]")),
    ];

    /// <summary>The one file allowed to use the disk directly.</summary>
    private static readonly string[] Exempt = [Path.Combine("IO", "PhysicalFileSystem.cs")];

    [Fact]
    public void CoreUsesNoAmbientStateOrDiskOutsideThePhysicalFileSystem()
    {
        string core = TestUtil.Sample("src", "S1kdTools.Core");
        var findings = new List<string>();
        foreach (var file in Directory.GetFiles(core, "*.cs", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(core, file);
            if (rel.StartsWith("bin", StringComparison.Ordinal) || rel.StartsWith("obj", StringComparison.Ordinal)) continue;
            if (Exempt.Contains(rel)) continue;
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string code = Code(lines[i]);
                foreach (var (what, pattern) in Forbidden)
                    if (pattern.IsMatch(code)) findings.Add($"{rel}:{i + 1}: {what}: {lines[i].Trim()}");
            }
        }
        Assert.True(findings.Count == 0, "Core reads its surroundings directly:\n" + string.Join("\n", findings));
    }

    [Fact]
    public void TheScanWouldNotice()
    {
        // The patterns catch what they are meant to (so an empty result above means something).
        Assert.Contains(Forbidden, f => f.Pattern.IsMatch("var x = File.ReadAllText(p);"));
        Assert.Contains(Forbidden, f => f.Pattern.IsMatch("Environment.GetEnvironmentVariable(\"LANG\")"));
        Assert.Contains(Forbidden, f => f.Pattern.IsMatch("System.IO.Directory.Exists(d)"));
        Assert.Contains(Forbidden, f => f.Pattern.IsMatch("var now = DateTime.Now;"));
        Assert.DoesNotContain(Forbidden, f => f.Pattern.IsMatch(Code("fs.FileExists(p); // File.Exists in a comment")));
        Assert.DoesNotContain(Forbidden, f => f.Pattern.IsMatch("Fs.ReadAllText(path)"));
    }

    /// <summary>A line without its <c>//</c> comment (and doc comments).</summary>
    private static string Code(string line)
    {
        string t = line.TrimStart();
        if (t.StartsWith("//", StringComparison.Ordinal) || t.StartsWith("*", StringComparison.Ordinal)) return "";
        int cut = line.IndexOf("//", StringComparison.Ordinal);
        // a // inside a string literal (a URL) is not a comment
        while (cut >= 0 && line[..cut].Count(c => c == '"') % 2 == 1) cut = line.IndexOf("//", cut + 2, StringComparison.Ordinal);
        return cut >= 0 ? line[..cut] : line;
    }
}
