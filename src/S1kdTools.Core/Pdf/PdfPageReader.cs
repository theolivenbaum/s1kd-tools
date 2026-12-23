// SPDX-License-Identifier: MIT

using System.Globalization;

using XRay.Pdf;
using XRay.Pdf.Content;
using XRay.Pdf.Fonts;
using XRay.Pdf.Graphics;

namespace S1kdTools.Pdf;

/// <summary>A painted colour, channels 0 to 1.</summary>
internal readonly record struct PdfRgb(double R, double G, double B)
{
    public string Hex => string.Create(CultureInfo.InvariantCulture, $"#{Channel(R):x2}{Channel(G):x2}{Channel(B):x2}");

    private static int Channel(double v) => (int)Math.Round(PdfMath.Clamp01(v) * 255);
}

/// <summary>What the page model wants to know about a font.</summary>
internal sealed record PdfFontFacts(string? Name, bool IsBold, bool IsItalic);

/// <summary>
/// One shown glyph in top-left page points: its text, the start of its baseline, where its advance ends
/// (character and word spacing not included), its box, its size on the page, and the direction its text
/// reads in, in whole degrees clockwise (0 is left to right). <see cref="Foot"/> is the part of the box on
/// the baseline, for a glyph that lies wholly below it.
/// </summary>
internal sealed record PdfLetter(string Text, PdfFontFacts Font, double Size, PdfRgb Color, double X, double Y, double EndX, double EndY, Rect Bounds, Rect Foot, bool IsBelowBaseline, int Direction);

/// <summary>One painted path: the box of its geometry, without line width.</summary>
internal sealed record PdfPaintedPath(Rect Bounds, bool IsFilled, PdfRgb Color);

internal sealed record PdfPageContent(double Width, double Height, int Rotation, List<PdfLetter> Letters, List<PdfPaintedPath> Paths, List<Rect> Images);

/// <summary>Collects the letters, painted paths and images of a page, forms included, in one run over its content.</summary>
internal sealed class PdfPageReader : ContentProcessor
{
    private readonly PdfRectangle _crop;
    private readonly int _rotation;
    private readonly PdfPageContent _content;
    private readonly Dictionary<PdfFont, FontReader> _fonts = new(ReferenceEqualityComparer.Instance);
    private readonly FontReader _noFont = new(null);

    private PdfPageReader(PdfPage page)
    {
        _crop = page.CropBox;
        _rotation = page.Rotation;
        bool turned = _rotation is 90 or 270;
        _content = new PdfPageContent(turned ? _crop.Height : _crop.Width, turned ? _crop.Width : _crop.Height, _rotation, [], [], []);
    }

    public static PdfPageContent Read(PdfPage page)
    {
        var reader = new PdfPageReader(page);
        page.ProcessContent(reader);
        return reader._content;
    }

    /// <inheritdoc/>
    public override ContentEvents Events => ContentEvents.Glyphs | ContentEvents.Paths | ContentEvents.Images | ContentEvents.HiddenContent;

    /// <inheritdoc/>
    public override void ShowGlyph(in GlyphEvent glyph, ContentContext context)
    {
        var font = _noFont;
        if (glyph.Font is { } used && !_fonts.TryGetValue(used, out font))
            _fonts.Add(used, font = new FontReader(used));
        var (width, top) = font.OutlineOf(glyph);
        width = Math.Max(width, glyph.HorizontalDisplacement);

        var toPage = Matrix.Multiply(glyph.TextMatrix, glyph.Ctm);
        var origin = Map(toPage.Transform(0, 0));
        var end = Map(toPage.Transform(glyph.HorizontalDisplacement, 0));
        // The box stands on the baseline, whatever hangs below it, and is as wide as the outline if that is
        // wider than the advance (oblique letters, swashes).
        var foot = Map(toPage.Transform(width, 0));
        var box = BoxOf([origin, foot, Map(toPage.Transform(0, top)), Map(toPage.Transform(width, top))]);
        var up = toPage.TransformVector(0, 1);

        // Vertical writing advances down the glyph's own axis; everything else along its baseline.
        var ahead = Map(glyph.IsVertical ? toPage.Transform(0, -1) : toPage.Transform(1, 0));
        double angle = Math.Atan2(ahead.Y - origin.Y, ahead.X - origin.X) * 180 / Math.PI;
        int direction = ((int)Math.Round(angle) + 360) % 360;
        if (glyph.IsVertical) end = Map(toPage.Transform(0, glyph.VerticalDisplacement));

        ref readonly var state = ref context.State;
        bool stroked = glyph.RenderingMode is TextRenderingMode.Stroke or TextRenderingMode.StrokeClip;
        _content.Letters.Add(new PdfLetter(TextOf(glyph), font.Facts, Math.Sqrt(up.X * up.X + up.Y * up.Y),
            ColorOf(stroked ? state.StrokeColor : state.FillColor, context), origin.X, origin.Y, end.X, end.Y, box, BoxOf([origin, foot]), top < 0, direction));
    }

