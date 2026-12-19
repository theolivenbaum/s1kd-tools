// SPDX-License-Identifier: MIT

using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.XPath;

namespace S1kdTools;

public static partial class BrexCheck
{
    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, out XmlDocument report) =>
        Check(doc, brex, opts, "-", "-", out report);

    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, string docPath, string brexPath, out XmlDocument report) =>
        Check(doc, [new BrexModule(brex, brexPath)], opts, docPath, false, null, out report);

    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, out XmlDocument report) =>
        Check(doc, brexChain, opts, docPath, brexChain.Count > 1, null, out report);

    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, bool layered, out XmlDocument report) =>
        Check(doc, brexChain, opts, docPath, layered, null, out report);

    /// <summary>Checks <paramref name="doc"/> against every module of <paramref name="brexChain"/>; returns the number of counted errors.</summary>
    public static int Check(XmlDocument doc, IReadOnlyList<BrexModule> brexChain, BrexCheckOptions opts, string docPath, bool layered,
                            BrexSeverityLevels? brsl, out XmlDocument report)
    {
        report = XmlUtils.NewDocument();
        var root = report.CreateElement("brexCheck");
        report.AppendChild(root);
        root.SetAttribute("layered", layered ? "yes" : "no");
        root.SetAttribute("checkObjectValues", opts.HasFlag(BrexCheckOptions.Values) ? "yes" : "no");
        root.SetAttribute("snsCheck", !opts.HasFlag(BrexCheckOptions.Sns) ? "no"
            : opts.HasFlag(BrexCheckOptions.StrictSns) ? "strict"
            : opts.HasFlag(BrexCheckOptions.UnstrictSns) ? "unstrict" : "normal");
        root.SetAttribute("notationCheck", opts.HasFlag(BrexCheckOptions.Notations) ? "yes" : "no");

        var document = report.CreateElement("document");
        document.SetAttribute("path", docPath);
        root.AppendChild(document);

        int errors = 0;

        if (opts.HasFlag(BrexCheckOptions.Sns))
            errors += CheckSns(doc, brexChain, opts, document);

        if (opts.HasFlag(BrexCheckOptions.Notations))
            errors += CheckNotations(doc, brexChain, document);

        string schemaUrl = doc.DocumentElement?.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace)?.Value ?? "";
        foreach (var module in brexChain)
        {
            var brexEl = report.CreateElement("brex");
            brexEl.SetAttribute("path", module.Path);
            document.AppendChild(brexEl);
            errors += CheckRules(doc, module.Document, schemaUrl, opts, brsl, brexEl);
            if (!brexEl.HasChildNodes) brexEl.AppendChild(report.CreateElement("noErrors"));
        }

        return errors;
    }

    /// <summary>The structure object rules (4.x and 3.0 names) that apply to an object with this schema URL, in document order.</summary>
    private static IEnumerable<XmlElement> Rules(XmlDocument brex, string schemaUrl)
    {
        foreach (XmlElement e in brex.GetElementsByTagName("*"))
        {
            string ctxName, attr;
            if (e.Name == "structureObjectRule") { ctxName = "contextRules"; attr = "rulesContext"; }
            else if (e.Name == "objrule") { ctxName = "contextrules"; attr = "context"; }
            else continue;

            for (var a = e.ParentNode as XmlElement; a is not null; a = a.ParentNode as XmlElement)
            {
                if (a.Name != ctxName) continue;
                var ctx = a.GetAttributeNode(attr);
                if (ctx is null || ctx.Value == schemaUrl)
                {
                    yield return e;
                    break;
                }
            }
        }
    }

    private static XmlElement? Child(XmlElement e, string a, string? b = null)
    {
        foreach (XmlNode n in e.ChildNodes)
            if (n is XmlElement c && (c.Name == a || c.Name == b)) return c;
        return null;
    }

    /// <summary>Evaluates an object path as an XPath 1.0 node-set; null when it cannot be evaluated.</summary>
    private static List<XmlNode>? Evaluate(XmlDocument doc, string path)
    {
        try
        {
            var expr = XPathExpression.Compile(path);
            if (expr.ReturnType != XPathResultType.NodeSet) return null;
            var it = doc.CreateNavigator()!.Select(expr);
            var nodes = new List<XmlNode>();
            while (it.MoveNext())
                if (it.Current is IHasXmlNode h) nodes.Add(h.GetNode());
            return nodes;
        }
        catch (Exception e) when (e is XPathException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    private static XmlElement TextElement(XmlDocument owner, string name, string text)
    {
        var e = owner.CreateElement(name);
        // An empty text node keeps an empty element written with an end tag, also after ImportNode.
        e.AppendChild(owner.CreateTextNode(text));
        return e;
    }

    private static int CheckRules(XmlDocument doc, XmlDocument brex, string schemaUrl, BrexCheckOptions opts,
                                  BrexSeverityLevels? brsl, XmlElement brexEl)
    {
        var report = brexEl.OwnerDocument;
        bool checkValues = opts.HasFlag(BrexCheckOptions.Values);
        int errors = 0;

        string? defaultSeverity = null;
        if (brex.GetElementsByTagName("brex") is { Count: > 0 } brexes && brexes[0] is XmlElement firstBrex)
        {
            string d = firstBrex.GetAttribute("defaultBrSeverityLevel");
            if (d.Length > 0) defaultSeverity = d;
        }

        foreach (var rule in Rules(brex, schemaUrl).ToList())
        {
            var pathEl = Child(rule, "objectPath", "objpath");
            if (pathEl is null) continue;
            string path = pathEl.InnerText;
            string use = Child(rule, "objectUse", "objuse")?.InnerText ?? "";
            string? flag = pathEl.GetAttribute(pathEl.Name == "objpath" ? "objappl" : "allowedObjectFlag");
            if (flag.Length == 0) flag = null;

            var matched = Evaluate(doc, path);
            if (matched is null)
            {
                var xe = report.CreateElement("xpathError");
                xe.SetAttribute("xpath", XmlUtils.XPathOf(pathEl));
                xe.AppendChild(report.CreateTextNode(path));
                brexEl.AppendChild(xe);
                continue;
            }

            var values = rule.ChildNodes.OfType<XmlElement>().Where(c => c.Name is "objectValue" or "objval").ToList();

            bool violated = flag switch
            {
                "0" => matched.Count > 0,
                "1" => matched.Count == 0,
                _ => false,
            };

            if (!violated && checkValues && values.Count > 0)
                violated = matched.Any(n => !ValuePasses(n, values));

            if (!violated) continue;

            string ruleSeverity = rule.GetAttribute("brSeverityLevel");
            string? sev = ruleSeverity.Length > 0 ? ruleSeverity : defaultSeverity;

            bool counted = !(sev is not null && brsl is not null && !brsl.IsFailure(sev));
            if (counted) errors++;

            var err = report.CreateElement("error");
            if (sev is not null)
            {
                err.SetAttribute("brSeverityLevel", sev);
                if (!counted) err.SetAttribute("fail", "no");
            }
            else err.SetAttribute("fail", "yes");

            if (brsl is not null && sev is not null)
                err.AppendChild(TextElement(report, "type", brsl.Type(sev) ?? ""));

            if (Child(rule, "brDecisionRef") is { } decision)
                err.AppendChild(report.ImportNode(decision, true));

            var op = report.CreateElement("objectPath");
            if (flag is not null) op.SetAttribute("allowedObjectFlag", flag);
            op.AppendChild(report.CreateTextNode(path));
            err.AppendChild(op);

            err.AppendChild(TextElement(report, "objectUse", use));

            foreach (var v in values) err.AppendChild(report.ImportNode(v, true));

            foreach (var node in matched)
            {
                if (checkValues && values.Count > 0 && ValuePasses(node, values)) continue;
                var obj = report.CreateElement("object");
                obj.SetAttribute("xpath", XmlUtils.XPathOf(node));
                XmlNode? copy = node switch
                {
                    XmlAttribute a => a.OwnerElement is { } owner ? report.ImportNode(owner, false) : null,
                    XmlElement e => report.ImportNode(e, false),
                    XmlDocument d => d.DocumentElement is { } de ? report.ImportNode(de, false) : null,
                    _ => report.ImportNode(node, false),
                };
                if (copy is not null) obj.AppendChild(copy);
                err.AppendChild(obj);
            }

            brexEl.AppendChild(err);
        }

        return errors;
    }

    private static bool ValuePasses(XmlNode node, List<XmlElement> values)
    {
        string value = node is XmlAttribute a ? a.Value : node.InnerText;
        foreach (var v in values)
        {
            string allowed;
            string form;
            if (v.Name == "objval")
            {
                allowed = v.GetAttribute("val1");
                if (v.GetAttributeNode("val2") is { } val2) allowed += "\u007e" + val2.Value;
                form = v.GetAttribute("valtype");
            }
            else
            {
                allowed = v.GetAttribute("valueAllowed");
                form = v.GetAttribute("valueForm");
            }

            bool ok = form switch
            {
                "range" => Csdb.IsInSet(value, allowed),
                "pattern" => PatternMatches(allowed, value),
                _ => value == allowed,
            };
            if (ok) return true;
        }
        return false;
    }

    private static bool PatternMatches(string pattern, string value)
    {
        try
        {
            return Regex.IsMatch(value, "^(?:" + pattern + ")$");
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static readonly (string Element, string Code, string General1, string General2)[] SnsLevels =
    [
        ("snsSystem", "systemCode", "00", "0000"),
        ("snsSubSystem", "subSystemCode", "0", "0"),
        ("snsSubSubSystem", "subSubSystemCode", "0", "0"),
        ("snsAssy", "assyCode", "00", "0000"),
    ];

    private static int CheckSns(XmlDocument doc, IReadOnlyList<BrexModule> chain, BrexCheckOptions opts, XmlElement document)
    {
        var report = document.OwnerDocument;
        var sns = report.CreateElement("sns");
        document.AppendChild(sns);

        var scratch = XmlUtils.NewDocument();
        var group = scratch.CreateElement("snsRulesGroup");
        scratch.AppendChild(group);
        foreach (var m in chain)
            if (m.Document.GetElementsByTagName("snsRules") is { Count: > 0 } r)
                group.AppendChild(scratch.ImportNode(r[0]!, true));

        var dmCode = doc.DocumentElement?.Name == "dmodule" ? doc.SelectSingleNode("//dmIdent//dmCode") as XmlElement : null;
        if (dmCode is null || !group.HasChildNodes)
        {
            sns.AppendChild(report.CreateElement("noErrors"));
            return 0;
        }

        string[] codes = SnsLevels.Select(l => dmCode.GetAttribute(l.Code)).ToArray();
        bool strict = opts.HasFlag(BrexCheckOptions.StrictSns);
        bool unstrict = !strict && opts.HasFlag(BrexCheckOptions.UnstrictSns);

        XmlElement context = group;
        for (int level = 0; level < 4; level++)
        {
            var (elName, codeName, g1, g2) = SnsLevels[level];
            string code = codes[level];
            bool hasLevel = context.GetElementsByTagName(elName).Count > 0;
            bool check = strict || (unstrict ? hasLevel : (code != g1 && code != g2) || hasLevel);
            if (!check) continue;

            XmlElement? found = null;
            foreach (XmlElement e in context.GetElementsByTagName(elName))
            {
                if (Child(e, "snsCode") is { } sc && sc.InnerText == code)
                {
                    found = e;
                    break;
                }
            }

            if (found is null)
            {
                string invalid = level switch
                {
                    0 => codes[0],
                    1 => codes[0] + "-" + codes[1],
                    2 => codes[0] + "-" + codes[1] + codes[2],
                    _ => codes[0] + "-" + codes[1] + codes[2] + "-" + codes[3],
                };
                var err = report.CreateElement("error");
                err.AppendChild(TextElement(report, "code", codeName));
                err.AppendChild(TextElement(report, "invalidValue", invalid));
                sns.AppendChild(err);
                return 1;
            }
            context = found;
        }

        sns.AppendChild(report.CreateElement("noErrors"));
        return 0;
    }

    private static int CheckNotations(XmlDocument doc, IReadOnlyList<BrexModule> chain, XmlElement document)
    {
        if (doc.DocumentType is not { } doctype) return 0;
        var report = document.OwnerDocument;
        var notations = report.CreateElement("notations");
        document.AppendChild(notations);

        var rules = new List<XmlElement>();
        foreach (var m in chain)
            if (m.Document.GetElementsByTagName("notationRuleList") is { Count: > 0 } l && l[0] is XmlElement list)
                rules.AddRange(list.GetElementsByTagName("notationRule").OfType<XmlElement>());

        var names = new List<string>();
        foreach (XmlEntity entity in doctype.Entities)
            if (!string.IsNullOrEmpty(entity.NotationName) && !names.Contains(entity.NotationName))
                names.Add(entity.NotationName);

        int errors = 0;
        foreach (var name in names)
        {
            bool allowed = rules.Any(r => r.ChildNodes.OfType<XmlElement>().Any(n =>
                n.Name == "notationName" && n.InnerText == name
                && n.GetAttributeNode("allowedNotationFlag") is { } f && f.Value != "0"));
            if (allowed) continue;

            errors++;
            var err = report.CreateElement("error");
            err.AppendChild(TextElement(report, "invalidNotation", name));
            if (rules.Count > 0 && Child(rules[0], "objectUse") is { } use)
                err.AppendChild(report.ImportNode(use, true));
            notations.AppendChild(err);
        }

        if (errors == 0) notations.AppendChild(report.CreateElement("noErrors"));
        return errors;
    }
}
