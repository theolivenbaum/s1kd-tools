// SPDX-License-Identifier: MIT

using System.Text;
using S1kdTools.Tools;

namespace S1kdTools.Tests;

internal static class TestUtil
{
    /// <summary>The workspace root (the directory holding S1kdTools.slnx).</summary>
    public static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "S1kdTools.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Workspace root not found.");
    }

    public static string Sample(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>A fresh scratch directory.</summary>
    public static string TempDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "s1kd-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>The machine's disk, as the tests' paths are.</summary>
    public static S1kdTools.IO.IS1kdFileSystem Disk => S1kdTools.IO.PhysicalFileSystem.Default;

    public sealed record Result(int Exit, string Out, string Err);

    /// <summary>Runs a tool in-process with the given stdin text.</summary>
    public static Result RunTool(Tool tool, string? stdin, params string[] args)
    {
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        var io = new ToolIO(o, e, ToolIO.StdinFrom(stdin ?? ""), options: Program.OptionsFromEnvironment());
        int exit = tool.Run(args, io);
        return new Result(exit, o.ToString(), e.ToString());
    }

    /// <summary>Runs a tool in-process with the given options.</summary>
    public static Result RunToolWith(Tool tool, S1kdToolsOptions options, string? stdin, params string[] args)
    {
        var r = tool.Run(args, options, stdin);
        return new Result(r.ExitCode, r.Stdout, r.Stderr);
    }

    /// <summary>The CLI's options without any schema: for tests of appcheck's applicability logic on objects that are not schema-valid.</summary>
    public static S1kdToolsOptions NoSchemas => Program.OptionsFromEnvironment() with { Schemas = S1kdTools.Schemas.SchemaProviders.None };

    /// <summary>Runs the host's dispatch in-process.</summary>
    public static Result Dispatch(string invokedName, params string[] args)
    {
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        int exit = Program.Dispatch(invokedName, args, new ToolIO(o, e, ToolIO.StdinFrom(""), options: Program.OptionsFromEnvironment()));
        return new Result(exit, o.ToString(), e.ToString());
    }

    /// <summary>Runs <paramref name="action"/> with the current directory set to <paramref name="dir"/>.</summary>
    public static T InDirectory<T>(string dir, Func<T> action)
    {
        lock (CwdLock)
        {
            string saved = Directory.GetCurrentDirectory();
            Directory.SetCurrentDirectory(dir);
            try { return action(); }
            finally { Directory.SetCurrentDirectory(saved); }
        }
    }

    public static readonly object CwdLock = new();

    private static readonly HashSet<string> PendingDeviations = LoadPendingDeviations();

    private static HashSet<string> LoadPendingDeviations()
    {
        string file = Sample("tests", "S1kdTools.Tests", "deliberate-deviations.txt");
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (!File.Exists(file)) return set;
        foreach (var line in File.ReadAllLines(file))
        {
            string t = line.Trim();
            if (t.Length > 0 && !t.StartsWith('#')) set.Add(t.Split(' ', 2)[0]);
        }
        return set;
    }

    /// <summary>
    /// Whether an example case (<c>specs/examples/&lt;tool&gt;/&lt;case&gt;</c>) differs from the oracle on purpose
    /// (PROGRESS.md "Deliberate deviations"): its case directory has a <c>DEVIATION</c> file, or, until the
    /// dirty room marks it, it is listed in <c>tests/S1kdTools.Tests/deliberate-deviations.txt</c>. The in-process
    /// replay tests skip such cases; targeted tests cover the new behaviour.
    /// </summary>
    public static bool IsDeliberateDeviation(string tool, string name) =>
        File.Exists(Sample("specs", "examples", tool, name, "DEVIATION")) || PendingDeviations.Contains(tool + "/" + name);

    /// <summary>
    /// Stderr with the lines this build adds on purpose removed (review F18: the warning about an
    /// object written without a responsible partner company), so replayed transcripts keep their
    /// coverage. tools/run-examples.py applies the same rule.
    /// </summary>
    public static string WithoutDeliberateWarnings(string stderr) =>
        System.Text.RegularExpressions.Regex.Replace(stderr,
            @"^[^\n]*: WARNING: [^\n]*: no responsible partner company given \(-R/-r or \.defaults\); S1000D requires its name or CAGE code\.\n",
            "", System.Text.RegularExpressions.RegexOptions.Multiline);

    public static string Utf8(byte[] bytes) => new UTF8Encoding(false).GetString(bytes);

    /// <summary>appcheck's real line numbers (REVIEW-samples B13) replaced by the oracle's 0.</summary>
    public static string ZeroAppcheckLines(string text) =>
        System.Text.RegularExpressions.Regex.Replace(
            System.Text.RegularExpressions.Regex.Replace(text, @"\bline \d+", "line 0"),
            @"\b(line|parentLine|duplicateOfLine)=""\d+""", "$1=\"0\"");
}
