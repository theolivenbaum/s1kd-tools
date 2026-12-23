// SPDX-License-Identifier: MIT

using System.Globalization;

using S1kdTools.IO;

using XRay.Pdf;

namespace S1kdTools.Pdf;

/// <summary>Reads a PDF (through X-Ray.Pdf) into the top-left page model. The only place PDF coordinates are seen.</summary>
public static class PdfExtractor
{
    // One engine for the process, as the package asks for. No fonts of the operating system: the boxes of
    // text in fonts that are not embedded must not depend on the machine.
    private static readonly Lazy<PdfEngine> Engine = new(() => new PdfEngine(new PdfOptions()
        .UseStandard14Fonts()
        .UsePredefinedCMaps()
        .UseSystemFontResolver(null)
        .WithSystemFontIndexPath(null)
        .UseColorManagement(new PlainColorManagement())));

    /// <summary>Loads every page of the PDF at <paramref name="path"/> of <paramref name="fileSystem"/>. See <see cref="Load(byte[], string)"/> for the exceptions.</summary>
    public static PdfDocumentModel Load(IS1kdFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentNullException.ThrowIfNull(path);
        return Load(fileSystem.ReadAllBytes(path), path);
    }

    /// <summary>
    /// Loads every page of a PDF held in memory; <paramref name="name"/> is recorded as its path. X-Ray.Pdf's
    /// exceptions propagate: <see cref="XRay.Pdf.Diagnostics.DiagnosticException"/> for data that is not a PDF,
    /// <see cref="XRay.Pdf.Security.PdfPasswordException"/> for a file that needs a password.
    /// </summary>
    public static PdfDocumentModel Load(byte[] pdf, string name = "(memory)")
    {
        ArgumentNullException.ThrowIfNull(pdf);
        using var document = Engine.Value.Open(pdf);
        var pages = new List<PdfPageModel>();
        for (int i = 0; i < document.Pages.Count; i++)
            pages.Add(ReadPage(document.Pages[i], i + 1));
        return new PdfDocumentModel { Path = name, Pages = pages };
    }

