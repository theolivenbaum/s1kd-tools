// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools;

/// <summary>One part of a display-text rule: the property name, literal text, or the values.</summary>
public sealed record DispTextPart(DispTextPartKind Kind, string Text = "", IReadOnlyDictionary<string, string>? Labels = null);

public enum DispTextPartKind { Name, Text, Values }

/// <summary>A <c>.disptext</c> configuration: operators and rules for writing display text.</summary>
public sealed class DispTextConfig
{
    public string And { get; set; } = " and ";
    public string Or { get; set; } = " or ";
    public string OpenGroup { get; set; } = "(";
    public string CloseGroup { get; set; } = ")";
    public string Set { get; set; } = ", ";
    public string Range { get; set; } = "-";

    public List<(string Ident, string Type, List<DispTextPart> Rule)> PropertyRules { get; } = [];
    public List<(string CondType, List<DispTextPart> Rule)> ConditionTypeRules { get; } = [];
    public List<DispTextPart>? ProductAttributes { get; set; }
    public List<DispTextPart>? Conditions { get; set; }
    public List<DispTextPart>? Default { get; set; }

    /// <summary>The built-in rule: name, ": ", values.</summary>
    public static List<DispTextPart> BuiltinRule() =>
        [new(DispTextPartKind.Name), new(DispTextPartKind.Text, ": "), new(DispTextPartKind.Values)];

    /// <summary>The text of the built-in <c>.disptext</c> file.</summary>
    public static string BuiltinText => EmbeddedResources.ReadText("aspp/disptext.xml");

    /// <summary>The built-in configuration.</summary>
    public static DispTextConfig Builtin() => Parse(XmlUtils.ReadMem(BuiltinText));

    /// <summary>Reads a <c>.disptext</c> document.</summary>
    public static DispTextConfig Parse(XmlDocument doc)
    {
        var c = new DispTextConfig();
        var root = doc.DocumentElement;
        if (root is null) return c;

        foreach (XmlNode n in root.ChildNodes)
        {
            if (n is not XmlElement e) continue;
            switch (e.Name)
            {
                case "operators":
                    foreach (XmlNode o in e.ChildNodes)
                    {
                        if (o is not XmlElement oe) continue;
                        switch (oe.Name)
                        {
                            case "and": c.And = oe.InnerText; break;
                            case "or": c.Or = oe.InnerText; break;
                            case "openGroup": c.OpenGroup = oe.InnerText; break;
                            case "closeGroup": c.CloseGroup = oe.InnerText; break;
                            case "set": c.Set = oe.InnerText; break;
                            case "range": c.Range = oe.InnerText; break;
                        }
                    }
                    break;
                case "property":
                    c.PropertyRules.Add((e.GetAttribute("ident"), e.GetAttribute("type"), ParseRule(e)));
                    break;
                case "conditionType":
                    c.ConditionTypeRules.Add((e.GetAttribute("ident"), ParseRule(e)));
                    break;
                case "productAttributes":
                    c.ProductAttributes ??= ParseRule(e);
                    break;
                case "conditions":
                    c.Conditions ??= ParseRule(e);
                    break;
                case "default":
                    c.Default ??= ParseRule(e);
                    break;
            }
        }
        return c;
    }

    private static List<DispTextPart> ParseRule(XmlElement e)
    {
        var parts = new List<DispTextPart>();
        foreach (XmlNode n in e.ChildNodes)
        {
            if (n is not XmlElement p) continue;
            switch (p.Name)
            {
                case "name":
                    parts.Add(new(DispTextPartKind.Name));
                    break;
                case "text":
                    parts.Add(new(DispTextPartKind.Text, p.InnerText));
                    break;
                case "values":
                {
                    var labels = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (XmlNode v in p.ChildNodes)
                        if (v is XmlElement ve && ve.Name == "value") labels[ve.GetAttribute("match")] = ve.InnerText;
                    parts.Add(new(DispTextPartKind.Values, "", labels));
                    break;
                }
            }
        }
        return parts;
    }

