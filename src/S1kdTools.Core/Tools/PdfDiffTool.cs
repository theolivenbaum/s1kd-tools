// SPDX-License-Identifier: MIT

using System.Globalization;
using S1kdTools.Pdf;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-pdfdiff</c>: compare a rendered PDF against a reference and report what differs.</summary>
public sealed class PdfDiffTool : Tool
{
    public override string Name => "pdfdiff";
    public override string Description => "Compare two PDFs and report the differences (for stylesheet work).";
    public override string VersionLine => "s1kd-pdfdiff (s1kd-tools) 1.0.0";

    private const int ExitMatch = 0, ExitDiffers = 1, ExitError = 2;

    public const string HelpText =
        "Usage: s1kd-pdfdiff [options] <rendered.pdf> <reference.pdf>\n" +
        "\n" +
        "Compare a PDF you produced against a reference PDF from another toolchain, and\n" +
        "report the differences as stylesheet properties: page count, words per page, ink\n" +
        "per page, where on the page the ink differs, and what changed line by line.\n" +
        "\n" +
        "Metrics always cover the whole document. Detailed findings stop at the FIRST\n" +
        "divergent page, because differences cascade and later pages usually restate the\n" +
        "same cause. Use -a to detail every divergent page.\n" +
        "\n" +
        "Options:\n" +
        "  -o, --out <file>        Write the report here instead of to stdout.\n" +
        "  -f, --format <fmt>      md (default), json, or summary (the progress line).\n" +
        "  -j, --json <file>       Also write the JSON report here.\n" +
        "  -I, --images <dir>      Write per-page PNGs: rendered, reference, and the\n" +
        "                          reference with differing regions boxed in red.\n" +
        "  -a, --all-pages         Detail every divergent page, not just the first.\n" +
        "  -p, --detail-pages <n>  Detail the first <n> divergent pages. Default 1.\n" +
        "  -l, --max-lines <n>     Line-level entries per detailed page. Default 80.\n" +
        "  -d, --dpi <n>           Ink raster resolution. Default 144 (2 cells per point).\n" +
        "  -t, --threshold <n>     Ink levels (0-255) closer than this are equal. Default 20.\n" +
        "  -D, --dilate <pt>       Join differing pixels this far apart. Default 1.5pt.\n" +
        "  -m, --min-region <f>    Ignore regions smaller than this share of the page.\n" +
        "                          Default 0.0004.\n" +
        "  -T, --tolerance <pt>    Displacement below this is not a move. Default 0.75pt.\n" +
        "  -F, --fail-under <n>    Exit 1 when the parity score is below <n>, rather than\n" +
        "                          on any difference at all. Use this as a build gate.\n" +
        "  -q, --quiet             Print only the one-line progress summary.\n" +
        "  -h, -?, --help          Show usage message.\n" +
        "      --version           Show version information.\n" +
        "\n" +
        "Exit status: 0 when the renderings agree (or the score clears --fail-under),\n" +
        "1 when they differ, 2 on a usage or input error.\n";

    private enum Format { Markdown, Json, Summary }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var options = new PdfCompareOptions();
        var format = Format.Markdown;
        string? output = null, jsonOut = null;
        double? failUnder = null;
        bool quiet = false, allPages = false;
        int detailPages = 1;
        var files = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            string? Value()
            {
                if (i + 1 < args.Count) return args[++i];
                Error(io, $"{arg} requires an argument.");
                return null;
            }
            int? Int()
            {
                if (Value() is not { } v) return null;
                if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) return n;
                Error(io, $"{arg} expects a whole number, got: {v}");
                return null;
            }
            double? Number()
            {
                if (Value() is not { } v) return null;
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)) return n;
                Error(io, $"{arg} expects a number, got: {v}");
                return null;
            }

            switch (arg)
            {
                case "-o" or "--out":
                    if (Value() is not { } o) return ExitError;
                    output = o;
                    break;
                case "-f" or "--format":
                    {
                        if (Value() is not { } f) return ExitError;
                        Format? parsed = f.ToLowerInvariant() switch
                        {
                            "md" or "markdown" => Format.Markdown,
                            "json" => Format.Json,
                            "summary" or "line" => Format.Summary,
                            _ => null,
                        };
                        if (parsed is null)
                        {
                            Error(io, $"Unknown format: {f}");
                            return ExitError;
                        }
                        format = parsed.Value;
                        break;
                    }
                case "-j" or "--json":
                    if (Value() is not { } j) return ExitError;
                    jsonOut = j;
                    break;
                case "-I" or "--images":
                    if (Value() is not { } dir) return ExitError;
                    options.ImageDirectory = dir;
                    options.FileSystem = Fs;
                    break;
                case "-a" or "--all-pages":
                    allPages = true;
                    break;
                case "-p" or "--detail-pages":
                    if (Int() is not { } p) return ExitError;
                    detailPages = p;
                    break;
                case "-l" or "--max-lines":
                    if (Int() is not { } l) return ExitError;
                    options.MaxLineEntries = l;
                    break;
                case "-d" or "--dpi":
                    if (Number() is not { } d) return ExitError;
                    options.Ink.Dpi = d;
                    break;
                case "-t" or "--threshold":
                    if (Int() is not { } t) return ExitError;
                    options.Ink.Threshold = t;
                    break;
                case "-D" or "--dilate":
                    if (Number() is not { } dil) return ExitError;
                    options.Ink.DilatePt = dil;
                    break;
                case "-m" or "--min-region":
                    if (Number() is not { } m) return ExitError;
                    options.Ink.MinRegionFraction = m;
                    break;
                case "-T" or "--tolerance":
                    if (Number() is not { } tol) return ExitError;
                    options.MovementTolerancePt = tol;
                    break;
                case "-F" or "--fail-under":
                    if (Number() is not { } fu) return ExitError;
                    failUnder = fu;
                    break;
                case "-q" or "--quiet":
                    quiet = true;
                    break;
                case "-h" or "-?" or "--help":
                    io.Out.Write(HelpText);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitError;
                    }
                    files.Add(arg);
                    break;
            }
        }
        options.DetailPages = allPages ? 0 : detailPages;

        if (files.Count != 2)
        {
            Error(io, "Expected exactly two PDFs: <rendered.pdf> <reference.pdf>.");
            io.Err.WriteLine("Run 's1kd-pdfdiff --help' for usage.");
            return ExitError;
        }
        foreach (var f in files)
        {
            if (!Fs.FileExists(f))
            {
                Error(io, $"No such file: {f}");
                return ExitError;
            }
        }

        try
        {
            var comparison = PdfComparer.Compare(Fs, files[0], files[1], options);
            string report = format switch
            {
                Format.Json => JsonReport.Write(comparison),
                Format.Summary => comparison.ProgressLine,
                _ => MarkdownReport.Write(comparison, options),
            };

            if (output is not null) PdfToolSupport.WriteFile(io, output, report);
            else if (!quiet) PdfToolSupport.Emit(report, null, io);
            if (jsonOut is not null && format != Format.Json) PdfToolSupport.WriteFile(io, jsonOut, JsonReport.Write(comparison));
            if (quiet && format != Format.Summary) io.Out.WriteLine(comparison.ProgressLine);

            if (failUnder is { } gate) return comparison.ParityScore >= gate ? ExitMatch : ExitDiffers;
            return comparison.Identical ? ExitMatch : ExitDiffers;
        }
        catch (Exception e) when (PdfToolSupport.IsLoadError(e))
        {
            Error(io, PdfToolSupport.LoadErrorMessage(e));
            return ExitError;
        }
    }
}
