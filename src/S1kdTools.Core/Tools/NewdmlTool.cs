// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newdml: create a new data management list (specs/tools/newdml.md).</summary>
public sealed class NewdmlTool : Tool
{
    public override string Name => "newdml";
    public override string Description => "Create a new data management list (DML).";
    public override string VersionLine => "s1kd-newdml (s1kd-tools) 4.0.0";

    private const int ExitExists = 1, ExitBadArg = 2, ExitBadInfoCode = 2, ExitBadCode = 3, ExitBadBrex = 4,
        ExitBadDate = 5, ExitBadIssue = 6, ExitNoTemplate = 7, ExitBadTemplDir = 8, ExitBadSns = 10;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Arg('d', "--defaults").Flag('f', "--overwrite").Flag('h', "--help").Flag('?').Arg('i', "--info-code")
        .Flag('l', "--list").Flag('N', "--omit-issue").Flag('p', "--prompt").Flag('q', "--quiet").Arg('S', "--sns")
        .Flag('v', "--verbose").Long("--version", false, "--version")
        .Arg('#', "--code").Arg('b', "--brex").Arg('c', "--security").Arg('I', "--date").Arg('m', "--remarks")
        .Arg('n', "--issno").Arg('R', "--rpccode").Arg('r', "--rpcname").Arg('w', "--inwork").Arg('z', "--issue-type");

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? code = null, issue = null, outPath = null, templates = null, defaultsFile = null, sns = null;
        string? brex = null, security = null, date = null, remarks = null, issueNumber = null, rpcCode = null;
        string? rpcName = null, inWork = null, issueType = null;
        bool overwrite = false, list = false, omitIssue = false, quiet = false, verbose = false;
        var infoCodes = new List<string>();
        var objects = new List<string>();

