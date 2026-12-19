// SPDX-License-Identifier: MIT

using S1kdTools.IO;

namespace S1kdTools.Pdf;

/// <summary>Tuning for the ink comparison.</summary>
public sealed class InkDiffOptions
{
    public double Dpi { get; set; } = 144.0;

    /// <summary>Cells whose ink differs by more than this differ.</summary>
    public int Threshold { get; set; } = 20;

    /// <summary>Dilation radius, points.</summary>
    public double DilatePt { get; set; } = 1.5;

    /// <summary>Smallest region kept, as a share of the page's cells.</summary>
    public double MinRegionFraction { get; set; } = 0.0004;

    /// <summary>Regions kept per page.</summary>
    public int MaxRegions { get; set; } = 25;
}

/// <summary>What a region of differing ink most likely is.</summary>
public enum InkRegionKind { MissingInk, ExtraInk, MissingRule, ExtraRule, MissingFill, ExtraFill, Displaced }

/// <summary>A connected region of differing ink, in the reference page's frame.</summary>
public sealed class InkRegion
{
    public required Rect Bounds { get; init; }
    public required double PageFraction { get; init; }
    public required double ActualInk { get; init; }
    public required double ReferenceInk { get; init; }
    public required double InkGap { get; init; }
    public required InkRegionKind Kind { get; init; }
    public required string Where { get; init; }
    public required IReadOnlyList<string> ReferenceText { get; init; }
    public required IReadOnlyList<string> ActualText { get; init; }
    public required string Summary { get; init; }
}

/// <summary>The ink comparison of one page pair.</summary>
public sealed class InkPageDiff
{
    public required bool GeometryMatches { get; init; }
    public required double ActualWidth { get; init; }
    public required double ActualHeight { get; init; }
    public required double ReferenceWidth { get; init; }
    public required double ReferenceHeight { get; init; }
    public required double DifferingFraction { get; init; }
    public required double MeanAbsError { get; init; }
    public required double ActualInkCoverage { get; init; }
    public required double ReferenceInkCoverage { get; init; }
    public required double InkRatio { get; init; }
    public required double InkIoU { get; init; }
    public required double VerticalShiftPt { get; init; }
    public required bool RegionsShiftCompensated { get; init; }
    public required IReadOnlyList<InkRegion> Regions { get; init; }
    public required int TotalRegions { get; init; }
    public bool HasDifference => TotalRegions > 0 || !GeometryMatches;
}

/// <summary>Compares two pages' synthetic ink rasters and clusters the difference into regions.</summary>
public static class InkDiff
{
    public static string SummaryOf(InkRegionKind kind) => kind switch
    {
        InkRegionKind.MissingInk => "ink missing from ours \u2014 glyphs, a graphic or a fill",
        InkRegionKind.ExtraInk => "ink we draw that the reference does not",
        InkRegionKind.MissingRule => "a rule or border the reference draws and we do not",
        InkRegionKind.ExtraRule => "a rule or border we draw and the reference does not",
        InkRegionKind.MissingFill => "a shaded area the reference has and we do not",
        InkRegionKind.ExtraFill => "a shaded area we draw and the reference does not",
        _ => "the same ink, displaced or reshaped",
    };

    private static (double W, double H) Canvas(PdfPageModel a, PdfPageModel b) =>
        (Math.Max(a.Width, b.Width), Math.Max(a.Height, b.Height));

