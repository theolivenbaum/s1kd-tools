// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newcom: create a new comment (specs/tools/newcom.md).</summary>
public sealed class NewcomTool : Tool
{
    public override string Name => "newcom";
    public override string Description => "Create a new S1000D comment.";
    public override string VersionLine => "s1kd-newcom (s1kd-tools) 4.0.0";

    private const int ExitBadCode = 1, ExitBadArg = 1, ExitExists = 2, ExitBadBrex = 3, ExitBadDate = 4,
        ExitBadIssue = 5, ExitNoTemplate = 6, ExitBadTemplDir = 7, ExitWrite = 8;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Arg('d', "--defaults").Flag('f', "--overwrite").Flag('p', "--prompt").Flag('q', "--quiet")
        .Flag('v', "--verbose").Long("--version", false, "--version").Flag('h', "--help").Flag('?')
        .Arg('#', "--code").Arg('b', "--brex").Arg('C', "--country").Arg('c', "--security").Arg('I', "--date")
        .Arg('m', "--remarks").Arg('L', "--language").Arg('o', "--origname").Arg('P', "--priority")
        .Arg('r', "--response").Arg('t', "--title").Arg('z', "--issue-type");

    private static string Cut(string s, int n) => LocaleDefaults.Truncate(s, n);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? code = null, issue = null, outPath = null, templates = null, defaultsFile = null, brex = null;
        string? country = null, security = null, date = null, remarks = null, language = null, origName = null;
        string? priority = null, response = null, title = null, issueType = null, city = null, origCountry = null;
        bool overwrite = false, prompt = false, quiet = false, verbose = false;
        var issueValue = S1000dIssue.Issue70;

