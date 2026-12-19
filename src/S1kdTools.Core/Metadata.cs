// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace S1kdTools;

/// <summary>A named metadata item of a CSDB object.</summary>
public sealed record MetadataKey(string Name, string XPath, string Description, bool Editable);

/// <summary>Reading and writing named metadata items on CSDB objects.</summary>
public static partial class Metadata
{
    public const string DefaultDateFormat = "%Y-%m-%d";

    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    private sealed record Rule(
        MetadataKey Key,
        Func<XmlElement, string?> Show,
        Func<XmlElement, string, bool>? Edit,
        Func<XmlDocument, string, bool>? Create,
        bool ShownCondition);

    [ThreadStatic] private static string? _dateFormat;

    private static readonly Dictionary<string, Rule> Rules = new(StringComparer.Ordinal);

    public static readonly IReadOnlyList<MetadataKey> Keys;

    public static readonly IReadOnlyList<string> IcnKeys = ["code", "issueNumber", "securityClassification", "type"];

    static Metadata()
    {
        var list = new List<Rule>();
        void Add(string name, string desc, string xpath, Func<XmlElement, string?> show,
                 Func<XmlElement, string, bool>? edit = null, Func<XmlDocument, string, bool>? create = null, bool shownCondition = false)
            => list.Add(new Rule(new MetadataKey(name, xpath, desc, edit is not null || create is not null), show, edit, create, shownCondition));

        // Legacy-element-or-attribute keys.
        void Code(string name, string desc, string attr, string? legacy)
        {
            string xpath = legacy is null ? $"//@{attr}" : $"//@{attr} | //{legacy}";
            Add(name, desc, xpath,
                e => legacy is not null && e.Name == legacy ? e.InnerText : AttrOrEmpty(e, attr),
                (e, v) =>
                {
                    if (legacy is not null && e.Name == legacy) SetText(e, v); else e.SetAttribute(attr, v);
                    return true;
                });
        }

        Add("act", "ACT data module code", "//applicCrossRefTableRef/dmRef/dmRefIdent/dmCode", ShowDmCode, EditDmCode, CreateAct, true);
        Add("applic", "Whole data module applicability", "//applic/displayText/simplePara | //applic/displaytext/p", e => e.InnerText, EditText);
        Code("assyCode", "Assembly code", "assyCode", "subject");
        Add("authorization", "Authorization for a DDN", "//authorization | //authrtn", e => e.InnerText, EditText);
        Add("brex", "BREX data module code", "//brexDmRef/dmRef/dmRefIdent/dmCode | //brexref/refdm/avee", ShowDmCode, EditDmCode, shownCondition: true);
        Add("code", "CSDB object code", "//dmCode | //avee | //pmCode | //pmc | //commentCode | //ccode | //ddnCode | //ddnc | //dmlCode | //dmlc", ShowAnyCode, EditAnyCode, shownCondition: true);
        Add("commentCode", "Comment code", "//commentCode | //ccode", ShowCommentCode, shownCondition: true);
        Add("commentPriority", "Priority code of a comment", "//commentPriority[@commentPriorityCode] | //priority[@cprio]",
            e => e.Name == "priority" ? AttrOrEmpty(e, "cprio") : AttrOrEmpty(e, "commentPriorityCode"),
            (e, v) => SetAttr(e, e.Name == "priority" ? "cprio" : "commentPriorityCode", v));
        Add("commentResponse", "Response type of a comment", "//commentResponse[@responseType] | //response[@rsptype]",
            e => e.Name == "response" ? AttrOrEmpty(e, "rsptype") : AttrOrEmpty(e, "responseType"),
            (e, v) => SetAttr(e, e.Name == "response" ? "rsptype" : "responseType", v));
        Add("commentTitle", "Title of a comment", "//commentTitle | //ctitle", e => e.InnerText, EditText, CreateCommentTitle);
        Add("commentType", "Type of a comment", "//@commentType | //ctype[@type]",
            e => e.Name == "ctype" ? AttrOrEmpty(e, "type") : AttrOrEmpty(e, "commentType"),
            (e, v) => SetAttr(e, e.Name == "ctype" ? "type" : "commentType", v));
        Add("countryIsoCode", "Country ISO code (CA, US, GB...)", "//language[@countryIsoCode] | //language[@country]",
            e => e.HasAttribute("countryIsoCode") ? e.GetAttribute("countryIsoCode") : AttrOrEmpty(e, "country"),
            (e, v) => SetAttr(e, e.HasAttribute("countryIsoCode") ? "countryIsoCode" : "country", v));
        Add("ddnCode", "Data dispatch note code", "//ddnCode | //ddnc", ShowDdnCode, shownCondition: true);
        Code("disassyCode", "Disassembly code", "disassyCode", "discode");
        Code("disassyCodeVariant", "Disassembly code variant", "disassyCodeVariant", "discodev");
        Add("dmCode", "Data module code", "//dmCode | //avee", ShowDmCode, EditDmCode, shownCondition: true);
        Add("dmlCode", "Data management list code", "//dmlCode | //dmlc", ShowDmlCode, shownCondition: true);
        Add("firstVerificationType", "First verification type", "//firstVerification[@verificationType] | //firstver[@type]",
            e => e.Name == "firstver" ? AttrOrEmpty(e, "type") : AttrOrEmpty(e, "verificationType"),
            EditFirstVerification, CreateFirstVerification);
        Add("icnTitle", "Title of an IMF", "//imfAddressItems//icnTitle", e => e.InnerText, EditText);
        Code("infoCode", "Information code", "infoCode", "incode");
        Code("infoCodeVariant", "Information code variant", "infoCodeVariant", "incodev");
        Add("infoName", "Information name of a data module", "//infoName | //infoname", e => e.InnerText, EditTextOrRemove, CreateInfoName);
        Add("infoNameVariant", "Information name variant of a data module", "//infoNameVariant", e => e.InnerText, EditTextOrRemove, CreateInfoNameVariant);
        Add("inWork", "Inwork issue number (NN)", "//issueInfo[@inWork] | //issno", ShowInWork, (e, v) => SetAttr(e, "inWork", v));
        Add("issue", "Issue of S1000D", "/*", ShowIssue, EditIssue, shownCondition: true);
        Add("issueDate", "Issue date of the CSDB object", "//issueDate | //issdate", ShowIssueDate, EditIssueDate, shownCondition: true);
        Add("issueInfo", "Issue info (NNN-NN)", "//issueInfo | //issno", ShowIssueInfo, shownCondition: true);
        Add("issueNumber", "Issue number (NNN)", "//issueInfo[@issueNumber] | //issno[@issno]", ShowIssueNumber, (e, v) => SetAttr(e, "issueNumber", v));
        Add("issueType", "Issue type (new, changed, deleted...)", "//dmStatus[@issueType] | //pmStatus[@issueType] | //issno[@type]",
            e => e.Name == "issno" ? AttrOrEmpty(e, "type") : AttrOrEmpty(e, "issueType"),
            (e, v) => SetAttr(e, e.Name == "issno" ? "type" : "issueType", v));
        Code("itemLocationCode", "Item location code", "itemLocationCode", "itemloc");
        Add("language", "Language and country ISO codes (en-CA, en-US, fr-FR, ...)", "//language", ShowLanguage, shownCondition: true);
        Add("languageIsoCode", "Language ISO code (en, fr, es...)", "//language[@languageIsoCode] | //language[@language]",
            e => e.HasAttribute("languageIsoCode") ? e.GetAttribute("languageIsoCode") : AttrOrEmpty(e, "language"),
            (e, v) => SetAttr(e, e.HasAttribute("languageIsoCode") ? "languageIsoCode" : "language", v));
        Code("learnCode", "Learn code", "learnCode", null);
        Code("learnEventCode", "Learn event code", "learnEventCode", null);
        Code("modelIdentCode", "Model identification code", "modelIdentCode", "modelic");
        Add("originator", "Name of the originator", "//originator/enterpriseName | //orig[@origname]",
            e => e.Name == "orig" ? AttrOrEmpty(e, "origname") : e.InnerText,
            (e, v) => { if (e.Name == "orig") e.SetAttribute("origname", v); else SetText(e, v); return true; },
            (d, v) => CreateEnterpriseName(d, v, "originator", "orig", "origname"));
        Add("originatorCode", "NCAGE code of the originator", "//originator[@enterpriseCode] | //orig[string(.) != '']",
            e => e.Name == "orig" ? e.InnerText : AttrOrEmpty(e, "enterpriseCode"),
            (e, v) => { if (e.Name == "orig") SetText(e, v); else e.SetAttribute("enterpriseCode", v); return true; },
            (d, v) => CreateEnterpriseCode(d, v, "originator", "orig"));
        Add("pmCode", "Publication module code", "//pmCode | //pmc", ShowPmCode, EditPmCode, shownCondition: true);
        Code("pmIssuer", "Issuing authority of the PM", "pmIssuer", "pmissuer");
        Code("pmNumber", "PM number", "pmNumber", "pmnumber");
        Add("pmTitle", "Title of a publication module", "//pmTitle | //pmtitle", e => e.InnerText, EditText);
        Code("pmVolume", "Volume of the PM", "pmVolume", "pmvolume");
        Add("qualityAssurance", "Quality assurance status", "//qualityAssurance | //qa", ShowQa, shownCondition: true);
        Add("reasonForUpdate", "Reason for update", "//reasonForUpdate | //rfu", ShowParaChild, EditParaChild, CreateReasonForUpdate, true);
        Code("receiverIdent", "Receiving authority", "receiverIdent", "recvid");
        Add("remarks", "General remarks",
            "//dmStatus/remarks | //status/remarks | //pmStatus/remarks | //pmstatus/remarks | //commentStatus/remarks | //dmlStatus/remarks | //ddnStatus/remarks | //scormContentPackageStatus/remarks | //imfStatus/remarks",
            ShowParaChild, EditParaChild, CreateRemarks, true);
        Add("responsiblePartnerCompany", "Name of the RPC", "//responsiblePartnerCompany/enterpriseName | //rpc[@rpcname]",
            e => e.Name == "rpc" ? AttrOrEmpty(e, "rpcname") : e.InnerText,
            (e, v) => { if (e.Name == "rpc") e.SetAttribute("rpcname", v); else SetText(e, v); return true; },
            (d, v) => CreateEnterpriseName(d, v, "responsiblePartnerCompany", "rpc", "rpcname"));
        Add("responsiblePartnerCompanyCode", "NCAGE code of the RPC", "//responsiblePartnerCompany[@enterpriseCode] | //rpc[string(.) != '']",
            e => e.Name == "rpc" ? e.InnerText : AttrOrEmpty(e, "enterpriseCode"),
            (e, v) => { if (e.Name == "rpc") SetText(e, v); else e.SetAttribute("enterpriseCode", v); return true; },
            (d, v) => CreateEnterpriseCode(d, v, "responsiblePartnerCompany", "rpc"));
        Add("schema", "S1000D schema name", "/*", ShowSchema, shownCondition: true);
        Add("schemaUrl", "XML schema URL", "/*", e => SchemaUrl(e) ?? "", EditSchemaUrl);
        Add("secondVerificationType", "Second verification type", "//secondVerification[@verificationType] | //secver[@type]",
            e => e.Name == "secver" ? AttrOrEmpty(e, "type") : AttrOrEmpty(e, "verificationType"),
            EditSecondVerification, CreateSecondVerification);
        Add("securityClassification", "Security classification (01, 02...)", "//security[@securityClassification] | //security[@class]",
            e => e.HasAttribute("securityClassification") ? e.GetAttribute("securityClassification") : AttrOrEmpty(e, "class"),
            (e, v) => SetAttr(e, e.HasAttribute("securityClassification") ? "securityClassification" : "class", v));
        Code("senderIdent", "Issuing authority", "senderIdent", "sendid");
        Code("seqNumber", "Sequence number", "seqNumber", "seqnum");
        Add("shortPmTitle", "Short title of a publication module", "//shortPmTitle", e => e.InnerText, EditText);
        Add("skillLevelCode", "Skill level code of the data module", "//dmStatus/skillLevel[@skillLevelCode] | //status/skill[@skill]",
            e => e.Name == "skill" ? AttrOrEmpty(e, "skill") : AttrOrEmpty(e, "skillLevelCode"),
            (e, v) => SetAttr(e, e.Name == "skill" ? "skill" : "skillLevelCode", v), CreateSkillLevel);
        Add("source", "Full source DM or PM identification", "//sourceDmIdent | //sourcePmIdent | //srcdmaddres", ShowSource);
        Add("sourceDmCode", "Source DM code", "//sourceDmIdent/dmCode | //srcdmaddres/dmc/avee", ShowDmCode, EditDmCode, shownCondition: true);
        Add("sourcePmCode", "Source PM code", "//sourcePmIdent/pmCode", ShowPmCode, EditPmCode, shownCondition: true);
        Add("sourceIssueNumber", "Source DM or PM issue number",
            "//sourceDmIdent/issueInfo[@issueNumber] | //sourcePmIdent/issueInfo[@issueNumber] | //srcdmaddres/issno[@issno]",
            ShowIssueNumber, (e, v) => SetAttr(e, "issueNumber", v));
        Add("sourceInWork", "Source DM or PM inwork issue number",
            "//sourceDmIdent/issueInfo[@inWork] | //sourcePmIdent/issueInfo[@inWork] | //srcdmaddres/issno",
            ShowInWork, (e, v) => SetAttr(e, "inWork", v));
        Add("sourceLanguageIsoCode", "Source DM or PM language ISO code",
            "//sourceDmIdent/language[@languageIsoCode] | //sourcePmIdent/language[@languageIsoCode] | //srcdmaddres/language[@language]",
            e => e.HasAttribute("languageIsoCode") ? e.GetAttribute("languageIsoCode") : AttrOrEmpty(e, "language"),
            (e, v) => SetAttr(e, e.HasAttribute("languageIsoCode") ? "languageIsoCode" : "language", v));
        Add("sourceCountryIsoCode", "Source DM or PM country ISO code",
            "//sourceDmIdent/language[@countryIsoCode] | //sourcePmIdent/language[@countryIsoCode] | //srcdmaddres/language[@country]",
            e => e.HasAttribute("countryIsoCode") ? e.GetAttribute("countryIsoCode") : AttrOrEmpty(e, "country"),
            (e, v) => SetAttr(e, e.HasAttribute("countryIsoCode") ? "countryIsoCode" : "country", v));
        Code("subSubSystemCode", "Subsubsystem code", "subSubSystemCode", "subsect");
        Code("subSystemCode", "Subsystem code", "subSystemCode", "section");
        Code("systemCode", "System code", "systemCode", "chapnum");
        Code("systemDiffCode", "System difference code", "systemDiffCode", "sdc");
        Add("techName", "Technical name of a data module", "//techName | //techname", e => e.InnerText, EditText);
        Add("title", "Title of a CSDB object", "//dmTitle | //dmtitle | //pmTitle | //pmtitle | //commentTitle | //ctitle | //icnTitle", ShowTitle);
        Add("type", "Name of the root element of the document", "/*", e => e.Name);
        Add("url", "URL of the document", "/..", _ => null);
        Code("yearOfDataIssue", "Year of data issue", "yearOfDataIssue", "diyear");

        foreach (var r in list) Rules[r.Key.Name] = r;
        Keys = list.Select(r => r.Key).ToList();
    }

