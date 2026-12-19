// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-render</c>: CSDB objects (through a presentation stylesheet) or XSL-FO to PDF, text, Markdown or HTML.</summary>
public sealed class RenderTool : Tool
{
    public override string Name => "render";
    public override string Description => "Render CSDB objects to PDF, text, Markdown or HTML (via FOP.Sharp).";
    public override string VersionLine => "s1kd-render (s1kd-tools) 1.0.0";

    private const int ExitError = 1;
    private const int ExitBadArgs = 2;

    public const string HelpText =
        "Usage: s1kd-render (-s <stylesheet> | -F) [-t <format>] [-o <file>] [options] [<object>...]\n" +
        "\n" +
        "Render S1000D CSDB objects to a presentation format using FOP.Sharp.\n" +
        "A presentation stylesheet (-s) transforms each object into XSL-FO, which is\n" +
        "then rendered. Use -F when the input is already XSL-FO.\n" +
        "\n" +
        "With several inputs and an explicit -o, the objects are merged into a single\n" +
        "rendered document (e.g. one combined PDF). Without -o, each input renders to\n" +
        "its own file (named after the input); a lone stdin object renders to stdout.\n" +
        "\n" +
        "Options:\n" +
        "  -s, --stylesheet <xsl>  XSLT stylesheet that produces XSL-FO from the object.\n" +
        "  -F, --fo                Input is already XSL-FO; skip the transform.\n" +
        "  -t, --format <fmt>      Output format: pdf (default), text, md or html.\n" +
        "  -o, --out <file>        Output file. With multiple inputs they are merged\n" +
        "                          into this one file. Default: derived from each input\n" +
        "                          name, or stdout when reading stdin.\n" +
        "  -p, --param <n=v>       Pass a parameter to the stylesheet (repeatable).\n" +
        "  -d, --fontdir <dir>     Register TTF/OTF fonts from <dir> (repeatable, PDF).\n" +
        "  -n, --native            Use the native (PdfSharp-free) PDF renderer.\n" +
        "  -q, --quiet             Quiet mode.\n" +
        "  -v, --verbose           Verbose output.\n" +
        "  -h, -?, --help          Show usage message.\n" +
        "      --version           Show version information.\n" +
        "\n" +
        "If -t is omitted, the format is inferred from the output extension, else PDF.\n";

    private enum Verbosity { Quiet, Normal, Verbose }

    private sealed class State
    {
        public Verbosity Verbosity = Verbosity.Normal;
        public required ToolIO IO;
        public required string Prefix;

        public void Error(string text)
        {
            if (Verbosity != Verbosity.Quiet) IO.Err.WriteLine($"{Prefix}: ERROR: {text}");
        }

        public void Info(string text)
        {
            if (Verbosity == Verbosity.Verbose) IO.Err.WriteLine($"{Prefix}: INFO: {text}");
        }
    }

    /// <summary>Parses a <c>-t</c> value; null when it is not a format.</summary>
    public static RenderFormat? ParseFormat(string value) => value.ToLowerInvariant() switch
    {
        "pdf" => RenderFormat.Pdf,
        "txt" or "text" => RenderFormat.Text,
        "md" or "markdown" => RenderFormat.Markdown,
        "html" or "htm" => RenderFormat.Html,
        _ => null,
    };

    /// <summary>The format an output path's extension implies (PDF when none matches).</summary>
    public static RenderFormat FormatFromExtension(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".txt" or ".text" => RenderFormat.Text,
        ".md" or ".markdown" => RenderFormat.Markdown,
        ".html" or ".htm" => RenderFormat.Html,
        _ => RenderFormat.Pdf,
    };

    /// <summary>The extension a format's derived output file gets.</summary>
    public static string ExtensionOf(RenderFormat format) => format switch
    {
        RenderFormat.Text => ".txt",
        RenderFormat.Markdown => ".md",
        RenderFormat.Html => ".html",
        _ => ".pdf",
    };

    /// <summary>The derived output path for an input: same directory, last extension replaced.</summary>
    public static string DerivedTarget(string input, RenderFormat format)
    {
        string dir = Path.GetDirectoryName(input) ?? "";
        string stem = Path.GetFileNameWithoutExtension(input);
        return Path.Combine(dir, stem + ExtensionOf(format));
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var st = new State { IO = io, Prefix = Prefix };
        string? stylesheet = null;
        bool fo = false;
        RenderFormat? format = null;
        string? output = null;
        var parameters = new List<KeyValuePair<string, string>>();
        var fontDirs = new List<string>();
        bool native = false;
        var inputs = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];

            string? Value()
            {
                if (i + 1 < args.Count) return args[++i];
                st.Error($"{arg} requires an argument.");
                return null;
            }

            switch (arg)
            {
                case "-s" or "--stylesheet":
                    if (Value() is not { } s) return ExitBadArgs;
                    stylesheet = s;
                    continue;
                case "-F" or "--fo":
                    fo = true;
                    continue;
                case "-t" or "--format":
                    {
                        if (Value() is not { } t) return ExitBadArgs;
                        var f = ParseFormat(t);
                        if (f is null)
                        {
                            st.Error($"Unknown format: {t}");
                            return ExitBadArgs;
                        }
                        format = f;
                        continue;
                    }
                case "-o" or "--out":
                    if (Value() is not { } o) return ExitBadArgs;
                    output = o;
                    continue;
                case "-p" or "--param":
                    {
                        if (Value() is not { } p) return ExitBadArgs;
                        int eq = p.IndexOf('=');
                        if (eq <= 0)
                        {
                            st.Error($"Invalid parameter (expected name=value): {p}");
                            return ExitBadArgs;
                        }
                        string name = p[..eq];
                        parameters.RemoveAll(kv => kv.Key == name);
                        parameters.Add(new(name, p[(eq + 1)..]));
                        continue;
                    }
                case "-d" or "--fontdir":
                    if (Value() is not { } d) return ExitBadArgs;
                    fontDirs.Add(d);
                    continue;
                case "-n" or "--native":
                    native = true;
                    continue;
                case "-q" or "--quiet":
                    st.Verbosity = Verbosity.Quiet;
                    continue;
                case "-v" or "--verbose":
                    st.Verbosity = Verbosity.Verbose;
                    continue;
                case "-h" or "-?" or "--help":
                    io.Out.Write(HelpText);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                case "-":
                    inputs.Add(arg);
                    continue;
            }

