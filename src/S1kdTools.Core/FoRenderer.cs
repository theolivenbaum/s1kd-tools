using System.Text;
using System.Xml;
using System.Xml.Xsl;
using Fop.Render.Pdf;
using Fop.Render.Text;

namespace S1kdTools;

/// <summary>The presentation formats FOP.Sharp can produce.</summary>
public enum RenderFormat
{
    /// <summary>PDF (the default).</summary>
    Pdf,

    /// <summary>Plain UTF-8 text.</summary>
    Text,

    /// <summary>GitHub-flavoured Markdown.</summary>
    Markdown,

    /// <summary>A semantic HTML5 document.</summary>
    Html,
}

/// <summary>
/// Lays out XSL-FO with <a href="https://www.nuget.org/packages/FOP.Sharp">FOP.Sharp</a> (the C# port of Apache FOP):
/// PDF, plain text, Markdown or HTML. The library half of <c>s1kd-render</c>; the command line lives in the CLI.
/// </summary>
public static class FoRenderer
{
    private const string FoNs = "http://www.w3.org/1999/XSL/Format";

    /// <summary>
    /// Merge several XSL-FO documents into one renderable document. The first
    /// document is the base; every subsequent document contributes its
    /// <c>fo:page-sequence</c>es (appended in order) and any page masters not
    /// already present (matched by <c>master-name</c>), plus its bookmark-tree
    /// entries. A single input is returned unchanged.
    /// </summary>
    public static XmlDocument MergeFo(IReadOnlyList<XmlDocument> foDocs)
    {
        ArgumentNullException.ThrowIfNull(foDocs);
        if (foDocs.Count == 0)
        {
            throw new ArgumentException("No FO documents to merge.", nameof(foDocs));
        }
        if (foDocs.Count == 1)
        {
            return foDocs[0];
        }

        XmlDocument baseDoc = foDocs[0];
        XmlElement root = baseDoc.DocumentElement
            ?? throw new XmlException("XSL-FO document has no root element.");

        XmlNode? masterSet = Child(root, "layout-master-set");
        var seenMasters = new HashSet<string>(StringComparer.Ordinal);
        if (masterSet != null)
        {
            foreach (XmlNode m in masterSet.ChildNodes)
            {
                string? name = (m as XmlElement)?.GetAttribute("master-name");
                if (!string.IsNullOrEmpty(name))
                {
                    seenMasters.Add(name);
                }
            }
        }

        XmlNode? bookmarkTree = Child(root, "bookmark-tree");

        for (int i = 1; i < foDocs.Count; i++)
        {
            XmlElement? other = foDocs[i].DocumentElement;
            if (other == null)
            {
                continue;
            }

            // Fold in any page masters this document defines that the base lacks.
            XmlNode? otherMasters = Child(other, "layout-master-set");
            if (otherMasters != null && masterSet != null)
            {
                foreach (XmlNode m in otherMasters.ChildNodes)
                {
                    string? name = (m as XmlElement)?.GetAttribute("master-name");
                    if (name != null && !seenMasters.Add(name))
                    {
                        continue; // a master of this name already exists; assume identical
                    }
                    masterSet.AppendChild(baseDoc.ImportNode(m, true));
                }
            }

            // Append the document's bookmarks (after the master set, before flows).
            XmlNode? otherBookmarks = Child(other, "bookmark-tree");
            if (otherBookmarks != null)
            {
                if (bookmarkTree == null)
                {
                    bookmarkTree = baseDoc.ImportNode(otherBookmarks, true);
                    root.InsertAfter(bookmarkTree, masterSet);
                }
                else
                {
                    foreach (XmlNode bm in otherBookmarks.ChildNodes)
                    {
                        bookmarkTree.AppendChild(baseDoc.ImportNode(bm, true));
                    }
                }
            }

            // Append every page-sequence so the documents render back to back.
            foreach (XmlNode seq in ChildList(other, "page-sequence"))
            {
                root.AppendChild(baseDoc.ImportNode(seq, true));
            }
        }

        return baseDoc;
    }

