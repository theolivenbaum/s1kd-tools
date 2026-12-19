// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools;

/// <summary>The formats an XSL-FO document can be laid out to. Numerically equal to <see cref="S1kdRenderFormat"/>.</summary>
public enum RenderFormat
{
    Pdf = 0,
    Text = 1,
    Markdown = 2,
    Html = 3,
}

/// <summary>Lays out XSL-FO through FOP.Sharp.</summary>
public static class FoRenderer
{
    /// <summary>The XSL-FO namespace.</summary>
    public const string FoNamespace = "http://www.w3.org/1999/XSL/Format";

    /// <summary>
    /// Reads XSL-FO from <paramref name="foInput"/> and writes the laid-out result to <paramref name="output"/>. Neither stream is closed.
    /// External graphics resolve through <paramref name="resources"/>, else the options' <see cref="S1kdToolsOptions.Resources"/>
    /// (else the renderer's own lookup). Font directories are directories of the options' file system that are on the
    /// machine's disk (the renderer reads font files itself); others are ignored.
    /// </summary>
    public static void Render(Stream foInput, Stream output, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null, S1kdToolsOptions? options = null)
    {
        resources ??= options?.Resources;
        // A file system that is not the machine's disk: the renderer must not read the disk on its own.
        if (resources is null && options?.FileSystem is { } own && own is not PhysicalFileSystem { Root: null })
            resources = ResourceResolvers.FromDelegate(name => own.FileExists(name) ? own.OpenRead(name) : null);
        ArgumentNullException.ThrowIfNull(foInput);
        ArgumentNullException.ThrowIfNull(output);

        switch (format)
        {
            case RenderFormat.Text:
                new Fop.Render.Text.PlainTextRenderer().Convert(foInput, output);
                return;
            case RenderFormat.Markdown:
                new Fop.Render.Text.MarkdownRenderer().Convert(foInput, output);
                return;
            case RenderFormat.Html:
                new Fop.Render.Text.HtmlRenderer().Convert(foInput, output);
                return;
        }

        var fop = new Fop.Render.Pdf.FopProcessor();
        if (resources is not null)
            fop.ResourceResolver = Fop.Layout.ResourceResolvers.FromDelegate(resources.Open);
        if (fontDirs is not null)
            foreach (var dir in fontDirs)
                if (!string.IsNullOrEmpty(dir) && options.GetFileSystem() is { } fs && fs.DirectoryExists(dir) && fs.GetPhysicalPath(dir) is { } physical)
                    fop.RegisterFontsDirectory(ReferenceEquals(fs, PhysicalFileSystem.Default) ? dir : physical);
        if (native)
            fop.ConvertNative(foInput, output);
        else
            fop.Convert(foInput, output);
    }

    /// <summary>Renders an XSL-FO string; returns the output bytes (UTF-8 text for the text formats).</summary>
    public static byte[] Render(string foXml, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null, S1kdToolsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(foXml);
        using var input = new MemoryStream(new UTF8Encoding(false).GetBytes(foXml));
        using var output = new MemoryStream();
        Render(input, output, format, fontDirs, native, resources, options);
        return output.ToArray();
    }

    /// <summary>
    /// Merges several FO documents into the first: masters unioned by name, bookmark trees joined,
    /// page-sequences appended in order. The first document is mutated and returned.
    /// </summary>
    public static XmlDocument MergeFo(IReadOnlyList<XmlDocument> foDocs)
    {
        ArgumentNullException.ThrowIfNull(foDocs);
        if (foDocs.Count == 0) throw new ArgumentException("No FO documents to merge.", nameof(foDocs));
        var baseDoc = foDocs[0];
        if (foDocs.Count == 1) return baseDoc;

        var root = baseDoc.DocumentElement ?? throw new XmlException("XSL-FO document has no root element.");
        var masters = FirstFoChild(root, "layout-master-set");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (masters is not null)
            foreach (XmlNode child in masters.ChildNodes)
                if (child is XmlElement e && e.GetAttribute("master-name") is { Length: > 0 } n)
                    seen.Add(n);
        var bookmarks = FirstFoChild(root, "bookmark-tree");

        for (int i = 1; i < foDocs.Count; i++)
        {
            var other = foDocs[i]?.DocumentElement;
            if (other is null) continue;

            var otherMasters = FirstFoChild(other, "layout-master-set");
            if (masters is not null && otherMasters is not null)
            {
                foreach (XmlNode child in otherMasters.ChildNodes)
                {
                    if (child is XmlElement e)
                    {
                        string name = e.GetAttribute("master-name");
                        if (seen.Contains(name)) continue;
                        masters.AppendChild(baseDoc.ImportNode(child, true));
                        seen.Add(name);
                    }
                    else
                    {
                        masters.AppendChild(baseDoc.ImportNode(child, true));
                    }
                }
            }

            var otherBookmarks = FirstFoChild(other, "bookmark-tree");
            if (otherBookmarks is not null)
            {
                if (bookmarks is null)
                {
                    var imported = (XmlElement)baseDoc.ImportNode(otherBookmarks, true);
                    if (masters is not null) root.InsertAfter(imported, masters);
                    else root.PrependChild(imported);
                    bookmarks = imported;
                }
                else
                {
                    foreach (XmlNode child in otherBookmarks.ChildNodes)
                        bookmarks.AppendChild(baseDoc.ImportNode(child, true));
                }
            }

            foreach (XmlNode child in other.ChildNodes)
                if (child is XmlElement e && e.LocalName == "page-sequence" && e.NamespaceURI == FoNamespace)
                    root.AppendChild(baseDoc.ImportNode(child, true));
        }

        return baseDoc;
    }

    private static XmlElement? FirstFoChild(XmlElement parent, string localName)
    {
        foreach (XmlNode child in parent.ChildNodes)
            if (child is XmlElement e && e.LocalName == localName && e.NamespaceURI == FoNamespace)
                return e;
        return null;
    }

    /// <summary>Serialises an FO document (UTF-8, no BOM, declaration, no indentation) into a stream positioned at 0.</summary>
    public static MemoryStream SerializeFo(XmlDocument fo)
    {
        ArgumentNullException.ThrowIfNull(fo);
        var ms = new MemoryStream();
        using (var writer = XmlWriter.Create(ms, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = false }))
            fo.Save(writer);
        ms.Position = 0;
        return ms;
    }
}
