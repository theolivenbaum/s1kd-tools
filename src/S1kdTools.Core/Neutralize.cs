// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

namespace S1kdTools;

/// <summary>
/// IETP-neutral metadata (<c>s1kd-neutralize</c>): XLink attributes, an RDF/Dublin Core description and,
/// optionally, the S1000D dm/pm namespaces — or their removal. Each step is one of the built-in
/// stylesheets under <c>Resources/neutralize/</c>, run over the document; the result is a new document
/// (no DOCTYPE, nothing outside the root element).
/// </summary>
public static class Neutralizer
{
    private static readonly Lazy<XslCompiledTransform> XLink = new(() => Load("xlink.xsl"));
    private static readonly Lazy<XslCompiledTransform> Rdf = new(() => Load("rdf.xsl"));
    private static readonly Lazy<XslCompiledTransform> Namespace = new(() => Load("namespace.xsl"));
    private static readonly Lazy<XslCompiledTransform> Delete = new(() => Load("delete.xsl"));

    private static XslCompiledTransform Load(string name)
    {
        var xslt = new XslCompiledTransform();
        using var stream = EmbeddedResources.Open("neutralize/" + name)
            ?? throw new FileNotFoundException($"No embedded resource 'neutralize/{name}'.");
        using var reader = XmlReader.Create(stream);
        xslt.Load(reader);
        return xslt;
    }

    /// <summary>Adds neutral metadata: XLink, then RDF, then (with <paramref name="namespaces"/>) the dm/pm namespaces.</summary>
    public static XmlDocument Neutralize(XmlDocument doc, bool namespaces = false)
    {
        var result = Apply(XLink.Value, doc);
        result = Apply(Rdf.Value, result);
        if (namespaces) result = Apply(Namespace.Value, result);
        return result;
    }

    /// <summary>Removes neutral metadata.</summary>
    public static XmlDocument RemoveNeutralMetadata(XmlDocument doc) => Apply(Delete.Value, doc);

    private static XmlDocument Apply(XslCompiledTransform xslt, XmlDocument doc)
    {
        using var ms = new MemoryStream();
        var settings = xslt.OutputSettings!.Clone();
        settings.OmitXmlDeclaration = true;
        settings.Indent = false;
        using (var writer = XmlWriter.Create(ms, settings))
            xslt.Transform(doc, null, writer);
        ms.Position = 0;
        return XmlUtils.ReadStream(ms);
    }
}
