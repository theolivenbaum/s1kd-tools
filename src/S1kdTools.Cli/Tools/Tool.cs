// SPDX-License-Identifier: MIT

using System.Text;

namespace S1kdTools.Tools;

/// <summary>Where a tool reads and writes: the process's streams, or captured ones in tests.</summary>
public sealed class ToolIO
{
    public ToolIO(TextWriter stdout, TextWriter stderr, Func<Stream>? openStdin = null, Func<Stream>? openStdout = null)
    {
        Out = stdout;
        Err = stderr;
        _openStdin = openStdin ?? Console.OpenStandardInput;
        _openStdout = openStdout;
    }

    private readonly Func<Stream> _openStdin;
    private readonly Func<Stream>? _openStdout;

    /// <summary>
    /// Standard output as bytes, for tools that write binary output. The text writer is flushed
    /// first; without a byte stream of its own, the bytes are decoded as UTF-8 into <see cref="Out"/>.
    /// The caller disposes the stream.
    /// </summary>
    public Stream OpenStdout()
    {
        Out.Flush();
        return _openStdout is not null ? _openStdout() : new TextWriterStream(Out);
    }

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

/// <summary>A write-only stream that decodes UTF-8 bytes into a text writer.</summary>
internal sealed class TextWriterStream(TextWriter writer) : Stream
{
    private readonly Decoder _decoder = new UTF8Encoding(false).GetDecoder();

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() => writer.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count)
    {
        var chars = new char[_decoder.GetCharCount(buffer, offset, count)];
        int n = _decoder.GetChars(buffer, offset, count, chars, 0);
        writer.Write(chars, 0, n);
    }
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
