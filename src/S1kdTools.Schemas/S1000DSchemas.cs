// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace S1kdTools.Schemas;

/// <summary>
/// The official flat XML schemas of every S1000D issue hosted at s1000d.org, embedded in this
/// assembly. As an <see cref="IS1kdSchemaProvider"/> it answers the locations CSDB objects cite,
/// <c>http://www.s1000d.org/S1000D_&lt;issue&gt;/xml_schema_flat/&lt;name&gt;.xsd</c> (also over https and
/// without <c>www.</c>; the issue folder, <c>xml_schema_flat</c> and the file name are matched
/// ignoring case), the schemas' relative imports (which resolve to the same folder), and the W3C
/// schema of the <c>xml:</c> namespace imported as <c>http://www.w3.org/2001/xml.xsd</c>, answered
/// with a local declaration of the four <c>xml:</c> attributes. Nothing is fetched from the network.
///
/// Each issue's files are unpacked on first use and kept; the instance is thread-safe.
/// The schema files are copyright ASD and the other S1000D organisations: see <see cref="Notice"/>.
/// </summary>
public sealed class S1000DSchemas : IS1kdSchemaProvider
{
    private const string ResourcePrefix = "S1kdTools.Schemas/";

    /// <summary>The location the S1000D schemas import the <c>xml:</c> namespace schema from.</summary>
    public const string XmlNamespaceSchemaLocation = "http://www.w3.org/2001/xml.xsd";

    /// <summary>The schema folder of every embedded issue, as it appears in the URLs: <c>2-3</c>, <c>3-0</c>, <c>4-0</c>, <c>4-0-1</c>, <c>4-1</c>, <c>4-2</c>, <c>5-0</c>, <c>6</c>, <c>7</c>.</summary>
    public static IReadOnlyList<string> Issues { get; } = ["2-3", "3-0", "4-0", "4-0-1", "4-1", "4-2", "5-0", "6", "7"];

    /// <summary>The shared instance.</summary>
    public static S1000DSchemas Default { get; } = new();

    private static readonly Assembly Assembly = typeof(S1000DSchemas).Assembly;
    private readonly ConcurrentDictionary<string, Lazy<IReadOnlyDictionary<string, byte[]>>> _issues = new(StringComparer.Ordinal);

    /// <summary>
    /// The copyright notices of the schema files and the licence of this package's code
    /// (the package's <c>NOTICE.md</c>).
    /// </summary>
    public static string Notice => _notice.Value;

    private static readonly Lazy<string> _notice = new(() =>
    {
        using var s = Assembly.GetManifestResourceStream(ResourcePrefix + "NOTICE.md");
        if (s is null) return "";
        using var reader = new StreamReader(s, new UTF8Encoding(false));
        return reader.ReadToEnd();
    });

    /// <summary>The URL objects cite for schema <paramref name="name"/> (e.g. <c>proced.xsd</c>) of <paramref name="issue"/> (e.g. <c>7</c>, <c>4-2</c>).</summary>
    public static Uri LocationOf(string issue, string name)
    {
        ArgumentNullException.ThrowIfNull(issue);
        ArgumentNullException.ThrowIfNull(name);
        return new Uri($"http://www.s1000d.org/S1000D_{issue}/xml_schema_flat/{name}");
    }

    /// <summary>
    /// Whether <paramref name="location"/> is an s1000d.org flat-schema URL of an embedded issue;
    /// gives the issue (as in <see cref="Issues"/>) and the file name as written.
    /// </summary>
    public static bool TryParseLocation(Uri location, out string issue, out string name)
    {
        issue = name = "";
        if (location is null || !location.IsAbsoluteUri) return false;
        if (location.Scheme is not ("http" or "https")) return false;
        string host = location.Host.ToLowerInvariant();
        if (host is not ("www.s1000d.org" or "s1000d.org")) return false;
        var segments = location.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString).ToArray();
        if (segments.Length != 3) return false;
        if (!segments[0].StartsWith("S1000D_", StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.Equals(segments[1], "xml_schema_flat", StringComparison.OrdinalIgnoreCase)) return false;
        string folder = segments[0]["S1000D_".Length..];
        string? known = Issues.FirstOrDefault(i => string.Equals(i, folder, StringComparison.OrdinalIgnoreCase));
        if (known is null || segments[2].Length == 0) return false;
        issue = known;
        name = segments[2];
        return true;
    }

    /// <summary>The file names of an issue's flat schemas, in ordinal order; empty for an issue not embedded.</summary>
    public IReadOnlyList<string> Files(string issue)
    {
        var files = Load(issue);
        return files is null ? [] : files.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
    }

    /// <summary>The bytes of one schema file (<paramref name="name"/> matched ignoring case), or null.</summary>
    public byte[]? GetBytes(string issue, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var files = Load(issue);
        if (files is null) return null;
        if (files.TryGetValue(name, out var exact)) return exact;
        foreach (var (key, value) in files)
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return value;
        return null;
    }

    /// <summary>Opens one schema file, or returns null.</summary>
    public Stream? Open(string issue, string name) =>
        GetBytes(issue, name) is { } bytes ? new MemoryStream(bytes, writable: false) : null;

    /// <inheritdoc />
    public Stream? Open(Uri location)
    {
        ArgumentNullException.ThrowIfNull(location);
        if (location.IsAbsoluteUri && location.AbsoluteUri == XmlNamespaceSchemaLocation)
            return new MemoryStream(Encoding.UTF8.GetBytes(XmlNamespaceSchema), writable: false);
        return TryParseLocation(location, out string issue, out string name) ? Open(issue, name) : null;
    }

    private IReadOnlyDictionary<string, byte[]>? Load(string issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        string? known = Issues.FirstOrDefault(i => string.Equals(i, issue, StringComparison.OrdinalIgnoreCase));
        if (known is null) return null;
        return _issues.GetOrAdd(known, k => new Lazy<IReadOnlyDictionary<string, byte[]>>(() => Unpack(k), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    private static IReadOnlyDictionary<string, byte[]> Unpack(string issue)
    {
        using var resource = Assembly.GetManifestResourceStream(ResourcePrefix + "S1000D_" + issue + ".bin")
            ?? throw new InvalidOperationException($"The schemas of S1000D issue {issue} are missing from {Assembly.GetName().Name}.");
        int kind = resource.ReadByte();
        using Stream data = kind switch
        {
            'B' => new BrotliStream(resource, CompressionMode.Decompress, leaveOpen: true),
            'D' => new DeflateStream(resource, CompressionMode.Decompress, leaveOpen: true),
            _ => throw new InvalidDataException($"Unknown schema blob format for S1000D issue {issue}."),
        };
        using var reader = new BinaryReader(data, new UTF8Encoding(false));
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        while (true)
        {
            int nameLength;
            try { nameLength = reader.ReadInt32(); }
            catch (EndOfStreamException) { break; }
            string name = Encoding.UTF8.GetString(reader.ReadBytes(nameLength));
            int length = reader.ReadInt32();
            files[name] = reader.ReadBytes(length);
        }
        return files;
    }

    /// <summary>
    /// A declaration of the <c>xml:</c> namespace's attributes, answering the
    /// <c>http://www.w3.org/2001/xml.xsd</c> import of the S1000D schemas locally.
    /// </summary>
    private const string XmlNamespaceSchema = """
        <?xml version="1.0"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://www.w3.org/XML/1998/namespace" xml:lang="en">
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
}