    /// <summary>The text of a glyph. A simple font that does not say what a code means gets the character of that code.</summary>
    private static string TextOf(in GlyphEvent glyph)
    {
        string text = glyph.Unicode.ToString();
        return text is "" or "\uFFFD" && glyph.Font is PdfSimpleFont && glyph.CharacterCode is > 0x20 and < 0x7F
            ? ((char)glyph.CharacterCode).ToString()
            : text;
    }

    /// <inheritdoc/>
    public override void PaintPath(in PathEvent path, ContentContext context)
    {
        if (path.Paint == PathPaint.None || path.Path.IsEmpty) return;
        ref readonly var state = ref context.State;
        var ctm = state.Ctm;
        var points = new List<PathPoint>();
        PathPoint current = default;
        int next = 0;
        var source = path.Path.Points;
        foreach (var verb in path.Path.Verbs)
        {
            switch (verb)
            {
                case PathVerb.MoveTo:
                case PathVerb.LineTo:
                    current = Map(ctm.Transform(source[next++]));
                    points.Add(current);
                    break;
                case PathVerb.QuadTo:
                {
                    PathPoint q = Map(ctm.Transform(source[next++])), to = Map(ctm.Transform(source[next++]));
                    AddCurve(points, current, new((current.X + 2 * q.X) / 3, (current.Y + 2 * q.Y) / 3), new((to.X + 2 * q.X) / 3, (to.Y + 2 * q.Y) / 3), to);
                    current = to;
                    break;
                }
                case PathVerb.CubicTo:
                {
                    PathPoint a = Map(ctm.Transform(source[next++])), b = Map(ctm.Transform(source[next++])), to = Map(ctm.Transform(source[next++]));
                    AddCurve(points, current, a, b, to);
                    current = to;
                    break;
                }
            }
        }
        if (points.Count == 0) return;
        bool filled = path.Paint is PathPaint.Fill or PathPaint.FillAndStroke;
        _content.Paths.Add(new PdfPaintedPath(BoxOf(points), filled, ColorOf(filled ? state.FillColor : state.StrokeColor, context)));
    }

    /// <inheritdoc/>
    public override void PaintImage(in ImageEvent image, ContentContext context)
    {
        var m = image.Ctm;
        _content.Images.Add(BoxOf([Map(m.Transform(0, 0)), Map(m.Transform(1, 0)), Map(m.Transform(0, 1)), Map(m.Transform(1, 1))]));
    }

    /// <summary>A point of default user space in top-left points of the page as displayed: crop box and rotation applied.</summary>
    private PathPoint Map(PathPoint p) => _rotation switch
    {
        90 => new(p.Y - _crop.Bottom, p.X - _crop.Left),
        180 => new(_crop.Right - p.X, p.Y - _crop.Bottom),
        270 => new(_crop.Top - p.Y, _crop.Right - p.X),
        _ => new(p.X - _crop.Left, _crop.Top - p.Y),
    };

    private static Rect BoxOf(IReadOnlyList<PathPoint> points)
    {
        double left = points[0].X, right = left, top = points[0].Y, bottom = top;
        foreach (var p in points)
        {
            left = Math.Min(left, p.X);
            right = Math.Max(right, p.X);
            top = Math.Min(top, p.Y);
            bottom = Math.Max(bottom, p.Y);
        }
        return Rect.FromEdges(left, top, right, bottom);
    }

    /// <summary>Adds the end of a Bézier curve and the points where it turns back in x or y, so that the box of the points is the curve's.</summary>
    private static void AddCurve(List<PathPoint> points, PathPoint p0, PathPoint p1, PathPoint p2, PathPoint p3)
    {
        points.Add(p3);
        AddTurns(p0.X, p1.X, p2.X, p3.X);
        AddTurns(p0.Y, p1.Y, p2.Y, p3.Y);

        void AddTurns(double v0, double v1, double v2, double v3)
        {
            // The derivative over 3 is a·t² + b·t + c.
            double a = v3 - 3 * v2 + 3 * v1 - v0, b = 2 * (v2 - 2 * v1 + v0), c = v1 - v0;
            if (Math.Abs(a) < 1e-12)
            {
                if (Math.Abs(b) > 1e-12) AddAt(-c / b);
                return;
            }
            double d = b * b - 4 * a * c;
            if (d < 0) return;
            AddAt((-b + Math.Sqrt(d)) / (2 * a));
            AddAt((-b - Math.Sqrt(d)) / (2 * a));
        }

        void AddAt(double t)
        {
            if (t is not (> 0 and < 1)) return;
            double u = 1 - t, k0 = u * u * u, k1 = 3 * u * u * t, k2 = 3 * u * t * t, k3 = t * t * t;
            points.Add(new(k0 * p0.X + k1 * p1.X + k2 * p2.X + k3 * p3.X, k0 * p0.Y + k1 * p1.Y + k2 * p2.Y + k3 * p3.Y));
        }
    }

