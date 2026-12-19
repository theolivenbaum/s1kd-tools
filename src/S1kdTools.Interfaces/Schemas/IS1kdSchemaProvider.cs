// SPDX-License-Identifier: MIT

namespace S1kdTools.Schemas;

/// <summary>
/// Where the XML schemas CSDB objects cite come from. An object names its schema in
/// <c>xsi:noNamespaceSchemaLocation</c>, for S1000D an http URL such as
/// <c>http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd</c>; the library never fetches
/// it, it asks a provider. The schemas' own imports (<c>xlink.xsd</c>, <c>rdf.xsd</c>, …) are
/// resolved against that URL and asked for the same way.
///
/// The default provider is the official S1000D schemas embedded in the <c>S1kdTools.Schemas</c>
/// package. Providers compose: a project with schemas of its own puts its provider first.
/// </summary>
public interface IS1kdSchemaProvider
{
    /// <summary>
    /// Opens the schema at the absolute <paramref name="location"/>, or returns null when this
    /// provider does not have it. The caller disposes the stream.
    /// </summary>
    Stream? Open(Uri location);
}
