// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Xml;
using System.Xml.Xsl;

namespace S1kdTools;

public static partial class Instance
{
    /// <summary>Runs a built-in whole-document stylesheet; the root element is replaced, the prolog kept.</summary>
    internal static void ApplyBuiltin(XmlDocument doc, string name, XsltArgumentList? args = null)
    {
        if (doc.DocumentElement is null) return;
        var result = Transform(BuiltinTransform("instance/builtin/" + name + ".xsl"), doc, args);
        if (result.DocumentElement is null) return;
        doc.ReplaceChild(doc.ImportNode(result.DocumentElement, true), doc.DocumentElement);
    }

    /// <summary>Flattens alts elements that hold a single element (§4.11).</summary>
    public static void FlattenAlts(XmlDocument doc, bool fixAltsRefs)
    {
        var args = new XsltArgumentList();
        args.AddParam("fix-alts-refs", "", fixAltsRefs);
        ApplyBuiltin(doc, "flatten-alts", args);
    }

    /// <summary>Acronym pre-pass: wraps acronyms and resolves acronymTerm references (§4.12).</summary>
    public static void FixAcronymsPre(XmlDocument doc) => ApplyBuiltin(doc, "acronyms-pre");

    /// <summary>Acronym post-pass: first occurrence full, later ones references (§4.12).</summary>
    public static void FixAcronymsPost(XmlDocument doc) => ApplyBuiltin(doc, "acronyms-post");

    /// <summary>Inserts the required "no ..." elements into emptied groups (§7.2.3).</summary>
    public static void Autocomplete(XmlDocument doc) => ApplyBuiltin(doc, "autocomplete");

    /// <summary>Removes PM entries that reference nothing (§7.2.4).</summary>
    public static void RemoveEmptyPmEntries(XmlDocument doc) => ApplyBuiltin(doc, "remove-empty-pmentries");

    // ------------------------------------------------------------------ containers

    /// <summary>Replaces references to container data modules by the one applicable alternative (§4.10).</summary>
    public static void ResolveContainers(XmlDocument doc, XmlNode defs,
        Func<XmlNode, (XmlDocument doc, string path)?> resolveRef, Action<string>? warn = null)
    {
        var refs = Descendants(doc).Where(e => e.Name == "dmRefIdent" && e.ParentNode is XmlElement p && p.Name == "dmRef").ToList();
        foreach (var ident in refs)
        {
            var found = resolveRef(ident);
            if (found is null) continue;
            var (container, path) = found.Value;

            var content = FirstDescendant(container, "content");
            var cont = content is null ? null : FirstChild(content, "container");
            if (content is null || cont is null) continue;

            XmlNode? group = FirstDescendant(container, "referencedApplicGroup");
            if (group is null)
            {
                var g = container.CreateElement("referencedApplicGroup");
                var contentRefs = FirstChild(content, "refs");
                if (contentRefs is not null) content.InsertAfter(g, contentRefs);
                else content.PrependChild(g);
                group = g;

                int n = 1;
                var crefs = FirstChild(cont, "refs");
                if (crefs is not null)
                {
                    foreach (var dmRef in ChildElementsList(crefs).Where(e => e.Name == "dmRef"))
                    {
                        var dri = FirstChild(dmRef, "dmRefIdent");
                        if (dri is null) continue;
                        var target = resolveRef(dri);
                        if (target is null) continue;
                        var applic = FirstDescendant(target.Value.doc, "applic");
                        if (applic is null) continue;
                        var copy = (XmlElement)container.ImportNode(applic, true);
                        string id = "app-" + n.ToString("D4", CultureInfo.InvariantCulture);
                        copy.SetAttribute("id", id);
                        g.AppendChild(copy);
                        dmRef.SetAttribute("applicRefId", id);
                        n++;
                    }
                }
            }

            if (container.DocumentElement is { } croot) StripApplic(defs, group, croot);

            var remaining = new List<XmlElement>();
            var crefs2 = FirstChild(cont, "refs");
            if (crefs2 is not null) remaining.AddRange(ChildElements(crefs2).Where(e => e.Name == "dmRef"));

            var objRef = (XmlElement)ident.ParentNode!;
            if (remaining.Count == 1)
            {
                var copy = (XmlElement)doc.ImportNode(remaining[0], true);
                copy.RemoveAttribute("applicRefId");
                objRef.ParentNode!.ReplaceChild(copy, objRef);
            }
            else
            {
                warn?.Invoke(path);
            }
        }
    }

