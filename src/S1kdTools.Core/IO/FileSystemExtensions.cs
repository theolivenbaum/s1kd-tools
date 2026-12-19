// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.IO;

/// <summary>The <c>File.ReadAll…</c>/<c>WriteAll…</c> conveniences, and URIs, over any <see cref="IS1kdFileSystem"/>.</summary>
public static class FileSystemExtensions
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>A file's bytes.</summary>
    public static byte[] ReadAllBytes(this IS1kdFileSystem fs, string path)
    {
        using var s = fs.OpenRead(path);
        if (s is MemoryStream { } m && m.Position == 0) return m.ToArray();
        using var copy = new MemoryStream();
        s.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>A file's text: UTF-8 unless a byte-order mark says otherwise (as <c>File.ReadAllText</c>).</summary>
    public static string ReadAllText(this IS1kdFileSystem fs, string path)
    {
        using var s = fs.OpenRead(path);
        using var reader = new StreamReader(s, Utf8NoBom, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>A file's lines (as <c>File.ReadAllLines</c>).</summary>
    public static string[] ReadAllLines(this IS1kdFileSystem fs, string path)
    {
        using var s = fs.OpenRead(path);
        using var reader = new StreamReader(s, Utf8NoBom, detectEncodingFromByteOrderMarks: true);
        var lines = new List<string>();
        string? line;
        while ((line = reader.ReadLine()) is not null) lines.Add(line);
        return lines.ToArray();
    }

    /// <summary>Creates or truncates a file with <paramref name="bytes"/>.</summary>
    public static void WriteAllBytes(this IS1kdFileSystem fs, string path, byte[] bytes)
    {
        using var s = fs.Create(path);
        s.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Creates or truncates a file with <paramref name="text"/> as UTF-8 without a byte-order mark (as <c>File.WriteAllText</c>).</summary>
    public static void WriteAllText(this IS1kdFileSystem fs, string path, string text) =>
        fs.WriteAllBytes(path, Utf8NoBom.GetBytes(text));

    /// <summary>Creates or truncates a file with <paramref name="text"/> in <paramref name="encoding"/> (its preamble written, as <c>File.WriteAllText</c>).</summary>
    public static void WriteAllText(this IS1kdFileSystem fs, string path, string text, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        using var s = fs.Create(path);
        var preamble = encoding.GetPreamble();
        if (preamble.Length > 0) s.Write(preamble, 0, preamble.Length);
        var bytes = encoding.GetBytes(text);
        s.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Copies a file's content (as <c>File.Copy</c>; <paramref name="overwrite"/> false throws when the target exists).</summary>
    public static void CopyFile(this IS1kdFileSystem fs, string source, string destination, bool overwrite = false)
    {
        if (!overwrite && fs.FileExists(destination)) throw new IOException($"The file '{destination}' already exists.");
        var bytes = fs.ReadAllBytes(source);
        fs.WriteAllBytes(destination, bytes);
    }

    /// <summary>
    /// The <c>file:</c> URI of a path of this file system (its full path), used as the base URI of
    /// the documents and stylesheets read from it so their relative references resolve back into it
    /// (<see cref="FileSystemXmlResolver"/>, <see cref="PathOf"/>).
    /// </summary>
    public static Uri UriOf(this IS1kdFileSystem fs, string path)
    {
        string full = fs.GetFullPath(path);
        if (full.StartsWith('/')) return new Uri("file://" + string.Concat(full.Split('/').Select((seg, i) => (i == 0 ? "" : "/") + Uri.EscapeDataString(seg))));
        return new Uri(full);
    }

    /// <summary>The path of this file system a <c>file:</c> URI stands for; null for any other URI.</summary>
    public static string? PathOf(this IS1kdFileSystem fs, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !uri.IsFile) return null;
        if (fs is PhysicalFileSystem { Root: null }) return uri.LocalPath;
        return Uri.UnescapeDataString(uri.AbsolutePath);
    }

    /// <summary>The path a base-URI string stands for (<see cref="PathOf(IS1kdFileSystem, Uri?)"/>); null when it is not a <c>file:</c> URI.</summary>
    public static string? PathOf(this IS1kdFileSystem fs, string? uri) =>
        !string.IsNullOrEmpty(uri) && Uri.TryCreate(uri, UriKind.Absolute, out var u) ? fs.PathOf(u) : null;

    /// <summary>The directory part of a path (as <c>Path.GetDirectoryName</c>, for both separators); null for a root.</summary>
    public static string? DirectoryOf(string path) => Path.GetDirectoryName(path);

    /// <summary>
    /// Reads an XML document from the file system exactly as <c>XmlDocument.Load(path)</c> reads one
    /// from disk (whitespace preserved; the internal DTD subset parsed; no external DTD or entity
    /// is read), with the file's URI as its base URI.
    /// </summary>
    public static XmlDocument LoadXml(this IS1kdFileSystem fs, string path)
    {
        var doc = XmlUtils.NewDocument();
        var uri = fs.UriOf(path);
        doc.XmlResolver = new MainDocumentResolver(fs, uri);
        doc.Load(uri.AbsoluteUri);
        doc.XmlResolver = null;
        return doc;
    }

    /// <summary>
    /// The resolver <see cref="LoadXml"/> gives the document while it loads: the document itself is
    /// read from the file system; an external DTD subset or external entity is answered as empty,
    /// which is what loading with no resolver does.
    /// </summary>
    private sealed class MainDocumentResolver(IS1kdFileSystem fs, Uri main) : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri == main || absoluteUri.AbsoluteUri == main.AbsoluteUri)
                return fs.OpenRead(fs.PathOf(absoluteUri) ?? throw new FileNotFoundException($"Could not find file '{absoluteUri}'."));
            return new MemoryStream([]);
        }
    }
}
