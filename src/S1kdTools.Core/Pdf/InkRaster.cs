// SPDX-License-Identifier: MIT

namespace S1kdTools.Pdf;

/// <summary>
/// A page as an 8-bit ink grid (0 bare paper, 255 solid black). Synthetic: each mark's measured box is
/// painted as a uniform block, so different font programs at the same metrics make no difference.
/// </summary>
public sealed class InkRaster
{
    /// <summary>A cell at or above this level counts as inked.</summary>
    public const byte InkThreshold = 24;

    private InkRaster(byte[] cells, int width, int height, double scale, double pageWidth, double pageHeight)
    {
        Cells = cells;
        Width = width;
        Height = height;
        Scale = scale;
        PageWidth = pageWidth;
        PageHeight = pageHeight;
    }

    /// <summary>Row-major cells.</summary>
    public byte[] Cells { get; }
    public int Width { get; }
    public int Height { get; }

    /// <summary>Cells per point.</summary>
    public double Scale { get; }
    public double PageWidth { get; }
    public double PageHeight { get; }

    public static InkRaster Render(PdfPageModel page, double dpi = 144.0, (double W, double H)? canvas = null)
    {
        double scale = dpi / 72;
        var (cw, ch) = canvas ?? (page.Width, page.Height);
        int w = Math.Max(1, (int)Math.Ceiling(cw * scale));
        int h = Math.Max(1, (int)Math.Ceiling(ch * scale));
        var raster = new InkRaster(new byte[(long)w * h], w, h, scale, cw, ch);
        foreach (var g in page.Graphics)
            raster.Paint(g.Bounds, g.Darkness, g.Kind == MarkKind.Rule ? 1.0 : 0.0);
        foreach (var line in page.Lines)
        {
            double intensity = PdfExtractor.DarknessOf(line.Color) * 0.45;
            foreach (var word in line.Words)
                raster.Paint(word.Bounds, intensity, 0.5);
        }
        return raster;
    }

    private void Paint(Rect r, double intensity, double minExtent)
    {
        if (intensity <= 0) return;
        double x0 = r.Left * Scale, y0 = r.Top * Scale, x1 = r.Right * Scale, y1 = r.Bottom * Scale;
        if (x1 - x0 < minExtent)
        {
            double mid = (x0 + x1) / 2;
            x0 = mid - minExtent / 2;
            x1 = mid + minExtent / 2;
        }
        if (y1 - y0 < minExtent)
        {
            double mid = (y0 + y1) / 2;
            y0 = mid - minExtent / 2;
            y1 = mid + minExtent / 2;
        }
        int cx0 = Math.Max(0, (int)Math.Floor(x0)), cx1 = Math.Min(Width - 1, (int)Math.Ceiling(x1) - 1);
        int cy0 = Math.Max(0, (int)Math.Floor(y0)), cy1 = Math.Min(Height - 1, (int)Math.Ceiling(y1) - 1);
        for (int cy = cy0; cy <= cy1; cy++)
        {
            double coverY = Math.Min(cy + 1, y1) - Math.Max(cy, y0);
            if (coverY <= 0) continue;
            int row = cy * Width;
            for (int cx = cx0; cx <= cx1; cx++)
            {
                double coverX = Math.Min(cx + 1, x1) - Math.Max(cx, x0);
                if (coverX <= 0) continue;
                int add = (int)Math.Round(intensity * coverX * coverY * 255);
                if (add <= 0) continue;
                int v = Cells[row + cx] + add;
                Cells[row + cx] = (byte)Math.Min(255, v);
            }
        }
    }

    public long InkCells()
    {
        long n = 0;
        foreach (byte b in Cells) if (b >= InkThreshold) n++;
        return n;
    }

    public double InkCoverage() => (double)InkCells() / Cells.Length;

    public int[] RowProfile()
    {
        var profile = new int[Height];
        for (int y = 0; y < Height; y++)
        {
            int n = 0, row = y * Width;
            for (int x = 0; x < Width; x++) if (Cells[row + x] >= InkThreshold) n++;
            profile[y] = n;
        }
        return profile;
    }

    public double ToPoints(int cells) => cells / Scale;
}