    /// <summary>Replaces every rule by the one a <c>-F</c> format string describes.</summary>
    public void UseFormat(string format)
    {
        var rule = new List<DispTextPart>();
        var text = new StringBuilder();
        void Flush()
        {
            if (text.Length > 0) rule.Add(new(DispTextPartKind.Text, text.ToString()));
            text.Clear();
        }

        for (int i = 0; i < format.Length; i++)
        {
            char ch = format[i];
            if (ch == '%')
            {
                int end = format.IndexOf('%', i + 1);
                if (end < 0) break;
                string key = format[(i + 1)..end];
                i = end;
                switch (key)
                {
                    case "": text.Append('%'); break;
                    case "name": Flush(); rule.Add(new(DispTextPartKind.Name)); break;
                    case "values": Flush(); rule.Add(new(DispTextPartKind.Values)); break;
                }
            }
            else if (ch == '\\' && i + 1 < format.Length && (format[i + 1] == 'n' || format[i + 1] == 't'))
            {
                text.Append(format[i + 1] == 'n' ? '\n' : '\t');
                i++;
            }
            else
            {
                text.Append(ch);
            }
        }
        Flush();

        PropertyRules.Clear();
        ConditionTypeRules.Clear();
        ProductAttributes = null;
        Conditions = null;
        Default = rule;
    }
}

/// <summary>The applicability statement preprocessor (<c>s1kd-aspp</c>).</summary>
public static class Aspp
{
    private static IEnumerable<XmlElement> Elements(XmlNode node) => Instance.Descendants(node);

    // ------------------------------------------------------------------ display text

    /// <summary>Writes display text for every applic with logic.</summary>
    public static void GenerateDisplayText(XmlDocument doc, IReadOnlyList<XmlDocument> acts, IReadOnlyList<XmlDocument> ccts,
        DispTextConfig config, bool keep)
    {
        var gen = new Generator(doc, acts, ccts, config);
        foreach (var applic in Elements(doc).Where(e => e.Name == "applic").ToList())
        {
            var logic = Instance.ChildElements(applic).FirstOrDefault(c => c.Name is "assert" or "evaluate" or "expression");
            if (logic is null) continue;

            bool legacy = applic.ParentNode is XmlElement p && p.Name is "status" or "inlineapplics";
            var old = Instance.ChildElements(applic).FirstOrDefault(c => c.Name is "displayText" or "displaytext");
            if (old is not null)
            {
                if (keep) continue;
                applic.RemoveChild(old);
            }

            var dt = doc.CreateElement(legacy ? "displaytext" : "displayText");
            var para = doc.CreateElement(legacy ? "p" : "simplePara");
            para.InnerText = gen.ApplicText(applic);
            dt.AppendChild(para);
            applic.InsertBefore(dt, logic);
        }
    }

    private sealed class Generator(XmlDocument doc, IReadOnlyList<XmlDocument> acts, IReadOnlyList<XmlDocument> ccts, DispTextConfig config)
    {
        public string ApplicText(XmlElement applic)
        {
            var sb = new StringBuilder();
            foreach (var c in Instance.ChildElements(applic))
            {
                switch (c.Name)
                {
                    case "assert": sb.Append(AssertText(c)); break;
                    case "evaluate": sb.Append(EvaluateText(c)); break;
                    case "expression": sb.Append(c.InnerText); break;
                }
            }
            return sb.ToString();
        }

        private static string Op(XmlElement e) => e.GetAttributeNode("andOr")?.Value ?? e.GetAttributeNode("operator")?.Value ?? "";

        private string EvaluateText(XmlElement evaluate)
        {
            string op = Op(evaluate);
            var sb = new StringBuilder();
            bool first = true;
            foreach (var c in Instance.ChildElements(evaluate))
            {
                if (c.Name is not ("assert" or "evaluate")) continue;
                if (!first)
                {
                    if (op == "and") sb.Append(config.And);
                    else if (op == "or") sb.Append(config.Or);
                }
                first = false;
                if (c.Name == "assert")
                {
                    sb.Append(AssertText(c));
                }
                else if (Op(c) != op)
                {
                    sb.Append(config.OpenGroup).Append(EvaluateText(c)).Append(config.CloseGroup);
                }
                else
                {
                    sb.Append(EvaluateText(c));
                }
            }
            return sb.ToString();
        }

