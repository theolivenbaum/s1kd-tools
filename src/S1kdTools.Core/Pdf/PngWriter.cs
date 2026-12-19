// SPDX-License-Identifier: MIT

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

using S1kdTools.IO;

namespace S1kdTools.Pdf;

/// <summary>Minimal 8-bit PNG output: greyscale or RGB, one IDAT, no filtering.</summary>
public static class PngWriter
{
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Writes a greyscale PNG file (its directory is created).</summary>
    public static void WriteGray(IS1kdFileSystem fileSystem, string path, int width, int height, byte[] pixels) => Write(fileSystem, path, width, height, pixels, 0, 1);

    /// <summary>Writes an RGB PNG file (its directory is created).</summary>
    public static void WriteRgb(IS1kdFileSystem fileSystem, string path, int width, int height, byte[] pixels) => Write(fileSystem, path, width, height, pixels, 2, 3);

    /// <summary>Writes a greyscale PNG to a stream (not closed).</summary>
    public static void WriteGray(Stream output, int width, int height, byte[] pixels) => Write(output, width, height, pixels, 0, 1);

    /// <summary>Writes an RGB PNG to a stream (not closed).</summary>
    public static void WriteRgb(Stream output, int width, int height, byte[] pixels) => Write(output, width, height, pixels, 2, 3);

    private static void Write(IS1kdFileSystem fileSystem, string path, int width, int height, byte[] pixels, byte colourType, int bytesPerPixel)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        string? dir = Path.GetDirectoryName(fileSystem.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) fileSystem.CreateDirectory(dir);
        using var file = fileSystem.Create(path);
        Write(file, width, height, pixels, colourType, bytesPerPixel);
    }

    private static void Write(Stream file, int width, int height, byte[] pixels, byte colourType, int bytesPerPixel)
    {
        file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(0), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4), (uint)height);
        ihdr[8] = 8;
        ihdr[9] = colourType;
        WriteChunk(file, "IHDR", ihdr);

        int stride = width * bytesPerPixel;
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        {
            for (int y = 0; y < height; y++)
            {
                z.WriteByte(0);
                z.Write(pixels, y * stride, stride);
            }
        }
        WriteChunk(file, "IDAT", compressed.ToArray());
        WriteChunk(file, "IEND", []);
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(len, (uint)data.Length);
        s.Write(len);
        var typeBytes = Encoding.ASCII.GetBytes(type);
        s.Write(typeBytes);
        s.Write(data);
        uint crc = 0xFFFFFFFF;
        foreach (byte b in typeBytes) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        foreach (byte b in data) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        crc ^= 0xFFFFFFFF;
        BinaryPrimitives.WriteUInt32BigEndian(len, crc);
        s.Write(len);
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