            if (arg.Length > 2 && arg[0] == '-' && arg[1] != '-')
            {
                for (int c = 1; c < arg.Length; c++)
                {
                    switch (arg[c])
                    {
                        case 'F': fo = true; break;
                        case 'n': native = true; break;
                        case 'q': st.Verbosity = Verbosity.Quiet; break;
                        case 'v': st.Verbosity = Verbosity.Verbose; break;
                        case 'h' or '?':
                            io.Out.Write(HelpText);
                            return 0;
                        default:
                            st.Error($"Unknown option: {arg}");
                            return ExitBadArgs;
                    }
                }
                continue;
            }

            if (arg.Length > 1 && arg[0] == '-')
            {
                st.Error($"Unknown option: {arg}");
                return ExitBadArgs;
            }

            inputs.Add(arg);
        }

        if (!fo && stylesheet is null)
        {
            st.Error("A presentation stylesheet is required (-s), or pass -F for XSL-FO input.");
            return ExitBadArgs;
        }

        XslCompiledTransform? xslt = null;
        if (!fo)
        {
            try
            {
                xslt = LoadStylesheet(stylesheet!);
            }
            catch (Exception e) when (IsProcessingError(e))
            {
                st.Error($"Could not load stylesheet {stylesheet}: {e.Message}");
                return ExitError;
            }
        }

        if (inputs.Count == 0) inputs.Add("-");

        var xsltArgs = new XsltArgumentList();
        foreach (var kv in parameters) xsltArgs.AddParam(kv.Key, "", kv.Value);

        if (output is not null)
        {
            var fmt = format ?? FormatFromExtension(output);
            var docs = new List<XmlDocument>();
            foreach (var input in inputs)
            {
                var doc = ProduceFo(input, xslt, xsltArgs, io, st);
                if (doc is null) return ExitError;
                docs.Add(doc);
            }
            var merged = FoRenderer.MergeFo(docs);
            string source = inputs.Count == 1 ? Describe(inputs[0]) : $"{inputs.Count} objects";
            return RenderTarget(merged, output, fmt, fontDirs, native, source, io, st) ? 0 : ExitError;
        }

        int exit = 0;
        var fmt1 = format ?? RenderFormat.Pdf;
        foreach (var input in inputs)
        {
            var doc = ProduceFo(input, xslt, xsltArgs, io, st);
            if (doc is null)
            {
                exit = ExitError;
                continue;
            }
            string? target = input == "-" ? null : DerivedTarget(input, fmt1);
            if (!RenderTarget(doc, target, fmt1, fontDirs, native, Describe(input), io, st))
                exit = ExitError;
        }
        return exit;
    }

    private static string Describe(string input) => input == "-" ? "<stdin>" : input;

    private static bool IsProcessingError(Exception e) =>
        e is IOException or XmlException or XsltException or UnauthorizedAccessException or System.Security.SecurityException;

    private XslCompiledTransform LoadStylesheet(string path)
    {
        var resolver = new FileSystemXmlResolver(Fs);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = resolver };
        using var stream = Fs.OpenRead(path);
        using var reader = XmlReader.Create(stream, settings, Fs.UriOf(path).AbsoluteUri);
        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.TrustedXslt, resolver);
        return xslt;
    }

    private static XmlDocument? ProduceFo(string input, XslCompiledTransform? xslt, XsltArgumentList xsltArgs, ToolIO io, State st)
    {
        try
        {
            var doc = CliCommon.LoadXml(input, io);
            if (xslt is null) return doc;

            var ms = new MemoryStream();
            using (var writer = XmlWriter.Create(ms))
                xslt.Transform(doc, xsltArgs, writer);
            ms.Position = 0;
            var result = new XmlDocument { PreserveWhitespace = true };
            result.Load(ms);
            return result;
        }
        catch (Exception e) when (IsProcessingError(e))
        {
            st.Error($"Could not process {Describe(input)}: {e.Message}");
            return null;
        }
    }

    private static bool RenderTarget(XmlDocument fo, string? target, RenderFormat format, IReadOnlyList<string> fontDirs,
        bool native, string source, ToolIO io, State st)
    {
        string where = target ?? "stdout";
        try
        {
            // The process's stdout is flushed, not disposed: the host still writes to it afterwards.
            var destination = target is null ? io.OpenStdout() : io.FileSystem.Create(target);
            try
            {
                using var input = FoRenderer.SerializeFo(fo);
                FoRenderer.Render(input, destination, format, fontDirs, native, options: io.Options);
                destination.Flush();
            }
            finally
            {
                if (target is not null) destination.Dispose();
            }
        }
        catch (Exception e)
        {
            st.Error($"Failed to render to {where}: {e.Message}");
            return false;
        }
        st.Info($"Rendered {source} to {where} ({format}).");
        return true;
    }
}