    /// <summary>A colour as RGB. A pattern has no one colour: an uncoloured tiling counts as the colour it is painted in, any other as missing (black).</summary>
    private static PdfRgb ColorOf(in PdfColor color, ContentContext context)
    {
        var space = color.ColorSpace;
        if (space is PdfPatternColorSpace pattern)
        {
            if (pattern.Underlying is not { } underlying) return default;
            space = underlying;
        }
        var converter = context.Document.GetColorConverter(space);
        Span<float> rgb = stackalloc float[Math.Max(3, converter.OutputCount)];
        converter.Convert(color, rgb);
        // Six decimals are what a single-precision component holds: 0.9 is meant, not 0.89999998.
        return new PdfRgb(Math.Round(rgb[0], 6), Math.Round(rgb[1], 6), Math.Round(rgb[2], 6));
    }

    /// <summary>The facts of one font, and the outline extents of its glyphs, read once per character code.</summary>
    private sealed class FontReader(PdfFont? font)
    {
        private readonly Dictionary<uint, (double Width, double Top)> _extents = [];
        private readonly GlyphOutline _outline = new();

        public PdfFontFacts Facts { get; } = FactsOf(font);

        private static PdfFontFacts FactsOf(PdfFont? font)
        {
            if (font is null) return new PdfFontFacts(null, false, false);
            var descriptor = (font as PdfType0Font)?.DescendantFont?.Descriptor ?? font.Descriptor;
            var flags = descriptor?.Flags ?? PdfFontFlags.None;
            return new PdfFontFacts(font.BaseFont ?? (font is PdfType3Font ? "Type3" : null),
                // The standard 14 fonts need no descriptor that states a weight: their names do.
                descriptor?.FontWeight >= 600 || font.BaseFont is "Helvetica-Bold" or "Helvetica-BoldOblique" or "Times-Bold" or "Times-BoldItalic" or "Courier-Bold" or "Courier-BoldOblique",
                flags.HasFlag(PdfFontFlags.Italic) || descriptor is { ItalicAngle: not 0 });
        }

        /// <summary>How wide the glyph's outline is and how far it reaches above its baseline, in ems.</summary>
        public (double Width, double Top) OutlineOf(in GlyphEvent glyph)
        {
            if (!_extents.TryGetValue(glyph.CharacterCode, out var extent))
                _extents.Add(glyph.CharacterCode, extent = Measure(glyph));
            return extent;
        }

        private (double Width, double Top) Measure(in GlyphEvent glyph)
        {
            if (font is PdfType3Font type3)
            {
                var box = glyph.Type3Metrics.Kind == Type3GlyphKind.ShapeOnly ? glyph.Type3Metrics.BoundingBox : type3.FontBBox;
                return (type3.FontMatrix.TransformVector(box.Width, 0).X, type3.FontMatrix.Transform(box.Right, box.Top).Y);
            }
            var (program, glyphId) = GlyphOf(glyph);
            if (program is not null && glyphId > 0)
            {
                switch (program.GetOutline(glyphId, _outline))
                {
                    case GlyphOutlineStatus.Complete when !_outline.IsEmpty:
                        var b = _outline.Path.Bounds;
                        return (program.FontMatrix.TransformVector(b.Width, 0).X, program.FontMatrix.Transform(b.Right, b.Top).Y);
                    case GlyphOutlineStatus.Empty:
                        return (0, 0);
                }
            }
            // No outline to be had (a composite font that is not embedded): the font's own ascent.
            var descriptor = (font as PdfType0Font)?.DescendantFont?.Descriptor ?? font?.Descriptor;
            double ascent = descriptor is null ? 0 : descriptor.Ascent != 0 ? descriptor.Ascent : descriptor.FontBBox.Top;
            return (0, ascent > 0 ? ascent / 1000 : 0.8);
        }

        private (FontProgram? Program, int GlyphId) GlyphOf(in GlyphEvent glyph)
        {
            switch (font)
            {
                case PdfTrueTypeFont trueType:
                    return (trueType.Program ?? trueType.Substitute?.Program, trueType.GetGlyphId((byte)glyph.CharacterCode));
                case PdfSimpleFont simple:
                {
                    var program = simple.Program ?? simple.Substitute?.Program;
                    return program is not null && program.TryGetGlyphId(simple.GetGlyphName((byte)glyph.CharacterCode), out int id) ? (program, id) : (program, 0);
                }
                case PdfType0Font { DescendantFont: { } descendant } composite:
                {
                    if (descendant.Program is { } program)
                        return (program, composite.ReadGlyph(glyph.SourceBytes.Slice(glyph.SourceIndex, glyph.CodeLength)).GlyphId);
                    var substitute = descendant.Substitute?.Program;
                    if (substitute is null || glyph.Unicode.IsEmpty || !System.Text.Rune.TryGetRuneAt(glyph.Unicode.ToString(), 0, out var rune)) return (null, 0);
                    foreach (var map in substitute.CharacterMaps)
                        if (map.PlatformId is 0 or 3 && map.GetGlyphId(rune.Value) is > 0 and var id) return (substitute, id);
                    return (null, 0);
                }
                default:
                    return (null, 0);
            }
        }
    }
}
