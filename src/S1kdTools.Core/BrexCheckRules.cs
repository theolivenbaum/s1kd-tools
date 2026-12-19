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
            errors += CheckNotations(doc, brexChain, document, SchemaUrl(doc));

        string schemaUrl = SchemaUrl(doc);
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

    private static string SchemaUrl(XmlDocument doc) =>
        doc.DocumentElement?.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace)?.Value ?? "";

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

    /// <summary>
    /// Evaluates an object path as an XPath 1.0 node-set, falling back to the XPath 2.0 binding expressions
    /// of <see cref="XPathBinders"/> (for/let/some/every); null when it cannot be evaluated.
    /// </summary>
    private static List<XmlNode>? Evaluate(XmlDocument doc, string path)
    {
        XPathExpression expr;
        try
        {
            expr = XPathExpression.Compile(path);
        }
        catch (XPathException)
        {
            return XPathBinders.Select(doc, path);
        }

        try
        {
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

            // allowedObjectFlag="0" with objectValues restricts the values (the Chap 4.10.2 example BREX:
            // "applies a small subset of information codes"): only values outside the list violate it.
            bool valueRestriction = flag == "0" && values.Count > 0;

            // A pattern that is not an XSD regular expression: the rule's values cannot be checked.
            if (checkValues && values.Count > 0 && matched.Count > 0 && InvalidPattern(values) is { } bad)
            {
                var pe = report.CreateElement("patternError");
                pe.SetAttribute("xpath", XmlUtils.XPathOf(bad.Value));
                pe.SetAttribute("pattern", PatternOf(bad.Value));
                pe.AppendChild(report.CreateTextNode(bad.Message));
                brexEl.AppendChild(pe);
                values = [];
            }

            bool violated = flag switch
            {
                "0" => !valueRestriction && matched.Count > 0,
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

    /// <summary>valueForm="pattern" is an XML Schema regular expression matching the whole value (Chap 4.10.2.2 Para 2.1.3).</summary>
    private static bool PatternMatches(string pattern, string value) =>
        XsdRegex.TryCompile(pattern, out var regex, out _) && regex!.IsMatch(value);

    private static string PatternOf(XmlElement v) =>
        v.Name == "objval" ? v.GetAttribute("val1") : v.GetAttribute("valueAllowed");

    private static bool IsPattern(XmlElement v) =>
        (v.Name == "objval" ? v.GetAttribute("valtype") : v.GetAttribute("valueForm")) == "pattern";

    /// <summary>The first pattern value that is not a valid XSD regular expression, with the reason.</summary>
    private static (XmlElement Value, string Message)? InvalidPattern(List<XmlElement> values)
    {
        foreach (var v in values)
            if (IsPattern(v) && !XsdRegex.TryCompile(PatternOf(v), out _, out var error))
                return (v, error!);
        return null;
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

    /// <summary>
    /// Notation rules (S1000D Issue 7 Chap 4.10.2.2 Para 2.2): a <c>notationRuleList</c> whose
    /// <c>contextRules</c> names no schema gives the base set; one under <c>contextRules</c> whose
    /// <c>rulesContext</c> is the object's schema restricts it for that schema. In a list,
    /// <c>allowedNotationFlag="0"</c> excludes the notation; <c>"1"</c> (or no flag) includes it, and a list
    /// with inclusions allows only what it includes (a schema-specific list with inclusions redefines the
    /// set for that schema). With no applicable list the BREX does not restrict notations. A notation
    /// matches a <c>notationName</c> by name (case ignored) or by its public or system identifier.
    /// Every module of the chain must allow the notation.
    /// </summary>
    private static int CheckNotations(XmlDocument doc, IReadOnlyList<BrexModule> chain, XmlElement document, string schemaUrl)
    {
        if (doc.DocumentType is not { } doctype) return 0;
        var report = document.OwnerDocument;
        var notations = report.CreateElement("notations");
        document.AppendChild(notations);

        var names = new List<string>();
        foreach (XmlEntity entity in doctype.Entities)
            if (!string.IsNullOrEmpty(entity.NotationName) && !names.Contains(entity.NotationName))
                names.Add(entity.NotationName);

        int errors = 0;
        foreach (var name in names)
        {
            var declared = doctype.Notations.GetNamedItem(name) as XmlNotation;
            XmlElement? failing = null;
            bool allowed = true;
            foreach (var m in chain)
            {
                (allowed, failing) = NotationVerdict(m.Document, schemaUrl, name, declared);
                if (!allowed) break;
            }
            if (allowed) continue;

            errors++;
            var err = report.CreateElement("error");
            err.AppendChild(TextElement(report, "invalidNotation", name));
            if (failing is not null && Child(failing, "objectUse") is { } use)
                err.AppendChild(report.ImportNode(use, true));
            notations.AppendChild(err);
        }

        if (errors == 0) notations.AppendChild(report.CreateElement("noErrors"));
        return errors;
    }

    /// <summary>Whether one BREX module allows the notation, and the rule that decides a refusal.</summary>
    private static (bool Allowed, XmlElement? Rule) NotationVerdict(XmlDocument brex, string schemaUrl, string name, XmlNotation? declared)
    {
        var baseRules = new List<(XmlElement Rule, XmlElement Name)>();
        var contextRules = new List<(XmlElement Rule, XmlElement Name)>();
        foreach (XmlElement list in brex.GetElementsByTagName("notationRuleList"))
        {
            XmlElement? ctx = null;
            for (var a = list.ParentNode as XmlElement; a is not null; a = a.ParentNode as XmlElement)
            {
                if (a.Name == "contextRules")
                {
                    ctx = a;
                    break;
                }
            }
            var context = ctx?.GetAttributeNode("rulesContext");
            List<(XmlElement, XmlElement)> target;
            if (context is null) target = baseRules;
            else if (context.Value == schemaUrl) target = contextRules;
            else continue;
            foreach (var rule in list.ChildNodes.OfType<XmlElement>().Where(r => r.Name == "notationRule"))
                if (Child(rule, "notationName") is { } n) target.Add((rule, n));
        }

        bool Matches(XmlElement n)
        {
            string t = n.InnerText.Trim();
            return string.Equals(t, name, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(declared?.PublicId) && t == declared.PublicId)
                || (!string.IsNullOrEmpty(declared?.SystemId) && t == declared.SystemId);
        }
        static bool Excludes(XmlElement n) => n.GetAttribute("allowedNotationFlag") == "0";

        foreach (var set in new[] { contextRules, baseRules })
        {
            if (set.FirstOrDefault(r => Excludes(r.Name) && Matches(r.Name)) is { Rule: not null } excluded)
                return (false, excluded.Rule);
            var inclusions = set.Where(r => !Excludes(r.Name)).ToList();
            if (inclusions.Count > 0)
                return inclusions.Any(r => Matches(r.Name)) ? (true, null) : (false, inclusions[0].Rule);
        }
        return (true, null);
    }
}
