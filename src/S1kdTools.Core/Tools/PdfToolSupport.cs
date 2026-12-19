// SPDX-License-Identifier: MIT

using System.Text;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>What pdfdiff and pdfdump share: which load failures are reported, and where output goes.</summary>
internal static class PdfToolSupport
{
    /// <summary>
    /// The exceptions reported as <c>ERROR: {message}</c> (exit 2). Besides the I/O, invalid-operation and
    /// not-supported exceptions the original reports, this includes PdfPig's format exception for a file
    /// that is not a PDF, which the original leaves unhandled (a crash, exit 134): a deliberate fix.
    /// </summary>
    public static bool IsLoadError(Exception e) =>
        e is IOException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException
            or UglyToad.PdfPig.Core.PdfDocumentFormatException;

    /// <summary>Writes <paramref name="text"/> to the file (directories created, no newline added) or to stdout plus a newline.</summary>
    public static void Emit(string text, string? path, ToolIO io)
    {
        if (path is null)
        {
            io.Out.Write(text);
            io.Out.Write('\n');
            return;
        }
        WriteFile(io, path, text);
    }

    /// <summary>Writes UTF-8 without BOM, creating parent directories.</summary>
    public static void WriteFile(ToolIO io, string path, string text)
    {
        string? dir = Path.GetDirectoryName(io.FileSystem.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) io.FileSystem.CreateDirectory(dir);
        io.FileSystem.WriteAllText(path, text, new UTF8Encoding(false));
    }
}
