// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;
using S1kdTools.IO;

namespace S1kdTools;

/// <summary>One <c>.fmtypes</c> entry: an info code prefix and the front matter it gets.</summary>
public sealed record FmTypeEntry(string InfoCode, string Type, string? Xsl, bool? IgnoreDel);

/// <summary>Why generating front matter failed.</summary>
public enum FrontMatterError { None = 0, UnknownType = 3, StylesheetNotFound = 5, GenerateFailed = 6 }

/// <summary>Front matter generation from a (flattened) publication module (<c>s1kd-fmgen</c>).</summary>
public static class FrontMatter
{
    private const string XProcNs = "http://www.w3.org/ns/xproc";

    /// <summary>The front-matter types with a built-in stylesheet.</summary>
    public static IReadOnlyList<string> BuiltinTypes { get; } =
        ["TITLE", "TOC", "HIGH", "LOEDM", "LOA", "LOT", "LOS", "LOASD", "LOI", "LOTBL"];

    /// <summary>A front-matter data module type S1000D defines that fmgen cannot generate.</summary>
    public sealed record UnsupportedType(string InfoCode, string Type, string Name, string Reason);

    /// <summary>
    /// Front matter S1000D defines (Chap 3.9.5.2.16, Chap 6.2.3.1, info codes of Chap 8.4.1) with no
    /// generator: the list of effective pages needs the page numbers of a page-oriented
    /// presentation, which the tool does not have; the technical standard record and the change
    /// record are authored with the descriptive schema (Chap 3.9.5.2.16 §1: the front matter other
    /// than TITLE, TOC, LOEP, LOEDM and HIGH uses the Descriptive Schema).
    /// </summary>
    public static IReadOnlyList<UnsupportedType> UnsupportedTypes { get; } =
    [
        new("00R", "LOEP", "list of effective pages", "it needs the page numbers of the presented publication"),
        new("008", "TSR", "technical standard record", "it is authored as a descriptive data module, not generated"),
        new("00T", "CR", "change record", "it is authored as a descriptive data module, not generated"),
    ];

    /// <summary>The unsupported type of a <c>-t</c> name or of an info code (variant ignored), if any.</summary>
    public static UnsupportedType? FindUnsupported(string? type = null, string? infoCode = null) =>
        UnsupportedTypes.FirstOrDefault(u =>
            (type is not null && u.Type == type) || (infoCode is not null && infoCode.Length >= 3 && u.InfoCode == infoCode[..3]));

    /// <summary>The message for an unsupported type.</summary>
    public static string NotSupportedMessage(UnsupportedType u) =>
        $"Front matter type {u.Type} ({u.Name}, info code {u.InfoCode}) is not supported: {u.Reason}.";

    /// <summary>The built-in <c>.fmtypes</c> in text form.</summary>
    public static string BuiltinFmTypesText => EmbeddedResources.ReadText("new/fmtypes.txt");

    /// <summary>The built-in <c>.fmtypes</c> in XML form.</summary>
    public static string BuiltinFmTypesXmlText => EmbeddedResources.ReadText("new/fmtypes.xml");

    /// <summary>The built-in <c>.fmtypes</c> as a document.</summary>
    public static XmlDocument BuiltinFmTypesXml() => EmbeddedResources.LoadXml("new/fmtypes.xml");

    /// <summary>The text of the built-in stylesheet for a type, or null.</summary>
    public static string? BuiltinXsl(string type) =>
        BuiltinTypes.Contains(type) ? EmbeddedResources.ReadText("fmgen/" + type + ".xsl") : null;

    /// <summary>Whether deleted content is dropped before generating this type by default.</summary>
    public static bool DefaultIgnoreDel(string type) => type is "LOA" or "LOASD" or "LOEDM" or "LOI" or "LOS" or "LOT" or "LOTBL" or "TOC" or "TITLE";

    // ------------------------------------------------------------------ .fmtypes

    /// <summary>Reads a <c>.fmtypes</c> file (XML, else text); relative stylesheet paths are resolved against its directory.</summary>
    public static List<FmTypeEntry> ReadFmTypes(IS1kdFileSystem fileSystem, string path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        string text = fileSystem.ReadAllText(path);
        string dir = Path.GetDirectoryName(fileSystem.GetFullPath(path)) ?? ".";
        XmlDocument? xml = null;
        try { xml = XmlUtils.ReadMem(text); }
        catch (XmlException) { }
        return xml is not null ? ParseFmTypes(xml, dir) : ParseFmTypesText(text, dir);
    }

