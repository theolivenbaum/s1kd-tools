// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Xml;
using System.Xml.Xsl;
using S1kdTools.IO;

namespace S1kdTools.Creation;

/// <summary>
/// Converts a new Issue 7 object to an older issue of S1000D (new-common.md §10), with this
/// library's own stylesheets (<c>Resources/new/downissue/</c>).
/// </summary>
public static class DownIssue
{
    private static readonly ConcurrentDictionary<string, XslCompiledTransform> Cache = new();

    /// <summary>The stylesheet for an issue, or null for Issue 7 (nothing to do).</summary>
    public static string? StylesheetName(S1000dIssue issue) => issue switch
    {
        S1000dIssue.Issue70 => null,
        S1000dIssue.Issue60 or S1000dIssue.Issue50 => "base.xsl",
        S1000dIssue.Issue42 or S1000dIssue.Issue41 => "v4x.xsl",
        S1000dIssue.Issue40 => "v40.xsl",
        S1000dIssue.Issue30 => "v30.xsl",
        S1000dIssue.Issue23 => "v23.xsl",
        S1000dIssue.Issue22 => "v22.xsl",
        S1000dIssue.Issue21 => "v21.xsl",
        _ => "v20.xsl",
    };

    private static XslCompiledTransform Compile(string name, string dir = "new/downissue/") => Cache.GetOrAdd(dir + name, _ =>
    {
        string n = name;
        var resources = ResourceResolvers.Embedded(dir);
        using var stream = resources.Open(n) ?? throw new FileNotFoundException($"No down-issue stylesheet '{n}'.", n);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(stream, settings, ResourceXmlResolver.OpaqueBaseUri + n);
        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.Default, new ResourceXmlResolver(resources));
        return xslt;
    });

    /// <summary>
    /// The transformed document: a fresh document holding only the result (no prolog). Throws
    /// <see cref="XslTransformException"/> where the transformation cannot build its result (a learn
    /// code down-issued to 3.0 or older, new-common.md §10.7).
    /// </summary>
    public static XmlDocument Transform(XmlDocument doc, S1000dIssue issue) => Transform(doc, issue, false);

    private static XmlDocument Transform(XmlDocument doc, S1000dIssue issue, bool dropEmptyText)
    {
        string? name = StylesheetName(issue);
        if (name is null) return doc;
        var xslt = Compile(name);
        var args = new XsltArgumentList();
        args.AddParam("prefix", "", issue.SchemaPrefix());
        var result = XmlUtils.NewDocument();
        using (var writer = result.CreateNavigator()!.AppendChild())
        {
            xslt.Transform(doc, args, writer);
        }
        if (dropEmptyText) DropEmptyText(result);
        return result;
    }

    /// <summary>
    /// A transformation's output has no empty text nodes (an element whose only content was set to
    /// the empty string comes out <c>&lt;x /&gt;</c>, as the reference's output does).
    /// </summary>
    private static void DropEmptyText(XmlDocument doc)
    {
        foreach (var t in doc.SelectNodes("//text()")!.OfType<XmlText>().Where(t => t.Value?.Length == 0).ToList())
        {
            var parent = t.ParentNode;
            parent?.RemoveChild(t);
            if (parent is XmlElement el && !el.HasChildNodes) el.IsEmpty = true;
        }
    }

    /// <summary>
    /// Down-issues in place by re-rooting (newpm, newupf, new-common.md §9.2): the transformed root
    /// replaces the document element; the prolog and any trailing whitespace are kept.
    /// </summary>
    public static void Reroot(XmlDocument doc, S1000dIssue issue)
    {
        if (issue == S1000dIssue.Issue70) return;
        ReplaceRoot(doc, Transform(doc, issue, true));
    }

    /// <summary>Sorts a DML's entries (newdml.md §4.7) in place, re-rooting the document.</summary>
    public static void SortDml(XmlDocument doc)
    {
        var result = XmlUtils.NewDocument();
        using (var writer = result.CreateNavigator()!.AppendChild())
        {
            Compile("dml-sort.xsl", "new/").Transform(doc, null, writer);
        }
        DropEmptyText(result);
        ReplaceRoot(doc, result);
    }

    private static void ReplaceRoot(XmlDocument doc, XmlDocument result)
    {
        if (result.DocumentElement is null || doc.DocumentElement is null) return;
        doc.ReplaceChild(doc.ImportNode(result.DocumentElement, true), doc.DocumentElement);
    }

    /// <summary>The issue's default BREX set into the first <c>brexDmRef</c> (new-common.md §6.2); no-op when it has none.</summary>
    public static void SetDefaultBrex(XmlDocument doc, string? brexCode)
    {
        if (brexCode is null) return;
        var code = DmCodeParsers.ParseNewdm(brexCode);
        if (code is null) return;
        if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) code.ApplyTo(el);
    }

    /// <summary>
    /// At the current issue (no down-issue step) the issue's default BREX replaces the template's
    /// <c>brexDmRef</c> only when that names an S1000D default BREX (<c>S1000D-?-04-10-0301-00A-022A-D</c>),
    /// so a custom template referencing a project BREX keeps it. S1000D Issue 7 Chap 4.10.3: the default
    /// BREX of an issue is identified by its system difference code.
    /// </summary>
    public static void RefreshDefaultBrex(XmlDocument doc, string? brexCode)
    {
        if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is not { } el) return;
        string A(string n) => el.GetAttribute(n);
        bool isDefault = A("modelIdentCode") == "S1000D" && A("systemCode") == "04" && A("subSystemCode") == "1"
            && A("subSubSystemCode") == "0" && A("assyCode") == "0301" && A("disassyCode") == "00"
            && A("disassyCodeVariant") == "A" && A("infoCode") == "022" && A("infoCodeVariant") == "A"
            && A("itemLocationCode") == "D";
        if (isDefault) SetDefaultBrex(doc, brexCode);
    }
}

/// <summary>Where a new object is written (new-common.md §8).</summary>
public static class NewOutput
{
    /// <summary>
    /// The path for a generated name and an optional <c>-@</c>: inside an existing directory
    /// (<c>&lt;dir&gt;/&lt;name&gt;</c>, the directory exactly as given), else the <c>-@</c> path itself.
    /// </summary>
    public static string Resolve(IS1kdFileSystem fileSystem, string generatedName, string? outPath)
    {
        if (outPath is null) return generatedName;
        if (fileSystem.DirectoryExists(outPath)) return outPath + "/" + generatedName;
        return outPath;
    }
}
