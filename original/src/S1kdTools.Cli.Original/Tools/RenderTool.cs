using System.Text;
using System.Xml;
using System.Xml.Xsl;
using Fop.Render.Pdf;
using Fop.Render.Text;

using S1kdTools;

namespace S1kdTools.Tools;

/// <summary>
/// <c>s1kd-render</c>: render S1000D CSDB objects to a presentation format using
/// the <a href="https://www.nuget.org/packages/FOP.Sharp">FOP.Sharp</a> engine
/// (the C# port of Apache FOP).
///
/// <para>
/// This tool has no direct counterpart in the upstream C s1kd-tools — the C
/// project leaves rendering to an external XSL-FO processor (Apache FOP, run as
/// a separate Java process). FOP.Sharp brings that processor in-process, so the
/// .NET port can produce the output targets FOP supports directly: <b>PDF</b>,
/// plain <b>text</b>, <b>Markdown</b> and <b>HTML</b>.
/// </para>
///
/// <para>
/// S1000D objects are not themselves XSL-FO, so a <i>presentation stylesheet</i>
/// (<c>-s</c>) transforms the data/publication module into XSL-FO first; the FO
/// is then laid out and rendered. When the input is already XSL-FO (e.g. the
/// output of an earlier transform), pass <c>-F</c> to skip the transform step.
/// </para>
/// </summary>
public sealed class RenderTool : ITool
{
    public string Name => "render";

    public string Description => "Render CSDB objects to PDF, text, Markdown or HTML (via FOP.Sharp).";

    // No upstream C tool to track; versioned independently within the suite.
    public string Version => "1.0.0";

    private const int ExitSuccess = 0;
    private const int ExitError = 1;
    private const int ExitBadArgs = 2;

    private const string ToolPrefix = "s1kd-render";
    private const string ErrPrefix = ToolPrefix + ": ERROR: ";
    private const string InfPrefix = ToolPrefix + ": INFO: ";

    private enum Verbosity { Quiet, Normal, Verbose }

