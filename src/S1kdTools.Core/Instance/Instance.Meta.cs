// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace S1kdTools;

public static partial class Instance
{
    public const string DefaultOrigCode = "S1KDI";
    public const string DefaultOrigName = "s1kd-instance tool";

    /// <summary>The first element of <paramref name="doc"/> named <paramref name="name"/> whose parent is named <paramref name="parent"/>.</summary>
    internal static XmlElement? FirstWithParent(XmlNode doc, string name, params string[] parents) =>
        Descendants(doc).FirstOrDefault(e => e.Name == name && e.ParentNode is XmlElement p && parents.Contains(p.Name));

    /// <summary>The first element matching any (name, parent) pair, in document order.</summary>
    internal static XmlElement? FirstOf(XmlNode doc, params (string Name, string? Parent)[] pairs) =>
        Descendants(doc).FirstOrDefault(e => pairs.Any(p => p.Name == e.Name
            && (p.Parent is null || (e.ParentNode is XmlElement pe && pe.Name == p.Parent))));

    // ------------------------------------------------------------------ source ident

    /// <summary>Adds a sourceDmIdent/sourcePmIdent/srcdmaddres copied from the object's own ident.</summary>
    public static void AddSource(XmlDocument source)
    {
        var ident = FirstDescendant(source, "dmIdent", "pmIdent", "dmaddres");
        if (ident is null) return;

        string name = ident.Name switch { "dmIdent" => "sourceDmIdent", "pmIdent" => "sourcePmIdent", _ => "srcdmaddres" };
        var sourceIdent = source.CreateElement(name);
        foreach (XmlNode c in ident.ChildNodes) sourceIdent.AppendChild(c.CloneNode(true));

        var old = FirstOf(source, ("sourceDmIdent", "dmStatus"), ("sourcePmIdent", "pmStatus"), ("srcdmaddres", "status"));
        if (old is not null) Remove(old);

        var anchor = FirstOf(source, ("repositorySourceDmIdent", "dmStatus"), ("security", "dmStatus"),
            ("security", "pmStatus"), ("security", "status"));
        anchor?.ParentNode!.InsertBefore(sourceIdent, anchor);
    }

    // ------------------------------------------------------------------ originator, skill

    /// <summary>Sets the originator and/or responsible partner company from <c>CODE/NAME|RPCCODE/RPCNAME</c>.</summary>
    public static void SetOrig(XmlDocument doc, string? origSpec)
    {
        // Null (plain -g): both originator defaults. Otherwise fields in sequence:
        // CODE up to the first '/', NAME up to the next '|', RPCCODE up to the next '/', RPCNAME the rest.
        string? origCode, origName = null, rpcCode = null, rpcName = null;
        if (origSpec is null)
        {
            origCode = "-";
            origName = "-";
        }
        else
        {
            int slash = origSpec.IndexOf('/');
            if (slash < 0)
            {
                origCode = origSpec;
            }
            else
            {
                origCode = origSpec[..slash];
                string rest = origSpec[(slash + 1)..];
                int bar = rest.IndexOf('|');
                if (bar < 0)
                {
                    origName = rest;
                }
                else
                {
                    origName = rest[..bar];
                    string rpc2 = rest[(bar + 1)..];
                    int s2 = rpc2.IndexOf('/');
                    rpcCode = s2 < 0 ? rpc2 : rpc2[..s2];
                    if (s2 >= 0) rpcName = rpc2[(s2 + 1)..];
                }
            }
        }

        if (origCode == "-") origCode = DefaultOrigCode;
        if (origName == "-") origName = DefaultOrigName;
        if (rpcCode == "-") rpcCode = DefaultOrigCode;
        if (rpcName == "-") rpcName = DefaultOrigName;

        var rpc = FirstDescendant(doc, "responsiblePartnerCompany", "rpc");
        var orig = FirstDescendant(doc, "originator", "orig");

        if (!string.IsNullOrEmpty(origCode) || !string.IsNullOrEmpty(origName))
        {
            if (orig is null && rpc is not null)
            {
                orig = doc.CreateElement(rpc.Name == "rpc" ? "orig" : "originator");
                rpc.ParentNode!.InsertAfter(orig, rpc);
            }
            if (orig is not null) SetEnterprise(doc, orig, origCode, origName, "origname");
        }

        if (rpc is not null && (!string.IsNullOrEmpty(rpcCode) || !string.IsNullOrEmpty(rpcName)))
            SetEnterprise(doc, rpc, rpcCode, rpcName, "rpcname");
    }

