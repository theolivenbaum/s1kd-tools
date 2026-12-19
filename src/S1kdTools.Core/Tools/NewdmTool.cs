// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newdm: create a new data module (specs/tools/newdm.md).</summary>
public sealed class NewdmTool : Tool
{
    public override string Name => "newdm";
    public override string Description => "Create a new S1000D data module.";
    public override string VersionLine => "newdm (s1kd-tools) 6.0.0";

    private const int ExitExists = 1, ExitBadArg = 2, ExitBadCode = 3, ExitBadActBrex = 4, ExitBadDate = 5,
        ExitBadIssue = 6, ExitBadTemplDir = 7, ExitWrite = 9;

    private const string XsiNs = "http://www.w3.org/2001/XMLSchema-instance";

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Flag(',', "--dump-dmtypes-xml").Flag('.', "--dump-dmtypes").Flag('!', "--no-infoname")
        .Flag('B', "--generate-brex-rules").Arg('D', "--dmtypes").Arg('d', "--defaults").Flag('f', "--overwrite")
        .Arg('j', "--brexmap").Arg('M', "--maintained-sns").Flag('N', "--omit-issue").Arg('P', "--sns-levels")
        .Flag('p', "--prompt").Flag('q', "--quiet").Arg('S', "--sns").Flag('v', "--verbose")
        .Long("--version", false, "--version").Flag('h', "--help").Flag('?')
        .Arg('#', "--code").Arg('a', "--act").Arg('b', "--brex").Arg('C', "--country").Arg('c', "--security")
        .Arg('I', "--date").Arg('i', "--infoname").Arg('k', "--skill").Arg('L', "--language").Arg('m', "--remarks")
        .Arg('n', "--issno").Arg('O', "--origcode").Arg('o', "--origname").Arg('R', "--rpccode").Arg('r', "--rpcname")
        .Arg('s', "--schema").Arg('T', "--type").Arg('t', "--techname").Arg('V', "--infoname-variant")
        .Arg('w', "--inwork").Arg('z', "--issue-type");