    public int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr)
    {
        string? stylesheet = null;
        string? outfile = null;
        RenderFormat? format = null;
        bool foInput = false;
        bool native = false;
        var verbosity = Verbosity.Normal;
        var fontDirs = new List<string>();
        var xsltParams = new Dictionary<string, string>(StringComparer.Ordinal);
        var files = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            switch (a)
            {
                case "-h" or "-?" or "--help":
                    ShowHelp(stdout);
                    return ExitSuccess;
                case "--version":
                    stdout.WriteLine($"{ToolPrefix} (s1kd-tools) {Version}");
                    return ExitSuccess;
                case "-F" or "--fo":
                    foInput = true;
                    break;
                case "-n" or "--native":
                    native = true;
                    break;
                case "-q" or "--quiet":
                    verbosity = Verbosity.Quiet;
                    break;
                case "-v" or "--verbose":
                    verbosity = Verbosity.Verbose;
                    break;
                case "-s" or "--stylesheet":
                    if (!Next(args, ref i, out stylesheet))
                    {
                        return MissingArg(a, verbosity, stderr);
                    }
                    break;
                case "-o" or "--out":
                    if (!Next(args, ref i, out outfile))
                    {
                        return MissingArg(a, verbosity, stderr);
                    }
                    break;
                case "-t" or "--format":
                    if (!Next(args, ref i, out string? fmt))
                    {
                        return MissingArg(a, verbosity, stderr);
                    }
                    if (!TryParseFormat(fmt!, out RenderFormat parsed))
                    {
                        if (verbosity >= Verbosity.Normal)
                        {
                            stderr.WriteLine($"{ErrPrefix}Unknown format: {fmt}");
                        }
                        return ExitBadArgs;
                    }
                    format = parsed;
                    break;
                case "-d" or "--fontdir":
                    if (!Next(args, ref i, out string? dir))
                    {
                        return MissingArg(a, verbosity, stderr);
                    }
                    fontDirs.Add(dir!);
                    break;
                case "-p" or "--param":
                    if (!Next(args, ref i, out string? param))
                    {
                        return MissingArg(a, verbosity, stderr);
                    }
                    int eq = param!.IndexOf('=');
                    if (eq < 1)
                    {
                        if (verbosity >= Verbosity.Normal)
                        {
                            stderr.WriteLine($"{ErrPrefix}Invalid parameter (expected name=value): {param}");
                        }
                        return ExitBadArgs;
                    }
                    xsltParams[param[..eq]] = param[(eq + 1)..];
                    break;
                default:
                    // Clustered short flags (boolean only), e.g. "-Fn", like getopt.
                    if (a.Length > 2 && a[0] == '-' && a[1] != '-')
                    {
                        bool consumed = true;
                        for (int c = 1; c < a.Length && consumed; c++)
                        {
                            switch (a[c])
                            {
                                case 'F': foInput = true; break;
                                case 'n': native = true; break;
                                case 'q': verbosity = Verbosity.Quiet; break;
                                case 'v': verbosity = Verbosity.Verbose; break;
                                case 'h' or '?': ShowHelp(stdout); return ExitSuccess;
                                default: consumed = false; break;
                            }
                        }
                        if (consumed)
                        {
                            break;
                        }
                    }

                    if (a.Length > 1 && a[0] == '-' && a != "-")
                    {
                        if (verbosity >= Verbosity.Normal)
                        {
                            stderr.WriteLine($"{ErrPrefix}Unknown option: {a}");
                        }
                        return ExitBadArgs;
                    }
                    files.Add(a);
                    break;
            }
        }

        if (!foInput && stylesheet == null)
        {
            if (verbosity >= Verbosity.Normal)
            {
                stderr.WriteLine($"{ErrPrefix}A presentation stylesheet is required (-s), or pass -F for XSL-FO input.");
            }
            return ExitBadArgs;
        }

        // No files: render a single object read from stdin.
        if (files.Count == 0)
        {
            files.Add("-");
        }

        XslCompiledTransform? style = null;
        if (!foInput)
        {
            try
            {
                style = LoadStylesheet(stylesheet!);
            }
            catch (Exception ex) when (ex is IOException or XmlException or XsltException or UnauthorizedAccessException)
            {
                if (verbosity >= Verbosity.Normal)
                {
                    stderr.WriteLine($"{ErrPrefix}Could not load stylesheet {stylesheet}: {ex.Message}");
                }
                return ExitError;
            }
        }

        // Output strategy:
        //  * an explicit -o collects ALL inputs into a single rendered document
        //    (their XSL-FO is merged, then rendered once — a single PDF, etc.);
        //  * with no -o, each input renders to its own file (auto-named from the
        //    input), and a lone stdin object renders to stdout.
        if (outfile != null)
        {
            RenderFormat fmt = format ?? FormatFromExtension(outfile);
            return RenderToTarget(files, style, xsltParams, outfile, fmt, fontDirs, native, verbosity, stderr)
                ? ExitSuccess
                : ExitError;
        }

        RenderFormat perFileFmt = format ?? RenderFormat.Pdf;
        int exit = ExitSuccess;
        foreach (string file in files)
        {
            string? target = file == "-" ? null : DeriveOutputPath(file, perFileFmt);
            if (!RenderToTarget(new[] { file }, style, xsltParams, target, perFileFmt, fontDirs, native, verbosity, stderr))
            {
                exit = ExitError;
            }
        }

        return exit;
    }

    /// <summary>
    /// Produce the XSL-FO for each input, merge it into a single FO document, and
    /// render that to <paramref name="target"/> (or stdout when <paramref name="target"/>
    /// is null). Returns false on any failure (already reported).
    /// </summary>
    private bool RenderToTarget(IReadOnlyList<string> files, XslCompiledTransform? style,
        IReadOnlyDictionary<string, string> xsltParams, string? target, RenderFormat fmt,
        IReadOnlyList<string> fontDirs, bool native, Verbosity verbosity, TextWriter stderr)
    {
        var foDocs = new List<XmlDocument>(files.Count);
        foreach (string file in files)
        {
            try
            {
                foDocs.Add(ProduceFo(file, style, xsltParams));
            }
            catch (Exception ex) when (ex is IOException or XmlException or XsltException or UnauthorizedAccessException)
            {
                if (verbosity >= Verbosity.Normal)
                {
                    stderr.WriteLine($"{ErrPrefix}Could not process {InputLabel(file)}: {ex.Message}");
                }
                return false;
            }
        }

        XmlDocument fo = FoRenderer.MergeFo(foDocs);

        try
        {
            using Stream output = target != null
                ? File.Create(target)
                : Console.OpenStandardOutput();
            using (Stream foStream = FoRenderer.SerializeFo(fo))
            {
                FoRenderer.Render(foStream, output, fmt, fontDirs, native);
            }
        }
        catch (Exception ex)
        {
            if (verbosity >= Verbosity.Normal)
            {
                stderr.WriteLine($"{ErrPrefix}Failed to render to {target ?? "stdout"}: {ex.Message}");
            }
            return false;
        }

        if (verbosity >= Verbosity.Verbose)
        {
            string sources = files.Count == 1 ? InputLabel(files[0]) : $"{files.Count} objects";
            stderr.WriteLine($"{InfPrefix}Rendered {sources} to {(target ?? "stdout")} ({fmt}).");
        }

        return true;
    }

    /// <summary>
    /// Produce the XSL-FO document for an input object: transform it through the
    /// presentation <paramref name="style"/> (passing <paramref name="xsltParams"/>),
    /// or, when <paramref name="style"/> is null, take the input verbatim as FO.
    /// </summary>
    private static XmlDocument ProduceFo(string file, XslCompiledTransform? style,
        IReadOnlyDictionary<string, string> xsltParams)
    {
        XmlDocument doc = file == "-"
            ? XmlUtils.ReadStream(Console.OpenStandardInput())
            : XmlUtils.ReadDoc(file);

        if (style == null)
        {
            return doc;
        }

        var argList = new XsltArgumentList();
        foreach (KeyValuePair<string, string> p in xsltParams)
        {
            argList.AddParam(p.Key, string.Empty, p.Value);
        }

        var result = new XmlDocument { PreserveWhitespace = true };
        using var buffer = new MemoryStream();
        using (XmlWriter writer = XmlWriter.Create(buffer, new XmlWriterSettings { CloseOutput = false }))
        {
            style.Transform(doc, argList, writer);
        }
        buffer.Position = 0;
        result.Load(buffer);
        return result;
    }

    private static XslCompiledTransform LoadStylesheet(string path)
    {
        var xslt = new XslCompiledTransform();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
        };
        using XmlReader reader = XmlReader.Create(path, settings);
        // Allow the stylesheet to resolve xsl:include/xsl:import relative to its
        // own location, matching libxslt's default document resolution.
        xslt.Load(reader, XsltSettings.TrustedXslt, new XmlUrlResolver());
        return xslt;
    }

    private static bool TryParseFormat(string s, out RenderFormat format)
    {
        switch (s.ToLowerInvariant())
        {
            case "pdf":
                format = RenderFormat.Pdf;
                return true;
            case "txt" or "text":
                format = RenderFormat.Text;
                return true;
            case "md" or "markdown":
                format = RenderFormat.Markdown;
                return true;
            case "html" or "htm":
                format = RenderFormat.Html;
                return true;
            default:
                format = RenderFormat.Pdf;
                return false;
        }
    }

    private static RenderFormat FormatFromExtension(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".txt" or ".text" => RenderFormat.Text,
            ".md" or ".markdown" => RenderFormat.Markdown,
            ".html" or ".htm" => RenderFormat.Html,
            _ => RenderFormat.Pdf,
        };

    private static string Extension(RenderFormat format) => format switch
    {
        RenderFormat.Text => ".txt",
        RenderFormat.Markdown => ".md",
        RenderFormat.Html => ".html",
        _ => ".pdf",
    };

    private static string DeriveOutputPath(string input, RenderFormat format)
    {
        string dir = Path.GetDirectoryName(input) ?? string.Empty;
        string stem = Path.GetFileNameWithoutExtension(input);
        return Path.Combine(dir, stem + Extension(format));
    }

    private static string InputLabel(string file) => file == "-" ? "<stdin>" : file;

    private static bool Next(IReadOnlyList<string> args, ref int i, out string? value)
    {
        if (i + 1 >= args.Count)
        {
            value = null;
            return false;
        }
        value = args[++i];
        return true;
    }

    private int MissingArg(string flag, Verbosity verbosity, TextWriter stderr)
    {
        if (verbosity >= Verbosity.Normal)
        {
            stderr.WriteLine($"{ErrPrefix}{flag} requires an argument.");
        }
        return ExitBadArgs;
    }

    private static void ShowHelp(TextWriter stdout)
    {
        stdout.WriteLine($"Usage: {ToolPrefix} (-s <stylesheet> | -F) [-t <format>] [-o <file>] [options] [<object>...]");
        stdout.WriteLine();
        stdout.WriteLine("Render S1000D CSDB objects to a presentation format using FOP.Sharp.");
        stdout.WriteLine("A presentation stylesheet (-s) transforms each object into XSL-FO, which is");
        stdout.WriteLine("then rendered. Use -F when the input is already XSL-FO.");
        stdout.WriteLine();
        stdout.WriteLine("With several inputs and an explicit -o, the objects are merged into a single");
        stdout.WriteLine("rendered document (e.g. one combined PDF). Without -o, each input renders to");
        stdout.WriteLine("its own file (named after the input); a lone stdin object renders to stdout.");
        stdout.WriteLine();
        stdout.WriteLine("Options:");
        stdout.WriteLine("  -s, --stylesheet <xsl>  XSLT stylesheet that produces XSL-FO from the object.");
        stdout.WriteLine("  -F, --fo                Input is already XSL-FO; skip the transform.");
        stdout.WriteLine("  -t, --format <fmt>      Output format: pdf (default), text, md or html.");
        stdout.WriteLine("  -o, --out <file>        Output file. With multiple inputs they are merged");
        stdout.WriteLine("                          into this one file. Default: derived from each input");
        stdout.WriteLine("                          name, or stdout when reading stdin.");
        stdout.WriteLine("  -p, --param <n=v>       Pass a parameter to the stylesheet (repeatable).");
        stdout.WriteLine("  -d, --fontdir <dir>     Register TTF/OTF fonts from <dir> (repeatable, PDF).");
        stdout.WriteLine("  -n, --native            Use the native (PdfSharp-free) PDF renderer.");
        stdout.WriteLine("  -q, --quiet             Quiet mode.");
        stdout.WriteLine("  -v, --verbose           Verbose output.");
        stdout.WriteLine("  -h, -?, --help          Show usage message.");
        stdout.WriteLine("      --version           Show version information.");
        stdout.WriteLine();
        stdout.WriteLine("If -t is omitted, the format is inferred from the output extension, else PDF.");
    }
}