    // ----- public API -----

    public static bool IsKnown(string name) => Rules.ContainsKey(name);

    public static string? Get(XmlDocument doc, string key) => Get(doc, key, null);

    public static string? Get(XmlDocument doc, string key, string? dateFormat)
    {
        var rule = RuleOf(key);
        var element = Locate(doc, rule);
        if (element is null) return null;

        string? saved = _dateFormat;
        _dateFormat = dateFormat;
        try { return rule.Show(element); }
        finally { _dateFormat = saved; }
    }

    public static bool HasNode(XmlDocument doc, string key) =>
        Rules.TryGetValue(key, out var rule) && Locate(doc, rule) is not null;

    public static string? GetConditionContent(XmlDocument doc, string key, string? dateFormat)
    {
        if (!Rules.TryGetValue(key, out var rule)) return null;
        var element = Locate(doc, rule);
        if (element is null) return null;
        if (!rule.ShownCondition) return element.InnerText;
        return Get(doc, key, dateFormat);
    }

    public static bool Set(XmlDocument doc, string key, string value)
    {
        var rule = RuleOf(key);
        var element = Locate(doc, rule);

        if (element is not null)
            return rule.Edit is not null && rule.Edit(element, value);

        return rule.Create is not null && rule.Create(doc, value);
    }

