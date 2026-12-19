// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Xsl;

using S1kdTools.IO;

namespace S1kdTools;

public static partial class Instance
{
    private static readonly string[] CirTypes =
    [
        "accessPointRepository", "applicRepository", "cautionRepository", "circuitBreakerRepository",
        "controlIndicatorRepository", "enterpriseRepository", "functionalItemRepository", "einlist",
        "partRepository", "illustratedPartsCatalog", "supplyRepository", "toolRepository",
        "warningRepository", "zoneRepository", "hazardRepository", "terminologyRepository",
        // Not in the reference program (REVIEW-rules F16). A functionalPhysicalAreaRepository has no
        // stylesheet: its references occur only inside other CIRs and have no content to fill in.
        "supplyRqmtRepository",
    ];

    /// <summary>The CIR type of <paramref name="cir"/> (the name of its type element; see <see cref="ResolveCir(XmlDocument, XmlNode, XmlDocument, bool, string?)"/>).</summary>
    public static string? CirTypeOf(XmlDocument cir) => CirTypeNode(cir)?.Name;

    /// <summary>The CIR types with a built-in resolution stylesheet.</summary>
    public static IReadOnlyCollection<string> SupportedCirTypes { get; } = CirTypes;

    /// <summary>The embedded resource of the built-in stylesheet for <paramref name="cirType"/>, or null.</summary>
    public static string? GetCirXslResource(string cirType) =>
        Array.IndexOf(CirTypes, cirType) >= 0 ? "instance/" + cirType + ".xsl" : null;

    /// <summary>The text of the built-in stylesheet for <paramref name="cirType"/>, or null.</summary>
    public static string? DumpCirXsl(string cirType)
    {
        var res = GetCirXslResource(cirType);
        return res is null ? null : EmbeddedResources.ReadText(res);
    }

    private static readonly ConcurrentDictionary<string, XslCompiledTransform> BuiltinXsl = new(StringComparer.Ordinal);

    /// <summary>A compiled built-in stylesheet from the embedded resources.</summary>
    internal static XslCompiledTransform BuiltinTransform(string resource) =>
        BuiltinXsl.GetOrAdd(resource, r =>
        {
            var xsl = new XslCompiledTransform();
            using var s = EmbeddedResources.Open(r) ?? throw new FileNotFoundException(r);
            using var reader = XmlReader.Create(s);
            xsl.Load(reader);
            return xsl;
        });

    /// <summary>Compiles stylesheet text.</summary>
    internal static XslCompiledTransform CompileXsl(string text)
    {
        var xsl = new XslCompiledTransform();
        using var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
        xsl.Load(reader);
        return xsl;
    }

    /// <summary>Runs <paramref name="xsl"/> over <paramref name="input"/> into a new whitespace-preserving document.</summary>
    internal static XmlDocument Transform(XslCompiledTransform xsl, XmlDocument input, XsltArgumentList? args = null)
    {
        var result = XmlUtils.NewDocument();
        using (var writer = result.CreateNavigator()!.AppendChild())
        {
            xsl.Transform(input, args, writer);
        }
        return result;
    }

    /// <summary>Builds <c>&lt;mux&gt;</c> holding copies of the given roots.</summary>
    internal static XmlDocument Mux(params XmlNode?[] roots)
    {
        var mux = XmlUtils.NewDocument();
        var m = mux.CreateElement("mux");
        mux.AppendChild(m);
        foreach (var r in roots)
            if (r is not null) m.AppendChild(mux.ImportNode(r, true));
        return mux;
    }

    /// <summary>Replaces the root element of <paramref name="doc"/> with the first element of the result's mux.</summary>
    internal static void ReplaceRootFromMux(XmlDocument doc, XmlDocument result)
    {
        var mux = result.DocumentElement;
        if (mux is null || doc.DocumentElement is null) return;
        var first = ChildElements(mux).FirstOrDefault();
        if (first is null) return;
        doc.ReplaceChild(doc.ImportNode(first, true), doc.DocumentElement);
    }

    /// <summary>The element whose name is the CIR's type.</summary>
    internal static XmlElement? CirTypeNode(XmlDocument cir)
    {
        foreach (var e in Descendants(cir))
        {
            if (e.ParentNode is XmlElement p && p.Name == "content"
                && (e.Name is "commonRepository" or "techRepository" or "techrep") && HasElementChild(e))
                return ChildElements(e).Last();
            if (e.Name == "illustratedPartsCatalog" && e.ParentNode is XmlElement p2 && p2.Name == "content")
                return e;
        }
        return cir.DocumentElement;
    }

    /// <summary>Resolves references to <paramref name="cir"/> in <paramref name="dm"/>.</summary>
    public static bool ResolveCir(XmlDocument dm, XmlNode defs, XmlDocument cir, bool addSource, string? customXslText = null)
    {
        XslCompiledTransform? xsl = customXslText is null ? null : CompileXsl(customXslText);
        return ResolveCir(dm, defs, cir, addSource, xsl);
    }

    internal static bool ResolveCir(XmlDocument dm, XmlNode defs, XmlDocument cir, bool addSource, XslCompiledTransform? customXsl)
    {
        if (cir.DocumentElement is null || dm.DocumentElement is null) return false;

        var content = FirstDescendant(cir, "content");
        var group = FirstDescendant(cir, "referencedApplicGroup");
        if (content is not null && group is not null) StripApplic(defs, group, content);

        var typeNode = CirTypeNode(cir);
        if (typeNode is null) return false;

        var xsl = customXsl;
        if (xsl is null)
        {
            var res = GetCirXslResource(typeNode.Name);
            if (res is null) return false;
            xsl = BuiltinTransform(res);
        }

        var result = Transform(xsl, Mux(dm.DocumentElement, cir.DocumentElement));
        ReplaceRootFromMux(dm, result);

        if (addSource && FirstDescendant(dm, "idstatus") is null)
        {
            var ident = FirstDescendant(cir, "dmIdent");
            var security = FirstDescendant(dm, "security");
            if (ident is not null && security is not null)
            {
                var rsi = dm.CreateElement("repositorySourceDmIdent");
                foreach (XmlNode c in ident.ChildNodes) rsi.AppendChild(dm.ImportNode(c, true));
                security.ParentNode!.InsertBefore(rsi, security);
            }
        }
        return true;
    }

    /// <summary>Whether the file is a CIR (holds a commonRepository, techRepository or techrep).</summary>
    public static bool IsCir(IS1kdFileSystem fileSystem, string path)
    {
        try
        {
            var doc = XmlUtils.ReadDoc(fileSystem, path);
            return Descendants(doc).Any(e => e.Name is "commonRepository" or "techRepository" or "techrep");
        }
        catch (Exception e) when (e is XmlException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
