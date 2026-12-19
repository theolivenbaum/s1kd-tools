// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newsmc: create a new SCORM content package (specs/tools/newsmc.md).</summary>
public sealed class NewsmcTool : Tool
{
    public override string Name => "newsmc";
    public override string Description => "Create a new SCORM content package (SMC).";
    public override string VersionLine => "s1kd-newsmc (s1kd-tools) 4.0.0";

    private const int ExitBadCode = 1, ExitExists = 2, ExitBadArg = 2, ExitBadActBrex = 3, ExitBadDate = 4, ExitBadIssue = 5,
        ExitNoTemplate = 6, ExitBadTemplDir = 7;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Flag('D', "--include-date").Arg('d', "--defaults").Flag('f', "--overwrite").Flag('i', "--include-issue")
        .Flag('l', "--include-lang").Flag('N', "--omit-issue").Flag('p', "--prompt").Flag('q', "--quiet")
        .Flag('v', "--verbose").Flag('T', "--include-title").Long("--version", false, "--version")
        .Flag('h', "--help").Flag('?')
        .Arg('#', "--code").Arg('a', "--act").Arg('b', "--brex").Arg('C', "--country").Arg('c', "--security")
        .Arg('I', "--date").Arg('L', "--language").Arg('m', "--remarks").Arg('n', "--issno").Arg('R', "--rpccode")
        .Arg('r', "--rpcname").Arg('k', "--skill").Arg('t', "--title").Arg('w', "--inwork").Arg('z', "--issue-type");

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? code = null, issue = null, outPath = null, templates = null, defaultsFile = null, act = null, brex = null;
        string? country = null, security = null, date = null, language = null, remarks = null, issueNumber = null;
        string? rpcCode = null, rpcName = null, skill = null, title = null, inWork = null, issueType = null;
        bool incDate = false, incIssue = false, incLang = false, incTitle = false, overwrite = false, omitIssue = false;
        bool quiet = false, verbose = false;
        var issueValue = S1000dIssue.Issue70;
        var files = new List<string>();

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
                    files.Add(a.Name);
                    continue;
            }
            string? v = a.Value;
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newsmc); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v!, "scormcontentpackage"))
                    {
                        Error(io, $"Cannot dump template to directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out issueValue) || issueValue < S1000dIssue.Issue41)
                    {
                        Error(io, $"Unsupported issue: {v}");
                        return ExitBadIssue;
                    }
                    issue = v;
                    break;
                case "-@": outPath = v; break;
                case "-%": templates = v; break;
                case "-D": incDate = true; break;
                case "-d": defaultsFile = v; break;
                case "-f": overwrite = true; break;
                case "-i": incIssue = true; break;
                case "-l": incLang = true; break;
                case "-N": omitIssue = true; break;
                case "-p": break;
                case "-q": quiet = true; break;
                case "-v": verbose = true; break;
                case "-T": incTitle = true; break;
                case "-#": code = string.IsNullOrEmpty(v) ? null : v; break;
                case "-a": act = v; break;
                case "-b": brex = v; break;
                case "-C": country = v; break;
                case "-c": security = v; break;
                case "-I": date = string.IsNullOrEmpty(v) ? null : v; break;
                case "-L": language = v; break;
                case "-m": remarks = v; break;
                case "-n": issueNumber = v; break;
                case "-R": rpcCode = v; break;
                case "-r": rpcName = v; break;
                case "-k": skill = v; break;
                case "-t": title = v; break;
                case "-w": inWork = v; break;
                case "-z": issueType = v; break;
            }
        }

        string? mic = null, issuer = null, number = null, volume = null;
        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "modelIdentCode": CreationSupport.Fill(ref mic, value); break;
                case "scormContentPackageIssuer": CreationSupport.Fill(ref issuer, value); break;
                case "scormContentPackageNumber": CreationSupport.Fill(ref number, value); break;
                case "scormContentPackageVolume": CreationSupport.Fill(ref volume, value); break;
                case "languageIsoCode": CreationSupport.Fill(ref language, value); break;
                case "countryIsoCode": CreationSupport.Fill(ref country, value); break;
                case "securityClassification": CreationSupport.Fill(ref security, value); break;
                case "responsiblePartnerCompany": CreationSupport.Fill(ref rpcName, value); break;
                case "responsiblePartnerCompanyCode": CreationSupport.Fill(ref rpcCode, value); break;
                case "issueNumber": CreationSupport.Fill(ref issueNumber, value); break;
                case "inWork": CreationSupport.Fill(ref inWork, value); break;
                case "brex": CreationSupport.Fill(ref brex, value); break;
                case "act": CreationSupport.FillNull(ref act, value); break;
                case "templates": CreationSupport.FillNull(ref templates, value); break;
                case "remarks": CreationSupport.FillNull(ref remarks, value); break;
                case "issueType": CreationSupport.FillNull(ref issueType, value); break;
                case "skillLevelCode": CreationSupport.FillNull(ref skill, value); break;
                case "issue":
                    if (CreationSupport.Unset(issue))
                    {
                        if (!S1000dIssues.TryParse(value, out issueValue) || issueValue < S1000dIssue.Issue41)
                        {
                            Error(io, $"Unsupported issue: {value}");
                            return ExitBadIssue;
                        }
                        issue = value;
                    }
                    break;
            }
        }

        XmlDocument doc;
        if (templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, templates!, "scormcontentpackage");
            if (custom is null)
            {
                Error(io, $"No schema scormcontentpackage in template directory \"{templates}\".");
                return ExitNoTemplate;
            }
            doc = custom;
        }
        else doc = Templates.Load("scormcontentpackage");

        if (code is not null)
        {
            string c = code.StartsWith("SMC-", StringComparison.Ordinal) ? code[4..] : code;
            var parts = c.Split('-');
            // Exactly the four parts, taken whole: extra parts or characters are not dropped.
            if (parts.Length != 4)
            {
                Error(io, "Bad SCORM content package code.");
                return ExitBadCode;
            }
            (mic, issuer, number, volume) = (parts[0], parts[1], parts[2], parts[3]);
        }
        if (CreationSupport.Unset(mic) || CreationSupport.Unset(issuer) || CreationSupport.Unset(number) || CreationSupport.Unset(volume))
        {
            static string Q(string? s) => CreationSupport.Unset(s) ? "???" : s!;
            Error(io, $"Missing required SMC components: SMC-{Q(mic)}-{Q(issuer)}-{Q(number)}-{Q(volume)}");
            return ExitBadCode;
        }
        foreach (var message in CodeRules.CheckPublicationModuleCode(mic!, issuer!, number!, volume!, issueValue,
                     "scormContentPackageIssuer", "scormContentPackageNumber", "scormContentPackageVolume"))
            Warning(io, message);

        if (CreationSupport.Unset(issueNumber)) issueNumber = "000";
        if (CreationSupport.Unset(inWork)) inWork = "01";
        if (CreationSupport.Unset(security)) security = "01";
        skill ??= "sk01";
        var (lang, ctry) = LocaleDefaults.Resolve(language, country, RunOptions);

        if (TemplateEdit.First(doc, "//scormContentPackageAddress/scormContentPackageIdent/scormContentPackageCode") is { } pmCode)
        {
            pmCode.SetAttribute("modelIdentCode", mic);
            pmCode.SetAttribute("scormContentPackageIssuer", issuer);
            pmCode.SetAttribute("scormContentPackageNumber", number);
            pmCode.SetAttribute("scormContentPackageVolume", volume);
        }
        if (TemplateEdit.First(doc, "//scormContentPackageAddress/scormContentPackageIdent/language") is { } langEl)
        {
            langEl.SetAttribute("languageIsoCode", lang);
            langEl.SetAttribute("countryIsoCode", ctry);
        }
        if (TemplateEdit.First(doc, "//scormContentPackageAddress/scormContentPackageIdent/issueInfo") is { } issueInfo)
        {
            issueInfo.SetAttribute("issueNumber", issueNumber);
            issueInfo.SetAttribute("inWork", inWork);
        }
        (string, string, string) d;
        if (date is null) d = IssueDates.Today(RunOptions);
        else if (!IssueDates.TrySplit(date, exact: false, allowEmpty: true, out d)) return ExitBadDate;
        if (TemplateEdit.First(doc, "//scormContentPackageAddressItems/issueDate") is { } issueDate) IssueDates.Apply(issueDate, d);
        if (issueType is not null) TemplateEdit.First(doc, "//scormContentPackageStatus")?.SetAttribute("issueType", issueType);
        if (TemplateEdit.First(doc, "//scormContentPackageAddressItems/scormContentPackageTitle") is { } smcTitle) TemplateEdit.SetText(smcTitle, title ?? "");
        if (TemplateEdit.First(doc, "//scormContentPackageStatus/security") is { } sec) sec.SetAttribute("securityClassification", security);
        if (TemplateEdit.First(doc, "//scormContentPackageStatus/responsiblePartnerCompany") is { } rpc) TemplateEdit.SetEnterprise(rpc, rpcCode, rpcName);

        if (act is not null)
        {
            var parsed = DmCodeParsers.ParseNewsmc(act!);
            if (parsed is null) return ExitBadActBrex;
            if (TemplateEdit.First(doc, "//applicCrossRefTableRef/dmRef/dmRefIdent/dmCode") is { } el) parsed.ApplyTo(el);
        }
        else TemplateEdit.Remove(TemplateEdit.First(doc, "//applicCrossRefTableRef"));
        if (!CreationSupport.Unset(brex))
        {
            var parsed = DmCodeParsers.ParseNewsmc(brex!);
            if (parsed is null) return ExitBadActBrex;
            if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) parsed.ApplyTo(el);
        }
        TemplateEdit.SetRemarks(doc, remarks);
        TemplateEdit.First(doc, "//personSkill")?.SetAttribute("skillLevelCode", skill);

        var entry = TemplateEdit.First(doc, "//content/scoEntry");
        foreach (var file in files)
        {
            var dm = CreationSupport.TryLoad(file, io);
            if (dm is null)
            {
                Error(io, $"Could not find referenced data module '{file}'.");
                continue;
            }
            if (entry is not null)
            {
                var item = doc.CreateElement("scoEntryItem");
                item.AppendChild(CreationSupport.DmRefTo(doc, dm, incIssue, incLang, incTitle, incDate));
                entry.AppendChild(item);
            }
        }

        if (issueValue != S1000dIssue.Issue70)
        {
            DownIssue.SetDefaultBrex(doc, issueValue.DefaultBrex());
            doc = DownIssue.Transform(doc, issueValue);
        }
        else
        {
            DownIssue.RefreshDefaultBrex(doc, issueValue.DefaultBrex());
        }

        string name = $"SMC-{mic}-{issuer}-{number}-{volume}";
        if (!omitIssue) name += $"_{issueNumber}-{inWork}";
        name += $"_{lang.ToUpperInvariant()}-{ctry}.XML";
        string path = NewOutput.Resolve(Fs, name, outPath);
        return CreationSupport.Write(this, io, doc, path, overwrite, quiet, verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => CreationSupport.CrashExit,
            _ => 0,
        };
    }
}