    /// <summary>Everything newdm collects before building the module.</summary>
    private sealed class Fields
    {
        public string? Code, Issue, Out, Templates, DmTypesFile, DefaultsFile, BrexMapFile, Maintained, SnsLevels, Sns;
        public string? Act, Brex, Country, Security, Date, InfoName, Skill, Language, Remarks, IssueNumber;
        public string? OrigCode, OrigName, RpcCode, RpcName, Schema, Type, TechName, Variant, InWork, IssueType;
        public bool NoInfoName, GenerateBrex, Overwrite, OmitIssue, Quiet, Verbose, TechNameGiven;
        public S1000dIssue IssueValue = S1000dIssue.Issue70;
        public DmCodeParts Parts = new();
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var f = new Fields();
        foreach (var a in Spec.ParseLiteral(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                case ParsedKind.Operand:
                    Error(io, $"Unknown option: {a.Name}");
                    return ExitBadArg;
                case ParsedKind.MissingArgument:
                    Error(io, $"{a.Spelling} requires an argument");
                    return ExitBadArg;
            }
            string? v = a.Value;
            switch (a.Name)
            {
                case "-h" or "-?":
                    io.Out.Write(CreationHelp.Newdm);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v!, Templates.DataModuleSchemas))
                    {
                        Error(io, $"Cannot dump templates in directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-,":
                    WriteBytes(io, Templates.DmTypesXml);
                    return 0;
                case "-.":
                    WriteBytes(io, Templates.DmTypesText);
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out f.IssueValue))
                    {
                        Error(io, $"Unsupported issue: {v}");
                        return ExitBadIssue;
                    }
                    f.Issue = v;
                    break;
                case "-#":
                    f.Code = v!.Length == 0 ? "-" : v.Contains('-') ? v : RandomCode(v);
                    break;
                case "-@": f.Out = v; break;
                case "-%": f.Templates = v; break;
                case "-!": f.NoInfoName = true; break;
                case "-B": f.GenerateBrex = true; break;
                case "-D": f.DmTypesFile = v; break;
                case "-d": f.DefaultsFile = v; break;
                case "-f": f.Overwrite = true; break;
                case "-j": f.BrexMapFile ??= v; break;
                case "-M": f.Maintained = v; break;
                case "-N": f.OmitIssue = true; break;
                case "-P": f.SnsLevels = v; break;
                case "-p": break;
                case "-q": f.Quiet = true; break;
                case "-S": f.Sns = v; break;
                case "-v": f.Verbose = true; break;
                case "-a": f.Act = v; break;
                case "-b": f.Brex = v; break;
                case "-C": f.Country = v; break;
                case "-c": f.Security = v; break;
                case "-I": f.Date = string.IsNullOrEmpty(v) ? null : v; break;
                case "-i": f.InfoName = v; break;
                case "-k": f.Skill = v; break;
                case "-L": f.Language = v; break;
                case "-m": f.Remarks = v; break;
                case "-n": f.IssueNumber = v; break;
                case "-O": f.OrigCode = v; break;
                case "-o": f.OrigName = v; break;
                case "-R": f.RpcCode = v; break;
                case "-r": f.RpcName = v; break;
                case "-s": f.Schema = v; break;
                case "-T": f.Type = v; break;
                case "-t": f.TechName = v; f.TechNameGiven = true; break;
                case "-V": f.Variant = v; break;
                case "-w": f.InWork = v; break;
                case "-z": f.IssueType = v; break;
            }
        }
        return Create(f, io);
    }

    private static void WriteBytes(ToolIO io, byte[] bytes) => io.Out.Write(new System.Text.UTF8Encoding(false).GetString(bytes));

    private static readonly char[] RandomChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray();

    private static string Random(int n)
    {
        var c = new char[n];
        for (int i = 0; i < n; i++) c[i] = RandomChars[System.Random.Shared.Next(RandomChars.Length)];
        return new string(c);
    }

    /// <summary>A random code for a model ident code (newdm.md §4.2.3).</summary>
    private static string RandomCode(string mic) =>
        $"{mic}-{Random(4)}-{Random(2)}-{Random(2)}-{Random(4)}-{Random(5)}-000A-D";

    private int Create(Fields f, ToolIO io)
    {
        // 2. Locate the configuration files.
        string? defaultsPath = DefaultsFile.Locate(Fs, f.DefaultsFile);
        string searchDir = defaultsPath is not null && Fs.FileExists(defaultsPath)
            ? Path.GetDirectoryName(Fs.GetFullPath(defaultsPath))!
            : Fs.CurrentDirectory;
        string? dmtypesPath = f.DmTypesFile ?? (Csdb.FindConfig(Fs, ".dmtypes", out var dp) ? dp : null);
        XmlDocument? brexMap = f.GenerateBrex ? LoadBrexMap(f.BrexMapFile) : null;

        // 3. The rule group.
        var rules = XmlUtils.NewDocument();
        XmlElement? group = null;
        if (f.GenerateBrex && brexMap?.DocumentElement is { } mapRoot)
        {
            group = rules.CreateElement("structureObjectRuleGroup");
            rules.AppendChild(group);
            if (mapRoot.SelectSingleNode("dmtypes") is XmlElement dmtypesMap)
            {
                var rule = NewRule(rules, dmtypesMap);
                rule.AppendChild(ObjectPath(rules, dmtypesMap.GetAttribute("path")));
                rule.AppendChild(Text(rules, "objectUse", "The information code used is not in the allowed set."));
                group.AppendChild(rule);
            }
        }

        // 4. .defaults.
        var defaults = DefaultsFile.Read(Fs, defaultsPath);
        foreach (var (key, value) in defaults.Entries)
        {
            if (!ApplyDefault(f, key, value)) return ExitBadIssue;
            if (group is not null && brexMap!.DocumentElement!.SelectNodes("default") is { } maps)
            {
                foreach (XmlElement m in maps)
                {
                    if (m.GetAttribute("ident") != key) continue;
                    var rule = NewRule(rules, m);
                    rule.AppendChild(ObjectPath(rules, m.GetAttribute("path")));
                    rule.AppendChild(Text(rules, "objectUse", $"{key} must be {value}"));
                    var ov = rules.CreateElement("objectValue");
                    ov.SetAttribute("valueAllowed", value);
                    rule.AppendChild(ov);
                    group.AppendChild(rule);
                    break;
                }
            }
        }

        // 5–6. The code.
        if (f.Code == "-")
            f.Code = RandomCode(CreationSupport.Unset(f.Parts.ModelIdentCode) ? Random(14) : f.Parts.ModelIdentCode);
        if (f.Code is not null)
        {
            var parsed = DmCodeParsers.ParseNewdmCode(f.Code);
            if (parsed is null)
            {
                Error(io, $"Bad data module code: {f.Code}");
                return ExitBadCode;
            }
            f.Parts = parsed;
        }

        // 7. .dmtypes.
        if (CreationSupport.Unset(f.Type) || CreationSupport.Unset(f.InfoName) && !f.NoInfoName)
        {
            var table = DmTypes.Load(Fs, dmtypesPath);
            foreach (var e in table.Entries)
            {
                if (DmTypes.Matches(e.Key, f.Parts))
                {
                    if (CreationSupport.Unset(f.Type)) f.Type = e.Schema;
                    if (e.InfoName is not null && CreationSupport.Unset(f.InfoName) && !f.NoInfoName)
                    {
                        f.InfoName = e.InfoName;
                        if (f.Variant is null && e.InfoNameVariant is not null) f.Variant = e.InfoNameVariant;
                    }
                }
                if (group?.SelectSingleNode("structureObjectRule") is XmlElement first)
                {
                    var ov = rules.CreateElement("objectValue");
                    ov.SetAttribute("valueAllowed", e.Key);
                    if (e.InfoName is not null) ov.AppendChild(rules.CreateTextNode(e.InfoName));
                    first.AppendChild(ov);
                }
            }
        }

        // 8. Required components.
        var p = f.Parts;
        if (new[] { p.ModelIdentCode, p.SystemDiffCode, p.SystemCode, p.SubSystemCode, p.SubSubSystemCode, p.AssyCode,
                p.DisassyCode, p.DisassyCodeVariant, p.InfoCode, p.InfoCodeVariant, p.ItemLocationCode }.Any(CreationSupport.Unset))
        {
            Error(io, $"Missing required DMC components: DMC-{p.Format(true)}");
            return ExitBadCode;
        }
        foreach (var message in CodeRules.CheckDataModuleCode(p, f.IssueValue)) Warning(io, message);

        // 9. Tech name from an SNS.
        int levels = f.SnsLevels is null ? 1 : CreationSupport.Atoi(f.SnsLevels);
        if (levels == 0) levels = 1;
        if (!f.TechNameGiven && (!CreationSupport.Unset(f.Maintained) || !CreationSupport.Unset(f.Sns) || !CreationSupport.Unset(f.Brex)))
        {
            XmlDocument? sns = null;
            if (!CreationSupport.Unset(f.Maintained)) sns = SnsTitles.LoadMaintained(f.Maintained!);
            if (sns is null && !CreationSupport.Unset(f.Sns)) sns = LoadByCode(searchDir, f.Sns!);
            if (sns is null && !CreationSupport.Unset(f.Brex)) sns = LoadByCode(searchDir, f.Brex!);
            if (sns is not null && SnsTitles.TechName(sns, p, levels) is { } title) f.TechName = title;
        }

        // 10. Fallbacks.
        if (CreationSupport.Unset(f.IssueNumber)) f.IssueNumber = "000";
        if (CreationSupport.Unset(f.InWork)) f.InWork = "01";
        if (CreationSupport.Unset(f.Security)) f.Security = "01";
        var (lang, country) = LocaleDefaults.Resolve(f.Language, f.Country, RunOptions);

        // 11. The template.
        if (CreationSupport.Unset(f.Type))
        {
            string learn = p.LearnCode.Length > 0 || p.LearnEventCode.Length > 0 ? $"-{p.LearnCode}{p.LearnEventCode}" : "";
            Error(io, $"No schema defined for information type {p.InfoCode}{p.InfoCodeVariant}-{p.ItemLocationCode}{learn}");
            return ExitBadArg;
        }
        XmlDocument doc;
        if (f.Templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, f.Templates!, f.Type!);
            if (custom is null)
            {
                Error(io, $"No schema {f.Type} in template directory \"{f.Templates}\".");
                return ExitBadArg;
            }
            doc = custom;
        }
        else
        {
            if (!Templates.DataModuleSchemas.Contains(f.Type))
            {
                Error(io, $"Unknown schema {f.Type}");
                return ExitBadArg;
            }
            if (!AvailableFor(f.Type!, f.IssueValue))
            {
                Error(io, $"No schema {f.Type} for issue {f.IssueValue.Name()}");
                return ExitBadArg;
            }
            if (f.Type == "brex" && !CreationSupport.Unset(f.Maintained))
            {
                var sns = SnsTitles.LoadMaintained(f.Maintained!);
                if (sns is null)
                {
                    Error(io, $"No maintained SNS: {f.Maintained}");
                    return ExitBadArg;
                }
                doc = sns;
            }
            else
            {
                doc = Templates.Load(f.Type!);
                if (f.Type == "learning") SelectLearningBranch(doc, f.Parts.LearnEventCode);
            }
        }

        // 12. Metadata.
        int rc = SetMetadata(doc, f, lang, country, group, rules);
        if (rc != 0) return rc;

        // 13. Older issues.
        if (f.IssueValue != S1000dIssue.Issue70)
        {
            if (CreationSupport.Unset(f.Brex)) DownIssue.SetDefaultBrex(doc, f.IssueValue.DefaultBrex());
            try
            {
                doc = DownIssue.Transform(doc, f.IssueValue);
            }
            catch (System.Xml.Xsl.XsltException)
            {
                Error(io, $"Cannot convert a data module with a learn code to issue {f.IssueValue.Name()}.");
                return CreationSupport.CrashExit;
            }
        }
        else
        {
            if (CreationSupport.Unset(f.Brex)) DownIssue.RefreshDefaultBrex(doc, f.IssueValue.DefaultBrex());
        }

        // 14. Output.
        string name = $"DMC-{p.Format(false)}";
        if (p.LearnCode.Length > 0 && p.LearnEventCode.Length > 0) name += $"-{p.LearnCode}{p.LearnEventCode}";
        if (!f.OmitIssue) name += $"_{f.IssueNumber}-{f.InWork}";
        name += $"_{lang.ToUpperInvariant()}-{country}.XML";
        string path = NewOutput.Resolve(Fs, name, f.Out);
        return CreationSupport.Write(this, io, doc, path, f.Overwrite, f.Quiet, f.Verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => ExitWrite,
            _ => 0,
        };
    }

    /// <summary>Fills a field from a <c>.defaults</c> entry; false for an unsupported <c>issue</c> (exit 6, silent).</summary>
    private bool ApplyDefault(Fields f, string key, string value)
    {
        switch (key)
        {
            case "issue":
                if (CreationSupport.Unset(f.Issue))
                {
                    if (!S1000dIssues.TryParse(value, out f.IssueValue)) return false;
                    f.Issue = value;
                }
                break;
            case "templates": CreationSupport.FillNull(ref f.Templates, value); break;
            case "remarks": CreationSupport.FillNull(ref f.Remarks, value); break;
            case "issueType": CreationSupport.FillNull(ref f.IssueType, value); break;
            case "act": CreationSupport.FillNull(ref f.Act, value); break;
            case "brex": CreationSupport.Fill(ref f.Brex, value); break;
            case "skillLevelCode": CreationSupport.FillNull(ref f.Skill, value); break;
            case "languageIsoCode": CreationSupport.Fill(ref f.Language, value); break;
            case "countryIsoCode": CreationSupport.Fill(ref f.Country, value); break;
            case "issueNumber": CreationSupport.Fill(ref f.IssueNumber, value); break;
            case "inWork": CreationSupport.Fill(ref f.InWork, value); break;
            case "securityClassification": CreationSupport.Fill(ref f.Security, value); break;
            case "responsiblePartnerCompany": CreationSupport.Fill(ref f.RpcName, value); break;
            case "responsiblePartnerCompanyCode": CreationSupport.Fill(ref f.RpcCode, value); break;
            case "originator": CreationSupport.Fill(ref f.OrigName, value); break;
            case "originatorCode": CreationSupport.Fill(ref f.OrigCode, value); break;
            case "maintainedSns": CreationSupport.Fill(ref f.Maintained, value); break;
            case "snsLevels": CreationSupport.Fill(ref f.SnsLevels, value); break;
            case "sns": CreationSupport.Fill(ref f.Sns, value); break;
            case "techName": CreationSupport.Fill(ref f.TechName, value); break;
            case "schema": CreationSupport.Fill(ref f.Schema, value); break;
            case "infoName":
                if (!f.NoInfoName) CreationSupport.Fill(ref f.InfoName, value);
                break;
            case "infoNameVariant": CreationSupport.FillNull(ref f.Variant, value); break;
            default:
                if (Array.IndexOf(DmCodeParts.AttributeNames, key) >= 0)
                {
                    var current = f.Parts.Values()[Array.IndexOf(DmCodeParts.AttributeNames, key)];
                    if (CreationSupport.Unset(current)) f.Parts.Set(key, value);
                }
                break;
        }
        return true;
    }

    private bool AvailableFor(string schema, S1000dIssue issue) => schema switch
    {
        "container" => issue >= S1000dIssue.Issue23,
        "appliccrossreftable" or "prdcrossreftable" or "condcrossreftable" => issue >= S1000dIssue.Issue30,
        "brex" => issue >= S1000dIssue.Issue22,
        "checklist" or "learning" => issue >= S1000dIssue.Issue40,
        "frontmatter" or "comrep" or "sb" or "scocontent" => issue >= S1000dIssue.Issue41,
        "brdoc" => issue >= S1000dIssue.Issue42,
        "techrep" => issue is S1000dIssue.Issue23 or S1000dIssue.Issue30 or S1000dIssue.Issue40,
        _ => true,
    };

    private XmlDocument? LoadBrexMap(string? explicitPath)
    {
        string? path = explicitPath is not null && Fs.FileExists(explicitPath) ? explicitPath
            : Csdb.FindConfig(Fs, ".brexmap", out var bp) ? bp : null;
        if (path is not null && ConfigText.TryParseXml(Fs.ReadAllBytes(path)) is { } doc) return doc;
        return ConfigText.TryParseXml(Templates.BrexMap);
    }

    private XmlDocument? LoadByCode(string dir, string code)
    {
        string? file = SnsTitles.FindByCode(Fs, dir, code);
        if (file is null) return null;
        try { return XmlUtils.ReadDoc(Fs, file); }
        catch (Exception e) when (CliCommon.IsReadError(e)) { return null; }
    }

    private static XmlElement NewRule(XmlDocument doc, XmlElement mapping)
    {
        var rule = doc.CreateElement("structureObjectRule");
        if (mapping.HasAttribute("id")) rule.SetAttribute("id", mapping.GetAttribute("id"));
        return rule;
    }

    private static XmlElement ObjectPath(XmlDocument doc, string path)
    {
        var el = doc.CreateElement("objectPath");
        el.SetAttribute("allowedObjectFlag", "2");
        el.AppendChild(doc.CreateTextNode(path));
        return el;
    }

    private static XmlElement Text(XmlDocument doc, string name, string text)
    {
        var el = doc.CreateElement(name);
        el.AppendChild(doc.CreateTextNode(text));
        return el;
    }

    /// <summary>
    /// The built-in learning template holds the learning-content branch, the smallest content the
    /// schema accepts. A learn event code names the branch instead (Chap 4.3.10: A plan, B overview,
    /// C content, D summary, E assessment); every branch but the plan starts with an empty title.
    /// </summary>
    private static void SelectLearningBranch(XmlDocument doc, string learnEventCode)
    {
        string? branch = learnEventCode switch
        {
            "A" => "learningPlan", "B" => "learningOverview", "D" => "learningSummary", "E" => "learningAssessment", _ => null,
        };
        if (branch is null || TemplateEdit.First(doc, "//content/learning/learningContent") is not { } content) return;
        var el = doc.CreateElement(branch);
        if (branch != "learningPlan")
            while (content.FirstChild is { } child) el.AppendChild(child);
        content.ParentNode!.ReplaceChild(el, content);
    }

    private int SetMetadata(XmlDocument doc, Fields f, string lang, string country, XmlElement? group, XmlDocument rules)
    {
        var p = f.Parts;
        if (!CreationSupport.Unset(f.Schema) && doc.DocumentElement is { } root)
            root.SetAttribute("noNamespaceSchemaLocation", XsiNs, f.Schema);

        if (TemplateEdit.First(doc, "//dmAddress/dmIdent/dmCode") is { } dmCode) p.ApplyTo(dmCode);
        if (TemplateEdit.First(doc, "//dmAddress/dmIdent/language") is { } language)
        {
            language.SetAttribute("languageIsoCode", lang);
            language.SetAttribute("countryIsoCode", country);
        }
        if (TemplateEdit.First(doc, "//dmAddress/dmIdent/issueInfo") is { } issueInfo)
        {
            issueInfo.SetAttribute("issueNumber", f.IssueNumber);
            issueInfo.SetAttribute("inWork", f.InWork);
        }

        (string, string, string) date;
        if (f.Date is null) date = IssueDates.Today(RunOptions);
        else if (!IssueDates.TrySplit(f.Date, exact: false, allowEmpty: false, out date)) return ExitBadDate;
        if (TemplateEdit.First(doc, "//dmAddressItems/issueDate") is { } issueDate) IssueDates.Apply(issueDate, date);

        var dmStatus = TemplateEdit.First(doc, "//dmStatus");
        if (f.IssueType is not null) dmStatus?.SetAttribute("issueType", f.IssueType);
        if (f.Type == "sb" && TemplateEdit.First(doc, "//sbOriginalIssueDate/issueDate") is { } sbDate) IssueDates.Apply(sbDate, date);
        if (TemplateEdit.First(doc, "//dmStatus/security") is { } security) security.SetAttribute("securityClassification", f.Security);

        if (TemplateEdit.First(doc, "//dmAddressItems/dmTitle/techName") is { } techName) TemplateEdit.SetText(techName, f.TechName ?? "");
        if (TemplateEdit.First(doc, "//dmAddressItems/dmTitle/infoName") is { } infoName)
        {
            if (CreationSupport.Unset(f.InfoName)) TemplateEdit.Remove(infoName);
            else TemplateEdit.SetText(infoName, f.InfoName!);
        }
        if (TemplateEdit.First(doc, "//dmAddressItems/dmTitle/infoNameVariant") is { } variant)
        {
            if (f.Variant is null) TemplateEdit.Remove(variant);
            else TemplateEdit.SetText(variant, f.Variant!);
        }

        if (TemplateEdit.First(doc, "//dmStatus/responsiblePartnerCompany") is { } rpc)
            TemplateEdit.SetEnterprise(rpc, f.RpcCode, f.RpcName, TemplateEdit.First(doc, "//responsiblePartnerCompany/enterpriseName"));
        if (TemplateEdit.First(doc, "//dmStatus/originator") is { } orig)
            TemplateEdit.SetEnterprise(orig, f.OrigCode, f.OrigName, TemplateEdit.First(doc, "//originator/enterpriseName"));

        if (TemplateEdit.First(doc, "//skillLevel") is { } skill)
        {
            if (f.Skill is null) TemplateEdit.Remove(skill);
            else skill.SetAttribute("skillLevelCode", f.Skill);
        }
        TemplateEdit.SetRemarks(doc, f.Remarks);

        if (f.Act is not null)
        {
            var act = DmCodeParsers.ParseNewdm(DmCodeParsers.StripFileName(f.Act!));
            if (act is null) return ExitBadActBrex;
            if (TemplateEdit.First(doc, "//applicCrossRefTableRef/dmRef/dmRefIdent/dmCode") is { } el) act.ApplyTo(el);
        }
        else TemplateEdit.Remove(TemplateEdit.First(doc, "//applicCrossRefTableRef"));

        if (!CreationSupport.Unset(f.Brex))
        {
            var brex = DmCodeParsers.ParseNewdm(DmCodeParsers.StripFileName(f.Brex!));
            if (brex is null) return ExitBadActBrex;
            if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) brex.ApplyTo(el);
        }

        if (group is not null && TemplateEdit.First(doc, "//contextRules") is { } contextRules)
            contextRules.AppendChild(doc.ImportNode(group, true));
        return 0;
    }
}
