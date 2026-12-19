// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace S1kdTools;

/// <summary>A NOTATION declaration of the internal DTD subset.</summary>
public sealed record NotationDecl(string Name, string? PublicId, string? SystemId);

/// <summary>An external general ENTITY declaration of the internal DTD subset.</summary>
public sealed record EntityDecl(string Name, string SystemId, string? Notation);

/// <summary>The internal DTD subset split into the declarations this library manages and everything else.</summary>
public sealed class DtdDecls
{
    public List<NotationDecl> Notations { get; } = [];
    public List<EntityDecl> Entities { get; } = [];
    public string Preamble { get; set; } = "";
    public bool HasNotation(string name) => Notations.Any(n => n.Name == name);
}

/// <summary>ICN entity and notation declarations.</summary>
public static partial class Icn
{
    [GeneratedRegex("""^NOTATION\s+(\S+)\s+SYSTEM\s+(?:"([^"]*)"|'([^']*)')\s*$""", RegexOptions.Singleline)]
    private static partial Regex NotationSystem();

    [GeneratedRegex("""^NOTATION\s+(\S+)\s+PUBLIC\s+(?:"([^"]*)"|'([^']*)')(?:\s+(?:"([^"]*)"|'([^']*)'))?\s*$""", RegexOptions.Singleline)]
    private static partial Regex NotationPublic();

    [GeneratedRegex("""^NOTATION\s+([^\s>]+)\s*$""", RegexOptions.Singleline)]
    private static partial Regex NotationBare();

    [GeneratedRegex("""^ENTITY\s+([^\s%][^\s]*)\s+SYSTEM\s+(?:"([^"]*)"|'([^']*)')(?:\s+NDATA\s+(\S+))?\s*$""", RegexOptions.Singleline)]
    private static partial Regex EntitySystem();

    private static string? Pick(Group a, Group b) => a.Success ? a.Value : b.Success ? b.Value : null;

    /// <summary>Splits the document's internal subset into declarations and preamble.</summary>
    public static DtdDecls ParseInternalSubset(XmlDocument doc, out string dtdName)
    {
        var doctype = doc.DocumentType;
        dtdName = doctype?.Name ?? doc.DocumentElement?.Name ?? "doc";

        var decls = new DtdDecls();
        string subset = doctype?.InternalSubset ?? "";
        var preamble = new StringBuilder();
        int i = 0;

        while (i < subset.Length)
        {
            int start = subset.IndexOf("<!", i, StringComparison.Ordinal);
            if (start < 0)
            {
                preamble.Append(subset, i, subset.Length - i);
                break;
            }

            preamble.Append(subset, i, start - i);
            int end = subset.IndexOf('>', start);
            if (end < 0)
            {
                preamble.Append(subset, start, subset.Length - start);
                break;
            }

            string whole = subset[start..(end + 1)];
            string body = subset[(start + 2)..end];
            Match m;

            if ((m = NotationSystem().Match(body)).Success)
                decls.Notations.Add(new NotationDecl(m.Groups[1].Value, null, Pick(m.Groups[2], m.Groups[3])));
            else if ((m = NotationPublic().Match(body)).Success)
                decls.Notations.Add(new NotationDecl(m.Groups[1].Value, Pick(m.Groups[2], m.Groups[3]), Pick(m.Groups[4], m.Groups[5])));
            else if ((m = NotationBare().Match(body)).Success)
                decls.Notations.Add(new NotationDecl(m.Groups[1].Value, null, null));
            else if ((m = EntitySystem().Match(body)).Success)
                decls.Entities.Add(new EntityDecl(m.Groups[1].Value, Pick(m.Groups[2], m.Groups[3]) ?? "", m.Groups[4].Success ? m.Groups[4].Value : null));
            else
                preamble.Append(whole);

            i = end + 1;
        }

        decls.Preamble = preamble.ToString();
        return decls;
    }

