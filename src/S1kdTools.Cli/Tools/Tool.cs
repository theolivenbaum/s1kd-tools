// SPDX-License-Identifier: MIT

using System.Text;

namespace S1kdTools.Tools;

/// <summary>Where a tool reads and writes: the process's streams, or captured ones in tests.</summary>
public sealed class ToolIO
{
    public ToolIO(TextWriter stdout, TextWriter stderr, Func<Stream>? openStdin = null)
    {
        Out = stdout;
        Err = stderr;
        _openStdin = openStdin ?? Console.OpenStandardInput;
    }

    private readonly Func<Stream> _openStdin;

    public TextWriter Out { get; }
    public TextWriter Err { get; }

    /// <summary>Opens standard input as bytes.</summary>
    public Stream OpenStdin() => _openStdin();

    /// <summary>Standard input as UTF-8 text.</summary>
    public TextReader StdinText() => new StreamReader(OpenStdin(), new UTF8Encoding(false));

    /// <summary>A stdin over a string, for tests.</summary>
    public static Func<Stream> StdinFrom(string text) => () => new MemoryStream(new UTF8Encoding(false).GetBytes(text));
}

/// <summary>One s1kd tool: a name, a description, a version line and an entry point.</summary>
public abstract class Tool
{
    /// <summary>The name without the <c>s1kd-</c> prefix.</summary>
    public abstract string Name { get; }

    /// <summary>The one-line description shown by the top-level help.</summary>
    public abstract string Description { get; }

    /// <summary>The exact line printed by <c>--version</c>.</summary>
    public abstract string VersionLine { get; }

    /// <summary>The message prefix: <c>s1kd-name</c>, or the bare name for some tools.</summary>
    public virtual string Prefix => ToolRegistry.BarePrefixTools.Contains(Name) ? Name : "s1kd-" + Name;

    /// <summary>Runs the tool; returns its exit code.</summary>
    public abstract int Run(IReadOnlyList<string> args, ToolIO io);

    /// <summary>Runs the tool over the process's stdin.</summary>
    public int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr) => Run(args, new ToolIO(stdout, stderr));

    protected void Error(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: ERROR: {text}");
    protected void Warning(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: WARNING: {text}");
    protected void Info(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: INFO: {text}");
    protected void Success(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: SUCCESS: {text}");
}

/// <summary>A tool that is listed but not implemented in this build: only <c>--version</c> works.</summary>
internal sealed class PendingTool(string name, string description, string versionLine) : Tool
{
    /// <summary>The exit code of every run of a tool that is not implemented.</summary>
    public const int NotImplementedExit = 70;

    public override string Name { get; } = name;
    public override string Description { get; } = description;
    public override string VersionLine { get; } = versionLine;

    public override int Run(IReadOnlyList<string> args, ToolIO io)
    {
        if (args.Contains("--version"))
        {
            io.Out.WriteLine(VersionLine);
            return 0;
        }

        Error(io, $"s1kd-{Name} is not implemented in this build yet.");
        return NotImplementedExit;
    }
}
