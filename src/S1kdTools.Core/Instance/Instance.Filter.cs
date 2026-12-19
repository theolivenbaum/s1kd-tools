// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using System.Xml;

namespace S1kdTools;

/// <summary>How far <see cref="Instance.Filter"/> goes beyond removing non-applicable content.</summary>
public enum FilterMode { Default = 0, Reduce = 1, Simplify = 2, Prune = 3 }

/// <summary>Applicability filtering of CSDB objects and the building blocks of <c>s1kd-instance</c>.</summary>
public static partial class Instance
{
    // ------------------------------------------------------------------ helpers

    internal static IEnumerable<XmlElement> ChildElements(XmlNode node)
    {
        for (var c = node.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement e) yield return e;
    }

    internal static List<XmlElement> ChildElementsList(XmlNode node) => ChildElements(node).ToList();

    internal static XmlElement? FirstChild(XmlNode node, string name)
    {
        for (var c = node.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement e && e.Name == name) return e;
        return null;
    }

    internal static bool HasElementChild(XmlNode node) => ChildElements(node).Any();

    /// <summary>All elements at or below <paramref name="node"/>, document order.</summary>
    internal static IEnumerable<XmlElement> DescendantsOrSelf(XmlNode node)
    {
        if (node is XmlElement e) yield return e;
        foreach (var d in Descendants(node)) yield return d;
    }