        private string AssertText(XmlElement assert)
        {
            string? ident = Instance.Attr2(assert, "applicPropertyIdent", "actidref");
            string? type = Instance.Attr2(assert, "applicPropertyType", "actreftype");
            string? values = Instance.Attr2(assert, "applicPropertyValues", "actvalues");

            var rule = SelectRule(ident, type);
            var prop = FindProperty(ident, type);
            var sb = new StringBuilder();
            foreach (var part in rule)
            {
                switch (part.Kind)
                {
                    case DispTextPartKind.Name: sb.Append(NameOf(prop, ident)); break;
                    case DispTextPartKind.Text: sb.Append(part.Text); break;
                    case DispTextPartKind.Values: sb.Append(ValuesText(part, prop, type, values)); break;
                }
            }
            return sb.ToString();
        }

        private List<DispTextPart> SelectRule(string? ident, string? type)
        {
            foreach (var (i, t, rule) in config.PropertyRules)
                if (i == ident && t == type) return rule;

            if (type == "condition" && ident is not null)
            {
                foreach (var (ct, rule) in config.ConditionTypeRules)
                {
                    // As the original: the cond is looked up in the object, not in the CCT.
                    var cond = Elements(doc).FirstOrDefault(e => e.Name is "cond" or "condition" && e.GetAttribute("id") == ident);
                    if (cond is not null && Instance.Attr2(cond, "condTypeRefId", "condtyperef") == ct) return rule;
                }
            }

            if (type == "prodattr" && config.ProductAttributes is { } pa) return pa;
            if (type == "condition" && config.Conditions is { } co) return co;
            return config.Default ?? DispTextConfig.BuiltinRule();
        }

        private XmlElement? FindProperty(string? ident, string? type)
        {
            if (ident is null) return null;
            if (type == "prodattr")
            {
                foreach (var act in acts)
                    foreach (var e in Elements(act))
                        if (e.Name is "productAttribute" or "prodattr" && e.GetAttribute("id") == ident) return e;
            }
            else if (type == "condition")
            {
                foreach (var cct in ccts)
                    foreach (var e in Elements(cct))
                        if (e.Name is "cond" or "condition" && e.GetAttribute("id") == ident) return e;
            }
            return null;
        }

        private static string NameOf(XmlElement? prop, string? ident)
        {
            if (prop is not null)
            {
                var dn = Instance.FirstChild(prop, "displayName") ?? Instance.FirstChild(prop, "displayname");
                if (dn is not null && dn.InnerText.Length > 0) return dn.InnerText;
                var n = Instance.FirstChild(prop, "name");
                if (n is not null && n.InnerText.Length > 0) return n.InnerText;
            }
            return ident ?? "";
        }

        private string ValuesText(DispTextPart part, XmlElement? prop, string? type, string? values)
        {
            if (values is null) return "";
            if (part.Labels is not null && part.Labels.TryGetValue(values, out var custom)) return custom;

            XmlElement? provider = null;
            if (type == "prodattr")
            {
                provider = prop;
            }
            else if (type == "condition" && prop is not null)
            {
                string? typeRef = Instance.Attr2(prop, "condTypeRefId", "condtyperef");
                if (typeRef is not null)
                {
                    foreach (var cct in ccts)
                    {
                        provider = Elements(cct).FirstOrDefault(e => e.Name is "condType" or "condition" && e.GetAttribute("id") == typeRef);
                        if (provider is not null) break;
                    }
                }
            }

            if (provider is not null)
            {
                // Values are compared by the declared data type (Chap 7.8 §2.2.1.2): an integer "007"
                // finds the label of the enumeration "7".
                string? dataType = provider.GetAttributeNode("valueDataType")?.Value;
                foreach (var en in Instance.ChildElements(provider))
                {
                    if (en.Name != "enumeration" || en.GetAttributeNode("applicPropertyValues")?.Value is not { } ev
                        || !Csdb.ValuesEqual(ev, values, dataType)) continue;
                    string label = en.GetAttribute("enumerationLabel");
                    if (label.Length > 0) return label;
                }
            }

            return values.Replace("|", config.Set).Replace("~", config.Range);
        }
    }

