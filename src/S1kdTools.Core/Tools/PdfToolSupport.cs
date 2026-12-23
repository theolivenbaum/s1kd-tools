// SPDX-License-Identifier: MIT

using System.Text;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>What pdfdiff and pdfdump share: which load failures are reported, and where output goes.</summary>
internal static class PdfToolSupport
{
    /// <summary>
    /// The exceptions reported as <c>ERROR: {message}</c> (exit 2). Besides the I/O, invalid-operation and
    /// not-supported exceptions the original reports, this includes X-Ray.Pdf's: a file that is not a PDF
    /// (which the original leaves unhandled, a crash with exit 134: a deliberate fix) and one that needs
    /// a password or a certificate. Encryption it does not know is a <see cref="NotSupportedException"/>.
    /// </summary>
    public static bool IsLoadError(Exception e) =>
        e is IOException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException
            or XRay.Pdf.Diagnostics.DiagnosticException or XRay.Pdf.Security.PdfPasswordException
            or XRay.Pdf.Security.PdfCertificateException;

    /// <summary>What to print for one of them. X-Ray.Pdf names the broken structure of a file; what that means comes first.</summary>
    public static string LoadErrorMessage(Exception e) =>
        e is XRay.Pdf.Diagnostics.DiagnosticException ? $"not a PDF file, or too damaged to read ({e.Message})" : e.Message;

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