    /// <summary>All elements below <paramref name="node"/>, document order.</summary>
    internal static IEnumerable<XmlElement> Descendants(XmlNode node)
    {
        var stack = new Stack<XmlNode>();
        for (var c = node.LastChild; c is not null; c = c.PreviousSibling) stack.Push(c);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            if (n is not XmlElement e) continue;
            yield return e;
            for (var c = e.LastChild; c is not null; c = c.PreviousSibling) stack.Push(c);
        }
    }

    internal static XmlElement? FirstDescendant(XmlNode node, string name) =>
        Descendants(node).FirstOrDefault(e => e.Name == name);

    internal static XmlElement? FirstDescendant(XmlNode node, params string[] names) =>
        Descendants(node).FirstOrDefault(e => names.Contains(e.Name));

    internal static string? Attr(XmlElement? e, string name) => e?.GetAttributeNode(name)?.Value;

    internal static string? Attr2(XmlElement e, string name, string legacy) =>
        e.GetAttributeNode(name)?.Value ?? e.GetAttributeNode(legacy)?.Value;

    internal static void Remove(XmlNode node) => node.ParentNode?.RemoveChild(node);

    internal static XmlDocument Owner(XmlNode node) => node as XmlDocument ?? node.OwnerDocument!;

    /// <summary>Evaluates the first assert child of an applic, else its first evaluate child, else <paramref name="assume"/>.</summary>
    internal static bool EvalApplicStmt(XmlNode defs, XmlNode applic, bool assume)
    {
        XmlElement? stmt = null;
        foreach (var c in ChildElements(applic))
            if (c.LocalName == "assert") { stmt = c; break; }
        if (stmt is null)
            foreach (var c in ChildElements(applic))
                if (c.LocalName == "evaluate") { stmt = c; break; }
        return stmt is null ? assume : Applicability.EvalApplic(defs, stmt, assume);
    }

    private static XmlElement? FindAnnotation(XmlNode? group, string id)
    {
        if (group is null) return null;
        foreach (var e in Descendants(group))
            if (e.GetAttribute("id") == id && e.HasAttribute("id")) return e;
        return null;
    }

    // ------------------------------------------------------------------ libs1kd entry point

    /// <summary>A filtered deep copy of <paramref name="doc"/>.</summary>
    public static XmlDocument Filter(XmlDocument doc, Applicability app, FilterMode mode)
    {
        var clone = (XmlDocument)doc.CloneNode(true);
        var defs = app.Definitions;
        if (!HasElementChild(defs)) return clone;

        var root = clone.DocumentElement;
        if (root is null) return clone;
        XmlNode? group = FirstDescendant(clone, "referencedApplicGroup");
        if (group is null || !HasElementChild(group)) return clone;

        StripApplic(defs, group, root);

        if (mode >= FilterMode.Reduce)
        {
            CleanApplicStmts(defs, group, mode < FilterMode.Prune);
            if (!HasElementChild(group)) { Remove(group); group = null; }
            CleanApplic(group, root);
            if (mode >= FilterMode.Simplify && group is not null)
                group = SimplApplicClean(defs, group, mode == FilterMode.Prune);
            if (mode != FilterMode.Prune && group is not null)
                group = RemSupersets(defs, group, root, mode < FilterMode.Simplify);
        }

        return clone;
    }

    // ------------------------------------------------------------------ building blocks

    /// <summary>Removes (or tags) every element whose annotation is not applicable.</summary>
    public static void StripApplic(XmlNode defs, XmlNode? referencedApplicGroup, XmlNode node, bool tagNonApplic = false)
    {
        Dictionary<string, XmlElement>? ids = null;
        if (referencedApplicGroup is not null)
        {
            ids = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
            foreach (var e in Descendants(referencedApplicGroup))
            {
                var id = e.GetAttributeNode("id");
                if (id is not null) ids.TryAdd(id.Value, e);
            }
        }
        Strip(defs, ids, node, tagNonApplic);
    }

    private static void Strip(XmlNode defs, Dictionary<string, XmlElement>? ids, XmlNode node, bool tag)
    {
        if (node is XmlElement e)
        {
            string? r = e.GetAttributeNode("applicRefId")?.Value;
            if (string.IsNullOrEmpty(r)) r = e.GetAttributeNode("refapplic")?.Value;
            if (!string.IsNullOrEmpty(r) && ids is not null && ids.TryGetValue(r, out var applic)
                && !EvalApplicStmt(defs, applic, true))
            {
                if (tag)
                    e.PrependChild(Owner(e).CreateProcessingInstruction("notApplicable", ""));
                else
                    Remove(e);
                return;
            }
        }
        else if (node is not XmlDocument)
        {
            return;
        }

        var children = new List<XmlNode>();
        for (var c = node.FirstChild; c is not null; c = c.NextSibling) children.Add(c);
        foreach (var c in children) Strip(defs, ids, c, tag);
    }

    /// <summary>Removes the group's statements that are false or (with <paramref name="remTrue"/>) definitely true.</summary>
    public static void CleanApplicStmts(XmlNode defs, XmlNode referencedApplicGroup, bool remTrue)
    {
        foreach (var child in ChildElementsList(referencedApplicGroup))
        {
            if (!EvalApplicStmt(defs, child, true) || (remTrue && EvalApplicStmt(defs, child, false)))
                Remove(child);
        }
    }

    private static HashSet<string> GroupIds(XmlNode? group)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (group is null) return set;
        foreach (var e in Descendants(group))
        {
            var id = e.GetAttributeNode("id");
            if (id is not null) set.Add(id.Value);
        }
        return set;
    }

    /// <summary>Removes <c>applicRefId</c>s that no longer match an annotation of the group.</summary>
    public static void CleanApplic(XmlNode? referencedApplicGroup, XmlNode node)
    {
        var ids = GroupIds(referencedApplicGroup);
        foreach (var e in DescendantsOrSelf(node).ToList())
        {
            var a = e.GetAttributeNode("applicRefId");
            if (a is not null && !ids.Contains(a.Value)) e.RemoveAttributeNode(a);
        }
    }

    /// <summary>Removes resolved parts of annotations; true when <paramref name="node"/> itself (an applic) was removed.</summary>
    public static bool SimplApplic(XmlNode defs, XmlNode node, bool remTrue, bool cleanDispText = false)
    {
        if (node is XmlElement e)
        {
            switch (e.LocalName)
            {
                case "applic":
                    if ((remTrue && EvalApplicStmt(defs, e, false)) || !EvalApplicStmt(defs, e, true))
                    {
                        Remove(e);
                        return true;
                    }
                    break;
                case "evaluate":
                case "assert":
                    if ((remTrue && Applicability.EvalApplic(defs, e, false)) || !Applicability.EvalApplic(defs, e, true))
                    {
                        if (cleanDispText)
                        {
                            var applic = NearestAncestor(e, "applic");
                            if (applic is not null)
                            {
                                var dt = FirstChild(applic, "displayText") ?? FirstChild(applic, "displaytext");
                                if (dt is not null) Remove(dt);
                            }
                        }
                        Remove(e);
                        return false;
                    }
                    break;
            }
        }

        var children = new List<XmlNode>();
        for (var c = node.FirstChild; c is not null; c = c.NextSibling) children.Add(c);
        foreach (var c in children) SimplApplic(defs, c, remTrue, cleanDispText);
        return false;
    }

    internal static XmlElement? NearestAncestor(XmlNode node, string localName)
    {
        for (var p = node.ParentNode; p is not null; p = p.ParentNode)
            if (p is XmlElement pe && pe.LocalName == localName) return pe;
        return null;
    }

    /// <summary>Collapses every <c>evaluate</c> with fewer than two element children (post-order).</summary>
    public static void SimplApplicEvals(XmlNode? node)
    {
        if (node is null) return;
        var children = new List<XmlNode>();
        for (var c = node.FirstChild; c is not null; c = c.NextSibling) children.Add(c);
        foreach (var c in children) SimplApplicEvals(c);

        if (node is XmlElement e && e.LocalName == "evaluate" && ChildElements(e).Count() < 2)
        {
            var parent = e.ParentNode;
            XmlElement? repl = ChildElements(e).FirstOrDefault(c => c.LocalName == "assert")
                ?? ChildElements(e).FirstOrDefault(c => c.LocalName == "evaluate");
            if (parent is null) return;
            if (repl is not null) parent.InsertBefore(repl, e);
            parent.RemoveChild(e);
        }
    }

    /// <summary><see cref="SimplApplic"/> then <see cref="SimplApplicEvals"/> on the group; null when the group went.</summary>
    public static XmlNode? SimplApplicClean(XmlNode defs, XmlNode? referencedApplicGroup, bool remTrue, bool cleanDispText = false)
    {
        if (referencedApplicGroup is null) return null;
        SimplApplic(defs, referencedApplicGroup, remTrue, cleanDispText);
        SimplApplicEvals(referencedApplicGroup);
        if (!ChildElements(referencedApplicGroup).Any(c => c.LocalName == "applic"))
        {
            Remove(referencedApplicGroup);
            return null;
        }
        return referencedApplicGroup;
    }

    /// <summary>Removes annotations that are supersets of the definitions.</summary>
    public static XmlNode? RemSupersets(XmlNode defs, XmlNode? referencedApplicGroup, XmlNode root, bool simpl)
    {
        if (referencedApplicGroup is null) return null;
        foreach (var applic in ChildElementsList(referencedApplicGroup))
        {
            if (applic.LocalName != "applic") continue;
            if (IsSuperset(defs, applic, simpl)) Remove(applic);
        }
        CleanApplic(referencedApplicGroup, root);
        if (!HasElementChild(referencedApplicGroup))
        {
            Remove(referencedApplicGroup);
            return null;
        }
        return referencedApplicGroup;
    }

    private static bool IsSuperset(XmlNode defs, XmlElement applic, bool simpl)
    {
        // Work on copies held in a private document so that removals have a parent.
        var work = XmlUtils.NewDocument();
        var holder = work.CreateElement("work");
        work.AppendChild(holder);
        var copyDefs = (XmlElement)work.ImportNode(defs, true);
        var copy = (XmlElement)work.ImportNode(applic, true);
        holder.AppendChild(copyDefs);
        holder.AppendChild(copy);

        if (simpl)
        {
            SimplApplic(copyDefs, copy, true);
            SimplApplicEvals(copy);
        }

        foreach (var assert in Descendants(copy).Where(d => d.LocalName == "assert").ToList())
        {
            string? ident = Attr2(assert, "applicPropertyIdent", "actidref");
            string? type = Attr2(assert, "applicPropertyType", "actreftype");
            XmlElement? def = null;
            foreach (var d in ChildElements(copyDefs))
            {
                if (Attr(d, "applicPropertyIdent") == ident && Attr(d, "applicPropertyType") == type) { def = d; break; }
            }
            if (def is null || ident is null || type is null) continue;
            if (!Applicability.EvalAssert(copyDefs, assert, true)) continue;

            string? values = Attr2(assert, "applicPropertyValues", "actvalues");
            if (values is null) continue;
            if (assert.ParentNode is not XmlElement parent || parent.LocalName != "evaluate") continue;
            string? op = Attr2(parent, "andOr", "operator");
            if (op is null) continue;
            if (op == "and" && !Applicability.EvalAssert(copyDefs, assert, false)) continue;

            Remove(assert);
            var single = def.GetAttributeNode("applicPropertyValues");
            if (single is not null)
            {
                if (Csdb.IsInSet(single.Value, values)) def.RemoveAttributeNode(single);
            }
            else
            {
                foreach (var v in ChildElementsList(def))
                    if (Csdb.IsInSet(v.InnerText, values)) def.RemoveChild(v);
            }
            if (def.GetAttributeNode("applicPropertyValues") is null && !HasElementChild(def))
                copyDefs.RemoveChild(def);
        }

        if (!Descendants(copy).Any(d => d.LocalName == "assert"))
            return EvalApplicStmt(copyDefs, applic, true);
        return EvalApplicStmt(copyDefs, copy, false);
    }

    /// <summary>Points references to duplicate annotations at the first of them.</summary>
    public static XmlNode? RemDuplAnnotations(XmlDocument doc, XmlNode? referencedApplicGroup)
    {
        if (referencedApplicGroup is null) return null;

        var stmts = new List<XmlElement>();
        foreach (var e in Descendants(doc))
        {
            if (e.LocalName != "assert" && e.LocalName != "evaluate") continue;
            if (e.ParentNode is XmlElement a && a.LocalName == "applic"
                && a.ParentNode is XmlElement g && g.LocalName == "referencedApplicGroup")
                stmts.Add(e);
        }

        if (stmts.Count > 1)
        {
            var refs = Descendants(doc).Where(e => e.HasAttribute("applicRefId")).ToList();
            var norm = stmts.Select(Normalized).ToList();
            for (int i = 0; i < stmts.Count; i++)
            {
                for (int j = i + 1; j < stmts.Count; j++)
                {
                    if (norm[i] != norm[j]) continue;
                    string idj = ((XmlElement)stmts[j].ParentNode!).GetAttribute("id");
                    if (idj.Length == 0) continue;
                    string idi = ((XmlElement)stmts[i].ParentNode!).GetAttribute("id");
                    foreach (var r in refs)
                        if (r.GetAttribute("applicRefId") == idj) r.SetAttribute("applicRefId", idi);
                }
            }
        }

        if (!HasElementChild(referencedApplicGroup))
        {
            Remove(referencedApplicGroup);
            return null;
        }

        foreach (var e in Descendants(doc).Where(e => e.HasAttribute("applicRefId")).ToList())
        {
            string v = e.GetAttribute("applicRefId");
            for (var p = e.ParentNode; p is XmlElement pe; p = p.ParentNode)
            {
                var pa = pe.GetAttributeNode("applicRefId");
                if (pa is not null && pa.Value == v)
                {
                    e.RemoveAttribute("applicRefId");
                    break;
                }
            }
        }

        return referencedApplicGroup;
    }

    private static string Normalized(XmlNode node)
    {
        var d = new XmlDocument { PreserveWhitespace = false };
        try
        {
            d.LoadXml(node.OuterXml);
            return d.DocumentElement?.OuterXml ?? "";
        }
        catch (XmlException)
        {
            return node.OuterXml;
        }
    }

    /// <summary>Removes the group's annotations that nothing references.</summary>
    public static XmlNode? RemUnusedAnnotations(XmlDocument doc, XmlNode? referencedApplicGroup)
    {
        if (referencedApplicGroup is null) return null;
        string attr = referencedApplicGroup.LocalName == "inlineapplics" ? "refapplic" : "applicRefId";
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in Descendants(doc))
        {
            var a = e.GetAttributeNode(attr);
            if (a is not null) used.Add(a.Value);
        }
        foreach (var applic in ChildElementsList(referencedApplicGroup))
        {
            if (applic.LocalName != "applic") continue;
            if (!used.Contains(applic.GetAttribute("id"))) Remove(applic);
        }
        if (!HasElementChild(referencedApplicGroup))
        {
            Remove(referencedApplicGroup);
            return null;
        }
        return referencedApplicGroup;
    }

    // ------------------------------------------------------------------ definitions

    /// <summary>Adds a value to the definition of (ident, type), creating or extending it.</summary>
    public static void DefineApplicValue(XmlElement defs, string ident, string type, string value, bool perDm, bool userDefined)
    {
        XmlElement? existing = null;
        foreach (var c in ChildElements(defs))
            if (Attr(c, "applicPropertyIdent") == ident && Attr(c, "applicPropertyType") == type) existing = c;

        var doc = Owner(defs);
        if (existing is null)
        {
            var a = doc.CreateElement("assert");
            a.SetAttribute("applicPropertyIdent", ident);
            a.SetAttribute("applicPropertyType", type);
            a.SetAttribute("applicPropertyValues", value);
            a.SetAttribute("userDefined", userDefined ? "true" : "false");
            if (perDm) a.SetAttribute("perDm", "true");
            defs.AppendChild(a);
            return;
        }

        bool allowed = userDefined || existing.GetAttribute("userDefined") != "true";
        if (!allowed) return;

        var single = existing.GetAttributeNode("applicPropertyValues");
        if (single is not null)
        {
            if (single.Value == value) return;
            string old = single.Value;
            existing.RemoveAttributeNode(single);
            var v1 = doc.CreateElement("value");
            v1.InnerText = old;
            existing.AppendChild(v1);
            var v2 = doc.CreateElement("value");
            v2.InnerText = value;
            existing.AppendChild(v2);
        }
        else
        {
            foreach (XmlNode c in existing.ChildNodes)
                if (c.InnerText == value) return;
            var v = doc.CreateElement("value");
            v.InnerText = value;
            existing.AppendChild(v);
        }
    }

    /// <summary>Removes the per-object definitions.</summary>
    public static void ClearPerDmApplic(XmlElement defs)
    {
        foreach (var c in ChildElementsList(defs))
            if (c.HasAttribute("perDm")) defs.RemoveChild(c);
    }

    /// <summary>The <c>ident:type=value</c> shape of applicability definitions.</summary>
    internal static readonly Regex DefinitionPattern = new(@"^[^:]+:(prodattr|condition)=[^|~]", RegexOptions.CultureInvariant);

    /// <summary>Splits a definition argument; null when it is malformed.</summary>
    internal static (string Ident, string Type, string Value)? ParseDefinition(string arg)
    {
        if (!DefinitionPattern.IsMatch(arg)) return null;
        int colon = arg.IndexOf(':');
        int eq = arg.IndexOf('=', colon + 1);
        return (arg[..colon], arg[(colon + 1)..eq], arg[(eq + 1)..]);
    }

    /// <summary>Defines the assigns of a PCT product; the number of assigns accepted.</summary>
    public static int LoadApplicFromPct(XmlElement defs, XmlDocument pct, string product, bool perDm = false)
    {
        var products = new List<XmlElement>();
        var key = ParseDefinition(product);
        foreach (var p in Descendants(pct))
        {
            if (p.LocalName != "product") continue;
            if (key is { } k)
            {
                if (ChildElements(p).Any(a => a.LocalName == "assign"
                        && Attr(a, "applicPropertyIdent") == k.Ident
                        && Attr(a, "applicPropertyType") == k.Type
                        && Attr(a, "applicPropertyValue") == k.Value))
                    products.Add(p);
            }
            else if (p.GetAttributeNode("id")?.Value == product)
            {
                products.Add(p);
                break;
            }
        }

        int n = 0;
        foreach (var p in products)
        {
            foreach (var a in ChildElements(p))
            {
                if (a.LocalName != "assign") continue;
                string? ident = Attr(a, "applicPropertyIdent"), type = Attr(a, "applicPropertyType"), value = Attr(a, "applicPropertyValue");
                if (string.IsNullOrEmpty(ident) || string.IsNullOrEmpty(type) || string.IsNullOrEmpty(value)) continue;
                DefineApplicValue(defs, ident, type, value, perDm, true);
                n++;
            }
        }
        return n;
    }
}