    /// <summary>How a <see cref="SetDetailed"/> went.</summary>
    internal enum SetResult { Applied, InvalidValue, CannotEdit }

    /// <summary>As <see cref="Set"/>, but says whether a failure was the value (an edit rule refused it) or the key.</summary>
    internal static SetResult SetDetailed(XmlDocument doc, string key, string value)
    {
        var rule = RuleOf(key);
        var element = Locate(doc, rule);

        if (element is not null)
        {
            if (rule.Edit is null) return SetResult.CannotEdit;
            return rule.Edit(element, value) ? SetResult.Applied : SetResult.InvalidValue;
        }

        return rule.Create is not null && rule.Create(doc, value) ? SetResult.Applied : SetResult.CannotEdit;
    }

    /// <summary>Whether the key has an edit rule or a create rule.</summary>
    public static bool IsEditable(string key) => Rules.TryGetValue(key, out var r) && r.Key.Editable;

    /// <summary>The description of a key, or null.</summary>
    public static string? Describe(string key) => Rules.TryGetValue(key, out var r) ? r.Key.Description : null;

    public static string? GetIcn(string fileName, string key)
    {
        string name = Path.GetFileName(fileName.Replace('\\', '/'));
        int slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];

        switch (key)
        {
            case "type":
                return "icn";
            case "code":
            {
                int dot = name.IndexOf('.');
                return dot < 0 ? name : name[..dot];
            }
            case "securityClassification":
            {
                int dash = name.LastIndexOf('-');
                if (dash < 0) return null;
                int dot = name.IndexOf('.', dash + 1);
                return dot < 0 ? name[(dash + 1)..] : name[(dash + 1)..dot];
            }
            case "issueNumber":
            {
                int dash = name.LastIndexOf('-');
                if (dash < 3) return null;
                int start = dash - 3;
                int end = name.IndexOf('-', start);
                if (end < 0) return null;
                return name[start..end];
            }
            default:
                return null;
        }
    }

    public static string Strftime(string fmt, DateTime t)
    {
        var sb = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;

        for (int i = 0; i < fmt.Length; i++)
        {
            char c = fmt[i];
            if (c != '%' || i + 1 >= fmt.Length)
            {
                sb.Append(c);
                continue;
            }

            char s = fmt[++i];
            switch (s)
            {
                case 'Y': sb.Append(t.Year.ToString("D4", inv)); break;
                case 'y': sb.Append((t.Year % 100).ToString("D2", inv)); break;
                case 'm': sb.Append(t.Month.ToString("D2", inv)); break;
                case 'd': sb.Append(t.Day.ToString("D2", inv)); break;
                case 'e': sb.Append(t.Day.ToString(inv).PadLeft(2)); break;
                case 'F': sb.Append(t.ToString("yyyy-MM-dd", inv)); break;
                case 'T': sb.Append(t.ToString("HH:mm:ss", inv)); break;
                case 'H': sb.Append(t.Hour.ToString("D2", inv)); break;
                case 'M': sb.Append(t.Minute.ToString("D2", inv)); break;
                case 'S': sb.Append(t.Second.ToString("D2", inv)); break;
                case 'I': sb.Append((t.Hour % 12 == 0 ? 12 : t.Hour % 12).ToString("D2", inv)); break;
                case 'p': sb.Append(t.Hour < 12 ? "AM" : "PM"); break;
                case 'j': sb.Append(t.DayOfYear.ToString("D3", inv)); break;
                case 'B': sb.Append(inv.DateTimeFormat.GetMonthName(t.Month)); break;
                case 'b':
                case 'h': sb.Append(inv.DateTimeFormat.GetAbbreviatedMonthName(t.Month)); break;
                case 'A': sb.Append(inv.DateTimeFormat.GetDayName(t.DayOfWeek)); break;
                case 'a': sb.Append(inv.DateTimeFormat.GetAbbreviatedDayName(t.DayOfWeek)); break;
                case '%': sb.Append('%'); break;
                case 'n': sb.Append('\n'); break;
                case 't': sb.Append('\t'); break;
                default: sb.Append('%').Append(s); break;
            }
        }

        return sb.ToString();
    }

    // ----- engine -----

    private static Rule RuleOf(string key) =>
        Rules.TryGetValue(key, out var rule) ? rule : throw new ArgumentException($"Unknown metadata key: {key}", nameof(key));

    private static XmlElement? Locate(XmlDocument doc, Rule rule)
    {
        XmlNodeList? nodes;
        try { nodes = doc.SelectNodes(rule.Key.XPath); }
        catch (System.Xml.XPath.XPathException) { return null; }
        if (nodes is null || nodes.Count == 0) return null;

        return nodes[0] switch
        {
            XmlAttribute a => a.OwnerElement,
            XmlElement e => e,
            XmlNode n when n.ParentNode is XmlElement p => p,
            _ => null,
        };
    }

    private static string AttrOrEmpty(XmlElement e, string name) => e.GetAttribute(name);

    private static string? AttrOrNull(XmlElement e, string name) => e.GetAttributeNode(name)?.Value;

    private static bool SetAttr(XmlElement e, string name, string value)
    {
        e.SetAttribute(name, value);
        return true;
    }

    private static void SetText(XmlElement e, string value)
    {
        while (e.FirstChild is not null) e.RemoveChild(e.FirstChild);
        e.AppendChild(e.OwnerDocument.CreateTextNode(value));
    }

    private static bool EditText(XmlElement e, string value)
    {
        SetText(e, value);
        return true;
    }

    private static bool EditTextOrRemove(XmlElement e, string value)
    {
        if (value.Length == 0)
        {
            e.ParentNode?.RemoveChild(e);
            return true;
        }
        SetText(e, value);
        return true;
    }

    private static XmlElement? FirstElement(XmlNode context, string xpath) =>
        context.SelectSingleNode(xpath) as XmlElement;

    private static XmlElement? LastElement(XmlDocument doc, string xpath)
    {
        var nodes = doc.SelectNodes(xpath);
        if (nodes is null || nodes.Count == 0) return null;
        return nodes[nodes.Count - 1] as XmlElement;
    }

    private static string? ChildText(XmlElement e, string name) =>
        e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == name)?.InnerText;

    // ----- codes -----

    private static readonly string[] DmAttrs =
        ["modelIdentCode", "systemDiffCode", "systemCode", "subSystemCode", "subSubSystemCode", "assyCode",
         "disassyCode", "disassyCodeVariant", "infoCode", "infoCodeVariant", "itemLocationCode"];

    private static readonly string[] DmLegacy =
        ["modelic", "sdc", "chapnum", "section", "subsect", "subject", "discode", "discodev", "incode", "incodev", "itemloc"];

    private static string? ShowDmCode(XmlElement e)
    {
        var parts = new string?[11];
        bool legacy = e.Name == "avee";
        for (int i = 0; i < 11; i++)
            parts[i] = legacy ? ChildText(e, DmLegacy[i]) : AttrOrNull(e, DmAttrs[i]);
        if (parts.Any(p => p is null)) return null;

        string code = $"{parts[0]}-{parts[1]}-{parts[2]}-{parts[3]}{parts[4]}-{parts[5]}-{parts[6]}{parts[7]}-{parts[8]}{parts[9]}-{parts[10]}";

        if (!legacy && AttrOrNull(e, "learnCode") is { } lc && AttrOrNull(e, "learnEventCode") is { } lec)
            code += $"-{lc}{lec}";

        return code;
    }

    [GeneratedRegex(@"^([^-]{1,14})-([^-]{1,4})-([^-]{1,3})-(.)(.)-([^-]{1,4})-(..)([^-]{1,3})-(...)(.)-(.)(?:-(...)-?(.))?$", RegexOptions.Singleline)]
    private static partial Regex DmCodePattern();

    private static bool EditDmCode(XmlElement e, string value)
    {
        string v = value.StartsWith("DMC-", StringComparison.Ordinal) ? value[4..] : value;
        var m = DmCodePattern().Match(v);
        if (!m.Success) return false;

        if (e.Name == "avee")
        {
            for (int i = 0; i < 11; i++)
            {
                var child = e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == DmLegacy[i]);
                if (child is not null) SetText(child, m.Groups[i + 1].Value);
            }
            return true;
        }

        for (int i = 0; i < 11; i++) e.SetAttribute(DmAttrs[i], m.Groups[i + 1].Value);
        if (m.Groups[12].Success)
        {
            e.SetAttribute("learnCode", m.Groups[12].Value);
            e.SetAttribute("learnEventCode", m.Groups[13].Value);
        }
        return true;
    }

    private static readonly string[] PmAttrs = ["modelIdentCode", "pmIssuer", "pmNumber", "pmVolume"];
    private static readonly string[] PmLegacy = ["modelic", "pmissuer", "pmnumber", "pmvolume"];

    private static string? ShowPmCode(XmlElement e)
    {
        bool legacy = e.Name == "pmc";
        var parts = new string?[4];
        for (int i = 0; i < 4; i++) parts[i] = legacy ? ChildText(e, PmLegacy[i]) : AttrOrNull(e, PmAttrs[i]);
        if (parts.Any(p => p is null)) return null;
        return string.Join("-", parts);
    }

    [GeneratedRegex(@"^([^-]{1,14})-([^-]{1,5})-([^-]{1,5})-(.{1,2})$", RegexOptions.Singleline)]
    private static partial Regex PmCodePattern();

    private static bool EditPmCode(XmlElement e, string value)
    {
        string v = value.StartsWith("PMC-", StringComparison.Ordinal) ? value[4..] : value;
        var m = PmCodePattern().Match(v);
        if (!m.Success) return false;

        if (e.Name == "pmc")
        {
            for (int i = 0; i < 4; i++)
            {
                var child = e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == PmLegacy[i]);
                if (child is not null) SetText(child, m.Groups[i + 1].Value);
            }
            return true;
        }

        for (int i = 0; i < 4; i++) e.SetAttribute(PmAttrs[i], m.Groups[i + 1].Value);
        return true;
    }

    private static string? Part(XmlElement e, string attr, string legacyChild) =>
        AttrOrNull(e, attr) ?? ChildText(e, legacyChild);

    private static string? ShowCommentCode(XmlElement e)
    {
        string? mic, sender, year, seq, type;
        if (e.Name == "ccode")
        {
            mic = ChildText(e, "modelic");
            sender = ChildText(e, "sendid");
            year = ChildText(e, "diyear");
            seq = ChildText(e, "seqnum");
            type = (e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == "ctype"))?.GetAttributeNode("type")?.Value;
        }
        else
        {
            mic = AttrOrNull(e, "modelIdentCode");
            sender = AttrOrNull(e, "senderIdent");
            year = AttrOrNull(e, "yearOfDataIssue");
            seq = AttrOrNull(e, "seqNumber");
            type = AttrOrNull(e, "commentType");
        }
        if (mic is null || sender is null || year is null || seq is null || type is null) return null;
        return $"{mic}-{sender}-{year}-{seq}-{type}";
    }

    private static string? ShowDdnCode(XmlElement e)
    {
        string? mic = Part(e, "modelIdentCode", "modelic");
        string? sender = Part(e, "senderIdent", "sendid");
        string? receiver = Part(e, "receiverIdent", "recvid");
        string? year = Part(e, "yearOfDataIssue", "diyear");
        string? seq = Part(e, "seqNumber", "seqnum");
        if (mic is null || sender is null || receiver is null || year is null || seq is null) return null;
        return $"{mic}-{sender}-{receiver}-{year}-{seq}";
    }

    private static string? ShowDmlCode(XmlElement e)
    {
        string? mic = Part(e, "modelIdentCode", "modelic");
        string? sender = Part(e, "senderIdent", "sendid");
        string? type = AttrOrNull(e, "dmlType")
            ?? e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == "dmltype")?.GetAttributeNode("type")?.Value;
        string? year = Part(e, "yearOfDataIssue", "diyear");
        string? seq = Part(e, "seqNumber", "seqnum");
        if (mic is null || sender is null || type is null || year is null || seq is null) return null;
        return $"{mic}-{sender}-{type}-{year}-{seq}";
    }

    private static string? ShowAnyCode(XmlElement e) => e.Name switch
    {
        "dmCode" or "avee" => ShowDmCode(e),
        "pmCode" or "pmc" => ShowPmCode(e),
        "commentCode" or "ccode" => ShowCommentCode(e),
        "ddnCode" or "ddnc" => ShowDdnCode(e),
        "dmlCode" or "dmlc" => ShowDmlCode(e),
        _ => null,
    };

    private static bool EditAnyCode(XmlElement e, string value) => e.Name switch
    {
        "dmCode" or "avee" => EditDmCode(e, value),
        "pmCode" or "pmc" => EditPmCode(e, value),
        _ => false,
    };

    private static bool CreateAct(XmlDocument doc, string value)
    {
        var originator = FirstElement(doc, "//dmStatus/originator");
        if (originator is null) return false;

        var refElem = doc.CreateElement("applicCrossRefTableRef");
        var dmRef = doc.CreateElement("dmRef");
        var ident = doc.CreateElement("dmRefIdent");
        var code = doc.CreateElement("dmCode");
        refElem.AppendChild(dmRef);
        dmRef.AppendChild(ident);
        ident.AppendChild(code);
        originator.ParentNode!.InsertAfter(refElem, originator);
        EditDmCode(code, value);
        return true;
    }

    // ----- issue, language, dates -----

    private static string ShowIssueNumber(XmlElement e) =>
        AttrOrNull(e, "issueNumber") ?? AttrOrEmpty(e, "issno");

    private static string ShowInWork(XmlElement e) =>
        AttrOrNull(e, "inWork") ?? AttrOrNull(e, "inwork") ?? "00";

    private static string ShowIssueInfo(XmlElement e) =>
        (AttrOrNull(e, "issueNumber") ?? AttrOrNull(e, "issno") ?? "") + "-" + ShowInWork(e);

    private static string ShowLanguage(XmlElement e) =>
        (AttrOrNull(e, "languageIsoCode") ?? AttrOrNull(e, "language") ?? "") + "-" +
        (AttrOrNull(e, "countryIsoCode") ?? AttrOrNull(e, "country") ?? "");

    private static string? ShowIssueDate(XmlElement e)
    {
        if (!int.TryParse(AttrOrNull(e, "year"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) ||
            !int.TryParse(AttrOrNull(e, "month"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) ||
            !int.TryParse(AttrOrNull(e, "day"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int d))
            return null;

        if (y < 1 || y > 9999 || m < 1 || m > 12 || d < 1 || d > DateTime.DaysInMonth(y, m)) return null;

        return Strftime(_dateFormat ?? DefaultDateFormat, new DateTime(y, m, d));
    }

    [GeneratedRegex(@"^(\d{1,4})-(\d{1,2})-(\d{1,2})")]
    private static partial Regex DatePattern();

    private static bool EditIssueDate(XmlElement e, string value)
    {
        var m = DatePattern().Match(value);
        if (!m.Success) return false;
        e.SetAttribute("year", m.Groups[1].Value);
        e.SetAttribute("month", m.Groups[2].Value);
        e.SetAttribute("day", m.Groups[3].Value);
        return true;
    }

    private static XmlAttribute? SchemaAttr(XmlElement root)
    {
        var a = root.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace);
        if (a is not null && a.Value.Length > 0) return a;
        var plain = root.GetAttributeNode("noNamespaceSchemaLocation");
        if (plain is not null && plain.Value.Length > 0) return plain;
        return a ?? plain;
    }

    private static string? SchemaUrl(XmlElement root)
    {
        string? url = SchemaAttr(root)?.Value;
        return string.IsNullOrEmpty(url) ? null : url;
    }

    private static string? ShowSchema(XmlElement root)
    {
        string? url = SchemaUrl(root);
        if (url is null) return null;
        int slash = url.LastIndexOf('/');
        string last = slash < 0 ? url : url[(slash + 1)..];
        int dot = last.LastIndexOf('.');
        return dot < 0 ? last : last[..dot];
    }

    [GeneratedRegex(@"S1000D_(\d+)-(\d+)")]
    private static partial Regex IssuePattern();

    private static string? ShowIssue(XmlElement root)
    {
        string? url = SchemaUrl(root);
        if (url is null) return null;
        var m = IssuePattern().Match(url);
        return m.Success ? $"{m.Groups[1].Value}.{m.Groups[2].Value}" : null;
    }

    private static readonly string[] Issues = ["2.0", "2.1", "2.2", "2.3", "3.0", "4.0", "4.1", "4.2", "5.0", "6", "7"];

    private static bool EditIssue(XmlElement root, string value)
    {
        var attr = SchemaAttr(root);
        string? url = attr?.Value;
        if (string.IsNullOrEmpty(url)) return false;
        int slash = url.LastIndexOf('/');
        string file = slash < 0 ? url : url[(slash + 1)..];
        if (!file.EndsWith(".xsd", StringComparison.Ordinal) || file.Length <= 4) return false;
        if (!Issues.Contains(value)) return false;

        attr!.Value = $"http://www.s1000d.org/S1000D_{value.Replace('.', '-')}/xml_schema_flat/{file}";
        return true;
    }

    private static bool EditSchemaUrl(XmlElement root, string value)
    {
        var attr = root.GetAttributeNode("noNamespaceSchemaLocation", XsiNamespace);
        if (attr is not null)
        {
            attr.Value = value;
            return true;
        }
        var created = root.OwnerDocument.CreateAttribute("xsi", "noNamespaceSchemaLocation", XsiNamespace);
        created.Value = value;
        root.Attributes.Append(created);
        return true;
    }

    // ----- titles -----

    private static string ShowTitle(XmlElement e)
    {
        if (e.Name != "dmTitle" && e.Name != "dmtitle") return e.InnerText;

        var children = e.ChildNodes.OfType<XmlElement>().ToList();
        var tech = children.FirstOrDefault(c => c.Name is "techName" or "techname");
        var info = children.FirstOrDefault(c => c.Name is "infoName" or "infoname");
        var variant = children.FirstOrDefault(c => c.Name == "infoNameVariant");

        var sb = new StringBuilder(tech?.InnerText ?? "");
        if (info is not null)
        {
            sb.Append(" - ").Append(info.InnerText);
            if (variant is not null) sb.Append(", ").Append(variant.InnerText);
        }
        return sb.ToString();
    }

    private static bool CreateInfoName(XmlDocument doc, string value)
    {
        var tech = FirstElement(doc, "//techName | //techname");
        if (tech is null) return false;
        var info = doc.CreateElement(tech.Name == "techname" ? "infoname" : "infoName");
        info.AppendChild(doc.CreateTextNode(value));
        tech.ParentNode!.InsertAfter(info, tech);
        return true;
    }

    private static bool CreateInfoNameVariant(XmlDocument doc, string value)
    {
        var info = FirstElement(doc, "//infoName");
        if (info is null) return false;
        var variant = doc.CreateElement("infoNameVariant");
        variant.AppendChild(doc.CreateTextNode(value));
        info.ParentNode!.InsertAfter(variant, info);
        return true;
    }

    private static bool CreateCommentTitle(XmlDocument doc, string value)
    {
        var date = FirstElement(doc, "//commentAddressItems//issueDate");
        if (date is null) return false;
        var title = doc.CreateElement("commentTitle");
        title.AppendChild(doc.CreateTextNode(value));
        date.ParentNode!.InsertAfter(title, date);
        return true;
    }

    // ----- status -----

    private static bool CreateEnterpriseName(XmlDocument doc, string value, string modern, string legacy, string legacyAttr)
    {
        var e = FirstElement(doc, $"//{modern} | //{legacy}");
        if (e is null) return false;
        if (e.Name == legacy)
        {
            e.SetAttribute(legacyAttr, value);
            return true;
        }
        var name = doc.CreateElement("enterpriseName");
        name.AppendChild(doc.CreateTextNode(value));
        e.AppendChild(name);
        return true;
    }

    private static bool CreateEnterpriseCode(XmlDocument doc, string value, string modern, string legacy)
    {
        var e = FirstElement(doc, $"//{legacy} | //{modern}");
        if (e is null) return false;
        if (e.Name == legacy) SetText(e, value);
        else e.SetAttribute("enterpriseCode", value);
        return true;
    }

    private static string ShowQa(XmlElement e)
    {
        var names = e.ChildNodes.OfType<XmlElement>().Select(c => c.Name).ToList();
        if (names.Contains("secondVerification") || names.Contains("secver")) return "secondVerification";
        if (names.Contains("firstVerification") || names.Contains("firstver")) return "firstVerification";
        return "unverified";
    }

    private static bool IsVerificationValue(string v) => v is "tabtop" or "onobject" or "ttandoo";

    private static bool EditFirstVerification(XmlElement e, string value)
    {
        bool legacy = e.Name == "firstver";
        if (value == "unverified")
        {
            if (e.ParentNode is not XmlElement qa) return false;
            while (qa.FirstChild is not null) qa.RemoveChild(qa.FirstChild);
            qa.AppendChild(qa.OwnerDocument.CreateElement(legacy ? "unverif" : "unverified"));
            return true;
        }
        e.SetAttribute(legacy ? "type" : "verificationType", value);
        return true;
    }

    private static bool CreateFirstVerification(XmlDocument doc, string value)
    {
        if (!IsVerificationValue(value)) return true;
        var unverified = FirstElement(doc, "//unverified | //unverif");
        if (unverified is null) return false;
        bool legacy = unverified.Name == "unverif";
        var first = doc.CreateElement(legacy ? "firstver" : "firstVerification");
        first.SetAttribute(legacy ? "type" : "verificationType", value);
        unverified.ParentNode!.ReplaceChild(first, unverified);
        return true;
    }

    private static bool EditSecondVerification(XmlElement e, string value)
    {
        if (value == "unverified")
        {
            e.ParentNode?.RemoveChild(e);
            return true;
        }
        e.SetAttribute(e.Name == "secver" ? "type" : "verificationType", value);
        return true;
    }

    private static bool CreateSecondVerification(XmlDocument doc, string value)
    {
        if (!IsVerificationValue(value)) return true;
        var first = FirstElement(doc, "//firstVerification | //firstver");
        if (first is null) return false;
        bool legacy = first.Name == "firstver";
        var second = doc.CreateElement(legacy ? "secver" : "secondVerification");
        second.SetAttribute(legacy ? "type" : "verificationType", value);
        first.ParentNode!.InsertAfter(second, first);
        return true;
    }

    private static bool CreateSkillLevel(XmlDocument doc, string value)
    {
        var anchor = LastElement(doc,
            "//qualityAssurance | //qa | //systemBreakdownCode | //sbc | //functionalItemCode | //fic | //dmStatus/functionalItemRef | //status/ein");
        if (anchor is null) return false;
        bool legacy = anchor.ParentNode is XmlElement { Name: "status" };
        var skill = doc.CreateElement(legacy ? "skill" : "skillLevel");
        skill.SetAttribute(legacy ? "skill" : "skillLevelCode", value);
        anchor.ParentNode!.InsertAfter(skill, anchor);
        return true;
    }

    private static XmlElement? ParaChild(XmlElement e) =>
        e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name is "simplePara" or "p");

    private static string? ShowParaChild(XmlElement e) => ParaChild(e)?.InnerText;

    private static bool EditParaChild(XmlElement e, string value)
    {
        var p = ParaChild(e);
        if (p is null) return false;
        SetText(p, value);
        return true;
    }

    private const string StatusChildren =
        "//dmStatus/* | //status/* | //pmStatus/* | //pmstatus/* | //commentStatus/* | //ddnStatus/* | //dmlStatus/* | //scormContentPackageStatus/*";

    private static bool CreateStatusPara(XmlDocument doc, XmlElement? anchor, string modern, string legacy, string value)
    {
        if (anchor is null) return false;
        bool old = anchor.ParentNode is XmlElement { Name: "status" or "pmstatus" };
        var wrapper = doc.CreateElement(old ? legacy : modern);
        var para = doc.CreateElement(old ? "p" : "simplePara");
        para.AppendChild(doc.CreateTextNode(value));
        wrapper.AppendChild(para);
        anchor.ParentNode!.InsertAfter(wrapper, anchor);
        return true;
    }

    private static bool CreateRemarks(XmlDocument doc, string value) =>
        CreateStatusPara(doc, LastElement(doc, StatusChildren), "remarks", "remarks", value);

    private static bool CreateReasonForUpdate(XmlDocument doc, string value)
    {
        var nodes = doc.SelectNodes(StatusChildren);
        XmlElement? anchor = null;
        if (nodes is not null)
        {
            foreach (XmlNode n in nodes)
                if (n is XmlElement e && e.Name != "productSafety" && e.Name != "remarks") anchor = e;
        }
        return CreateStatusPara(doc, anchor, "reasonForUpdate", "rfu", value);
    }

    // ----- source -----

    private static string? ShowSource(XmlElement e)
    {
        var children = e.ChildNodes.OfType<XmlElement>().ToList();
        XmlElement? code = children.FirstOrDefault(c => c.Name is "dmCode" or "pmCode");
        if (code is null)
        {
            var dmc = children.FirstOrDefault(c => c.Name == "dmc");
            code = dmc?.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => c.Name == "avee");
        }
        var issue = children.FirstOrDefault(c => c.Name is "issueInfo" or "issno");
        var lang = children.FirstOrDefault(c => c.Name == "language");
        if (code is null || issue is null || lang is null) return null;

        string prefix = code.Name == "pmCode" ? IdentCodes.PmPrefix(code) : IdentCodes.DmPrefix(code);
        string codeText = (code.Name == "pmCode" ? ShowPmCode(code) : ShowDmCode(code)) ?? "";
        return $"{prefix}{codeText}_{ShowIssueNumber(issue)}-{ShowInWork(issue)}_{ShowLanguage(lang)}";
    }
}