        foreach (var a in Spec.ParseLiteral(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {a.Name}");
                    return ExitBadArg;
                case ParsedKind.MissingArgument:
                    Error(io, $"{a.Name} requires an argument");
                    return ExitBadArg;
                case ParsedKind.Operand:
                    objects.Add(a.Name);
                    continue;
            }
            string v = a.Value ?? "";
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newdml); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v, "dml"))
                    {
                        Error(io, $"Cannot dump template in directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out _))
                    {
                        Error(io, $"Unsupported issue: {v}");
                        return ExitBadIssue;
                    }
                    issue = v;
                    break;
                case "-@": outPath = v; break;
                case "-%": templates = v; break;
                case "-d": defaultsFile = v; break;
                case "-f": overwrite = true; break;
                case "-i": infoCodes.Add(v); break;
                case "-l": list = true; break;
                case "-N": omitIssue = true; break;
                case "-p": break;
                case "-q": quiet = true; break;
                case "-S": sns = v; break;
                case "-v": verbose = true; break;
                case "-#": code = string.IsNullOrEmpty(v) ? null : v; break;
                case "-b": brex = v; break;
                case "-c": security = v; break;
                case "-I": date = string.IsNullOrEmpty(v) ? null : v; break;
                case "-m": remarks = v; break;
                case "-n": issueNumber = v; break;
                case "-R": rpcCode = v; break;
                case "-r": rpcName = v; break;
                case "-w": inWork = v; break;
                case "-z": issueType = v; break;
            }
        }

        string? mic = null, sender = null, type = null, year = null, seq = null;
        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "modelIdentCode": CreationSupport.Fill(ref mic, value); break;
                case "senderIdent": CreationSupport.Fill(ref sender, value); break;
                case "dmlType": CreationSupport.Fill(ref type, value); break;
                case "yearOfDataIssue": CreationSupport.Fill(ref year, value); break;
                case "seqNumber": CreationSupport.Fill(ref seq, value); break;
                case "issue": CreationSupport.Fill(ref issue, value); break;
                case "brex": CreationSupport.Fill(ref brex, value); break;
                case "securityClassification": CreationSupport.Fill(ref security, value); break;
                case "remarks": CreationSupport.FillNull(ref remarks, value); break;
                case "issueNumber": CreationSupport.Fill(ref issueNumber, value); break;
                case "inWork": CreationSupport.Fill(ref inWork, value); break;
                case "responsiblePartnerCompanyCode": CreationSupport.FillNull(ref rpcCode, value); break;
                case "responsiblePartnerCompany": CreationSupport.FillNull(ref rpcName, value); break;
                case "issueType": CreationSupport.FillNull(ref issueType, value); break;
                case "templates": CreationSupport.FillNull(ref templates, value); break;
            }
        }
        if (infoCodes.Count == 0) infoCodes.Add("000");

        if (code is not null)
        {
            string c = code.StartsWith("DML-", StringComparison.Ordinal) ? code[4..] : code;
            var parts = c.Split('-');
            // Exactly the five parts: extra parts are not dropped.
            if (parts.Length != 5)
            {
                Error(io, "Bad DML code.");
                return ExitBadCode;
            }
            (mic, sender, type, year, seq) = (parts[0], parts[1], parts[2], parts[3], parts[4]);
        }
        string?[] codeParts = [mic, sender, type, year, seq];
        if (codeParts.Any(CreationSupport.Unset))
        {
            Error(io, $"Missing required DML code components: DML-{string.Join("-", codeParts.Select(x => CreationSupport.Unset(x) ? "???" : x))}");
            return ExitBadCode;
        }
        if (CreationSupport.Unset(issue)) issue = "7";
        if (CreationSupport.Unset(issueNumber)) issueNumber = "000";
        if (CreationSupport.Unset(inWork)) inWork = "01";
        if (CreationSupport.Unset(security)) security = "01";
        string typeAttr = char.ToLowerInvariant(type![0]) + type[1..];
        string typeName = char.ToUpperInvariant(type[0]) + type[1..];
        bool csl = typeAttr[0] == 's';
        var issueValue = S1000dIssues.TryParse(issue, out var parsedIssue) ? parsedIssue : S1000dIssue.Issue70;
        foreach (var message in CodeRules.CheckDmlCode(mic!, sender!, typeAttr, year!, seq!, issueValue)) Warning(io, message);

        XmlDocument doc;
        if (templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, templates!, "dml");
            if (custom is null)
            {
                Error(io, $"No schema dml found in template directory \"{templates}\".");
                return ExitNoTemplate;
            }
            doc = custom;
        }
        else doc = Templates.Load("dml");

        if (TemplateEdit.First(doc, "//dmlIdent/dmlCode") is { } dc)
        {
            dc.SetAttribute("modelIdentCode", mic);
            dc.SetAttribute("senderIdent", sender);
            dc.SetAttribute("dmlType", typeAttr);
            dc.SetAttribute("yearOfDataIssue", year);
            dc.SetAttribute("seqNumber", seq);
        }
        if (TemplateEdit.First(doc, "//dmlIdent/issueInfo") is { } ii)
        {
            ii.SetAttribute("issueNumber", issueNumber);
            ii.SetAttribute("inWork", inWork);
        }
        (string, string, string) d;
        if (date is null) d = IssueDates.Today(RunOptions);
        else if (!IssueDates.TrySplit(date, exact: true, allowEmpty: false, out d))
        {
            Error(io, $"Bad issue date: {date}");
            return ExitBadDate;
        }
        if (TemplateEdit.First(doc, "//dmlAddressItems/issueDate") is { } issueDate) IssueDates.Apply(issueDate, d);
        if (issueType is not null) TemplateEdit.First(doc, "//dmlStatus")?.SetAttribute("issueType", issueType);
        TemplateEdit.First(doc, "//dmlStatus/security")?.SetAttribute("securityClassification", security);
        if (!CreationSupport.Unset(brex))
        {
            var parsed = DmCodeParsers.ParseNewdml(brex!);
            if (parsed is null)
            {
                Error(io, "Bad BREX data module code.");
                return ExitBadBrex;
            }
            if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) parsed.ApplyTo(el);
        }
        TemplateEdit.SetRemarks(doc, remarks, emptyElement: true);

        var content = TemplateEdit.First(doc, "//dmlContent");
        var builder = new EntryBuilder(doc, csl, rpcCode, rpcName);

        if (sns is not null)
        {
            XmlDocument? brexDoc = CreationSupport.TryLoad(sns, io);
            if (brexDoc is null)
            {
                Error(io, $"Specified BREX DM could not be read: {sns}");
                return ExitBadSns;
            }
            foreach (var ic in infoCodes)
            {
                int dash = ic.IndexOf('-');
                string head = dash < 0 ? ic : ic[..dash];
                if (head.Length == 0)
                {
                    Error(io, $"Bad info code: {ic}");
                    return ExitBadInfoCode;
                }
                string info = LocaleDefaults.Truncate(head, 3);
                string variant = head.Length >= 4 ? head[3..4] : "A";
                string ilc = dash >= 0 && dash + 1 < ic.Length ? ic[(dash + 1)..(dash + 2)] : "D";
                foreach (var e in builder.FromSns(brexDoc, info, variant, ilc)) content?.AppendChild(e);
            }
        }

        IEnumerable<string> paths = objects;
        if (list)
        {
            var all = new List<string>();
            if (objects.Count == 0) all.AddRange(CliCommon.ReadList(io.StdinText()));
            foreach (var lf in objects)
            {
                var items = CliCommon.ReadListFile(lf, io);
                if (items is null) Error(io, $"Could not read list: {lf}");
                else all.AddRange(items);
            }
            paths = all;
        }
        foreach (var path in paths)
            if (builder.FromObject(path, io) is { } e) content?.AppendChild(e);

        DownIssue.SortDml(doc);

        if (issue != "7")
        {
            if (CreationSupport.Unset(brex)) DownIssue.SetDefaultBrex(doc, S1000dIssues.DefaultBrexFor(issue!));
            if (S1000dIssues.TryParse(issue, out var iv)) doc = DownIssue.Transform(doc, iv);
        }
        else
        {
            if (CreationSupport.Unset(brex)) DownIssue.RefreshDefaultBrex(doc, S1000dIssue.Issue70.DefaultBrex());
        }

        string name = $"DML-{mic}-{sender}-{typeName}-{year}-{seq}";
        if (!omitIssue) name += $"_{issueNumber}-{inWork}";
        string outFile = NewOutput.Resolve(Fs, name + ".XML", outPath);
        return CreationSupport.Write(this, io, doc, outFile, overwrite, quiet, verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => CreationSupport.CrashExit,
            _ => 0,
        };
    }

    /// <summary>Builds DML entries (newdml.md §4.2, §4.4).</summary>
    private sealed class EntryBuilder(XmlDocument doc, bool csl, string? rpcCode, string? rpcName)
    {
        private bool HasDefaultRpc => rpcCode is not null || rpcName is not null;

        private XmlElement DefaultRpc()
        {
            var rpc = doc.CreateElement("responsiblePartnerCompany");
            if (rpcCode is not null) rpc.SetAttribute("enterpriseCode", rpcCode);
            if (rpcName is not null)
            {
                var name = El(rpc, "enterpriseName");
                if (rpcName.Length > 0) name.AppendChild(doc.CreateTextNode(rpcName));
            }
            return rpc;
        }

        private void Copy(XmlElement parent, XmlDocument from, string xpath)
        {
            if (from.SelectSingleNode(xpath) is XmlElement el) parent.AppendChild(doc.ImportNode(el, true));
        }

        private XmlElement El(XmlElement parent, string name)
        {
            var e = doc.CreateElement(name);
            parent.AppendChild(e);
            return e;
        }

        private XmlElement Entry(XmlDocument obj, string statusPath)
        {
            var entry = doc.CreateElement("dmlEntry");
            if (csl && obj.SelectSingleNode(statusPath + "/@issueType") is XmlAttribute it) entry.SetAttribute("issueType", it.Value);
            return entry;
        }

        public XmlElement? FromObject(string path, ToolIO io)
        {
            var obj = CreationSupport.TryLoad(path, io);
            if (obj?.DocumentElement is not { } root)
            {
                string file = Path.GetFileName(path);
                return file.StartsWith("ICN-", StringComparison.Ordinal) ? Icn(file) : null;
            }
            switch (root.Name)
            {
                case "dmodule":
                {
                    var entry = Entry(obj, "//dmStatus");
                    var r = El(entry, "dmRef");
                    var ident = El(r, "dmRefIdent");
                    Copy(ident, obj, "//dmIdent/identExtension");
                    Copy(ident, obj, "//dmIdent/dmCode");
                    if (csl) Copy(ident, obj, "//dmIdent/issueInfo");
                    Copy(ident, obj, "//dmIdent/language");
                    var items = El(r, "dmRefAddressItems");
                    Copy(items, obj, "//dmAddressItems/dmTitle");
                    if (csl) Copy(items, obj, "//dmAddressItems/issueDate");
                    Copy(entry, obj, "//dmStatus/security");
                    Copy(entry, obj, "//dmStatus/responsiblePartnerCompany");
                    return entry;
                }
                case "pm":
                {
                    var entry = Entry(obj, "//pmStatus");
                    var r = El(entry, "pmRef");
                    var ident = El(r, "pmRefIdent");
                    Copy(ident, obj, "//pmIdent/identExtension");
                    Copy(ident, obj, "//pmIdent/pmCode");
                    if (csl) Copy(ident, obj, "//pmIdent/issueInfo");
                    Copy(ident, obj, "//pmIdent/language");
                    var items = El(r, "pmRefAddressItems");
                    Copy(items, obj, "//pmAddressItems/pmTitle");
                    if (csl) Copy(items, obj, "//pmAddressItems/issueDate");
                    Copy(items, obj, "//pmAddressItems/shortPmTitle");
                    Copy(entry, obj, "//pmStatus/security");
                    Copy(entry, obj, "//pmStatus/responsiblePartnerCompany");
                    return entry;
                }
                case "comment":
                {
                    var entry = doc.CreateElement("dmlEntry");
                    var ident = El(El(entry, "commentRef"), "commentRefIdent");
                    Copy(ident, obj, "//commentIdent/commentCode");
                    Copy(ident, obj, "//commentIdent/language");
                    Copy(entry, obj, "//commentStatus/security");
                    entry.AppendChild(DefaultRpc());
                    return entry;
                }
                case "dml":
                {
                    var entry = doc.CreateElement("dmlEntry");
                    var ident = El(El(entry, "dmlRef"), "dmlRefIdent");
                    Copy(ident, obj, "//dmlIdent/dmlCode");
                    if (csl) Copy(ident, obj, "//dmlIdent/issueInfo");
                    Copy(entry, obj, "//dmlStatus/security");
                    entry.AppendChild(DefaultRpc());
                    return entry;
                }
                case "icnMetadataFile":
                {
                    string icn = (obj.SelectSingleNode("//imfIdent/imfCode/@imfIdentIcn") as XmlAttribute)?.Value ?? "";
                    return Icn("ICN-" + icn);
                }
                default:
                    return null;
            }
        }

        private XmlElement Icn(string name)
        {
            int dot = name.IndexOf('.');
            string ident = dot < 0 ? name : name[..dot];
            int dash = ident.LastIndexOf('-');
            string sec = dash < 0 ? ident : ident[(dash + 1)..];
            var entry = doc.CreateElement("dmlEntry");
            El(entry, "infoEntityRef").SetAttribute("infoEntityRefIdent", ident);
            El(entry, "security").SetAttribute("securityClassification", sec);
            entry.AppendChild(DefaultRpc());
            return entry;
        }

        public IEnumerable<XmlElement> FromSns(XmlDocument brex, string info, string variant, string ilc)
        {
            string mic = (brex.SelectSingleNode("(//@modelIdentCode)[1]") as XmlAttribute)?.Value ?? "";
            var brexRpc = brex.SelectSingleNode("//responsiblePartnerCompany") as XmlElement;
            var result = new List<XmlElement>();
            string[] levels = ["snsSystem", "snsSubSystem", "snsSubSubSystem", "snsAssy"];

            void Visit(XmlElement el, int depth, string[] codes)
            {
                codes = (string[])codes.Clone();
                codes[depth] = (el.SelectSingleNode("snsCode") as XmlElement)?.InnerText ?? "";
                if (depth + 1 < levels.Length)
                {
                    var children = el.ChildNodes.OfType<XmlElement>().Where(c => c.Name == levels[depth + 1]).ToList();
                    if (children.Count > 0)
                    {
                        foreach (var c in children) Visit(c, depth + 1, codes);
                        return;
                    }
                }
                var entry = doc.CreateElement("dmlEntry");
                var dmCode = El(El(El(entry, "dmRef"), "dmRefIdent"), "dmCode");
                dmCode.SetAttribute("modelIdentCode", mic);
                dmCode.SetAttribute("systemDiffCode", "A");
                dmCode.SetAttribute("systemCode", codes[0]);
                dmCode.SetAttribute("subSystemCode", codes[1]);
                dmCode.SetAttribute("subSubSystemCode", codes[2]);
                dmCode.SetAttribute("assyCode", codes[3]);
                dmCode.SetAttribute("disassyCode", "00");
                dmCode.SetAttribute("disassyCodeVariant", "A");
                dmCode.SetAttribute("infoCode", info);
                dmCode.SetAttribute("infoCodeVariant", variant);
                dmCode.SetAttribute("itemLocationCode", ilc);
                if (HasDefaultRpc) entry.AppendChild(DefaultRpc());
                else if (brexRpc is not null) entry.AppendChild(doc.ImportNode(brexRpc, true));
                result.Add(entry);
            }

            foreach (XmlElement sys in brex.GetElementsByTagName("snsSystem"))
                Visit(sys, 0, ["", "0", "0", "00"]);
            return result;
        }
    }
}