    /// <summary>The entries of an XML <c>.fmtypes</c>.</summary>
    public static List<FmTypeEntry> ParseFmTypes(XmlDocument doc, string? dir = null)
    {
        var list = new List<FmTypeEntry>();
        foreach (var fm in Instance.Descendants(doc).Where(e => e.Name == "fm"))
        {
            string? xsl = fm.GetAttributeNode("xsl")?.Value;
            bool? ignore = fm.GetAttributeNode("ignoreDel") is { } a ? a.Value == "yes" : null;
            list.Add(new FmTypeEntry(fm.GetAttribute("infoCode"), fm.GetAttribute("type"), Resolve(xsl, dir), ignore));
        }
        return list;
    }

    /// <summary>The entries of a text <c>.fmtypes</c>: <c>infoCode type [xsl]</c> per line.</summary>
    public static List<FmTypeEntry> ParseFmTypesText(string text, string? dir = null)
    {
        var list = new List<FmTypeEntry>();
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r', '\n');
            if (line.Length == 0) continue;
            var fields = SplitFields(line, 3);
            if (fields.Count < 2) continue;
            list.Add(new FmTypeEntry(fields[0], fields[1], fields.Count > 2 ? Resolve(fields[2], dir) : null, null));
        }
        return list;
    }

    private static List<string> SplitFields(string line, int max)
    {
        var fields = new List<string>();
        int i = 0;
        while (i < line.Length && fields.Count < max)
        {
            while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
            if (i >= line.Length) break;
            if (fields.Count == max - 1)
            {
                fields.Add(line[i..]);
                break;
            }
            int start = i;
            while (i < line.Length && !char.IsWhiteSpace(line[i])) i++;
            fields.Add(line[start..i]);
        }
        return fields;
    }

    private static string? Resolve(string? xsl, string? dir)
    {
        if (string.IsNullOrEmpty(xsl)) return xsl;
        if (dir is null || Path.IsPathRooted(xsl)) return xsl;
        return Normalize(Path.Combine(dir, xsl));
    }

    /// <summary>Removes <c>.</c> and <c>..</c> segments of an absolute path (no file system access).</summary>
    private static string Normalize(string path)
    {
        char sep = Path.DirectorySeparatorChar;
        string root = Path.GetPathRoot(path) ?? "";
        var parts = new List<string>();
        foreach (var seg in path[root.Length..].Split('/', sep))
        {
            if (seg.Length == 0 || seg == ".") continue;
            if (seg == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); continue; }
            parts.Add(seg);
        }
        return root + string.Join(sep, parts);
    }

    /// <summary>The first entry whose info code is a non-empty prefix of <paramref name="code"/>.</summary>
    public static FmTypeEntry? FindType(IEnumerable<FmTypeEntry> entries, string code) =>
        entries.FirstOrDefault(e => e.InfoCode.Length > 0 && code.StartsWith(e.InfoCode, StringComparison.Ordinal));

    /// <summary>The info code and variant of a data module (issue 3.0 incode/incodev elements).</summary>
    public static string InfoCodeOf(XmlDocument dm)
    {
        string? ic = null, icv = null;
        foreach (var e in Instance.Descendants(dm))
        {
            ic ??= e.GetAttributeNode("infoCode")?.Value ?? (e.Name == "incode" ? e.InnerText : null);
            icv ??= e.GetAttributeNode("infoCodeVariant")?.Value ?? (e.Name == "incodev" ? e.InnerText : null);
            if (ic is not null && icv is not null) break;
        }
        return (ic ?? "") + (icv ?? "");
    }

    // ------------------------------------------------------------------ generation

    /// <summary>A copy of the PM without deleted data modules and deleted elements.</summary>
    public static XmlDocument RemoveDeleted(XmlDocument pm)
    {
        var copy = (XmlDocument)pm.CloneNode(true);
        foreach (var dm in Instance.Descendants(copy).Where(e => e.Name == "dmodule").ToList())
        {
            var status = Instance.FirstChild(dm, "identAndStatusSection") is { } ias ? Instance.FirstChild(ias, "dmStatus") : null;
            bool deleted = status?.GetAttribute("issueType") == "deleted";
            if (!deleted)
            {
                var st = Instance.FirstDescendant(dm, "status");
                var issno = st is null ? null : Instance.FirstChild(st, "issno");
                deleted = issno?.GetAttribute("isstype") == "deleted";
            }
            if (deleted) dm.ParentNode?.RemoveChild(dm);
        }
        XmlUtils.RemoveDeleteElements(copy);
        return copy;
    }

    /// <summary>
    /// Generates front matter of <paramref name="type"/>. The stylesheet is <paramref name="xslPath"/> (an XSLT
    /// file or an XProc pipeline of the options' file system; its imports and the pipeline's documents are read
    /// from there too) if given, else the built-in one. Returns the generated document, or null with the error.
    /// </summary>
    public static XmlDocument? Generate(XmlDocument pm, string type, string? xslPath, IReadOnlyList<KeyValuePair<string, string>> parameters,
        bool ignoreDeleted, S1kdToolsOptions? options, out FrontMatterError error)
    {
        var fs = options.GetFileSystem();
        error = FrontMatterError.None;
        var source = ignoreDeleted ? RemoveDeleted(pm) : pm;

        var baseParams = new List<KeyValuePair<string, object>>();
        foreach (var p in parameters)
            if (p.Key != "type" && !baseParams.Any(b => b.Key == p.Key)) baseParams.Add(new(p.Key, p.Value));
        baseParams.Add(new("type", type));

        try
        {
            if (xslPath is null)
            {
                if (!BuiltinTypes.Contains(type))
                {
                    error = FrontMatterError.UnknownType;
                    return null;
                }
                return Run(BuiltinTransform(type), source, baseParams);
            }

            if (!fs.FileExists(xslPath))
            {
                error = FrontMatterError.StylesheetNotFound;
                return null;
            }

            var styleDoc = XmlUtils.ReadDoc(fs, xslPath);
            if (styleDoc.DocumentElement is { LocalName: "pipeline", NamespaceURI: XProcNs } pipeline)
                return RunPipeline(fs, pipeline, xslPath, source, baseParams, ref error);

            return Run(Compile(fs, styleDoc, xslPath), source, baseParams);
        }
        catch (Exception e) when (e is XmlException or XsltException or XPathException or IOException or UnauthorizedAccessException)
        {
            error = FrontMatterError.GenerateFailed;
            return null;
        }
    }

    private static XmlDocument? RunPipeline(IS1kdFileSystem fs, XmlElement pipeline, string pipelinePath, XmlDocument source,
        List<KeyValuePair<string, object>> baseParams, ref FrontMatterError error)
    {
        var current = source;
        foreach (var step in Instance.ChildElements(pipeline).Where(e => e.LocalName == "xslt" && e.NamespaceURI == XProcNs))
        {
            var input = Instance.ChildElements(step).FirstOrDefault(e => e.LocalName == "input" && e.NamespaceURI == XProcNs
                && e.GetAttribute("port") == "stylesheet");
            var first = input is null ? null : Instance.ChildElements(input).FirstOrDefault();

            XslCompiledTransform? xsl = null;
            if (first is { LocalName: "document", NamespaceURI: XProcNs })
            {
                string href = first.GetAttribute("href");
                string path = href.Length == 0 ? pipelinePath
                    : Path.Combine(Path.GetDirectoryName(fs.GetFullPath(pipelinePath)) ?? ".", href);
                if (!fs.FileExists(path))
                {
                    error = FrontMatterError.StylesheetNotFound;
                    return null;
                }
                xsl = Compile(fs, XmlUtils.ReadDoc(fs, path), path);
            }
            else if (first is { LocalName: "inline", NamespaceURI: XProcNs })
            {
                var sheet = Instance.ChildElements(first).FirstOrDefault();
                if (sheet is not null)
                {
                    var d = XmlUtils.NewDocument();
                    d.AppendChild(d.ImportNode(sheet, true));
                    xsl = Compile(fs, d, pipelinePath);
                }
            }
            if (xsl is null) continue;

            var stepParams = new List<KeyValuePair<string, object>>(baseParams);
            foreach (var wp in Instance.ChildElements(step).Where(e => e.LocalName == "with-param" && e.NamespaceURI == XProcNs))
            {
                string name = wp.GetAttribute("name");
                if (stepParams.Any(p => p.Key == name)) continue;
                stepParams.Add(new(name, EvalSelect(wp.GetAttribute("select"))));
            }

            var result = Run(xsl, current, stepParams);
            if (result is null) return null;
            current = result;
        }
        return current;
    }

    private static object EvalSelect(string select)
    {
        try
        {
            var nav = new XmlDocument().CreateNavigator()!;
            var v = nav.Evaluate(select);
            return v is string or double or bool ? v : select;
        }
        catch (Exception e) when (e is XPathException or ArgumentException or InvalidOperationException)
        {
            return select;
        }
    }

    private static XslCompiledTransform Compile(IS1kdFileSystem fs, XmlDocument styleDoc, string path)
    {
        var xsl = new XslCompiledTransform();
        string baseUri = fs.UriOf(path).AbsoluteUri;
        using var reader = XmlReader.Create(new StringReader(styleDoc.OuterXml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore }, baseUri);
        xsl.Load(reader, XsltSettings.TrustedXslt, new FileSystemXmlResolver(fs));
        return xsl;
    }

    private static readonly Dictionary<string, XslCompiledTransform> Builtins = new(StringComparer.Ordinal);

    private static XslCompiledTransform BuiltinTransform(string type)
    {
        lock (Builtins)
        {
            if (Builtins.TryGetValue(type, out var x)) return x;
            var xsl = new XslCompiledTransform();
            using var s = EmbeddedResources.Open("fmgen/" + type + ".xsl")!;
            using var reader = XmlReader.Create(s, new XmlReaderSettings(), "res:///fmgen/" + type + ".xsl");
            xsl.Load(reader, XsltSettings.Default, new ResourceUriResolver());
            Builtins[type] = xsl;
            return xsl;
        }
    }

    private static XmlDocument? Run(XslCompiledTransform xsl, XmlDocument source, IEnumerable<KeyValuePair<string, object>> parameters)
    {
        var args = new XsltArgumentList();
        foreach (var p in parameters) args.AddParam(p.Key, "", p.Value);

        var sb = new StringBuilder();
        var settings = xsl.OutputSettings?.Clone() ?? new XmlWriterSettings();
        settings.ConformanceLevel = ConformanceLevel.Fragment;
        settings.OmitXmlDeclaration = true;
        using (var sw = new StringWriter(sb))
        using (var writer = XmlWriter.Create(sw, settings))
        {
            xsl.Transform(source, args, writer);
        }

        var result = XmlUtils.NewDocument();
        try { result.LoadXml(sb.ToString()); }
        catch (XmlException) { }
        return result;
    }

    /// <summary>Resolves the built-in stylesheets' <c>xsl:include</c>s against the embedded resources.</summary>
    private sealed class ResourceUriResolver : XmlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            EmbeddedResources.Open(absoluteUri.AbsolutePath.TrimStart('/'));

        public override Uri ResolveUri(Uri? baseUri, string? relativeUri) =>
            new(baseUri ?? new Uri("res:///fmgen/"), relativeUri ?? "");
    }

    // ------------------------------------------------------------------ merging into a data module

    /// <summary>Copies authored title-page parts of the data module into the generated title page (§4.3).</summary>
    public static void MergeTitlePage(XmlDocument generated, XmlDocument dm)
    {
        var page = Instance.Descendants(generated).FirstOrDefault(e => e.Name == "frontMatterTitlePage");
        if (page is null) return;

        XmlElement? Source(string name) => Instance.Descendants(dm).FirstOrDefault(e => e.Name == name);
        XmlElement? LastOf(params string[] names) => Instance.ChildElements(page).LastOrDefault(c => names.Contains(c.Name));

        void Before(string name, string anchorName)
        {
            var src = Source(name);
            var anchor = Instance.ChildElements(page).FirstOrDefault(c => c.Name == anchorName);
            if (src is null || anchor is null) return;
            page.InsertBefore(generated.ImportNode(src, true), anchor);
        }

        void After(string name, params string[] anchors)
        {
            var src = Source(name);
            var anchor = LastOf(anchors);
            if (src is null || anchor is null) return;
            page.InsertAfter(generated.ImportNode(src, true), anchor);
        }

        Before("productIntroName", "pmTitle");
        After("externalPubCode", "issueDate");
        After("productAndModel", "issueDate", "externalPubCode");
        After("productIllustration", "security", "derivativeClassification", "dataRestrictions");
        After("enterpriseSpec", "security", "derivativeClassification", "dataRestrictions", "productIllustration");
        After("enterpriseLogo", "security", "derivativeClassification", "dataRestrictions", "productIllustration", "enterpriseSpec");
        After("barCode", "responsiblePartnerCompany", "publisherLogo");
        After("frontMatterInfo", "responsiblePartnerCompany", "publisherLogo", "barCode");
    }

    /// <summary>Sets the issue date of a data module: <c>pm</c> (from the PM), <c>-</c> (today) or <c>Y-M-D</c>. False when malformed.</summary>
    public static bool SetIssueDate(XmlDocument dm, XmlDocument pm, string date, S1kdToolsOptions? options = null)
    {
        var target = Instance.FirstDescendant(dm, "issueDate", "issdate");
        string y, m, d;
        if (string.Equals(date, "pm", StringComparison.OrdinalIgnoreCase))
        {
            var src = Instance.FirstDescendant(pm, "issueDate", "issdate");
            if (target is null || src is null) return true;
            y = src.GetAttribute("year"); m = src.GetAttribute("month"); d = src.GetAttribute("day");
        }
        else if (date == "-")
        {
            var now = options.LocalNow();
            y = now.Year.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
            m = now.Month.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            d = now.Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            var parts = date.Split('-');
            if (parts.Length != 3 || parts.Any(p => p.Length == 0)) return false;
            y = parts[0]; m = parts[1]; d = parts[2];
        }
        if (target is null) return true;
        target.SetAttribute("year", y);
        target.SetAttribute("month", m);
        target.SetAttribute("day", d);
        return true;
    }
}
