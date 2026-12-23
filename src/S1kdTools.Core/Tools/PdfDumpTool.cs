// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using S1kdTools.Pdf;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-pdfdump</c>: describe a PDF's pages and the layout facts behind them.</summary>
public sealed class PdfDumpTool : Tool
{
    public override string Name => "pdfdump";
    public override string Description => "Dump a PDF's page structure and layout measurements.";
    public override string VersionLine => "s1kd-pdfdump (s1kd-tools) 1.0.0";

    private const int ExitError = 2;

    public const string HelpText =
        "Usage: s1kd-pdfdump [options] <file.pdf>\n" +
        "\n" +
        "Describe what is on a PDF's pages: every text line with its position, font,\n" +
        "size, weight and colour, every rule, fill and image, and the layout the\n" +
        "stylesheet behind it must have set \u2014 paper, margins, body font, leading,\n" +
        "indent stops and running heads.\n" +
        "\n" +
        "Positions are in points from the top-left of the page; for text lines, `y`\n" +
        "is the baseline.\n" +
        "\n" +
        "Options:\n" +
        "  -s, --style             Layout measurements only; no per-page marks.\n" +
        "  -x, --text              Plain text of each page and nothing else.\n" +
        "  -p, --pages <spec>      Pages to dump: \"3\", \"2-5\", \"1,4-6\".\n" +
        "  -J, --json              Emit JSON instead of the readable dump.\n" +
        "  -o, --out <file>        Write here instead of to stdout.\n" +
        "  -h, -?, --help          Show usage message.\n" +
        "      --version           Show version information.\n";

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool styleOnly = false, textOnly = false, json = false;
        string? pageSpec = null, output = null;
        var files = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-s" or "--style": styleOnly = true; break;
                case "-x" or "--text": textOnly = true; break;
                case "-J" or "--json": json = true; break;
                case "-p" or "--pages" or "-o" or "--out":
                    if (i + 1 >= args.Count)
                    {
                        Error(io, $"{arg} requires an argument.");
                        return ExitError;
                    }
                    if (arg is "-p" or "--pages") pageSpec = args[++i];
                    else output = args[++i];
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

        if (files.Count != 1)
        {
            Error(io, "Expected exactly one PDF.");
            io.Err.WriteLine("Run 's1kd-pdfdump --help' for usage.");
            return ExitError;
        }
        string path = files[0];
        if (!Fs.FileExists(path))
        {
            Error(io, $"No such file: {path}");
            return ExitError;
        }

        PdfDocumentModel document;
        try
        {
            document = PdfExtractor.Load(Fs, path);
        }
        catch (Exception e) when (PdfToolSupport.IsLoadError(e))
        {
            Error(io, PdfToolSupport.LoadErrorMessage(e));
            return ExitError;
        }

        HashSet<int>? wanted = null;
        if (pageSpec is not null)
        {
            wanted = ParsePageSpec(pageSpec, out string? bad);
            if (wanted is null)
            {
                Error(io, $"Bad page spec: {bad}");
                return ExitError;
            }
        }

        var facts = StyleAnalyser.Analyse(document);
        var pages = document.Pages.Where(p => wanted is null || wanted.Contains(p.Number)).ToList();
        string text = json ? Json(document, facts, pages, styleOnly, textOnly) : Readable(document, facts, pages, styleOnly, textOnly);

