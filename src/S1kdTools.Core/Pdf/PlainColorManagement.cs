// SPDX-License-Identifier: MIT

using XRay.Pdf.Graphics;

namespace S1kdTools.Pdf;

/// <summary>
/// The package's colour management, but with DeviceCMYK to RGB as red = (1 − c)(1 − k) and so on: the
/// colours a page model reports are for comparing two documents, not a simulation of a printing process.
/// </summary>
internal sealed class PlainColorManagement : IColorManagement
{
    /// <inheritdoc/>
    public IColorConverter CreateConverter(PdfColorSpace source, ColorConversion conversion)
        => source.Family == PdfColorSpaceFamily.DeviceCmyk && conversion.Target == DeviceColorModel.Rgb
            ? new CmykToRgb()
            : ManagedColorManagement.Classic.CreateConverter(source, conversion);

    private sealed class CmykToRgb : IColorConverter
    {
        public int InputCount => 4;

        public int OutputCount => 3;

        public void Convert(ReadOnlySpan<float> source, Span<float> destination, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float light = 1 - Math.Clamp(source[4 * i + 3], 0, 1);
                for (int c = 0; c < 3; c++)
                    destination[3 * i + c] = (1 - Math.Clamp(source[4 * i + c], 0, 1)) * light;
            }
        }
    }
}
