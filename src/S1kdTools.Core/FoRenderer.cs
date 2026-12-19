// SPDX-License-Identifier: MIT

using System.Xml;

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
    public static void Render(Stream foInput, Stream output, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null) =>
        throw new NotImplementedException("Rendering is not implemented yet (later wave).");

    public static byte[] Render(string foXml, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null)
    {
        using var input = new MemoryStream(new System.Text.UTF8Encoding(false).GetBytes(foXml));
        using var output = new MemoryStream();
        Render(input, output, format, fontDirs, native, resources);
        return output.ToArray();
    }

    public static XmlDocument MergeFo(IReadOnlyList<XmlDocument> foDocs) =>
        throw new NotImplementedException("FO merging is not implemented yet (later wave).");

    public static MemoryStream SerializeFo(XmlDocument fo)
    {
        var ms = new MemoryStream();
        XmlUtils.SaveDoc(fo, ms);
        ms.Position = 0;
        return ms;
    }
}
