// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Creation;

/// <summary>The three configuration file kinds <c>defaults</c> converts.</summary>
public enum ConfigKind { Defaults, DmTypes, FmTypes }

/// <summary>
/// Conversions between the text and XML forms of <c>.defaults</c>, <c>.dmtypes</c> and <c>.fmtypes</c>, and
/// their derivation from a BREX data module (defaults.md §4–§5).
/// </summary>
public static class ConfigConvert
{
    /// <summary>The root element name of a kind.</summary>
    public static string RootName(ConfigKind kind) => kind switch
    {
        ConfigKind.Defaults => "defaults",
        ConfigKind.DmTypes => "dmtypes",
        _ => "fmtypes",
    };

    /// <summary>The entry element name of a kind.</summary>
    public static string EntryName(ConfigKind kind) => kind switch
    {
        ConfigKind.Defaults => "default",
        ConfigKind.DmTypes => "type",
        _ => "fm",
    };

    /// <summary>An empty document of a kind.</summary>
    public static XmlDocument NewDocument(ConfigKind kind)
    {
        var doc = XmlUtils.NewDocument();
        doc.AppendChild(doc.CreateElement(RootName(kind)));
        return doc;
    }

    /// <summary>Appends an entry with the given attributes (null values are left out).</summary>
    public static XmlElement AddEntry(XmlDocument doc, ConfigKind kind, params (string Name, string? Value)[] attrs)
    {
        var el = doc.CreateElement(EntryName(kind));
        foreach (var (n, v) in attrs)
            if (v is not null) el.SetAttribute(n, v);
        doc.DocumentElement!.AppendChild(el);
        return el;
    }

    /// <summary>The built-in <c>.defaults</c>, with language and country from <c>LANG</c> (not truncated or re-cased).</summary>
    public static XmlDocument BuiltInDefaults(S1kdToolsOptions? options)
    {
        string? l = string.IsNullOrEmpty(options?.Language) ? null : options.Language;
        string? c = string.IsNullOrEmpty(options?.Country) ? null : options.Country;
        var doc = NewDocument(ConfigKind.Defaults);
        AddEntry(doc, ConfigKind.Defaults, ("ident", "countryIsoCode"), ("value", c ?? "ZZ"));
        AddEntry(doc, ConfigKind.Defaults, ("ident", "inWork"), ("value", "01"));
        AddEntry(doc, ConfigKind.Defaults, ("ident", "issue"), ("value", "7"));
        AddEntry(doc, ConfigKind.Defaults, ("ident", "issueNumber"), ("value", "000"));
        AddEntry(doc, ConfigKind.Defaults, ("ident", "languageIsoCode"), ("value", l ?? "und"));
        AddEntry(doc, ConfigKind.Defaults, ("ident", "securityClassification"), ("value", "01"));
        return doc;
    }


    /// <summary>
    /// scanf-like fields: runs of non-whitespace cut at their width (the remainder starts the next
    /// field); the last field is the rest of the line from its first non-whitespace character, cut at its width.
    /// </summary>
    private static List<string> Fields(string line, int[] widths)
    {
        var result = new List<string>();
        int i = 0;
        for (int f = 0; f < widths.Length; f++)
        {
            while (i < line.Length && ConfigText.IsSpace(line[i])) i++;
            if (i >= line.Length) break;
            int start = i;
            if (f == widths.Length - 1)
            {
                int end = Math.Min(line.Length, start + widths[f]);
                result.Add(line[start..end]);
                break;
            }
            while (i < line.Length && !ConfigText.IsSpace(line[i]) && i - start < widths[f]) i++;
            result.Add(line[start..i]);
        }
        return result;
    }

    /// <summary>Parses the text form (defaults.md §4.8); lines with too few fields are skipped.</summary>
    public static XmlDocument ParseText(ConfigKind kind, byte[] bytes)
    {
        var doc = NewDocument(kind);
        foreach (var line in ConfigText.Lines(bytes))
        {
            switch (kind)
            {
                case ConfigKind.Defaults:
                {
                    var f = Fields(line, [31, 255]);
                    if (f.Count < 2) continue;
                    AddEntry(doc, kind, ("ident", f[0]), ("value", f[1]));
                    break;
                }
                case ConfigKind.DmTypes:
                {
                    var f = Fields(line, [5, 63, 255]);
                    if (f.Count < 2) continue;
                    AddEntry(doc, kind, ("infoCode", f[0]), ("schema", f[1]), ("infoName", f.Count > 2 ? f[2] : null));
                    break;
                }
                default:
                {
                    var f = Fields(line, [4, 31, 1023]);
                    if (f.Count < 2) continue;
                    AddEntry(doc, kind, ("infoCode", f[0]), ("type", f[1]), ("xsl", f.Count > 2 ? f[2] : null));
                    break;
                }
            }
        }
        return doc;
    }

    /// <summary>
    /// Sorts the entries of a <c>defaults</c>/<c>dmtypes</c>/<c>fmtypes</c> root stably by <c>ident</c> (or
    /// <c>infoCode</c>), ordinal; comments after the entries; anything else dropped.
    /// </summary>
    public static void Sort(XmlDocument doc)
    {
        var root = doc.DocumentElement;
        if (root is null || root.Name is not ("defaults" or "dmtypes" or "fmtypes")) return;
        var entries = root.ChildNodes.OfType<XmlElement>().Where(e => e.Name is "default" or "type" or "fm").ToList();
        var comments = root.ChildNodes.OfType<XmlComment>().ToList();
        static string Key(XmlElement e) => e.HasAttribute("ident") ? e.GetAttribute("ident") : e.GetAttribute("infoCode");
        var sorted = entries.OrderBy(Key, StringComparer.Ordinal).ToList();
        while (root.HasChildNodes) root.RemoveChild(root.FirstChild!);
        foreach (var e in sorted) root.AppendChild(e);
        foreach (var c in comments) root.AppendChild(c);
    }