    /// <summary>Rebuilds the internal subset from <paramref name="decls"/> and puts it on the document.</summary>
    public static void ApplyInternalSubset(XmlDocument doc, string dtdName, DtdDecls decls)
    {
        var sb = new StringBuilder("\n");
        string pre = decls.Preamble.Trim('\n', '\r');
        if (!string.IsNullOrWhiteSpace(decls.Preamble)) sb.Append(pre).Append('\n');

        foreach (var n in decls.Notations)
        {
            if (n.PublicId is not null)
            {
                sb.Append("<!NOTATION ").Append(n.Name).Append(" PUBLIC \"").Append(n.PublicId).Append('"');
                if (n.SystemId is not null) sb.Append(" \"").Append(n.SystemId).Append('"');
                sb.Append(">\n");
            }
            else
            {
                sb.Append("<!NOTATION ").Append(n.Name).Append(" SYSTEM \"").Append(n.SystemId ?? "").Append("\">\n");
            }
        }

        foreach (var e in decls.Entities)
        {
            sb.Append("<!ENTITY ").Append(e.Name).Append(" SYSTEM \"").Append(e.SystemId).Append('"');
            if (e.Notation is not null) sb.Append(" NDATA ").Append(e.Notation);
            sb.Append(">\n");
        }

        var old = doc.DocumentType;
        var created = doc.CreateDocumentType(dtdName, old?.PublicId, old?.SystemId, sb.ToString());

        if (old is not null)
            doc.ReplaceChild(created, old);
        else if (doc.DocumentElement is { } root)
            doc.InsertBefore(created, root);
        else
            doc.AppendChild(created);
    }

    /// <summary>Declares a notation unless one of that name exists.</summary>
    public static void AddNotation(XmlDocument doc, string? name, string? pubId, string? sysId)
    {
        if (name is null) return;
        var decls = ParseInternalSubset(doc, out string dtdName);
        if (decls.HasNotation(name)) return;
        decls.Notations.Add(new NotationDecl(name, pubId, sysId));
        ApplyInternalSubset(doc, dtdName, decls);
    }

    /// <summary>Declares the ICN file <paramref name="path"/> as an unparsed entity (and its notation).</summary>
    public static void AddIcn(XmlDocument doc, string path, bool fullpath)
    {
        string baseName = BaseName(path);
        int dot = baseName.IndexOf('.');
        string ident = dot < 0 ? baseName : baseName[..dot];
        string? notation = dot < 0 || dot == baseName.Length - 1 ? null : baseName[(dot + 1)..];

        var decls = ParseInternalSubset(doc, out string dtdName);

        if (notation is not null && !decls.HasNotation(notation))
            decls.Notations.Add(new NotationDecl(notation, null, notation));

        decls.Entities.RemoveAll(e => e.Name == ident);
        decls.Entities.Add(new EntityDecl(ident, fullpath ? path : baseName, notation));

        ApplyInternalSubset(doc, dtdName, decls);
    }

    /// <summary>The document serialised with its (possibly rebuilt) DOCTYPE.</summary>
    public static string SerializeWithDtd(XmlDocument doc)
    {
        var doctype = doc.DocumentType;
        if (doctype is null) return XmlUtils.ToXmlString(doc);

        var decl = doc.FirstChild as XmlDeclaration;
        string version = decl?.Version is { Length: > 0 } v ? v : "1.0";
        string encoding = decl?.Encoding is { Length: > 0 } e ? e : "utf-8";

        var sb = new StringBuilder();
        sb.Append("<?xml version=\"").Append(version).Append("\" encoding=\"").Append(encoding).Append("\"?>\n");
        sb.Append("<!DOCTYPE ").Append(doctype.Name);
        if (doctype.PublicId is not null)
            sb.Append(" PUBLIC \"").Append(doctype.PublicId).Append("\" \"").Append(doctype.SystemId).Append('"');
        else if (doctype.SystemId is not null)
            sb.Append(" SYSTEM \"").Append(doctype.SystemId).Append('"');
        if (!string.IsNullOrEmpty(doctype.InternalSubset))
            sb.Append(" [").Append(doctype.InternalSubset).Append(']');
        sb.Append(">\n");
        if (doc.DocumentElement is { } root) sb.Append(root.OuterXml);
        return sb.ToString();
    }

    /// <summary>POSIX basename, on <c>/</c> only.</summary>
    public static string BaseName(string path)
    {
        if (path.Length == 0) return path;
        string trimmed = path.TrimEnd('/');
        if (trimmed.Length == 0) return "/";
        int slash = trimmed.LastIndexOf('/');
        return slash < 0 ? trimmed : trimmed[(slash + 1)..];
    }
}