    private static void SetEnterprise(XmlDocument doc, XmlElement e, string? code, string? name, string legacyNameAttr)
    {
        bool legacy = e.Name is "orig" or "rpc";
        if (!string.IsNullOrEmpty(code))
        {
            if (legacy) e.InnerText = code;
            else e.SetAttribute("enterpriseCode", code);
        }
        if (!string.IsNullOrEmpty(name))
        {
            if (legacy)
            {
                e.SetAttribute(legacyNameAttr, name);
            }
            else
            {
                var en = FirstChild(e, "enterpriseName");
                if (en is null)
                {
                    en = doc.CreateElement("enterpriseName");
                    e.AppendChild(en);
                }
                en.InnerText = name;
            }
        }
    }

    /// <summary>Sets the skill level of a data module.</summary>
    public static void SetSkill(XmlDocument doc, string skill)
    {
        if (doc.DocumentElement?.Name != "dmodule") return;
        var sl = FirstDescendant(doc, "skillLevel");
        if (sl is not null)
        {
            sl.SetAttribute("skillLevelCode", skill);
            return;
        }
        XmlElement? anchor = null;
        foreach (var e in Descendants(doc))
        {
            if (e.Name is "qualityAssurance" or "systemBreakdownCode" or "functionalItemCode"
                || (e.Name == "functionalItemRef" && e.ParentNode is XmlElement p && p.Name == "dmStatus"))
                anchor = e;
        }
        if (anchor is null) return;
        sl = doc.CreateElement("skillLevel");
        sl.SetAttribute("skillLevelCode", skill);
        anchor.ParentNode!.InsertAfter(sl, anchor);
    }

    // ------------------------------------------------------------------ whole-object applicability

    /// <summary>The first <c>dmStatus/applic</c> or <c>pmStatus/applic</c>.</summary>
    public static XmlNode? GetWholeDmApplic(XmlDocument dm) =>
        FirstOf(dm, ("applic", "dmStatus"), ("applic", "pmStatus"));

    /// <summary>Whether the whole-object applicability can be true (true when there is none).</summary>
    public static bool CheckWholeDmApplic(XmlDocument dm, XmlNode defs)
    {
        var applic = GetWholeDmApplic(dm);
        return applic is null || EvalApplicStmt(defs, applic, true);
    }

    /// <summary>Whether the object's issue type is <c>deleted</c>.</summary>
    public static bool IsDeleted(XmlDocument doc)
    {
        var status = FirstDescendant(doc, "dmStatus", "pmStatus", "commentStatus", "dmlStatus", "scormContentPackageStatus");
        if (status is not null && status.GetAttribute("issueType") == "deleted") return true;
        var issno = FirstDescendant(doc, "issno");
        return issno is not null && issno.GetAttribute("type") == "deleted";
    }

    /// <summary>Whether an instance of the object should be created at all.</summary>
    public static bool CreateInstance(XmlDocument doc, XmlNode defs, string? skills, string? securities, bool delete)
    {
        if (!CheckWholeDmApplic(doc, defs)) return false;
        if (securities is not null)
        {
            var sec = FirstWithParent(doc, "security", "dmStatus")?.GetAttributeNode("securityClassification");
            if (sec is not null && !securities.Contains(sec.Value, StringComparison.Ordinal)) return false;
        }
        if (skills is not null)
        {
            var sk = FirstWithParent(doc, "skillLevel", "dmStatus")?.GetAttributeNode("skillLevelCode");
            if (sk is not null && !skills.Contains(sk.Value, StringComparison.Ordinal)) return false;
        }
        if (delete && IsDeleted(doc)) return false;
        return true;
    }

    /// <summary>Simplifies the whole-object applicability against the user-defined definitions.</summary>
    public static void SimplWholeApplic(XmlNode defs, XmlDocument doc, bool remTrue)
    {
        var applic = GetWholeDmApplic(doc);
        if (applic is null) return;

        var work = XmlUtils.NewDocument();
        var holder = work.CreateElement("work");
        work.AppendChild(holder);
        var userDefs = work.CreateElement("defs");
        holder.AppendChild(userDefs);
        foreach (var d in ChildElements(defs))
            if (d.GetAttribute("userDefined") != "false") userDefs.AppendChild(work.ImportNode(d, true));
        var copy = (XmlElement)work.ImportNode(applic, true);
        holder.AppendChild(copy);

        XmlNode replacement;
        if (SimplApplic(userDefs, copy, remTrue))
        {
            var all = doc.CreateElement("applic");
            var dt = doc.CreateElement("displayText");
            var sp = doc.CreateElement("simplePara");
            sp.InnerText = "All";
            dt.AppendChild(sp);
            all.AppendChild(dt);
            replacement = all;
        }
        else
        {
            SimplApplicEvals(copy);
            replacement = doc.ImportNode(copy, true);
        }
        applic.ParentNode!.ReplaceChild(replacement, applic);
    }