    public static InkPageDiff Compare(PdfPageModel actual, PdfPageModel reference, InkDiffOptions? options = null)
    {
        options ??= new InkDiffOptions();
        bool geometry = Math.Abs(actual.Width - reference.Width) < 1.0 && Math.Abs(actual.Height - reference.Height) < 1.0;
        var canvas = Canvas(actual, reference);
        var ra = InkRaster.Render(actual, options.Dpi, canvas);
        var rb = InkRaster.Render(reference, options.Dpi, canvas);
        byte[] a = ra.Cells, b = rb.Cells;
        int W = ra.Width, H = ra.Height;
        long n = a.Length;
        double scale = ra.Scale;

        long differing = 0, both = 0, either = 0;
        double absSum = 0;
        for (long i = 0; i < n; i++)
        {
            int d = Math.Abs(a[i] - b[i]);
            if (d > options.Threshold) differing++;
            absSum += d;
            bool ia = a[i] >= InkRaster.InkThreshold, ib = b[i] >= InkRaster.InkThreshold;
            if (ia && ib) both++;
            if (ia || ib) either++;
        }
        double covA = ra.InkCoverage(), covB = rb.InkCoverage();
        double ratio = covB > 1e-9 ? covA / covB : covA <= 1e-9 ? 1.0 : double.PositiveInfinity;

        int alignment = BestAlignment(ra.RowProfile(), rb.RowProfile(), scale);

        // The difference mask, in the reference's frame: our row y - alignment against reference row y.
        var mask = new bool[n];
        for (int y = 0; y < H; y++)
        {
            int ay = y - alignment;
            bool inside = ay >= 0 && ay < H;
            int rowB = y * W, rowA = ay * W;
            for (int x = 0; x < W; x++)
            {
                int av = inside ? a[rowA + x] : 0;
                if (Math.Abs(av - b[rowB + x]) > options.Threshold) mask[rowB + x] = true;
            }
        }

        int radius = Math.Max(1, (int)Math.Round(options.DilatePt * scale));
        mask = Dilate(mask, W, H, radius);

        long minCells = Math.Max(4, (long)Math.Round(options.MinRegionFraction * n));
        var regions = new List<InkRegion>();
        foreach (var (x0, y0, x1, y1, count) in Components(mask, W, H))
        {
            if (count < minCells) continue;
            regions.Add(Describe(x0, y0, x1, y1, count, a, b, W, H, alignment, scale, canvas, actual, reference));
        }
        var ordered = regions.OrderBy(r => r.Kind == InkRegionKind.Displaced ? 1 : 0).ThenByDescending(r => r.Bounds.Area).ToList();

        return new InkPageDiff
        {
            GeometryMatches = geometry,
            ActualWidth = actual.Width,
            ActualHeight = actual.Height,
            ReferenceWidth = reference.Width,
            ReferenceHeight = reference.Height,
            DifferingFraction = (double)differing / n,
            MeanAbsError = absSum / n / 255,
            ActualInkCoverage = covA,
            ReferenceInkCoverage = covB,
            InkRatio = ratio,
            InkIoU = either == 0 ? 1.0 : (double)both / either,
            VerticalShiftPt = -(alignment / scale),
            RegionsShiftCompensated = alignment != 0,
            Regions = ordered.Take(options.MaxRegions).ToList(),
            TotalRegions = ordered.Count,
        };
    }

    private static int BestAlignment(int[] pa, int[] pb, double scale)
    {
        int N = Math.Min(pa.Length, pb.Length);
        if (N == 0) return 0;
        int limit = Math.Min((int)(40 * scale), Math.Max(1, N / 4));
        int best = 0;
        double bestCost = double.PositiveInfinity;
        for (int shift = -limit; shift <= limit; shift++)
        {
            long sum = 0;
            int rows = 0;
            for (int y = 0; y < N; y++)
            {
                int yb = y + shift;
                if (yb < 0 || yb >= N) continue;
                sum += Math.Abs(pa[y] - pb[yb]);
                rows++;
            }
            double cost = rows == 0 ? double.PositiveInfinity : (double)sum / rows;
            if (cost < bestCost)
            {
                bestCost = cost;
                best = shift;
            }
        }
        return best;
    }

