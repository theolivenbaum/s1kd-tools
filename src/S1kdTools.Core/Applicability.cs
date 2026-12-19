// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools;

/// <summary>Evaluation of S1000D applicability annotations against defined property values.</summary>
public sealed class Applicability
{
    private readonly XmlDocument _doc;

    public Applicability()
    {
        _doc = XmlUtils.NewDocument();
        Definitions = _doc.CreateElement("assigns");
        _doc.AppendChild(Definitions);
    }

    /// <summary>The definitions element: one child per defined property.</summary>
    public XmlElement Definitions { get; }

    /// <summary>Defines a single-valued property.</summary>
    public void Assign(string ident, string type, string value)
    {
        var assign = _doc.CreateElement("assign");
        assign.SetAttribute("applicPropertyIdent", ident);
        assign.SetAttribute("applicPropertyType", type);
        assign.SetAttribute("applicPropertyValues", value);
        Definitions.AppendChild(assign);
    }

    /// <summary>Evaluates an assert or evaluate element against <see cref="Definitions"/>.</summary>
    public bool Eval(XmlNode node, bool assume) => EvalApplic(Definitions, node, assume);

    private static XmlElement? FindDefinition(XmlNode defs, string ident, string type)
    {
        foreach (XmlNode child in defs.ChildNodes)
        {
            if (child is not XmlElement e) continue;
            if (e.GetAttributeNode("applicPropertyIdent")?.Value == ident &&
                e.GetAttributeNode("applicPropertyType")?.Value == type)
                return e;
        }
        return null;
    }

    /// <summary>Whether the asserted <paramref name="value"/> set holds for the defined property.</summary>
    public static bool IsApplic(XmlNode defs, string? ident, string? type, string? value, bool assume)
    {
        if (ident is null || type is null || value is null) return assume;

        var def = FindDefinition(defs, ident, type);
        if (def is null) return assume;

        var single = def.GetAttributeNode("applicPropertyValues");
        if (single is not null) return Csdb.IsInSet(single.Value, value);

        if (!assume) return false;

        foreach (XmlNode child in def.ChildNodes)
            if (Csdb.IsInSet(child.InnerText, value)) return true;

        return false;
    }

    private static string? Attr(XmlNode node, string name, string legacy)
    {
        if (node is not XmlElement e) return null;
        return e.GetAttributeNode(name)?.Value ?? e.GetAttributeNode(legacy)?.Value;
    }

    /// <summary>Evaluates one <c>assert</c>.</summary>
    public static bool EvalAssert(XmlNode defs, XmlNode assert, bool assume) =>
        IsApplic(defs,
            Attr(assert, "applicPropertyIdent", "actidref"),
            Attr(assert, "applicPropertyType", "actreftype"),
            Attr(assert, "applicPropertyValues", "actvalues"),
            assume);

