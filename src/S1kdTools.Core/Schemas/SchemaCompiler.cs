// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Schema;
using S1kdTools.IO;

namespace S1kdTools.Schemas;

/// <summary>The outcome of finding and compiling a schema.</summary>
/// <param name="Set">The compiled schema; null when it could not be found or compiled.</param>
/// <param name="Reason">Why <paramref name="Set"/> is null (<c>schema is not locally resolvable</c>, or the compiler's message).</param>
/// <param name="Source">Where it came from: the provider's URI, or the file's full path.</param>
public sealed record SchemaLoadResult(XmlSchemaSet? Set, string? Reason, string? Source);

/// <summary>
/// Finds the schema a location names and compiles it, through the options' schema provider and
/// file system — never the network, never the disk directly. A location is looked up:
/// <list type="number">
/// <item>as a file of the file system (relative paths: beside the citing document when its base URI
/// is a file of that file system, then against the current directory); a <c>file:</c> URI as its path;</item>
/// <item>any other absolute URI — the http URLs objects cite — through the schema provider (by default
/// the embedded official S1000D schemas);</item>
/// <item>if the provider does not have it and <c>fileNameFallback</c> is set, as the URL's file name in
/// the current directory (validate's rule for schemas kept beside the objects).</item>
/// </list>
/// A schema's own imports and includes resolve the same way: <c>file:</c> ones from the file system,
/// others through the provider; <c>http://www.w3.org/2001/xml.xsd</c> is always answered locally.
/// Schemas from the provider are compiled once per provider; those from files once per compiler.
/// </summary>
public sealed class SchemaCompiler
{
    private static readonly ConditionalWeakTable<IS1kdSchemaProvider, ConcurrentDictionary<string, Lazy<SchemaLoadResult>>> ProviderCache = new();

    private readonly IS1kdFileSystem _fs;
    private readonly IS1kdSchemaProvider _provider;
    private readonly ConcurrentDictionary<string, Lazy<SchemaLoadResult>> _files = new(StringComparer.Ordinal);

    /// <summary>A compiler over the options' file system and schema provider.</summary>
    public SchemaCompiler(S1kdToolsOptions? options = null)
    {
        _fs = options.GetFileSystem();
        _provider = options.GetSchemas();
    }

    /// <summary>The file system schema files are read from.</summary>
    public IS1kdFileSystem FileSystem => _fs;

    /// <summary>The provider asked for URLs.</summary>
    public IS1kdSchemaProvider Provider => _provider;

    /// <summary>Finds and compiles the schema <paramref name="location"/> names (see the class remarks).</summary>
    public SchemaLoadResult Load(string location, string? documentBaseUri = null, bool fileNameFallback = false)
    {
        ArgumentNullException.ThrowIfNull(location);
        location = location.Trim();
        if (location.Length == 0) return new SchemaLoadResult(null, "no schema location", null);

        // 1. a file of the file system
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.Scheme.Length > 1)
        {
            if (uri.IsFile)
            {
                string? p = _fs.PathOf(uri);
                return p is not null && _fs.FileExists(p) ? FromFile(p) : NotFound;
            }
        }
        else
        {
            if (_fs.PathOf(documentBaseUri) is { } docPath && FileSystemExtensions.DirectoryOf(docPath) is { } own)
            {
                string beside = own.TrimEnd('/', '\\') + "/" + location;
                if (_fs.FileExists(beside)) return FromFile(beside);
            }
            return _fs.FileExists(location) ? FromFile(location) : NotFound;
        }

        if (_fs.FileExists(location)) return FromFile(location);

        // 2. the provider
        var cache = ProviderCache.GetValue(_provider, _ => new ConcurrentDictionary<string, Lazy<SchemaLoadResult>>(StringComparer.Ordinal));
        var fromProvider = cache.GetOrAdd(uri.AbsoluteUri, _ => new Lazy<SchemaLoadResult>(() => CompileFromProvider(uri), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
        if (fromProvider.Set is not null || fromProvider.Reason != NotFound.Reason) return fromProvider;

        // 3. the URL's file name in the current directory
        if (fileNameFallback)
        {
            string last = uri.Segments.Length > 0 ? Uri.UnescapeDataString(uri.Segments[^1]) : "";
            if (last.Length > 0 && !last.EndsWith('/') && _fs.FileExists(last)) return FromFile(last);
        }
        return NotFound;
    }

    /// <summary>The compiled schema <paramref name="doc"/> declares in <c>xsi:noNamespaceSchemaLocation</c>, or null.</summary>
    public XmlSchemaSet? For(XmlDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        string location = doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", "http://www.w3.org/2001/XMLSchema-instance") ?? "";
        return location.Length == 0 ? null : Load(location, doc.BaseURI).Set;
    }

    private static readonly SchemaLoadResult NotFound = new(null, "schema is not locally resolvable", null);

    private SchemaLoadResult FromFile(string path)
    {
        string full = _fs.GetFullPath(path);
        return _files.GetOrAdd(full, f => new Lazy<SchemaLoadResult>(() => CompileFile(f), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private SchemaLoadResult CompileFile(string full)
    {
        try
        {
            using var stream = _fs.OpenRead(full);
            return new SchemaLoadResult(Compile(stream, _fs.UriOf(full).AbsoluteUri), null, full);
        }
        catch (Exception e) when (e is XmlSchemaException or XmlException or IOException or UnauthorizedAccessException)
        {
            return new SchemaLoadResult(null, e.Message, full);
        }
    }

    private SchemaLoadResult CompileFromProvider(Uri uri)
    {
        Stream? stream;
        try { stream = _provider.Open(uri); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new SchemaLoadResult(null, e.Message, uri.AbsoluteUri); }
        if (stream is null) return NotFound;
        try
        {
            using (stream)
                return new SchemaLoadResult(Compile(stream, uri.AbsoluteUri), null, uri.AbsoluteUri);
        }
        catch (Exception e) when (e is XmlSchemaException or XmlException or IOException or UnauthorizedAccessException)
        {
            return new SchemaLoadResult(null, e.Message, uri.AbsoluteUri);
        }
    }

    private XmlSchemaSet Compile(Stream stream, string baseUri)
    {
        var set = new XmlSchemaSet { XmlResolver = new ImportResolver(_fs, _provider) };
        using (var reader = XmlReader.Create(stream, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore }, baseUri))
            set.Add(null, reader);
        set.Compile();
        return set;
    }

    /// <summary>
    /// Imports and includes: <c>file:</c> URIs from the file system, others from the provider, the
    /// <c>xml:</c> namespace schema locally; anything else is not resolved (null, which the schema
    /// compiler reports as a warning and skips).
    /// </summary>
    private sealed class ImportResolver(IS1kdFileSystem fs, IS1kdSchemaProvider provider) : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri.AbsoluteUri == S1000DSchemas.XmlNamespaceSchemaLocation)
                return provider.Open(absoluteUri) ?? S1000DSchemas.Default.Open(absoluteUri);
            if (absoluteUri.IsFile)
            {
                string? p = fs.PathOf(absoluteUri);
                return p is not null && fs.FileExists(p) ? fs.OpenRead(p) : null;
            }
            return provider.Open(absoluteUri);
        }
    }
}
