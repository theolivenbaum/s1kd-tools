// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>Conventions shared by the tools: list files, reading objects, writing documents.</summary>
public static class CliCommon
{
    /// <summary>The paths in a list: each line up to its first TAB or CR; empty paths skipped.</summary>
    public static List<string> ReadList(TextReader reader)
    {
        var paths = new List<string>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            int cut = line.IndexOfAny(['\t', '\r']);
            string path = cut < 0 ? line : line[..cut];
            if (path.Length > 0) paths.Add(path);
        }
        return paths;
    }

    /// <summary>Reads the list file <paramref name="path"/> (<c>-</c>: stdin); null when it cannot be opened.</summary>
    public static List<string>? ReadListFile(string path, ToolIO io)
    {
        try
        {
            if (path == "-")
            {
                using var stdin = io.StdinText();
                return ReadList(stdin);
            }
            using var reader = new StreamReader(io.FileSystem.OpenRead(path), new UTF8Encoding(false));
            return ReadList(reader);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Loads an object: a path, or <c>-</c> for stdin. Throws the parser's or the file system's exception.</summary>
    public static XmlDocument LoadXml(string path, ToolIO io)
    {
        if (path == "-")
        {
            using var stdin = io.OpenStdin();
            return XmlUtils.ReadStream(stdin);
        }
        return XmlUtils.ReadDoc(io.FileSystem, path);
    }

    /// <summary>Whether an exception is one that reading an object can raise.</summary>
    public static bool IsReadError(Exception e) =>
        e is XmlException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException;

    /// <summary>Writes a document to a text writer exactly as the shared serialiser produces it.</summary>
    public static void WriteXml(TextWriter writer, XmlDocument doc) => writer.Write(XmlUtils.ToXmlString(doc));

    /// <summary>Runs a shell command, inheriting the standard streams; returns its exit code.</summary>
    public static int Shell(string command, ToolIO io)
    {
        io.Out.Flush();
        io.Err.Flush();
        var psi = new System.Diagnostics.ProcessStartInfo("/bin/sh")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        // The command runs on the machine's disk: in the file system's current directory when that has one there.
        if (!ReferenceEquals(io.FileSystem, PhysicalFileSystem.Default) && io.FileSystem.GetPhysicalPath(io.FileSystem.CurrentDirectory) is { } cwd)
            psi.WorkingDirectory = cwd;
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add(command);
        using var process = System.Diagnostics.Process.Start(psi);
        if (process is null) return 127;
        var stderr = process.StandardError.ReadToEndAsync();
        string stdout = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        io.Out.Write(stdout);
        io.Err.Write(stderr.Result);
        return process.ExitCode;
    }
}
