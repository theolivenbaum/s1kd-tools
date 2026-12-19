// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.IO;

/// <summary>
/// An <see cref="XmlResolver"/> that reads <c>file:</c> URIs from an <see cref="IS1kdFileSystem"/>
/// and nothing else: stylesheet imports, <c>document()</c> and schema includes of files read from
/// that file system resolve back into it, and no other URI (http, …) is ever fetched — those throw
/// <see cref="FileNotFoundException"/>.
/// </summary>
public sealed class FileSystemXmlResolver(IS1kdFileSystem fileSystem) : XmlResolver
{
    private readonly IS1kdFileSystem _fs = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));

    /// <inheritdoc />
    public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
    {
        if (baseUri is null || !baseUri.IsAbsoluteUri)
        {
            string rel = relativeUri ?? "";
            if (Uri.TryCreate(rel, UriKind.Absolute, out var abs) && abs.Scheme.Length > 1) return abs;
            return new Uri(_fs.UriOf(_fs.CurrentDirectory + "/"), rel);
        }
        return new Uri(baseUri, relativeUri ?? "");
    }

    /// <inheritdoc />
    public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
    {
        ArgumentNullException.ThrowIfNull(absoluteUri);
        string? path = _fs.PathOf(absoluteUri);
        if (path is null) throw new FileNotFoundException($"Only files are read: {absoluteUri}", absoluteUri.OriginalString);
        return _fs.OpenRead(path);
    }
}