    // ------------------------------------------------------------------ presentation applicability

    /// <summary>The elements whose applicability <see cref="Presentation"/> makes explicit.</summary>
    public static readonly IReadOnlySet<string> PresentationElements = new HashSet<string>(StringComparer.Ordinal)
    {
        "accessory", "accessPointRef", "accpnlalt", "action", "afi-proc", "attentionListItemPara", "attentionRandomList",
        "attentionRandomListItem", "attentionSequentialList", "attentionSequentialListItem", "bfe", "button", "capbody",
        "capentry", "capgrp", "caprow", "caption", "captionBody", "captionEntry", "captionGroup", "captionRow", "case",
        "caution", "cbalt", "cbdata", "cblst", "cbsublst", "cfault", "challeng", "challenge", "circuitBreakerDescr",
        "circuitBreakerDescrGroup", "circuitBreakerDescrSubGroup", "commonInfoDescrPara", "conduit", "conitemalt",
        "connector", "copyrightPara", "correlatedFault", "crew", "crewDrill", "crewDrillStep", "crewmem", "crewMember",
        "crewMemberGroup", "crewProcedureName", "datarest", "dataRestrictions", "def", "definitionList",
        "definitionListItem", "deflist", "deftask", "detectedFault", "dfault", "dialog", "dm-node", "dmRef", "drill",
        "einalt", "elecequip", "elseIf", "elseif", "embeddedSpareDescr", "embeddedSupplyDescr",
        "embeddedSupportEquipDescr", "endMatter", "endmattr", "entry", "externalPubRef", "faultIsolationProcedure",
        "figure", "fillin", "footnote", "footnoteRemarks", "ftnote", "functionalItemRef", "graphic", "harness", "hotspot",
        "ics", "ident-sleeve", "if", "ifault", "internalRef", "isoend", "isolatedFault", "isolationProcedureEnd",
        "isolationStep", "isostep", "item", "levelledPara", "listItem", "listItemDefinition", "listItemTerm", "lru",
        "materialSetRef", "menu", "menuchoice", "message", "multimedia", "multimediaObject", "multimediaobject", "note",
        "notePara", "observedFault", "ofault", "otherPossibleCause", "para", "para0", "pmd", "pmRef", "procd",
        "proceduralStep", "productionMaintData", "qa", "qualityAssurance", "randlist", "randomList",
        "reasonForAmendment", "reasonForUpdate", "refdm", "reftp", "remarks", "reqcblst", "reqCond", "reqcond",
        "reqCondCircuitBreaker", "reqCondDm", "reqCondExternalPub", "reqcondm", "reqCondNoRef", "reqCondPm", "reqcontp",
        "reqpers", "reqPersons", "response", "rfa", "rfu", "row", "rplby", "seqlist", "sequentialList", "shrink-sleeve",
        "solder-sleeve", "spare", "spareDescr", "sru", "step", "step1", "step2", "step3", "step4", "step5", "step6",
        "step7", "step8", "stocknbr", "subCrewDrill", "subdrill", "subpara1", "subpara2", "subpara3", "subpara4",
        "subpara5", "subpara6", "subpara7", "supequi", "supply", "supplyDescr", "supportEquipDescr", "symbol", "table",
        "taskitem", "term", "tgroup", "timelim", "toolalt", "vpart", "warning", "warningAndCautionPara",
        "warningMalfunction", "wire", "wire-mat", "wiringPossibleCause", "wmlfdesc", "workAreaLocationGroup",
        "workLocation", "xref", "zonealt", "zoneRef",
    };

    private static string? RefOf(XmlElement e) =>
        e.GetAttributeNode("applicRefId")?.Value ?? e.GetAttributeNode("refapplic")?.Value;