    /// <summary>Evaluates one <c>evaluate</c>.</summary>
    public static bool EvalEvaluate(XmlNode defs, XmlNode evaluate, bool assume)
    {
        string? op = Attr(evaluate, "andOr", "operator");
        if (op is null) return false;
        bool and = op == "and";

        bool result = assume;
        foreach (XmlNode child in evaluate.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element) continue;
            if (child.LocalName != "assert" && child.LocalName != "evaluate") continue;
            result = EvalApplic(defs, child, assume);
            if (and && !result) break;
            if (!and && result) break;
        }
        return result;
    }

    /// <summary>Evaluates an <c>assert</c> or <c>evaluate</c>; anything else is false.</summary>
    public static bool EvalApplic(XmlNode defs, XmlNode node, bool assume) => node.LocalName switch
    {
        "assert" when node.NodeType == XmlNodeType.Element => EvalAssert(defs, node, assume),
        "evaluate" when node.NodeType == XmlNodeType.Element => EvalEvaluate(defs, node, assume),
        _ => false,
    };

    /// <summary>Whether two annotations are the same structure, ignoring whitespace-only text.</summary>
    public static bool SameAnnotation(XmlNode a, XmlNode b) => Normalized(a) == Normalized(b);

    /// <summary>The node re-parsed without whitespace-only text, as markup (its own markup if it does not parse).</summary>
    internal static string Normalized(XmlNode node)
    {
        var doc = new XmlDocument { PreserveWhitespace = false };
        try
        {
            doc.LoadXml(node.OuterXml);
            return doc.DocumentElement?.OuterXml ?? "";
        }
        catch (XmlException)
        {
            return node.OuterXml;
        }
    }

    /// <summary>ANDs each CCT dependency test onto the assertions in <paramref name="doc"/> that use a dependant value.</summary>
    public static void AddCctDepends(XmlDocument doc, XmlDocument cct, string? id)
    {
        if (doc.DocumentElement is null || cct.DocumentElement is null) return;

        var deps = new List<XmlElement>();
        foreach (XmlElement dep in cct.GetElementsByTagName("dependency"))
        {
            if (dep.ParentNode is not XmlElement cond || cond.LocalName != "cond") continue;
            if (id is not null && cond.GetAttribute("id") != id) continue;
            deps.Add(dep);
        }

        foreach (var dep in deps)
        {
            var cond = (XmlElement)dep.ParentNode!;
            string condId = cond.GetAttribute("id");
            string test = dep.GetAttribute("dependencyTest");
            string vals = dep.GetAttribute("forCondValues");

            XmlElement? testApplic = null;
            foreach (XmlElement a in cct.GetElementsByTagName("applic"))
            {
                if (a.GetAttribute("id") == test) { testApplic = a; break; }
            }
            if (testApplic is null) continue;

            foreach (var v in vals.Split('|'))
            {
                if (v.Length == 0) continue;
                var asserts = new List<XmlElement>();
                foreach (XmlElement a in doc.GetElementsByTagName("assert"))
                {
                    if (a.GetAttribute("applicPropertyIdent") == condId && a.GetAttribute("applicPropertyType") == "condition")
                        asserts.Add(a);
                }
                foreach (var a in asserts) AddDependency(doc, a, testApplic, condId, v);
            }

            var subs = new List<string>();
            foreach (XmlElement a in testApplic.GetElementsByTagName("assert"))
            {
                if (a.HasAttribute("applicPropertyIdent") && a.GetAttribute("applicPropertyType") == "condition")
                    subs.Add(a.GetAttribute("applicPropertyIdent"));
            }
            foreach (var sub in subs) AddCctDepends(doc, cct, sub);
        }
    }

    private static XmlElement NewAssert(XmlDocument doc, string ident, string value)
    {
        var a = doc.CreateElement("assert");
        a.SetAttribute("applicPropertyIdent", ident);
        a.SetAttribute("applicPropertyType", "condition");
        a.SetAttribute("applicPropertyValues", value);
        return a;
    }

    private static void AddDependency(XmlDocument doc, XmlElement assert, XmlElement testApplic, string condId, string forval)
    {
        if (assert.ParentNode is not { } parent) return;

        var e = doc.CreateElement("evaluate");
        e.SetAttribute("andOr", "or");
        bool matched = false;

        foreach (var p in assert.GetAttribute("applicPropertyValues").Split('|'))
        {
            if (p.Length == 0) continue;
            if (p == forval)
            {
                matched = true;
                var and = doc.CreateElement("evaluate");
                and.SetAttribute("andOr", "and");
                foreach (XmlNode child in testApplic.ChildNodes)
                {
                    if (child is XmlElement ce && (ce.LocalName == "assert" || ce.LocalName == "evaluate"))
                        and.AppendChild(doc.ImportNode(ce, true));
                }
                and.AppendChild(NewAssert(doc, condId, p));
                e.AppendChild(and);
            }
            else
            {
                e.AppendChild(NewAssert(doc, condId, p));
            }
        }

        if (!matched) return;

        string op = (parent as XmlElement)?.GetAttribute("andOr") ?? "";

        if (e.ChildNodes.Count == 1 || op == "or")
        {
            foreach (var child in e.ChildNodes.Cast<XmlNode>().ToList())
            {
                if (op.Length > 0 && child is XmlElement ce && ce.LocalName == "evaluate" && ce.GetAttribute("andOr") == op)
                {
                    foreach (var gc in ce.ChildNodes.Cast<XmlNode>().ToList())
                        parent.InsertBefore(gc, assert);
                }
                else
                {
                    parent.InsertBefore(child, assert);
                }
            }
        }
        else
        {
            parent.InsertBefore(e, assert);
        }

        parent.RemoveChild(assert);
    }
}