    // ------------------------------------------------------------------ properties report

    public enum ListPropsMethod { Standalone, Applic, All }

    /// <summary>The <c>-H</c> properties report (§4.15).</summary>
    public static XmlDocument BuildPropertiesReport(
        IEnumerable<string> paths, ListPropsMethod method,
        Func<string, XmlDocument?> readObject,
        Func<XmlDocument, XmlDocument?>? findAct = null,
        Func<XmlDocument, XmlDocument?>? findCct = null,
        Func<XmlDocument, XmlDocument?>? findPct = null)
    {
        var report = XmlUtils.NewDocument();
        var root = report.CreateElement("properties");
        root.SetAttribute("method", method switch { ListPropsMethod.Applic => "applic", ListPropsMethod.All => "all", _ => "standalone" });
        report.AppendChild(root);

        foreach (var path in paths)
        {
            var doc = readObject(path);
            if (doc is null) continue;

            var obj = report.CreateElement("object");
            obj.SetAttribute("path", path);
            root.AppendChild(obj);

            if (method == ListPropsMethod.Standalone)
                AddStandaloneProps(report, obj, doc);
            else
                AddApplicProps(report, obj, doc, method, findAct, findCct, findPct);

            var props = ChildElementsList(obj).Where(e => e.Name == "property")
                .OrderBy(e => e.GetAttribute("ident"), StringComparer.Ordinal)
                .ThenBy(e => e.GetAttribute("type"), StringComparer.Ordinal).ToList();
            var products = ChildElementsList(obj).Where(e => e.Name == "product").ToList();
            obj.RemoveAll();
            obj.SetAttribute("path", path);
            foreach (var p in props) obj.AppendChild(p);
            foreach (var p in products) obj.AppendChild(p);
        }
        return report;
    }

    private static XmlElement GetProperty(XmlDocument report, XmlElement obj, string ident, string type, out bool created)
    {
        foreach (var p in ChildElements(obj))
            if (p.Name == "property" && p.GetAttribute("ident") == ident && p.GetAttribute("type") == type)
            {
                created = false;
                return p;
            }
        var np = report.CreateElement("property");
        np.SetAttribute("ident", ident);
        np.SetAttribute("type", type);
        obj.AppendChild(np);
        created = true;
        return np;
    }

    private static bool HasValueText(XmlElement prop, string text) =>
        ChildElements(prop).Any(c => c.InnerText == text);

    private static void AddStandaloneProps(XmlDocument report, XmlElement obj, XmlDocument doc)
    {
        foreach (var a in Descendants(doc).Where(e => e.Name == "assert").ToList())
        {
            string ident = Attr2(a, "applicPropertyIdent", "actidref") ?? "";
            string type = Attr2(a, "applicPropertyType", "actreftype") ?? "";
            var prop = GetProperty(report, obj, ident, type, out _);
            string? values = Attr2(a, "applicPropertyValues", "actvalues");
            if (values is null) continue;
            foreach (var piece in values.Split('|'))
            {
                if (HasValueText(prop, piece)) continue;
                var v = report.CreateElement("value");
                v.InnerText = piece;
                prop.AppendChild(v);
            }
        }
    }

    private static XmlElement? ById(XmlDocument? doc, string id, params string[] names) =>
        doc is null ? null : Descendants(doc).FirstOrDefault(e => names.Contains(e.Name) && e.GetAttribute("id") == id && e.HasAttribute("id"));

