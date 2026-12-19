// SPDX-License-Identifier: MIT

using System.Text;
using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>
/// Where a tool reads and writes: its standard streams (the process's, or captured ones in tests and
/// library hosts) and its <see cref="Options"/> — the file system every path argument and every
/// file the tool looks for (<c>.defaults</c>, <c>.dmtypes</c>, …) belong to, the schemas, the
/// language/country defaults and the clock. The tools read nothing else: no environment variable,
/// no process current directory, no console unless given.
/// </summary>
public sealed class ToolIO
{
    /// <param name="stdout">Standard output (text).</param>
    /// <param name="stderr">Standard error.</param>
    /// <param name="openStdin">Opens standard input; null: an empty input.</param>
    /// <param name="openStdout">Opens standard output as bytes, for binary output; null: bytes are decoded into <paramref name="stdout"/>.</param>
    /// <param name="options">The options; null: <see cref="S1kdToolsOptions.Default"/> (the machine's disk, relative paths against the process's current directory).</param>
    public ToolIO(TextWriter stdout, TextWriter stderr, Func<Stream>? openStdin = null, Func<Stream>? openStdout = null, S1kdToolsOptions? options = null)
    {
        Out = stdout;
        Err = stderr;
        _openStdin = openStdin ?? (() => new MemoryStream([], writable: false));
        _openStdout = openStdout;
        Options = options ?? S1kdToolsOptions.Default;
    }

    /// <summary>The options the tool works with.</summary>
    public S1kdToolsOptions Options { get; }

    /// <summary>The file system of <see cref="Options"/>.</summary>
    public IS1kdFileSystem FileSystem => Options.GetFileSystem();

    /// <summary>The same streams with other options (for a tool that runs another).</summary>
    public ToolIO With(TextWriter stdout, TextWriter stderr) => new(stdout, stderr, _openStdin, _openStdout, Options);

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

    /// <summary>
    /// Runs the tool; returns its exit code. Every run executes on a fresh instance of the tool, so options
    /// parsed into fields by one run never leak into the next, however the instance was obtained (the shared
    /// ones of <see cref="ToolRegistry"/>, one held by a library consumer, a tool run by another in-process).
    /// </summary>
    public int Run(IReadOnlyList<string> args, ToolIO io)
    {
        ArgumentNullException.ThrowIfNull(io);
        var tool = NewInstance();
        tool.RunOptions = io.Options;
        return tool.Execute(args, io);
    }

    /// <summary>
    /// Runs the tool in-process with <paramref name="options"/> (e.g. an <c>InMemoryFileSystem</c>) and
    /// captured streams: what a library host calls.
    /// </summary>
    public ToolResult Run(IReadOnlyList<string> args, S1kdToolsOptions options, string? stdin = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        var bytes = new MemoryStream();
        var io = new ToolIO(o, e, ToolIO.StdinFrom(stdin ?? ""), () => new NonClosingStream(bytes), options);
        int exit = Run(args, io);
        o.Flush();
        string text = o.ToString();
        if (bytes.Length > 0) text += new UTF8Encoding(false).GetString(bytes.ToArray());
        return new ToolResult(exit, text, e.ToString(), bytes.ToArray());
    }

    /// <summary>The options of the current run (set by <see cref="Run(IReadOnlyList{string}, ToolIO)"/>).</summary>
    protected S1kdToolsOptions RunOptions { get; set; } = S1kdToolsOptions.Default;

    /// <summary>The file system of the current run.</summary>
    protected IS1kdFileSystem Fs => RunOptions.GetFileSystem();

    /// <summary>The tool's work, on an instance used for this one run only.</summary>
    protected abstract int Execute(IReadOnlyList<string> args, ToolIO io);

    /// <summary>A new instance of this tool with no per-run state (every tool has a parameterless constructor).</summary>
    protected virtual Tool NewInstance() => (Tool)Activator.CreateInstance(GetType())!;

    /// <summary>Runs the tool over the process's stdin.</summary>
    public int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr) => Run(args, new ToolIO(stdout, stderr));

    protected void Error(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: ERROR: {text}");
    protected void Warning(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: WARNING: {text}");
    protected void Info(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: INFO: {text}");
    protected void Success(ToolIO io, string text) => io.Err.WriteLine($"{Prefix}: SUCCESS: {text}");
}

/// <summary>What an in-process run of a tool produced.</summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Stdout">Standard output as text (binary output decoded as UTF-8 and appended).</param>
/// <param name="Stderr">Standard error.</param>
/// <param name="StdoutBytes">The bytes written to binary standard output (a PDF, a PNG), if any.</param>
public sealed record ToolResult(int ExitCode, string Stdout, string Stderr, byte[] StdoutBytes);

/// <summary>A stream that ignores disposal of the stream it wraps.</summary>
internal sealed class NonClosingStream(Stream inner) : Stream
{
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => inner.Length;
    public override long Position { get => inner.Position; set => throw new NotSupportedException(); }
    public override void Flush() => inner.Flush();
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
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