    /// <summary>Replaces or combines the whole-object applicability with the user-defined definitions.</summary>
    public static void SetApplic(XmlDocument doc, XmlNode defs, int napplics, string newText, bool combine)
    {
        var old = FirstOf(doc, ("applic", "dmStatus"), ("applic", "pmStatus"), ("applic", "status"), ("applic", "pmstatus"));
        if (old is null) return;
        bool legacy = old.ParentNode!.Name is "status" or "pmstatus";

        var applic = doc.CreateElement("applic");
        old.ParentNode.InsertAfter(applic, old);

        if (newText.Length > 0)
        {
            var dt = doc.CreateElement(legacy ? "displaytext" : "displayText");
            var p = doc.CreateElement(legacy ? "p" : "simplePara");
            p.InnerText = newText;
            dt.AppendChild(p);
            applic.AppendChild(dt);
        }

        XmlElement target = applic;
        string opAttr = legacy ? "operator" : "andOr";

        if (combine && ChildElements(old).Any(c => c.Name is "assert" or "evaluate" or "expression"))
        {
            var and = doc.CreateElement("evaluate");
            and.SetAttribute(opAttr, "and");
            foreach (var c in ChildElements(old))
                if (c.Name is not ("displayText" or "displaytext")) and.AppendChild(c.CloneNode(true));
            applic.AppendChild(and);
            target = and;
        }

        if (napplics > 1)
        {
            var and = doc.CreateElement("evaluate");
            and.SetAttribute(opAttr, "and");
            target.AppendChild(and);
            target = and;
        }

        foreach (var d in ChildElements(defs))
        {
            if (d.GetAttribute("userDefined") != "true") continue;
            string ident = d.GetAttribute("applicPropertyIdent"), type = d.GetAttribute("applicPropertyType");
            var single = d.GetAttributeNode("applicPropertyValues");
            if (single is not null)
            {
                target.AppendChild(NewAssert(doc, legacy, ident, type, single.Value));
            }
            else
            {
                var or = doc.CreateElement("evaluate");
                or.SetAttribute(opAttr, "or");
                foreach (var v in ChildElements(d)) or.AppendChild(NewAssert(doc, legacy, ident, type, v.InnerText));
                target.AppendChild(or);
            }
        }

        Remove(old);
    }

    private static XmlElement NewAssert(XmlDocument doc, bool legacy, string ident, string type, string value)
    {
        var a = doc.CreateElement("assert");
        a.SetAttribute(legacy ? "actidref" : "applicPropertyIdent", ident);
        a.SetAttribute(legacy ? "actreftype" : "applicPropertyType", type);
        a.SetAttribute(legacy ? "actvalues" : "applicPropertyValues", value);
        return a;
    }

    // ------------------------------------------------------------------ comments, entities

    /// <summary>Inserts <c>&lt;!--text--&gt;</c> at the first node matched by <paramref name="path"/>.</summary>
    public static void InsertComment(XmlDocument doc, string text, string path)
    {
        XmlNode? target;
        try
        {
            var nodes = doc.SelectNodes(path);
            target = nodes is { Count: > 0 } ? nodes[0] : null;
        }
        catch (System.Xml.XPath.XPathException)
        {
            target = null;
        }
        if (target is null) return;

        var comment = doc.CreateComment(text);
        if (target.FirstChild is { } first) target.InsertBefore(comment, first);
        else target.AppendChild(comment);
    }

    /// <summary>Removes unparsed entity declarations that no attribute refers to.</summary>
    public static void CleanEntities(XmlDocument doc)
    {
        var dt = doc.DocumentType;
        if (dt?.InternalSubset is not { Length: > 0 } subset) return;

        var values = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in Descendants(doc))
            foreach (XmlAttribute a in e.Attributes) values.Add(a.Value);

        var unused = new List<string>();
        foreach (XmlNode n in dt.Entities)
            if (n is XmlEntity ent && ent.NotationName is not null && !values.Contains(ent.Name)) unused.Add(ent.Name);
        if (unused.Count == 0) return;

