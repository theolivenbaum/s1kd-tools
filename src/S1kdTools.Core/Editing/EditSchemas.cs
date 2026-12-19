// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Text;
using System.Xml;
using System.Xml.Schema;

namespace S1kdTools.Editing;

/// <summary>
/// Where the editor finds the schema an object declares, so that what it offers to insert is what
/// that schema allows. An object names its schema in <c>xsi:noNamespaceSchemaLocation</c>; the
/// S1000D ones are URLs (<c>http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd</c>) that
/// are never fetched. A location is resolved to a local file: a file path or <c>file:</c> URI as
/// given (relative ones against the object's own directory), else under each of
/// <see cref="Directories"/>, trying the URL's path from the issue folder down to the bare file
/// name — so a directory can be a mirror of the site (<c>S1000D_7/xml_schema_flat/…</c>, the layout
/// of <c>specs/s1000d/schemas</c>) or one issue's flat folder. Compiled schemas are cached.
/// </summary>
public static class EditSchemas
{
    private static readonly object Gate = new();
    private static readonly List<string> Dirs = InitialDirectories();
    private static readonly ConcurrentDictionary<string, Lazy<XmlSchemaSet?>> Compiled = new(StringComparer.Ordinal);

    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    /// <summary>
    /// The directories searched for schemas, in order. Initially the entries of the environment
    /// variable <c>S1KD_SCHEMAS</c> (separated by the platform's path separator).
    /// </summary>
    public static IReadOnlyList<string> Directories
    {
        get { lock (Gate) return Dirs.ToList(); }
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            lock (Gate)
            {
                Dirs.Clear();
                Dirs.AddRange(value.Where(d => !string.IsNullOrWhiteSpace(d)));
                Located.Clear();
            }
        }
    }

    /// <summary>The compiled schema <paramref name="doc"/> declares, or null when none can be found or compiled.</summary>
    public static XmlSchemaSet? For(XmlDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        string location = doc.DocumentElement?.GetAttribute("noNamespaceSchemaLocation", XsiNamespace) ?? "";
        if (location.Length == 0) return null;
        string key = location + "\n" + doc.BaseURI;
        if (!Located.TryGetValue(key, out string? file))
            Located[key] = file = Locate(location, doc.BaseURI);
        return file is null ? null : Load(file);
    }

    private static readonly ConcurrentDictionary<string, string?> Located = new(StringComparer.Ordinal);

    /// <summary>The local file a schema location stands for, or null.</summary>
    public static string? Locate(string location, string? baseUri = null) => Locate(location, baseUri, Directories);

    internal static string? Locate(string location, string? baseUri, IReadOnlyList<string> directories)
    {
        if (string.IsNullOrWhiteSpace(location)) return null;
        location = location.Trim();

        if (Uri.TryCreate(location, UriKind.Absolute, out var uri))
        {
            if (uri.IsFile)
            {
                if (File.Exists(uri.LocalPath)) return Path.GetFullPath(uri.LocalPath);
            }
            else
            {
                var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                    .Select(Uri.UnescapeDataString).ToArray();
                if (segments.Length > 0 && FromDirectories(directories, segments) is { } found) return found;
            }
            return null;
        }

        // A relative path: against the object's directory, then as given, then under the directories.
        if (DirectoryOf(baseUri) is { } own)
        {
            string beside = Path.Combine(own, location);
            if (File.Exists(beside)) return Path.GetFullPath(beside);
        }
        if (File.Exists(location)) return Path.GetFullPath(location);
        return FromDirectories(directories, location.Split('/', '\\', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? FromDirectories(IReadOnlyList<string> directories, string[] segments)
    {
        foreach (var dir in directories)
        {
            for (int skip = 0; skip < segments.Length; skip++)
            {
                string candidate = Path.Combine([dir, .. segments[skip..]]);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }
        }
        return null;
    }

    private static string? DirectoryOf(string? baseUri)
    {
        if (string.IsNullOrEmpty(baseUri)) return null;
        if (!Uri.TryCreate(baseUri, UriKind.Absolute, out var uri) || !uri.IsFile) return null;
        return Path.GetDirectoryName(uri.LocalPath);
    }

    /// <summary>Compiles the schema file (once per path); null when it does not compile.</summary>
    internal static XmlSchemaSet? Load(string file) =>
        Compiled.GetOrAdd(Path.GetFullPath(file), f => new Lazy<XmlSchemaSet?>(() => Compile(f), LazyThreadSafetyMode.ExecutionAndPublication)).Value;

    private static XmlSchemaSet? Compile(string file)
    {
        try
        {
            var set = new XmlSchemaSet { XmlResolver = new LocalSchemaResolver() };
            using (var reader = XmlReader.Create(file, new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore }))
                set.Add(null, reader);
            set.Compile();
            return set;
        }
        catch (Exception e) when (e is XmlSchemaException or XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<string> InitialDirectories()
    {
        string? env = Environment.GetEnvironmentVariable("S1KD_SCHEMAS");
        if (string.IsNullOrWhiteSpace(env)) return [];
        return env.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    /// <summary>
    /// Local files only. The W3C schema of the <c>xml:</c> namespace, which S1000D schemas import by
    /// its http URL, is answered with the four attribute declarations it holds.
    /// </summary>
    private sealed class LocalSchemaResolver : XmlUrlResolver
    {
        private const string XmlNamespaceSchema = """
            <?xml version="1.0"?>
            <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/XML/1998/namespace">
              <xs:attribute name="lang">
                <xs:simpleType>
                  <xs:union memberTypes="xs:language">
                    <xs:simpleType>
                      <xs:restriction base="xs:string">
                        <xs:enumeration value=""/>
                      </xs:restriction>
                    </xs:simpleType>
                  </xs:union>
                </xs:simpleType>
              </xs:attribute>
              <xs:attribute name="space">
                <xs:simpleType>
                  <xs:restriction base="xs:NCName">
                    <xs:enumeration value="default"/>
                    <xs:enumeration value="preserve"/>
                  </xs:restriction>
                </xs:simpleType>
              </xs:attribute>
              <xs:attribute name="base" type="xs:anyURI"/>
              <xs:attribute name="id" type="xs:ID"/>
              <xs:attributeGroup name="specialAttrs">
                <xs:attribute ref="xml:base"/>
                <xs:attribute ref="xml:lang"/>
                <xs:attribute ref="xml:space"/>
                <xs:attribute ref="xml:id"/>
              </xs:attributeGroup>
            </xs:schema>
            """;

        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            if (absoluteUri.AbsoluteUri == "http://www.w3.org/2001/xml.xsd")
                return new MemoryStream(Encoding.UTF8.GetBytes(XmlNamespaceSchema));
            if (!absoluteUri.IsFile) throw new FileNotFoundException($"Schemas are only read from local files: {absoluteUri}");
            return base.GetEntity(absoluteUri, role, ofObjectToReturn);
        }
    }
}