    private static XmlNode? Child(XmlNode parent, string localName)
    {
        foreach (XmlNode n in parent.ChildNodes)
        {
            if (n.NodeType == XmlNodeType.Element && n.LocalName == localName && n.NamespaceURI == FoNs)
            {
                return n;
            }
        }
        return null;
    }

    private static List<XmlNode> ChildList(XmlNode parent, string localName)
    {
        var list = new List<XmlNode>();
        foreach (XmlNode n in parent.ChildNodes)
        {
            if (n.NodeType == XmlNodeType.Element && n.LocalName == localName && n.NamespaceURI == FoNs)
            {
                list.Add(n);
            }
        }
        return list;
    }

    /// <summary>An FO document as UTF-8 bytes, positioned at the start.</summary>
    public static MemoryStream SerializeFo(XmlDocument fo)
    {
        var ms = new MemoryStream();
        using (XmlWriter writer = XmlWriter.Create(ms, new XmlWriterSettings
        {
            CloseOutput = false,
            Encoding = new UTF8Encoding(false),
        }))
        {
            fo.Save(writer);
        }
        ms.Position = 0;
        return ms;
    }

    /// <summary>
    /// Render an XSL-FO document (read from <paramref name="foInput"/>) to the
    /// requested format, writing the result to <paramref name="output"/>. This is
    /// the stream-based entry point backed by FOP.Sharp's stream renderers; the
    /// caller owns both streams. Text formats are written as UTF-8.
    /// </summary>
    /// <param name="resources">
    /// Where an image URI the FO names turns into bytes, when it is not a file on this machine.
    /// Passed straight to FOP.Sharp's own resolver hook, so a URI it does not have falls back to
    /// the file system exactly as before. Null means "everything is a file", which is what a
    /// command line renders.
    /// </param>
    public static void Render(Stream foInput, Stream output, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false,
        IResourceResolver? resources = null)
    {
        ArgumentNullException.ThrowIfNull(foInput);
        ArgumentNullException.ThrowIfNull(output);

        switch (format)
        {
            case RenderFormat.Text:
                new PlainTextRenderer().Convert(foInput, output);
                break;
            case RenderFormat.Markdown:
                new MarkdownRenderer().Convert(foInput, output);
                break;
            case RenderFormat.Html:
                new HtmlRenderer().Convert(foInput, output);
                break;
            default:
                FopProcessor processor = CreatePdfProcessor(fontDirs, resources);
                if (native)
                {
                    processor.ConvertNative(foInput, output);
                }
                else
                {
                    processor.Convert(foInput, output);
                }
                break;
        }
    }

    /// <summary>
    /// Render an XSL-FO string to the requested format, returning the encoded
    /// bytes (UTF-8 for the text formats). Convenience wrapper over the
    /// stream-based <see cref="Render(Stream, Stream, RenderFormat, IReadOnlyList{string}, bool)"/>.
    /// </summary>
    public static byte[] Render(string foXml, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false,
        IResourceResolver? resources = null)
    {
        ArgumentNullException.ThrowIfNull(foXml);
        using var input = new MemoryStream(Utf8(foXml));
        using var output = new MemoryStream();
        Render(input, output, format, fontDirs, native, resources);
        return output.ToArray();
    }

    private static FopProcessor CreatePdfProcessor(IReadOnlyList<string>? fontDirs,
        IResourceResolver? resources = null)
    {
        var processor = new FopProcessor();

        // FOP.Sharp has the same seam as this library and means the same thing by it, so the two
        // interfaces are one delegate apart rather than a translation layer.
        if (resources is not null)
        {
            processor.ResourceResolver =
                Fop.Layout.ResourceResolvers.FromDelegate(resources.Open);
        }

        if (fontDirs != null)
        {
            foreach (string dir in fontDirs)
            {
                if (Directory.Exists(dir))
                {
                    processor.RegisterFontsDirectory(dir);
                }
            }
        }
        return processor;
    }

    private static byte[] Utf8(string s) => new UTF8Encoding(false).GetBytes(s);

}