    /// <summary>Makes applicability explicit where it changes, and adds the whole-object annotation as <paramref name="id"/>.</summary>
    public static void Presentation(XmlDocument doc, string id)
    {
        string attr = Elements(doc).Any(e => e.Name == "idstatus") ? "refapplic" : "applicRefId";

        foreach (var dmodule in Instance.DescendantsOrSelf(doc).Where(e => e.Name == "dmodule").ToList())
        {
            var elements = Elements(dmodule).Where(e => PresentationElements.Contains(e.Name)).ToList();

            foreach (var e in elements)
            {
                if (RefOf(e) is not null) continue;
                string value = id;
                foreach (var a in Instance.Ancestors(e))
                {
                    var r = RefOf(a);
                    if (r is not null) { value = r; break; }
                    if (a == dmodule) break;
                }
                e.SetAttribute(attr, value);
            }

            string current = id;
            foreach (var e in elements)
            {
                var an = e.GetAttributeNode("applicRefId") ?? e.GetAttributeNode("refapplic");
                if (an is null) continue;
                if (an.Value == current) e.RemoveAttributeNode(an);
                else current = an.Value;
            }

            var group = Elements(dmodule).FirstOrDefault(e => e.Name is "referencedApplicGroup" or "inlineapplics");
            var whole = Elements(dmodule).FirstOrDefault(e => e.Name == "applic" && e.ParentNode is XmlElement p && p.Name is "dmStatus" or "status");
            if (group is not null && whole is not null)
            {
                var copy = (XmlElement)whole.CloneNode(true);
                copy.SetAttribute("id", id);
                group.AppendChild(copy);
            }
        }
    }

    // ------------------------------------------------------------------ tags and deletion

    /// <summary>Removes old <c>s1kd-aspp</c> PIs, then (pi/comment) inserts "Applicable to:" tags before annotated elements.</summary>
    public static void Tags(XmlDocument doc, string mode)
    {
        foreach (var pi in AllNodes(doc).OfType<XmlProcessingInstruction>().Where(p => p.Name == "s1kd-aspp").ToList())
            pi.ParentNode?.RemoveChild(pi);

        if (mode is not ("pi" or "comment")) return;

        foreach (var e in Elements(doc).Where(e => e.HasAttribute("applicRefId")).ToList())
        {
            string id = e.GetAttribute("applicRefId");
            var applic = Elements(doc).FirstOrDefault(a => a.Name == "applic" && a.GetAttribute("id") == id);
            string text = "";
            if (applic is not null)
            {
                var dt = Instance.ChildElements(applic).FirstOrDefault(c => c.Name == "displayText");
                var sp = dt is null ? null : Instance.ChildElements(dt).FirstOrDefault(c => c.Name == "simplePara");
                if (sp is null)
                {
                    var dt3 = Instance.ChildElements(applic).FirstOrDefault(c => c.Name == "displaytext");
                    sp = dt3 is null ? null : Instance.ChildElements(dt3).FirstOrDefault(c => c.Name == "p");
                }
                text = sp?.InnerText ?? "";
            }
            XmlNode tag = mode == "pi"
                ? doc.CreateProcessingInstruction("s1kd-aspp", "Applicable to: " + text)
                : doc.CreateComment("Applicable to: " + text);
            e.ParentNode!.InsertBefore(tag, e);
        }
    }

    private static IEnumerable<XmlNode> AllNodes(XmlNode node)
    {
        for (var c = node.FirstChild; c is not null; c = c.NextSibling)
        {
            yield return c;
            foreach (var d in AllNodes(c)) yield return d;
        }
    }

    /// <summary>Removes display text, except from annotations that consist of nothing else.</summary>
    public static void DeleteDisplayText(XmlDocument doc)
    {
        foreach (var dt in Elements(doc).Where(e => e.Name is "displayText" or "displaytext").ToList())
        {
            if (dt.ParentNode is XmlElement p && Instance.ChildElements(p).Count() > 1) p.RemoveChild(dt);
        }
    }
}