    /// <summary>Applies user defaults (<c>-n</c>/<c>-v</c>) to a <c>.defaults</c> document (defaults.md §4.5).</summary>
    public static void ApplyUserDefaults(XmlDocument doc, IEnumerable<(string Name, string? Value)> values)
    {
        var root = doc.DocumentElement;
        if (root is null) return;
        foreach (var (name, value) in values)
        {
            var existing = root.ChildNodes.OfType<XmlElement>().FirstOrDefault(e => e.Name == "default" && e.GetAttribute("ident") == name);
            if (existing is not null) existing.SetAttribute("value", value ?? "");
            else AddEntry(doc, ConfigKind.Defaults, ("ident", name), ("value", value));
        }
    }

    private static string Escape(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>The XML form (defaults.md §5.1).</summary>
    public static string ToXml(XmlDocument doc)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\"?>\n");
        var root = doc.DocumentElement!;
        var children = root.ChildNodes.OfType<XmlNode>().Where(n => n is XmlElement or XmlComment).ToList();
        if (children.Count == 0)
        {
            sb.Append('<').Append(root.Name).Append(" />\n");
            return sb.ToString();
        }
        sb.Append('<').Append(root.Name).Append(">\n");
        foreach (var n in children)
        {
            if (n is XmlComment c)
            {
                sb.Append("  <!--").Append(c.Value).Append("-->\n");
                continue;
            }
            var e = (XmlElement)n;
            sb.Append("  <").Append(e.Name);
            foreach (XmlAttribute a in e.Attributes) sb.Append(' ').Append(a.Name).Append("=\"").Append(Escape(a.Value)).Append('"');
            sb.Append(" />\n");
        }
        sb.Append("</").Append(root.Name).Append(">\n");
        return sb.ToString();
    }

    /// <summary>The text form (defaults.md §5.2).</summary>
    public static string ToText(XmlDocument doc, ConfigKind kind)
    {
        var sb = new StringBuilder();
        var root = doc.DocumentElement;
        if (root is null) return "";
        foreach (XmlNode n in root.ChildNodes)
        {
            if (n is XmlComment c)
            {
                sb.Append('#').Append(c.Value).Append('\n');
                continue;
            }
            if (n is not XmlElement e || e.Name != EntryName(kind)) continue;
            switch (kind)
            {
                case ConfigKind.Defaults:
                    sb.Append(e.GetAttribute("ident")).Append('\t').Append(e.GetAttribute("value"));
                    break;
                case ConfigKind.DmTypes:
                    sb.Append(e.GetAttribute("infoCode")).Append('\t').Append(e.GetAttribute("schema"));
                    if (e.HasAttribute("infoName"))
                    {
                        sb.Append('\t').Append(e.GetAttribute("infoName"));
                        if (e.HasAttribute("infoNameVariant")) sb.Append(", ").Append(e.GetAttribute("infoNameVariant"));
                    }
                    break;
                default:
                    sb.Append(e.GetAttribute("infoCode")).Append('\t').Append(e.GetAttribute("type"));
                    if (e.HasAttribute("xsl")) sb.Append('\t').Append(e.GetAttribute("xsl"));
                    break;
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static bool RuleMatches(XmlElement mapping, XmlElement rule)
    {
        if (mapping.HasAttribute("id")) return rule.GetAttribute("id") == mapping.GetAttribute("id") && rule.HasAttribute("id");
        if (!mapping.HasAttribute("path")) return false;
        return rule.SelectSingleNode("objectPath") is XmlElement op && op.InnerText == mapping.GetAttribute("path");
    }

    /// <summary>A <c>.defaults</c> or <c>.dmtypes</c> derived from a BREX data module via a brexmap (defaults.md §4.6), sorted.</summary>
    public static XmlDocument FromBrex(ConfigKind kind, XmlDocument brex, XmlDocument brexMap)
    {
        var doc = NewDocument(kind);
        var map = brexMap.DocumentElement;
        var rules = brex.SelectNodes("//structureObjectRule")!.OfType<XmlElement>().ToList();
        if (map is not null && kind == ConfigKind.Defaults)
        {
            var mappings = map.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "default").ToList();
            foreach (var rule in rules)
            {
                var m = mappings.FirstOrDefault(x => RuleMatches(x, rule));
                if (m is null || rule.SelectSingleNode("objectValue") is not XmlElement ov) continue;
                AddEntry(doc, kind, ("ident", m.GetAttribute("ident")), ("value", ov.GetAttribute("valueAllowed")));
            }
        }
        else if (map is not null && kind == ConfigKind.DmTypes && map.SelectSingleNode("dmtypes") is XmlElement dm)
        {
            foreach (var rule in rules)
            {
                if (!RuleMatches(dm, rule)) continue;
                foreach (var ov in rule.ChildNodes.OfType<XmlElement>().Where(e => e.Name == "objectValue"))
                    AddEntry(doc, kind, ("infoCode", ov.GetAttribute("valueAllowed")), ("infoName", ov.InnerText));
            }
        }
        Sort(doc);
        return doc;
    }
}
