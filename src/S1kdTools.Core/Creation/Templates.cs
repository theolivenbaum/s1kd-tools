// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.IO;

namespace S1kdTools.Creation;

/// <summary>The built-in templates of the <c>new*</c> tools (new-common.md §7) and other built-in data.</summary>
public static class Templates
{
    private const string Dir = "new/templates/";

    /// <summary>The 22 data module schemas, in the order <c>newdm</c> knows them.</summary>
    public static readonly string[] DataModuleSchemas =
    [
        "descript", "proced", "frontmatter", "brex", "brdoc", "appliccrossreftable", "prdcrossreftable",
        "condcrossreftable", "comrep", "process", "ipd", "fault", "checklist", "learning", "container", "crew",
        "sb", "schedul", "wrngdata", "wrngflds", "scocontent", "techrep",
    ];

    /// <summary>Whether a built-in template of that name (without <c>.xml</c>) exists.</summary>
    public static bool Exists(string name) => EmbeddedResources.Exists(Dir + name + ".xml");

    /// <summary>The template's bytes, exactly as dumped.</summary>
    public static byte[] Bytes(string name) => EmbeddedResources.ReadBytes(Dir + name + ".xml");

    /// <summary>The template parsed (whitespace kept).</summary>
    public static XmlDocument Load(string name) => EmbeddedResources.LoadXml(Dir + name + ".xml");

    /// <summary>
    /// Writes templates into an existing directory; false if <paramref name="dir"/> is not a directory.
    /// </summary>
    public static bool Dump(IS1kdFileSystem fileSystem, string dir, params string[] names)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (!fileSystem.DirectoryExists(dir)) return false;
        foreach (var n in names) fileSystem.WriteAllBytes(Path.Combine(dir, n + ".xml"), Bytes(n));
        return true;
    }

    /// <summary>
    /// The template for a custom directory (<c>-%</c>): <c>&lt;dir&gt;/&lt;name&gt;.xml</c>, or null when that file
    /// does not exist. Parse errors propagate.
    /// </summary>
    public static XmlDocument? LoadFrom(IS1kdFileSystem fileSystem, string dir, string name)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        string path = dir + "/" + name + ".xml";
        if (!fileSystem.FileExists(path)) return null;
        return XmlUtils.ReadDoc(fileSystem, path);
    }

    /// <summary>The built-in <c>.dmtypes</c> (XML form) bytes.</summary>
    public static byte[] DmTypesXml => EmbeddedResources.ReadBytes("new/dmtypes.xml");

    /// <summary>The built-in <c>.dmtypes</c> (text form) bytes.</summary>
    public static byte[] DmTypesText => EmbeddedResources.ReadBytes("new/dmtypes.txt");

    /// <summary>The built-in <c>.brexmap</c> bytes.</summary>
    public static byte[] BrexMap => EmbeddedResources.ReadBytes("new/brexmap.xml");

    /// <summary>The built-in <c>.fmtypes</c> (XML form) bytes, as <c>fmgen -,</c> prints them.</summary>
    public static byte[] FmTypesXml => EmbeddedResources.ReadBytes("new/fmtypes.xml");

    /// <summary>The built-in <c>.fmtypes</c> (text form) bytes, as <c>fmgen -.</c> prints them.</summary>
    public static byte[] FmTypesText => EmbeddedResources.ReadBytes("new/fmtypes.txt");
}

/// <summary>DOM edits the <c>new*</c> tools make to a template (new-common.md §9.1).</summary>
public static class TemplateEdit
{
    /// <summary>The first element matched (document order), or null.</summary>
    public static XmlElement? First(XmlNode context, string xpath) => context.SelectSingleNode(xpath) as XmlElement;

    /// <summary>Removes an element, leaving its surrounding whitespace.</summary>
    public static void Remove(XmlNode? node) => node?.ParentNode?.RemoveChild(node);

    /// <summary>Replaces the content of an element with a single text node (an empty string gives <c>&lt;x&gt;&lt;/x&gt;</c>).</summary>
    public static void SetText(XmlElement el, string text)
    {
        while (el.HasChildNodes) el.RemoveChild(el.FirstChild!);
        el.IsEmpty = false;
        el.AppendChild(el.OwnerDocument.CreateTextNode(text));
    }

    /// <summary>Appends a new child element with text content, no whitespace around it.</summary>
    public static XmlElement AppendTextChild(XmlElement parent, string name, string text)
    {
        var child = parent.OwnerDocument.CreateElement(name);
        child.AppendChild(parent.OwnerDocument.CreateTextNode(text));
        parent.AppendChild(child);
        return child;
    }

    /// <summary>Remarks: a <c>simplePara</c> with the text appended to the first <c>remarks</c>, or that element removed.</summary>
    /// <remarks>
    /// An empty (but given) remark gives <c>&lt;simplePara&gt;&lt;/simplePara&gt;</c>, or with
    /// <paramref name="emptyElement"/> <c>&lt;simplePara /&gt;</c> (newdml).
    /// </remarks>
    public static void SetRemarks(XmlDocument doc, string? remarks, bool emptyElement = false)
    {
        var el = First(doc, "//remarks");
        if (el is null) return;
        if (remarks is null) Remove(el);
        else if (emptyElement && remarks.Length == 0) el.AppendChild(doc.CreateElement("simplePara"));
        else AppendTextChild(el, "simplePara", remarks);
    }

    /// <summary>
    /// An enterprise (RPC or originator): <c>enterpriseCode</c> if a code; the name into an existing
    /// <c>enterpriseName</c> or a new one appended.
    /// </summary>
    public static void SetEnterprise(XmlElement el, string? code, string? name, XmlElement? existingName = null)
    {
        if (!string.IsNullOrEmpty(code)) el.SetAttribute("enterpriseCode", code);
        if (!string.IsNullOrEmpty(name))
        {
            if (existingName is not null) SetText(existingName, name);
            else AppendTextChild(el, "enterpriseName", name);
        }
    }
}