        foreach (var a in Spec.ParseLiteral(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {a.Name}");
                    return ExitBadArg;
                case ParsedKind.MissingArgument:
                    Error(io, $"{a.Spelling} requires an argument");
                    return ExitBadArg;
                case ParsedKind.Operand:
                    continue;
            }
            string v = a.Value ?? "";
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newcom); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v, "comment"))
                    {
                        Error(io, $"Cannot dump template in directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out issueValue))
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
                case "-p": prompt = true; break;
                case "-q": quiet = true; break;
                case "-v": verbose = true; break;
                case "-#": code = string.IsNullOrEmpty(v) ? null : v; break;
                case "-b": brex = v; break;
                case "-C": country = Cut(v, 2); break;
                case "-c": security = Cut(v, 2); break;
                case "-I": date = string.IsNullOrEmpty(v) ? null : v; break;
                case "-m": remarks = v; break;
                case "-L": language = Cut(v, 3); break;
                case "-o": origName = v; break;
                case "-P": priority = Cut(v, 4); break;
                case "-r": response = Cut(v, 4); break;
                case "-t": title = v; break;
                case "-z": issueType = v; break;
            }
        }

        string? mic = null, sender = null, year = null, seq = null, type = null;
        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "modelIdentCode": CreationSupport.Fill(ref mic, value); break;
                case "senderIdent": CreationSupport.Fill(ref sender, value); break;
                case "yearOfDataIssue": CreationSupport.Fill(ref year, value); break;
                case "seqNumber": CreationSupport.Fill(ref seq, value); break;
                case "commentType": CreationSupport.Fill(ref type, value); break;
                case "languageIsoCode": CreationSupport.Fill(ref language, value); break;
                case "countryIsoCode": CreationSupport.Fill(ref country, value); break;
                case "securityClassification": CreationSupport.Fill(ref security, value); break;
                case "originator": CreationSupport.Fill(ref origName, value); break;
                case "city": CreationSupport.Fill(ref city, value); break;
                case "country": CreationSupport.Fill(ref origCountry, value); break;
                case "commentPriorityCode": CreationSupport.Fill(ref priority, value); break;
                case "brex": CreationSupport.Fill(ref brex, value); break;
                case "templates": CreationSupport.FillNull(ref templates, value); break;
                case "remarks": CreationSupport.FillNull(ref remarks, value); break;
                case "issueType": CreationSupport.FillNull(ref issueType, value); break;
                case "issue":
                    if (CreationSupport.Unset(issue) && S1000dIssues.TryParse(value, out var iv))
                    {
                        issueValue = iv;
                        issue = value;
                    }
                    break;
            }
        }

        XmlDocument doc;
        if (templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, templates!, "comment");
            if (custom is null)
            {
                Error(io, $"No schema comment in template directory \"{templates}\".");
                return ExitNoTemplate;
            }
            doc = custom;
        }
        else doc = Templates.Load("comment");

        if (code is not null)
        {
            string c = code.StartsWith("COM-", StringComparison.Ordinal) ? code[4..] : code;
            var parts = c.Split('-');
            if (parts.Length != 5 || parts.Any(x => x.Length == 0))
            {
                Error(io, $"Invalid comment code: '{code}'");
                return ExitBadCode;
            }
            (mic, sender, year, seq, type) = (parts[0], parts[1], parts[2], parts[3], parts[4]);
        }

        if (prompt)
        {
            using var stdin = io.StdinText();
            void Ask(string label, ref string? field)
            {
                io.Out.Write(CreationSupport.Unset(field) ? $"{label}: " : $"{label} [{field}]: ");
                io.Out.Flush();
                string? line = stdin.ReadLine();
                if (!string.IsNullOrEmpty(line)) field = line;
            }
            if (code is null)
            {
                Ask("Model ident code", ref mic);
                Ask("Sender ident", ref sender);
                Ask("Year of data issue", ref year);
                Ask("Sequence numer", ref seq);
                Ask("Comment type", ref type);
            }
            Ask("Language ISO code", ref language);
            Ask("Country ISO code", ref country);
            Ask("Originator enterprise name", ref origName);
            Ask("Originator city", ref city);
            Ask("Originator country", ref origCountry);
            Ask("Security classification", ref security);
            Ask("Comment priority code", ref priority);
        }

        string?[] codeParts = [mic, sender, year, seq, type];
        if (codeParts.Any(CreationSupport.Unset))
        {
            string[] q = codeParts.Select(x => CreationSupport.Unset(x) ? "???" : x!).ToArray();
            Error(io, $"Missing required comment code components: COM-{string.Join("-", q)}");
            return ExitBadCode;
        }

        if (CreationSupport.Unset(security)) security = "01";
        if (CreationSupport.Unset(response)) response = "rt02";
        if (CreationSupport.Unset(priority)) priority = "cp01";
        var (lang, ctry) = LocaleDefaults.Resolve(language, country, RunOptions);
        type = type!.ToLowerInvariant();
        foreach (var message in CodeRules.CheckCommentCode(mic!, sender!, year!, seq!, type, issueValue)) Warning(io, message);

        if (TemplateEdit.First(doc, "//commentAddress/commentIdent/commentCode") is { } cc)
        {
            cc.SetAttribute("modelIdentCode", mic);
            cc.SetAttribute("senderIdent", sender);
            cc.SetAttribute("yearOfDataIssue", year);
            cc.SetAttribute("seqNumber", seq);
            cc.SetAttribute("commentType", type);
        }
        if (TemplateEdit.First(doc, "//commentAddress/commentIdent/language") is { } langEl)
        {
            langEl.SetAttribute("languageIsoCode", lang);
            langEl.SetAttribute("countryIsoCode", ctry);
        }
        var issueDate = TemplateEdit.First(doc, "//commentAddressItems/issueDate");
        if (!CreationSupport.Unset(title) && issueDate is not null)
        {
            var t = doc.CreateElement("commentTitle");
            t.AppendChild(doc.CreateTextNode(title!));
            issueDate.ParentNode!.InsertBefore(t, issueDate);
        }
        (string, string, string) d;
        if (date is null) d = IssueDates.Today(RunOptions);
        else if (!IssueDates.TryScanf(date, out d))
        {
            Error(io, $"Bad issue date: {date}");
            return ExitBadDate;
        }
        if (issueDate is not null) IssueDates.Apply(issueDate, d);
        if (issueType is not null) TemplateEdit.First(doc, "//commentStatus")?.SetAttribute("issueType", issueType);
        const string addr = "//commentOriginator/dispatchAddress";
        if (TemplateEdit.First(doc, addr + "/enterprise/enterpriseName") is { } en) TemplateEdit.SetText(en, origName ?? "");
        if (TemplateEdit.First(doc, addr + "/address/city") is { } ci) TemplateEdit.SetText(ci, city ?? "");
        if (TemplateEdit.First(doc, addr + "/address/country") is { } co) TemplateEdit.SetText(co, origCountry ?? "");
        TemplateEdit.First(doc, "//commentStatus/security")?.SetAttribute("securityClassification", security);
        TemplateEdit.First(doc, "//commentStatus/commentPriority")?.SetAttribute("commentPriorityCode", priority);
        TemplateEdit.First(doc, "//commentStatus/commentResponse")?.SetAttribute("responseType", response);
        if (!CreationSupport.Unset(brex))
        {
            var parsed = DmCodeParsers.ParseNewcom(brex!);
            if (parsed is null)
            {
                Error(io, "Bad BREX data module code.");
                return ExitBadBrex;
            }
            if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) parsed.ApplyTo(el);
        }
        TemplateEdit.SetRemarks(doc, remarks);

        if (issueValue != S1000dIssue.Issue70)
        {
            if (CreationSupport.Unset(brex)) DownIssue.SetDefaultBrex(doc, issueValue.DefaultBrex());
            doc = DownIssue.Transform(doc, issueValue);
        }
        else
        {
            if (CreationSupport.Unset(brex)) DownIssue.RefreshDefaultBrex(doc, issueValue.DefaultBrex());
        }

        string name = $"COM-{mic}-{sender}-{year}-{seq}-{type.ToUpperInvariant()}_{lang.ToUpperInvariant()}-{ctry}.XML";
        string path = NewOutput.Resolve(Fs, name, outPath);
        return CreationSupport.Write(this, io, doc, path, overwrite, quiet, verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => ExitWrite,
            _ => 0,
        };
    }
}