    private static void AddApplicProps(XmlDocument report, XmlElement obj, XmlDocument doc, ListPropsMethod method,
        Func<XmlDocument, XmlDocument?>? findAct, Func<XmlDocument, XmlDocument?>? findCct, Func<XmlDocument, XmlDocument?>? findPct)
    {
        var act = findAct?.Invoke(doc);
        XmlDocument? cct = null, pct = null;
        if (act is not null)
        {
            cct = findCct?.Invoke(act);
            pct = findPct?.Invoke(act);
        }

        var whole = GetWholeDmApplic(doc);

        var asserts = Descendants(doc).Where(e => e.Name == "assert"
            && Ancestors(e).Any(p => p.Name is "content" or "inlineapplics")).ToList();

        foreach (var a in asserts)
        {
            string ident = Attr2(a, "applicPropertyIdent", "actidref") ?? "";
            string type = Attr2(a, "applicPropertyType", "actreftype") ?? "";
            var prop = GetProperty(report, obj, ident, type, out bool created);
            if (!created) continue;

            XmlElement? descr = null, provider = null;
            if (type == "prodattr")
            {
                descr = provider = ById(act, ident, "productAttribute", "prodattr");
            }
            else if (type == "condition")
            {
                descr = ById(cct, ident, "cond", "condition");
                if (descr is not null)
                {
                    string? typeRef = Attr2(descr, "condTypeRefId", "condtyperef");
                    if (typeRef is not null) provider = ById(cct, typeRef, "condType", "conditiontype");
                }
            }

            if (provider is not null && Attr2(provider, "valuePattern", "pattern") is { } pattern)
                prop.SetAttribute("pattern", pattern);

            if (descr is not null)
            {
                foreach (var (name, legacy) in new[] { ("name", "name"), ("descr", "description"), ("displayName", "displayname") })
                {
                    var c = FirstChild(descr, name) ?? FirstChild(descr, legacy);
                    if (c is null) continue;
                    var e = report.CreateElement(name);
                    e.InnerText = c.InnerText;
                    prop.AppendChild(e);
                }
            }

            if (provider is null) continue;
            foreach (var en in ChildElements(provider).Where(c => c.Name is "enumeration" or "enum"))
            {
                string? values = Attr2(en, "applicPropertyValues", "actvalues");
                if (values is null) continue;
                string? label = Attr(en, "enumerationLabel");
                foreach (var piece in values.Split('|'))
                {
                    if (HasValueText(prop, piece)) continue;
                    if (method == ListPropsMethod.Applic && whole is not null)
                    {
                        var single = new Applicability();
                        single.Assign(ident, type, piece);
                        if (!EvalApplicStmt(single.Definitions, whole, true)) continue;
                    }
                    var v = report.CreateElement("value");
                    if (label is not null) v.SetAttribute("label", label);
                    v.InnerText = piece;
                    prop.AppendChild(v);
                }
            }
        }

        if (pct is null) return;
        foreach (var product in Descendants(pct).Where(e => e.Name == "product").ToList())
        {
            var p = report.CreateElement("product");
            if (product.GetAttributeNode("id") is { } id) p.SetAttribute("ident", id.Value);

            if (method == ListPropsMethod.Applic)
            {
                var defs = new Applicability();
                foreach (var assign in ChildElements(product).Where(c => c.Name == "assign"))
                {
                    var na = report.CreateElement("assign");
                    string ai = assign.GetAttribute("applicPropertyIdent"), at = assign.GetAttribute("applicPropertyType"),
                        av = assign.GetAttribute("applicPropertyValue");
                    na.SetAttribute("applicPropertyIdent", ai);
                    na.SetAttribute("applicPropertyType", at);
                    na.SetAttribute("applicPropertyValue", av);
                    p.AppendChild(na);
                    defs.Assign(ai, at, av);
                }
                if (whole is not null && !EvalApplicStmt(defs.Definitions, whole, false)) continue;
            }
            obj.AppendChild(p);
        }
    }

    internal static IEnumerable<XmlElement> Ancestors(XmlNode node)
    {
        for (var p = node.ParentNode; p is XmlElement e; p = p.ParentNode) yield return e;
    }
}