    /// <summary>Drops a 6-letter subset tag (<c>ABCDEF+</c>); <c>(unknown)</c> for null or empty.</summary>
    public static string NormaliseFontName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "(unknown)";
        if (name.Length > 7 && name[6] == '+') return name[7..];
        return name;
    }

    /// <summary>The darkness of a <c>#rrggbb</c> colour; 1.0 for anything else.</summary>
    public static double DarknessOf(string hex)
    {
        if (hex is null || hex.Length != 7 || hex[0] != '#') return 1.0;
        if (!int.TryParse(hex.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r) ||
            !int.TryParse(hex.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g) ||
            !int.TryParse(hex.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b))
            return 1.0;
        return Darkness(r / 255.0, g / 255.0, b / 255.0);
    }

    internal static double Darkness(double r, double g, double b) =>
        PdfMath.Clamp01(1 - (0.299 * r + 0.587 * g + 0.114 * b));

    // A word with its place along and across its own reading direction: for ordinary horizontal text, Start
    // and End are its left and right edges and Across is the distance of its baseline from the page top.
    private sealed record WordInfo(string Text, Rect Bounds, double Start, double End, double Across, double Baseline, IReadOnlyList<PdfLetter> Letters);

    private static PdfPageModel ReadPage(PdfPage page, int number)
    {
        var content = PdfPageReader.Read(page);

        // Horizontal text first, then each other reading direction by itself: letters of turned text share
        // no baseline with the lines they stand beside.
        var lines = new List<TextLine>();
        foreach (var direction in content.Letters.GroupBy(l => l.Direction).OrderBy(g => g.Key))
            BuildLines(BuildWords(direction, direction.Key), lines);

        var graphics = new List<GraphicMark>();
        foreach (var path in content.Paths)
        {
            double darkness = Darkness(path.Color.R, path.Color.G, path.Color.B);
            if (darkness < 0.04) continue;
            var r = path.Bounds;
            double w = r.Width, h = r.Height;
            if (w <= 0 && h <= 0) continue;
            double thin = Math.Min(w, h), along = Math.Max(w, h);
            var kind = thin <= 3.0 && along >= 4 * thin ? MarkKind.Rule : path.IsFilled ? MarkKind.Fill : MarkKind.Stroke;
            graphics.Add(new GraphicMark { Kind = kind, Bounds = r, Color = path.Color.Hex, Darkness = darkness });
        }
        foreach (var image in content.Images)
            graphics.Add(new GraphicMark { Kind = MarkKind.Image, Bounds = image, Color = "(image)", Darkness = 0.5 });

        return new PdfPageModel
        {
            Number = number,
            Width = content.Width,
            Height = content.Height,
            Rotation = content.Rotation,
            Lines = lines,
            Graphics = graphics,
        };
    }

    /// <summary>
    /// The words of the letters of one reading direction. Letters are taken row by row (half a point of
    /// difference in baseline starts another row) and along the row; a word ends at white space, at a
    /// visible gap, and where the size changes.
    /// </summary>
    private static List<WordInfo> BuildWords(IEnumerable<PdfLetter> letters, int direction)
    {
        var (sin, cos) = direction % 90 == 0
            ? direction switch { 0 => (0.0, 1.0), 90 => (1.0, 0.0), 180 => (0.0, -1.0), _ => (-1.0, 0.0) }
            : Math.SinCos(direction * Math.PI / 180);
        double Along(double x, double y) => x * cos + y * sin;
        double Across(PdfLetter l) => l.Y * cos - l.X * sin;

        var words = new List<WordInfo>();
        var word = new List<PdfLetter>();
        void Close()
        {
            if (word.Count == 0) return;
            string text = string.Concat(word.Select(l => l.Text));
            if (!string.IsNullOrWhiteSpace(text))
            {
                // An underscore inside a word does not take the word's box below the baseline.
                bool standing = word.Any(l => !l.IsBelowBaseline);
                Rect BoxOf(PdfLetter l) => standing && l.IsBelowBaseline ? l.Foot : l.Bounds;
                var bounds = BoxOf(word[0]);
                foreach (var l in word.Skip(1)) bounds = bounds.Union(BoxOf(l));
                bool horizontal = direction == 0;
                words.Add(new WordInfo(text, bounds,
                    horizontal ? bounds.Left : word.Min(l => Along(l.X, l.Y)),
                    horizontal ? bounds.Right : word.Max(l => Along(l.EndX, l.EndY)),
                    PdfMath.Median(word.Select(Across)), PdfMath.Median(word.Select(l => l.Y)), word.ToList()));
            }
            word.Clear();
        }

        var rows = new List<List<PdfLetter>>();
        double last = double.NegativeInfinity;
        foreach (var l in letters.OrderBy(Across))
        {
            double across = Across(l);
            if (rows.Count == 0 || across - last > 0.5) rows.Add([]);
            rows[^1].Add(l);
            last = across;
        }

        foreach (var row in rows)
        {
            PdfLetter? previous = null;
            foreach (var l in row.OrderBy(l => Along(l.X, l.Y)))
            {
                if (string.IsNullOrWhiteSpace(l.Text))
                {
                    Close();
                    previous = null;
                    continue;
                }
                if (previous is { } p)
                {
                    double gap = Along(l.X, l.Y) - Along(p.EndX, p.EndY);
                    if (gap > WordGap * Math.Max(p.Size, l.Size) || Math.Abs(p.Size - l.Size) > 0.1) Close();
                }
                word.Add(l);
                previous = l;
            }
            Close();
        }
        return words;
    }

    /// <summary>
    /// The gap between two letters, in ems, that separates words when no space character does. Letter-spaced
    /// text with more than this between its letters is read as single letters.
    /// </summary>
    private const double WordGap = 0.15;

    private static void BuildLines(List<WordInfo> words, List<TextLine> lines)
    {
        var group = new List<WordInfo>();
        foreach (var w in words.OrderBy(w => w.Across).ThenBy(w => w.Start))
        {
            if (group.Count > 0)
            {
                double tolerance = Math.Max(0.8, 0.35 * DominantSize(group.SelectMany(g => g.Letters)));
                if (w.Across - group[^1].Across > tolerance)
                {
                    SplitColumns(group, lines);
                    group = [];
                }
            }
            group.Add(w);
        }
        if (group.Count > 0) SplitColumns(group, lines);
    }

    private static double DominantSize(IEnumerable<PdfLetter> letters)
    {
        var keys = letters.Select(l => Math.Round(l.Size, 1)).ToList();
        return keys.Count > 0 ? PdfMath.MostFrequent(keys) : 0;
    }

    private static void SplitColumns(List<WordInfo> group, List<TextLine> lines)
    {
        var ordered = group.OrderBy(w => w.Start).ToList();
        double columnGap = Math.Max(10.0, 2.5 * DominantSize(ordered.SelectMany(w => w.Letters)));
        var run = new List<WordInfo>();
        foreach (var w in ordered)
        {
            if (run.Count > 0 && w.Start - run[^1].End > columnGap)
            {
                lines.Add(BuildLine(run));
                run = [];
            }
            run.Add(w);
        }
        if (run.Count > 0) lines.Add(BuildLine(run));
    }

    private static TextLine BuildLine(List<WordInfo> words)
    {
        var letters = words.SelectMany(w => w.Letters).ToList();
        var bounds = words[0].Bounds;
        foreach (var w in words.Skip(1)) bounds = bounds.Union(w.Bounds);

        string font = PdfMath.MostFrequent(letters.Select(l => NormaliseFontName(l.Font.Name)))!;
        return new TextLine
        {
            Text = string.Join(" ", words.Select(w => w.Text)),
            Bounds = bounds,
            Baseline = PdfMath.Median(words.Select(w => w.Baseline)),
            FontName = font,
            FontSize = Math.Round(DominantSize(letters), 1),
            Bold = font.Contains("bold", StringComparison.OrdinalIgnoreCase) || font.Contains("black", StringComparison.OrdinalIgnoreCase) ||
                   letters.Any(l => l.Font.IsBold),
            Italic = font.Contains("italic", StringComparison.OrdinalIgnoreCase) || font.Contains("oblique", StringComparison.OrdinalIgnoreCase) ||
                     letters.Any(l => l.Font.IsItalic),
            Color = PdfMath.MostFrequent(letters.Select(l => l.Color.Hex))!,
            Words = words.Select(w => new WordBox { Text = w.Text, Bounds = w.Bounds }).ToList(),
            GlyphCount = letters.Count,
        };
    }
}
