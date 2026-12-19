// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newimf: create ICN metadata files (specs/tools/newimf.md).</summary>
public sealed class NewimfTool : Tool
{
    public override string Name => "newimf";
    public override string Description => "Create a new ICN metadata file (IMF).";
    public override string VersionLine => "s1kd-newimf (s1kd-tools) 4.0.0";

    private const int ExitExists = 1, ExitBadArg = 2, ExitBadBrex = 2, ExitBadDate = 3, ExitNoTemplate = 4,
        ExitBadTemplDir = 5, ExitBadIssue = 8;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Arg('d', "--defaults").Flag('f', "--overwrite").Flag('N', "--omit-issue").Flag('p', "--prompts")
        .Flag('q', "--quiet").Flag('v', "--verbose").Long("--version", false, "--version").Flag('h', "--help").Flag('?')
        .Arg('b', "--brex").Arg('c', "--security").Arg('I', "--date").Arg('m', "--remarks").Arg('n', "--issno")
        .Arg('O', "--origcode").Arg('o', "--origname").Arg('R', "--rpccode").Arg('r', "--rpcname")
        .Arg('t', "--title").Arg('w', "--inwork");

    private static string Cut(string s, int n) => LocaleDefaults.Truncate(s, n);

    private static bool IsSupported(S1000dIssue i) => i >= S1000dIssue.Issue42;

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? issue = null, outPath = null, templates = null, defaultsFile = null, brex = null, security = null;
        string? date = null, remarks = null, issueNumber = null, origCode = null, origName = null, rpcCode = null;
        string? rpcName = null, title = null, inWork = null;
        bool overwrite = false, omitIssue = false, prompt = false, quiet = false, verbose = false;
        var issueValue = S1000dIssue.Issue70;
        var icns = new List<string>();

        foreach (var a in Spec.ParseLiteral(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                    Error(io, $"Unknown option: {a.Name}");
                    return ExitBadArg;
                case ParsedKind.MissingArgument:
                    Error(io, $"{a.Spelling} requires an argument.");
                    return ExitBadArg;
                case ParsedKind.Operand:
                    icns.Add(a.Name);
                    continue;
            }
            string v = a.Value ?? "";
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newimf); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v, "icnmetadata"))
                    {
                        Error(io, $"Cannot dump template in directory: {v}");
                        return ExitBadTemplDir;
                    }
                    return 0;
                case "-$":
                    if (!S1000dIssues.TryParse(v, out issueValue) || !IsSupported(issueValue))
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
                case "-N": omitIssue = true; break;
                case "-p": prompt = true; break;
                case "-q": quiet = true; break;
                case "-v": verbose = true; break;
                case "-b": brex = Cut(v, 255); break;
                case "-c": security = Cut(v, 2); break;
                case "-I": date = v.Length == 0 ? null : Cut(v, 15); break;
                case "-m": remarks = v; break;
                case "-n": issueNumber = Cut(v, 6); break;
                case "-O": origCode = Cut(v, 5); break;
                case "-o": origName = Cut(v, 255); break;
                case "-R": rpcCode = Cut(v, 5); break;
                case "-r": rpcName = Cut(v, 255); break;
                case "-t": title = Cut(v, 255); break;
                case "-w": inWork = Cut(v, 3); break;
            }
        }

        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "templates": CreationSupport.FillNull(ref templates, value); break;
                case "brex": CreationSupport.Fill(ref brex, value); break;
                case "securityClassification": CreationSupport.Fill(ref security, value); break;
                case "remarks": CreationSupport.FillNull(ref remarks, value); break;
                case "issueNumber": CreationSupport.Fill(ref issueNumber, value); break;
                case "inWork": CreationSupport.Fill(ref inWork, value); break;
                case "originatorCode": CreationSupport.Fill(ref origCode, value); break;
                case "originator": CreationSupport.Fill(ref origName, value); break;
                case "responsiblePartnerCompanyCode": CreationSupport.Fill(ref rpcCode, value); break;
                case "responsiblePartnerCompany": CreationSupport.Fill(ref rpcName, value); break;
                case "issue":
                    if (CreationSupport.Unset(issue))
                    {
                        if (!S1000dIssues.TryParse(value, out issueValue) || !IsSupported(issueValue))
                        {
                            Error(io, $"Unsupported issue: {value}");
                            return ExitBadIssue;
                        }
                        issue = value;
                    }
                    break;
            }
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
            Ask("Issue number", ref issueNumber);
            Ask("In-work issue", ref inWork);
            Ask("Security classification", ref security);
            Ask("Responsible partner company", ref rpcName);
            Ask("Originator", ref origName);
            Ask("ICN title", ref title);
        }

        if (CreationSupport.Unset(issueNumber)) issueNumber = "000";
        if (CreationSupport.Unset(inWork)) inWork = "01";
        if (CreationSupport.Unset(security)) security = "01";

        foreach (var icn in icns)
        {
            if (!icn.StartsWith("ICN-", StringComparison.Ordinal)) continue;
            int dot = icn.IndexOf('.', 4);
            if (dot <= 4 || dot + 1 >= icn.Length) continue;
            string ident = icn[4..dot];

            XmlDocument doc;
            if (templates is not null)
            {
                var custom = Templates.LoadFrom(Fs, templates!, "icnmetadata");
                if (custom is null)
                {
                    Error(io, $"No schema icnmetadata in template directory \"{templates}\".");
                    return ExitNoTemplate;
                }
                doc = custom;
            }
            else doc = Templates.Load("icnmetadata");

            TemplateEdit.First(doc, "//imfAddress/imfIdent/imfCode")?.SetAttribute("imfIdentIcn", ident);
            if (TemplateEdit.First(doc, "//imfIdent/issueInfo") is { } ii)
            {
                ii.SetAttribute("issueNumber", issueNumber);
                ii.SetAttribute("inWork", inWork);
            }
            if (TemplateEdit.First(doc, "//imfAddressItems/icnTitle") is { } t) TemplateEdit.SetText(t, title ?? "");
            (string, string, string) d;
            if (date is null) d = IssueDates.Today(RunOptions);
            else if (!IssueDates.TrySplit(date, exact: true, allowEmpty: false, out d))
            {
                Error(io, $"Bad issue date: {date}");
                return ExitBadDate;
            }
            if (TemplateEdit.First(doc, "//imfAddressItems/issueDate") is { } issueDate) IssueDates.Apply(issueDate, d);
            TemplateEdit.First(doc, "//imfStatus/security")?.SetAttribute("securityClassification", security);
            if (TemplateEdit.First(doc, "//imfStatus/responsiblePartnerCompany") is { } rpc) TemplateEdit.SetEnterprise(rpc, rpcCode, rpcName);
            if (TemplateEdit.First(doc, "//imfStatus/originator") is { } orig) TemplateEdit.SetEnterprise(orig, origCode, origName);
            if (!CreationSupport.Unset(brex))
            {
                var parsed = DmCodeParsers.ParseNewimf(brex!);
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

            string name = omitIssue ? $"IMF-{ident}.XML" : $"IMF-{ident}_{issueNumber}-{inWork}.XML";
            string path = NewOutput.Resolve(Fs, name, outPath);
            switch (CreationSupport.Write(this, io, doc, path, overwrite, quiet, verbose))
            {
                case CreationSupport.WriteOutcome.ExistsQuiet: return 0;
                case CreationSupport.WriteOutcome.Exists: return ExitExists;
                case CreationSupport.WriteOutcome.Failed: return CreationSupport.CrashExit;
            }
        }
        return 0;
    }
}
