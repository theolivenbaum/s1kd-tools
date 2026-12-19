// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.IO;

namespace S1kdTools;

/// <summary>Reading, writing and addressing XML documents the way every tool does.</summary>
public static class XmlUtils
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>An empty document that preserves whitespace.</summary>
    public static XmlDocument NewDocument() => new() { PreserveWhitespace = true };

    /// <summary>Loads a file of <paramref name="fileSystem"/> (relative paths against its current directory); its base URI is the file's URI.</summary>
    public static XmlDocument ReadDoc(IS1kdFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        return fileSystem.LoadXml(path);
    }

    /// <summary>Parses a string.</summary>
    public static XmlDocument ReadMem(string xml)
    {
        var doc = NewDocument();
        doc.LoadXml(xml);
        return doc;
    }

    /// <summary>Parses a stream; the caller owns it.</summary>
    public static XmlDocument ReadStream(Stream stream)
    {
        var doc = NewDocument();
        doc.Load(stream);
        return doc;
    }

    /// <summary>The writer settings of the shared serialiser.</summary>
    internal static XmlWriterSettings WriterSettings() => new()
    {
        Indent = false,
        Encoding = Utf8NoBom,
        OmitXmlDeclaration = false,
        CloseOutput = false,
        NewLineHandling = NewLineHandling.Replace,
    };

    /// <summary>Serialises <paramref name="doc"/> to <paramref name="stream"/> (not closed).</summary>
    public static void SaveDoc(XmlDocument doc, Stream stream)
    {
        using var writer = XmlWriter.Create(stream, WriterSettings());
        doc.Save(writer);
        writer.Flush();
    }

    /// <summary>Serialises <paramref name="doc"/> to the file <paramref name="path"/> of <paramref name="fileSystem"/> (created or truncated).</summary>
    public static void SaveDoc(XmlDocument doc, IS1kdFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        var bytes = ToBytes(doc);
        fileSystem.WriteAllBytes(path, bytes);
    }

    /// <summary>The serialised bytes.</summary>
    public static byte[] ToBytes(XmlDocument doc)
    {
        using var ms = new MemoryStream();
        SaveDoc(doc, ms);
        return ms.ToArray();
    }

    /// <summary>The serialised document as a string.</summary>
    public static string ToXmlString(XmlDocument doc) => Utf8NoBom.GetString(ToBytes(doc));

    /// <summary>The first node (document order) matched by <paramref name="xpath"/>.</summary>
    public static XmlNode? XPathFirstNode(XmlDocument? doc, XmlNode? context, string xpath)
    {
        XmlNode? ctx = context ?? doc;
        if (ctx is null) return null;
        var nodes = ctx.SelectNodes(xpath);
        if (nodes is null || nodes.Count == 0) return null;
        return nodes[0];
    }

    /// <summary>The value of the first node matched by <paramref name="xpath"/>.</summary>
    public static string? XPathFirstValue(XmlDocument? doc, XmlNode? context, string xpath)
    {
        var node = XPathFirstNode(doc, context, xpath);
        if (node is null) return null;
        return node.Value ?? node.InnerText;
    }

    /// <summary>The path of <paramref name="node"/>, as the tools and the editor address nodes.</summary>
    public static string XPathOf(XmlNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.NodeType == XmlNodeType.Document) return "/";

        var steps = new List<string>();
        XmlNode? current = node;

        while (current is not null && current.NodeType != XmlNodeType.Document)
        {
            if (current is XmlAttribute attr)
            {
                steps.Add("@" + attr.Name);
                current = attr.OwnerElement;
                if (current is null) break;
                continue;
            }

            string name = current.NodeType switch
            {
                XmlNodeType.Element => current.Name,
                XmlNodeType.Text => "text()",
                XmlNodeType.Comment => "comment()",
                XmlNodeType.ProcessingInstruction => "processing-instruction()",
                _ => current.Name,
            };

            var parent = current.ParentNode;
            int position = 1;

            if (parent is not null)
            {
                for (var sib = current.PreviousSibling; sib is not null; sib = sib.PreviousSibling)
                {
                    if (sib.NodeType != current.NodeType) continue;
                    if (current.NodeType == XmlNodeType.Element && sib.Name != current.Name) continue;
                    position++;
                }
            }

            steps.Add(name + "[" + position.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]");

            if (parent is null) break;
            current = parent;
        }

        steps.Reverse();
        return "/" + string.Join("/", steps);
    }

    /// <summary>Removes every element whose <c>change</c> (else <c>changeType</c>) is <c>delete</c>.</summary>
    public static void RemoveDeleteElements(XmlDocument doc)
    {
        if (doc.DocumentElement is { } root) RemoveDeleted(root);
    }

    private static void RemoveDeleted(XmlElement element)
    {
        string change = element.GetAttribute("change");
        if (change.Length == 0) change = element.GetAttribute("changeType");

        if (change == "delete")
        {
            element.ParentNode?.RemoveChild(element);
            return;
        }

        var children = element.ChildNodes.OfType<XmlElement>().ToList();
        foreach (var child in children) RemoveDeleted(child);
    }
}