    private static bool[] Dilate(bool[] mask, int W, int H, int r)
    {
        var rows = new bool[mask.Length];
        var prefix = new int[Math.Max(W, H) + 1];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++) prefix[x + 1] = prefix[x] + (mask[row + x] ? 1 : 0);
            for (int x = 0; x < W; x++)
            {
                int lo = Math.Max(0, x - r), hi = Math.Min(W - 1, x + r);
                rows[row + x] = prefix[hi + 1] - prefix[lo] > 0;
            }
        }
        var result = new bool[mask.Length];
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++) prefix[y + 1] = prefix[y] + (rows[y * W + x] ? 1 : 0);
            for (int y = 0; y < H; y++)
            {
                int lo = Math.Max(0, y - r), hi = Math.Min(H - 1, y + r);
                result[y * W + x] = prefix[hi + 1] - prefix[lo] > 0;
            }
        }
        return result;
    }

    private static IEnumerable<(int X0, int Y0, int X1, int Y1, long Count)> Components(bool[] mask, int W, int H)
    {
        var seen = new bool[mask.Length];
        var stack = new Stack<int>();
        for (int start = 0; start < mask.Length; start++)
        {
            if (!mask[start] || seen[start]) continue;
            seen[start] = true;
            stack.Push(start);
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            long count = 0;
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                int x = i % W, y = i / W;
                count++;
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
                if (x > 0 && mask[i - 1] && !seen[i - 1]) { seen[i - 1] = true; stack.Push(i - 1); }
                if (x < W - 1 && mask[i + 1] && !seen[i + 1]) { seen[i + 1] = true; stack.Push(i + 1); }
                if (y > 0 && mask[i - W] && !seen[i - W]) { seen[i - W] = true; stack.Push(i - W); }
                if (y < H - 1 && mask[i + W] && !seen[i + W]) { seen[i + W] = true; stack.Push(i + W); }
            }
            yield return (x0, y0, x1, y1, count);
        }
    }

    private static InkRegion Describe(int X0, int Y0, int X1, int Y1, long count, byte[] a, byte[] b, int W, int H,
        int alignment, double scale, (double W, double H) canvas, PdfPageModel actual, PdfPageModel reference)
    {
        int bw = X1 - X0 + 1, bh = Y1 - Y0 + 1;
        int step = Math.Max(1, bw * bh / 4000);
        double sumA = 0, sumB = 0;
        long samples = 0;
        for (int y = Y0; y <= Y1; y++)
        {
            int ay = y - alignment;
            bool inside = ay >= 0 && ay < H;
            for (int x = X0; x <= X1; x += step)
            {
                sumB += b[y * W + x];
                sumA += inside ? a[ay * W + x] : 0;
                samples++;
            }
        }
        double actualInk = sumA / samples / 255, referenceInk = sumB / samples / 255;
        var bounds = new Rect(X0 / scale, Y0 / scale, bw / scale, bh / scale);
        var ourBounds = bounds with { Y = bounds.Y - alignment / scale };

        string where;
        if (bounds.Width > 0.8 * canvas.W && bounds.Height > 0.8 * canvas.H)
        {
            where = "the whole page";
        }
        else
        {
            double cx = bounds.CentreX / Math.Max(1, canvas.W), cy = bounds.CentreY / Math.Max(1, canvas.H);
            string row = cy < 0.33 ? "top" : cy < 0.67 ? "middle" : "bottom";
            string col = cx < 0.33 ? "left" : cx < 0.67 ? "centre" : "right";
            where = row + "-" + col;
        }

        static List<string> TextIn(PdfPageModel page, Rect box) =>
            page.Lines.Where(l => l.Bounds.IntersectionArea(box) > 0.4 * l.Bounds.Area).Select(l => l.Text).Take(6).ToList();

        var kind = Classify(actualInk, referenceInk, bounds, ourBounds, actual, reference);
        return new InkRegion
        {
            Bounds = bounds,
            PageFraction = (double)count / ((long)W * H),
            ActualInk = actualInk,
            ReferenceInk = referenceInk,
            InkGap = actualInk - referenceInk,
            Kind = kind,
            Where = where,
            ReferenceText = TextIn(reference, bounds),
            ActualText = TextIn(actual, ourBounds),
            Summary = SummaryOf(kind),
        };
    }

    private static InkRegionKind Classify(double actualInk, double referenceInk, Rect bounds, Rect ourBounds,
        PdfPageModel actual, PdfPageModel reference)
    {
        double gap = actualInk - referenceInk;
        double gapThreshold = Math.Max(0.06, 0.35 * Math.Max(actualInk, referenceInk));
        if (Math.Abs(gap) <= gapThreshold) return InkRegionKind.Displaced;

        bool missing = gap < 0;
        var (sourcePage, sourceBox) = missing ? (reference, bounds) : (actual, ourBounds);
        var (otherPage, otherBox) = missing ? (actual, ourBounds) : (reference, bounds);

        double thin = Math.Min(bounds.Width, bounds.Height), along = Math.Max(bounds.Width, bounds.Height);
        bool ruleShaped = thin <= 6.0 && along >= 6 * thin;
        static bool HasRule(PdfPageModel page, Rect box) =>
            page.Graphics.Any(g => g.Kind == MarkKind.Rule && g.Bounds.IntersectionArea(box) > 0.25 * g.Bounds.Area);
        if (ruleShaped && HasRule(sourcePage, sourceBox) && !HasRule(otherPage, otherBox))
            return missing ? InkRegionKind.MissingRule : InkRegionKind.ExtraRule;

        static double FillCoverage(PdfPageModel page, Rect box)
        {
            if (box.Area <= 0) return 0;
            double sum = page.Graphics.Where(g => g.Kind == MarkKind.Fill).Sum(g => g.Bounds.IntersectionArea(box));
            return Math.Min(1, sum / box.Area);
        }
        if (FillCoverage(sourcePage, sourceBox) > 0.5 && FillCoverage(otherPage, otherBox) < 0.2)
            return missing ? InkRegionKind.MissingFill : InkRegionKind.ExtraFill;

        return missing ? InkRegionKind.MissingInk : InkRegionKind.ExtraInk;
    }

    /// <summary>Writes <c>page-NNN-actual.png</c>, <c>-reference.png</c> and <c>-diff.png</c> into <paramref name="directory"/>.</summary>
    public static void WriteImages(IS1kdFileSystem fileSystem, string directory, int pageNumber, PdfPageModel actual, PdfPageModel reference, InkPageDiff diff, InkDiffOptions options)
    {
        var canvas = Canvas(actual, reference);
        var ra = InkRaster.Render(actual, options.Dpi, canvas);
        var rb = InkRaster.Render(reference, options.Dpi, canvas);
        fileSystem.CreateDirectory(directory);
        int W = rb.Width, H = rb.Height;
        string name = $"page-{pageNumber:D3}";

        var grayA = new byte[ra.Cells.Length];
        for (int i = 0; i < grayA.Length; i++) grayA[i] = (byte)(255 - ra.Cells[i]);
        PngWriter.WriteGray(fileSystem, Path.Combine(directory, name + "-actual.png"), ra.Width, ra.Height, grayA);
        var grayB = new byte[rb.Cells.Length];
        for (int i = 0; i < grayB.Length; i++) grayB[i] = (byte)(255 - rb.Cells[i]);
        PngWriter.WriteGray(fileSystem, Path.Combine(directory, name + "-reference.png"), W, H, grayB);

        var rgb = new byte[(long)W * H * 3];
        for (int i = 0; i < rb.Cells.Length; i++)
        {
            byte p = (byte)(255 - rb.Cells[i] / 3);
            rgb[i * 3] = rgb[i * 3 + 1] = rgb[i * 3 + 2] = p;
        }
        double scale = rb.Scale;
        static int Clamp(int v, int max) => v < 0 ? 0 : v > max ? max : v;
        foreach (var region in diff.Regions)
        {
            int x0 = Clamp((int)(region.Bounds.Left * scale), W - 1), x1 = Clamp((int)(region.Bounds.Right * scale), W - 1);
            int y0 = Clamp((int)(region.Bounds.Top * scale), H - 1), y1 = Clamp((int)(region.Bounds.Bottom * scale), H - 1);
            for (int y = y0 + 1; y < y1; y++)
                for (int x = x0 + 1; x < x1; x++)
                {
                    long i = ((long)y * W + x) * 3;
                    rgb[i] = (byte)Math.Min(255, rgb[i] + 40);
                    rgb[i + 1] = (byte)Math.Max(0, rgb[i + 1] - 25);
                    rgb[i + 2] = (byte)Math.Max(0, rgb[i + 2] - 25);
                }
            void Red(int x, int y)
            {
                long i = ((long)y * W + x) * 3;
                rgb[i] = 220;
                rgb[i + 1] = 0;
                rgb[i + 2] = 0;
            }
            for (int y = y0; y <= y1; y++) { Red(x0, y); Red(x1, y); }
            for (int x = x0; x <= x1; x++) { Red(x, y0); Red(x, y1); }
        }
        PngWriter.WriteRgb(fileSystem, Path.Combine(directory, name + "-diff.png"), W, H, rgb);
    }
}