        string newSubset = subset;
        foreach (var name in unused)
        {
            var re = new Regex(@"<!ENTITY\s+" + Regex.Escape(name) + @"\s(?:[^>""']|""[^""]*""|'[^']*')*>\s*", RegexOptions.CultureInvariant);
            newSubset = re.Replace(newSubset, "", 1);
        }
        if (newSubset == subset) return;

        var replacement = doc.CreateDocumentType(dt.Name, dt.PublicId, dt.SystemId, newSubset);
        doc.ReplaceChild(replacement, dt);
    }

    // ------------------------------------------------------------------ update instances

    /// <summary>The first sourceDmIdent, sourcePmIdent or srcdmaddres.</summary>
    public static XmlNode? FindSourceIdent(XmlDocument inst) =>
        FirstDescendant(inst, "sourceDmIdent", "sourcePmIdent", "srcdmaddres");

    /// <summary>Defines (per object, not user-defined) the assertions of the object's whole-object applicability.</summary>
    public static void LoadApplicFromInst(XmlElement defs, XmlDocument doc)
    {
        foreach (var iss in Descendants(doc).Where(e => e.Name == "identAndStatusSection").ToList())
        {
            var applic = FirstDescendant(iss, "applic");
            if (applic is null) continue;
            foreach (var a in Descendants(applic).Where(e => e.Name == "assert").ToList())
            {
                bool underOr = false;
                for (var p = a.ParentNode; p is XmlElement pe && p != applic; p = p.ParentNode)
                    if (pe.Name == "evaluate" && pe.GetAttribute("andOr") == "or") { underOr = true; break; }
                if (underOr) continue;
                string? ident = Attr(a, "applicPropertyIdent"), type = Attr(a, "applicPropertyType"), values = Attr(a, "applicPropertyValues");
                if (string.IsNullOrEmpty(ident) || string.IsNullOrEmpty(type) || string.IsNullOrEmpty(values)) continue;
                DefineApplicValue(defs, ident, type, values, true, false);
            }
        }
    }

    /// <summary>The instance's skill level, or null.</summary>
    public static string? LoadSkillFromInst(XmlDocument doc)
    {
        foreach (var e in Descendants(doc))
        {
            if (e.Name == "skillLevel" && e.GetAttributeNode("skillLevelCode") is { } a) return a.Value;
            if (e.Name == "skill" && e.GetAttributeNode("skill") is { } b) return b.Value;
        }
        return null;
    }

    /// <summary>The instance's security classification, or null.</summary>
    public static string? LoadSecFromInst(XmlDocument doc)
    {
        foreach (var e in Descendants(doc))
        {
            if (e.Name != "security") continue;
            if (e.GetAttributeNode("securityClassification") is { } a) return a.Value;
            if (e.GetAttributeNode("class") is { } b) return b.Value;
        }
        return null;
    }

    /// <summary>Removes and returns every repositorySourceDmIdent.</summary>
    public static IReadOnlyList<XmlNode> TakeCirsFromInst(XmlDocument doc)
    {
        var list = Descendants(doc).Where(e => e.Name == "repositorySourceDmIdent").Cast<XmlNode>().ToList();
        foreach (var n in list) Remove(n);
        return list;
    }

    // ------------------------------------------------------------------ metadata setters (tool §4.6)

    /// <summary>Adds or updates the code extension (<c>PRODUCER-CODE</c>).</summary>
    public static void SetExtension(XmlDocument doc, string extension)
    {
        var parts = extension.Split('-');
        string producer = parts.Length > 0 ? parts[0] : "", code = parts.Length > 1 ? parts[1] : "";
        var codeEl = FirstOf(doc, ("dmCode", "dmIdent"), ("pmCode", "pmIdent"), ("dmc", "dmaddres"));
        var ext = FirstOf(doc, ("identExtension", "dmIdent"), ("identExtension", "pmIdent"), ("dmcextension", "dmaddres"));
        if (codeEl is null && ext is null) return;

        bool legacy = (ext?.Name ?? codeEl!.Name) is "dmcextension" or "dmc";
        if (ext is null)
        {
            ext = doc.CreateElement(legacy ? "dmcextension" : "identExtension");
            codeEl!.ParentNode!.InsertBefore(ext, codeEl);
        }
        if (legacy)
        {
            var p = doc.CreateElement("dmeproducer");
            p.InnerText = producer;
            ext.AppendChild(p);
            var c = doc.CreateElement("dmecode");
            c.InnerText = code;
            ext.AppendChild(c);
        }
        else
        {
            ext.SetAttribute("extensionProducer", producer);
            ext.SetAttribute("extensionCode", code);
        }
    }

    /// <summary>Removes the code extension.</summary>
    public static void RemoveExtension(XmlDocument doc)
    {
        var ext = FirstOf(doc, ("identExtension", "dmIdent"), ("identExtension", "pmIdent"), ("dmcextension", "dmaddres"));
        if (ext is not null) Remove(ext);
    }

    private static readonly Regex DmCodeRe = new(
        @"^([^-]{1,14})-([^-]{1,4})-([^-]{1,3})-(.)(.)-([^-]{1,4})-(..)([^-]{1,3})-(...)(.)-(.)(?:-(...)(.))?$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static readonly Regex PmCodeRe = new(@"^([^-]{1,14})-([^-]{1,5})-([^-]{1,5})-(..)$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline);

    /// <summary>Sets a new DM or PM code; false (unchanged) when the code is malformed. Null when the object has neither.</summary>
    public static bool? SetCode(XmlDocument doc, string code, out bool isPm)
    {
        isPm = false;
        var el = FirstOf(doc, ("dmCode", "dmIdent"), ("pmCode", "pmIdent"));
        if (el is null) return null;
        if (el.Name == "dmCode")
        {
            var m = DmCodeRe.Match(code);
            if (!m.Success) return false;
            string[] names = ["modelIdentCode", "systemDiffCode", "systemCode", "subSystemCode", "subSubSystemCode", "assyCode",
                "disassyCode", "disassyCodeVariant", "infoCode", "infoCodeVariant", "itemLocationCode"];
            for (int i = 0; i < names.Length; i++) el.SetAttribute(names[i], m.Groups[i + 1].Value);
            if (m.Groups[12].Success)
            {
                el.SetAttribute("learnCode", m.Groups[12].Value);
                el.SetAttribute("learnEventCode", m.Groups[13].Value);
            }
            return true;
        }

        isPm = true;
        var pm = PmCodeRe.Match(code);
        if (!pm.Success) return false;
        el.SetAttribute("modelIdentCode", pm.Groups[1].Value);
        el.SetAttribute("pmIssuer", pm.Groups[2].Value);
        el.SetAttribute("pmNumber", pm.Groups[3].Value);
        el.SetAttribute("pmVolume", pm.Groups[4].Value);
        return true;
    }

    /// <summary>The <c>-t/-i/-V/-!</c> title changes.</summary>
    public static void SetTitles(XmlDocument doc, string? techName, string? infoName, string? infoNameVariant, bool noInfoName)
    {
        var target = Descendants(doc).FirstOrDefault(e => e.ParentNode is XmlElement p && (
            (e.Name == "techName" && p.Name == "dmTitle" && p.ParentNode?.Name == "dmAddressItems")
            || (e.Name == "pmTitle" && p.Name == "pmAddressItems")
            || (e.Name == "commentTitle" && p.Name == "commentAddressItems")
            || (e.Name == "techname" && p.Name == "dmtitle" && p.ParentNode?.Name == "dmaddres")
            || (e.Name == "pmtitle" && p.Name == "pmaddres")
            || (e.Name == "ctitle" && p.Name == "cstatus")));
        if (target is null) return;

        if (techName is not null) target.InnerText = techName;

        var dmTitle = target.ParentNode as XmlElement;
        bool isDmTitle = dmTitle is not null && dmTitle.Name is "dmTitle" or "dmtitle";

        if (infoName is not null)
        {
            if (isDmTitle)
            {
                var info = FirstChild(dmTitle!, "infoName") ?? FirstChild(dmTitle!, "infoname");
                if (info is null)
                {
                    info = doc.CreateElement(dmTitle!.Name == "dmtitle" ? "infoname" : "infoName");
                    dmTitle.AppendChild(info);
                }
                info.InnerText = infoName;
            }
        }
        else if (noInfoName && isDmTitle)
        {
            var info = FirstChild(dmTitle!, "infoName") ?? FirstChild(dmTitle!, "infoname");
            if (info is not null) Remove(info);
        }

        if (infoNameVariant is not null)
        {
            if (isDmTitle)
            {
                var v = FirstChild(dmTitle!, "infoNameVariant");
                if (v is null)
                {
                    v = doc.CreateElement("infoNameVariant");
                    dmTitle!.AppendChild(v);
                }
                v.InnerText = infoNameVariant;
            }
        }
        else if (noInfoName && isDmTitle)
        {
            var v = FirstChild(dmTitle!, "infoNameVariant");
            if (v is not null) Remove(v);
        }
    }

    /// <summary>Sets the language (<c>lang-COUNTRY</c>).</summary>
    public static void SetLanguage(XmlDocument doc, string lang)
    {
        var el = FirstWithParent(doc, "language", "dmIdent", "dmaddres", "pmIdent", "pmaddres", "commentIdent", "cstatus", "updateIdent");
        if (el is null) return;
        int dash = lang.IndexOf('-');
        string l = (dash < 0 ? lang : lang[..dash]).ToLowerInvariant();
        string c = dash < 0 ? "" : lang[(dash + 1)..].ToUpperInvariant();
        switch (((XmlElement)el.ParentNode!).Name)
        {
            case "dmIdent":
            case "pmIdent":
                el.SetAttribute("languageIsoCode", l);
                el.SetAttribute("countryIsoCode", c);
                break;
            case "dmaddres":
            case "pmaddres":
                el.SetAttribute("language", l);
                el.SetAttribute("country", c);
                break;
        }
    }

    private static readonly Regex IssueRe = new("^[0-9]{1,3}-[0-9]{1,2}$", RegexOptions.CultureInvariant);

    /// <summary>Sets the issue and in-work numbers; false when the format is bad, null when there is no target.</summary>
    public static bool? SetIssue(XmlDocument doc, string issue)
    {
        var el = FirstOf(doc, ("issueInfo", "dmIdent"), ("issueInfo", "pmIdent"), ("issueInfo", "dmlIdent"), ("issueInfo", "imfIdent"),
            ("issueInfo", "updateIdent"), ("issno", "dmaddres"), ("issno", "pmaddres"), ("issno", "dml"));
        if (el is null) return null;
        if (!IssueRe.IsMatch(issue)) return false;
        int dash = issue.IndexOf('-');
        if (el.Name == "issno")
        {
            el.SetAttribute("issno", issue[..dash]);
            el.SetAttribute("inwork", issue[(dash + 1)..]);
        }
        else
        {
            el.SetAttribute("issueNumber", issue[..dash]);
            el.SetAttribute("inWork", issue[(dash + 1)..]);
        }
        return true;
    }

    private static readonly Regex DateRe = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", RegexOptions.CultureInvariant);

    /// <summary>Whether <paramref name="date"/> is <c>-</c> or <c>YYYY-MM-DD</c>.</summary>
    public static bool IsValidIssueDate(string date) => date == "-" || DateRe.IsMatch(date);

    /// <summary>Sets the issue date (<c>-</c> is today).</summary>
    public static void SetIssueDate(XmlDocument doc, string date, S1kdToolsOptions? options = null)
    {
        var el = FirstDescendant(doc, "issueDate", "issdate");
        if (el is null) return;
        string y, m, d;
        if (date == "-")
        {
            var now = options.LocalNow();
            y = now.Year.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
            m = now.Month.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
            d = now.Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            y = date[..4];
            m = date.Substring(5, 2);
            d = date.Substring(8, 2);
        }
        el.SetAttribute("year", y);
        el.SetAttribute("month", m);
        el.SetAttribute("day", d);
    }

    /// <summary>Sets the issue type.</summary>
    public static void SetIssueType(XmlDocument doc, string type)
    {
        var status = FirstDescendant(doc, "dmStatus", "pmStatus", "commentStatus", "dmlStatus", "scormContentPackageStatus", "issno");
        if (status is null) return;
        status.SetAttribute(status.Name == "issno" ? "type" : "issueType", type);
    }

    /// <summary>Sets the security classification.</summary>
    public static void SetSecurity(XmlDocument doc, string sec)
    {
        var el = FirstDescendant(doc, "security");
        if (el is null) return;
        bool modern = el.ParentNode is XmlElement p && p.Name is "dmStatus" or "pmStatus";
        el.SetAttribute(modern ? "securityClassification" : "class", sec);
    }

    /// <summary>Replaces the remarks (empty text removes them).</summary>
    public static void SetRemarks(XmlDocument doc, string text)
    {
        var status = FirstDescendant(doc, "dmStatus", "pmStatus", "commentStatus", "dmlStatus", "status", "pmstatus", "cstatus");
        if (status is null) return;
        var old = FirstChild(status, "remarks");
        if (old is not null) Remove(old);
        if (text.Length == 0) return;
        bool legacy = status.Name is "status" or "pmstatus" or "cstatus";
        var r = doc.CreateElement("remarks");
        var p = doc.CreateElement(legacy ? "p" : "simplePara");
        p.InnerText = text;
        r.AppendChild(p);
        status.AppendChild(r);
    }

    // ------------------------------------------------------------------ automatic names

    /// <summary>The automatic file name of an instance; null for an unsupported object type.</summary>
    public static string? AutoName(string src, XmlDocument dm, string dir, bool noIss)
    {
        string prefix = dir == "." ? "" : dir + "/";
        string fallback = prefix + Path.GetFileName(src);

        // Issue 3.0 DML/DDN idents are named like their root; they are recognised by their code child.
        var ident = Descendants(dm).FirstOrDefault(e => e.Name switch
        {
            "dmIdent" or "dmaddres" or "pmIdent" or "pmaddres" or "updateIdent" or "dmlIdent"
                or "commentIdent" or "cstatus" or "ddnIdent" or "imfIdent" => true,
            "dml" => FirstChild(e, "dmlc") is not null,
            "ddn" => FirstChild(e, "ddnc") is not null,
            _ => false,
        });
        if (ident is null) return fallback;

        string? name = ident.Name switch
        {
            "dmIdent" or "dmaddres" => DmName(ident, noIss, "DMC", "DME"),
            "updateIdent" => DmName(ident, noIss, "UPF", "UPE"),
            "pmIdent" or "pmaddres" => PmName(ident, noIss),
            "dmlIdent" or "dml" => DmlName(ident, noIss),
            "commentIdent" or "cstatus" => ComName(ident),
            "ddnIdent" or "ddn" => DdnName(ident),
            "imfIdent" => ImfName(ident, noIss),
            _ => null,
        };
        return name is null ? fallback : prefix + name;
    }

    private static string? Val(XmlElement e, string attr, string legacyChild)
    {
        var a = e.GetAttributeNode(attr);
        if (a is not null) return a.Value;
        var c = FirstChild(e, legacyChild);
        return c?.InnerText;
    }

    private static string? IssuePart(XmlElement ident, bool noIss)
    {
        var iss = FirstChild(ident, "issueInfo") ?? FirstChild(ident, "issno");
        if (iss is null) return null;
        if (noIss) return "";
        string n = iss.GetAttributeNode("issueNumber")?.Value ?? iss.GetAttribute("issno");
        string w = iss.GetAttributeNode("inWork")?.Value ?? iss.GetAttribute("inwork");
        if (w.Length == 0) w = "00";
        return "_" + n + "-" + w;
    }

    private static string? LanguagePart(XmlElement ident)
    {
        var lang = FirstChild(ident, "language");
        if (lang is null) return null;
        string l = lang.GetAttributeNode("languageIsoCode")?.Value ?? lang.GetAttribute("language");
        string c = lang.GetAttributeNode("countryIsoCode")?.Value ?? lang.GetAttribute("country");
        return "_" + l.ToUpperInvariant() + "-" + c;
    }

    private static string? ExtensionPart(XmlElement ident)
    {
        var ext = FirstChild(ident, "identExtension") ?? FirstChild(ident, "dmcextension");
        if (ext is null) return null;
        string p = Val(ext, "extensionProducer", "dmeproducer") ?? "";
        string c = Val(ext, "extensionCode", "dmecode") ?? "";
        return p + "-" + c + "-";
    }

    private static string? DmName(XmlElement ident, bool noIss, string plain, string extended)
    {
        var code = FirstChild(ident, "dmCode") ?? FirstChild(ident, "updateCode");
        string mic, sdc, sc, ss, sss, ac, dc, dcv, ic, icv, ilc, lc = "", lec = "";
        if (code is not null)
        {
            mic = code.GetAttribute("modelIdentCode"); sdc = code.GetAttribute("systemDiffCode"); sc = code.GetAttribute("systemCode");
            ss = code.GetAttribute("subSystemCode"); sss = code.GetAttribute("subSubSystemCode"); ac = code.GetAttribute("assyCode");
            dc = code.GetAttribute("disassyCode"); dcv = code.GetAttribute("disassyCodeVariant"); ic = code.GetAttribute("infoCode");
            icv = code.GetAttribute("infoCodeVariant"); ilc = code.GetAttribute("itemLocationCode");
            lc = code.GetAttribute("learnCode"); lec = code.GetAttribute("learnEventCode");
        }
        else
        {
            var dmc = FirstChild(ident, "dmc");
            var avee = dmc is null ? null : FirstChild(dmc, "avee");
            if (avee is null) return null;
            string C(string n) => FirstChild(avee, n)?.InnerText ?? "";
            mic = C("modelic"); sdc = C("sdc"); sc = C("chapnum"); ss = C("section"); sss = C("subsect"); ac = C("subject");
            dc = C("discode"); dcv = C("discodev"); ic = C("incode"); icv = C("incodev"); ilc = C("itemloc");
        }

        string? iss = IssuePart(ident, noIss);
        string? lang = LanguagePart(ident);
        if (iss is null || lang is null) return null;

        string? ext = ExtensionPart(ident);
        var sb = new StringBuilder();
        sb.Append(ext is null ? plain : extended).Append('-');
        if (ext is not null) sb.Append(ext);
        sb.Append(mic).Append('-').Append(sdc).Append('-').Append(sc).Append('-').Append(ss).Append(sss).Append('-')
          .Append(ac).Append('-').Append(dc).Append(dcv).Append('-').Append(ic).Append(icv).Append('-').Append(ilc);
        if (lc.Length > 0 && lec.Length > 0) sb.Append('-').Append(lc).Append(lec);
        sb.Append(iss).Append(lang).Append(".XML");
        return sb.ToString();
    }

    private static string? PmName(XmlElement ident, bool noIss)
    {
        var code = FirstChild(ident, "pmCode");
        string mic, issuer, number, volume;
        if (code is not null)
        {
            mic = code.GetAttribute("modelIdentCode"); issuer = code.GetAttribute("pmIssuer");
            number = code.GetAttribute("pmNumber"); volume = code.GetAttribute("pmVolume");
        }
        else
        {
            var pmc = FirstChild(ident, "pmc");
            if (pmc is null) return null;
            string C(string n) => FirstChild(pmc, n)?.InnerText ?? "";
            mic = C("modelic"); issuer = C("pmissuer"); number = C("pmnumber"); volume = C("pmvolume");
        }
        string? iss = IssuePart(ident, noIss);
        string? lang = LanguagePart(ident);
        if (iss is null || lang is null) return null;
        string? ext = ExtensionPart(ident);
        return (ext is null ? "PMC-" : "PME-" + ext) + mic + "-" + issuer + "-" + number + "-" + volume + iss + lang + ".XML";
    }

    private static string UpperFirst(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    private static string? DmlName(XmlElement ident, bool noIss)
    {
        var code = FirstChild(ident, "dmlCode") ?? FirstChild(ident, "dmlc");
        if (code is null) return null;
        string? iss = IssuePart(ident, noIss);
        if (iss is null) return null;
        return "DML-" + code.GetAttribute("modelIdentCode") + "-" + code.GetAttribute("senderIdent") + "-"
            + UpperFirst(code.GetAttribute("dmlType")) + "-" + code.GetAttribute("yearOfDataIssue") + "-"
            + code.GetAttribute("seqNumber") + iss + ".XML";
    }

    private static string? ComName(XmlElement ident)
    {
        var code = FirstChild(ident, "commentCode") ?? FirstChild(ident, "ccode");
        if (code is null) return null;
        string? lang = LanguagePart(ident);
        if (lang is null) return null;
        return "COM-" + code.GetAttribute("modelIdentCode") + "-" + code.GetAttribute("senderIdent") + "-"
            + code.GetAttribute("yearOfDataIssue") + "-" + code.GetAttribute("seqNumber") + "-"
            + UpperFirst(code.GetAttribute("commentType")) + lang + ".XML";
    }

    private static string? DdnName(XmlElement ident)
    {
        var code = FirstChild(ident, "ddnCode") ?? FirstChild(ident, "ddnc");
        if (code is null) return null;
        return "DDN-" + code.GetAttribute("modelIdentCode") + "-" + code.GetAttribute("senderIdent") + "-"
            + code.GetAttribute("receiverIdent") + "-" + code.GetAttribute("yearOfDataIssue") + "-"
            + code.GetAttribute("seqNumber") + ".XML";
    }

    private static string? ImfName(XmlElement ident, bool noIss)
    {
        var code = FirstChild(ident, "imfCode");
        if (code is null) return null;
        string? iss = IssuePart(ident, noIss);
        if (iss is null) return null;
        return "IMF-" + code.GetAttribute("imfIdentIcn") + iss + ".XML";
    }
}