        try
        {
            PdfToolSupport.Emit(text, output, io);
        }
        catch (Exception e) when (PdfToolSupport.IsLoadError(e))
        {
            Error(io, e.Message);
            return ExitError;
        }
        return 0;
    }

    /// <summary>The pages a spec selects; null (with the failing part) when a part is malformed.</summary>
    public static HashSet<int>? ParsePageSpec(string spec, out string? bad)
    {
        bad = null;
        var pages = new HashSet<int>();
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var pieces = part.Split('-', 2);
            if (!int.TryParse(pieces[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int a))
            {
                bad = part;
                return null;
            }
            int b = a;
            if (pieces.Length == 2 && !int.TryParse(pieces[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
            {
                bad = part;
                return null;
            }
            for (int n = Math.Min(a, b); n <= Math.Max(a, b); n++)
            {
                pages.Add(n);
                if (n == int.MaxValue) break;
            }
        }
        return pages;
    }

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static string Length(double pt) => Inv($"{pt,6:F1}pt ({StyleAnalyser.ToMillimetres(pt):F1}mm)");

    private static string Margins(double l, double r, double t, double b) =>
        $"left {Length(l)}  right {Length(r)}  top {Length(t)}  bottom {Length(b)}";

    private static string Readable(PdfDocumentModel document, DocumentStyleFacts facts, List<PdfPageModel> pages, bool styleOnly, bool textOnly)
    {
        var sb = new StringBuilder();
        if (textOnly)
        {
            foreach (var p in pages)
                sb.Append("=== page ").Append(p.Number.ToString(CultureInfo.InvariantCulture)).Append(" ===\n").Append(p.Text).Append('\n');
            return sb.ToString();
        }

        sb.Append("# ").Append(document.Path).Append("\n\n");
        sb.Append(Inv($"pages          {document.PageCount}\n"));
        sb.Append(Inv($"words          {document.WordCount}\n"));
        sb.Append(Inv($"paper          {facts.PaperName} ({facts.Width:F1}x{facts.Height:F1}pt)\n"));
        sb.Append("margins        ").Append(Margins(facts.MarginLeft, facts.MarginRight, facts.MarginTop, facts.MarginBottom)).Append('\n');
        sb.Append("body style     ").Append(facts.Body?.Key ?? "(no text)").Append('\n');
        sb.Append(Inv($"leading        {facts.Leading:F1}pt"));
        if (facts.LineHeightRatio > 0) sb.Append(Inv($"  ({facts.LineHeightRatio:F2}x the body size)"));
        sb.Append('\n');
        sb.Append(Inv($"graphics       {facts.RuleCount} rule(s), {facts.FillCount} fill(s), {facts.ImageCount} image(s)\n"));
        if (facts.RunningHeader.Count > 0) sb.Append("running head   ").Append(string.Join(" | ", facts.RunningHeader)).Append('\n');
        if (facts.RunningFooter.Count > 0) sb.Append("running foot   ").Append(string.Join(" | ", facts.RunningFooter)).Append('\n');
        sb.Append('\n');

        sb.Append("## Text styles (most glyphs first)\n\n");
        foreach (var f in facts.Fonts.Take(15))
        {
            sb.Append(Inv($"  {f.Glyphs,7} glyphs  {f.Lines,4} lines  {f.Key}\n"));
            sb.Append(new string(' ', 29)).Append("e.g. \"").Append(f.Sample).Append("\"\n");
        }
        sb.Append('\n');

        if (facts.IndentStops.Count > 0)
        {
            sb.Append("## Indent stops (line-start x, and how many lines use it)\n\n");
            foreach (var s in facts.IndentStops)
                sb.Append(Inv($"  x={s.X,7:F1}pt ({StyleAnalyser.ToMillimetres(s.X),6:F1}mm)  {s.Lines} line(s)\n"));
            sb.Append('\n');
        }

        if (styleOnly) return sb.ToString();

        foreach (var p in pages)
        {
            var pf = facts.Pages[document.Pages.ToList().IndexOf(p)];
            sb.Append(Inv($"## Page {p.Number} \u2014 {p.Width:F1}x{p.Height:F1}pt, {p.Lines.Count} line(s), {p.Graphics.Count} graphic mark(s), {p.WordCount} words\n\n"));
            sb.Append("   content box  ").Append(p.ContentBounds is { } c ? c.ToString() : "(blank page)").Append('\n');
            sb.Append("   margins      ").Append(Margins(pf.MarginLeft, pf.MarginRight, pf.MarginTop, pf.MarginBottom)).Append("\n\n");
            foreach (var m in MarkdownReport.Marks(p))
                sb.Append("   ").Append(m is TextLine l ? MarkdownReport.MarkLine(l, l.Text) : MarkdownReport.MarkLine((GraphicMark)m)).Append('\n');
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static string Json(PdfDocumentModel document, DocumentStyleFacts facts, List<PdfPageModel> pages, bool styleOnly, bool textOnly)
    {
        var root = new Dictionary<string, object?>
        {
            ["schema"] = "s1kd-pdfdump/1",
            ["path"] = document.Path,
            ["pages"] = document.PageCount,
            ["words"] = document.WordCount,
            ["paper"] = facts.PaperName,
            ["pageWidthPt"] = Math.Round(facts.Width, 2),
            ["pageHeightPt"] = Math.Round(facts.Height, 2),
            ["marginsPt"] = new Dictionary<string, object?>
            {
                ["left"] = Math.Round(facts.MarginLeft, 2),
                ["right"] = Math.Round(facts.MarginRight, 2),
                ["top"] = Math.Round(facts.MarginTop, 2),
                ["bottom"] = Math.Round(facts.MarginBottom, 2),
            },
            ["bodyStyle"] = facts.Body?.Key,
            ["leadingPt"] = Math.Round(facts.Leading, 2),
            ["lineHeightRatio"] = Math.Round(facts.LineHeightRatio, 3),
            ["fonts"] = JsonReport.FontList(facts.Fonts, 20),
            ["indentStopsPt"] = facts.IndentStops.Select(s => (object?)new Dictionary<string, object?> { ["x"] = s.X, ["lines"] = s.Lines }).ToList(),
            ["runningHeader"] = facts.RunningHeader.ToList(),
            ["runningFooter"] = facts.RunningFooter.ToList(),
            ["rules"] = facts.RuleCount,
            ["fills"] = facts.FillCount,
            ["images"] = facts.ImageCount,
        };
        if (textOnly)
            root["text"] = pages.Select(p => (object?)new Dictionary<string, object?> { ["page"] = p.Number, ["text"] = p.Text }).ToList();
        else if (!styleOnly)
            root["outlines"] = pages.Select(p =>
            {
                var o = JsonReport.Outline(p);
                o["page"] = p.Number;
                return (object?)o;
            }).ToList();
        return JsonReport.Serialize(root);
    }
}
