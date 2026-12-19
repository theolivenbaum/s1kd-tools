// SPDX-License-Identifier: MIT

using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-newddn: create a new data dispatch note (specs/tools/newddn.md).</summary>
public sealed class NewddnTool : Tool
{
    public override string Name => "newddn";
    public override string Description => "Create a new data dispatch note.";
    public override string VersionLine => "s1kd-newddn (s1kd-tools) 4.0.0";

    private const int ExitExists = 1, ExitBadArg = 2, ExitBadCode = 2, ExitBadBrex = 3, ExitBadDate = 4,
        ExitBadIssue = 5, ExitNoTemplate = 6, ExitBadTemplDir = 7, ExitWrite = 8;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('~', "--dump-templates")
        .Arg('d', "--defaults").Flag('f', "--overwrite").Flag('p', "--prompt").Flag('q', "--quiet")
        .Flag('v', "--verbose").Long("--version", false, "--version").Flag('h', "--help").Flag('?')
        .Arg('#', "--code").Arg('a', "--authorization").Arg('b', "--brex").Arg('I', "--date").Arg('m', "--remarks")
        .Arg('N', "--receiver-country").Arg('n', "--sender-country").Arg('o', "--sender").Arg('r', "--receiver")
        .Arg('T', "--receiver-city").Arg('t', "--sender-city");

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string? code = null, issue = null, outPath = null, templates = null, defaultsFile = null, auth = null;
        string? brex = null, date = null, remarks = null, recvCountry = null, sendCountry = null, sender = null;
        string? receiver = null, recvCity = null, sendCity = null, security = null;
        bool overwrite = false, quiet = false, verbose = false;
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
            string v = a.Value ?? "";
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Newddn); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-~":
                    if (!CreationSupport.DumpTemplates(io, v, "ddn"))
                    {
                        Error(io, $"Cannot dump template to directory: {v}");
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
                case "-p": break;
                case "-q": quiet = true; break;
                case "-v": verbose = true; break;
                case "-#": code = string.IsNullOrEmpty(v) ? null : v; break;
                case "-a": auth = v; break;
                case "-b": brex = v; break;
                case "-I": date = string.IsNullOrEmpty(v) ? null : v; break;
                case "-m": remarks = v; break;
                case "-N": recvCountry = v; break;
                case "-n": sendCountry = v; break;
                case "-o": sender = v; break;
                case "-r": receiver = v; break;
                case "-T": recvCity = v; break;
                case "-t": sendCity = v; break;
            }
        }

        string? mic = null, senderIdent = null, receiverIdent = null, year = null, seq = null;
        foreach (var (key, value) in DefaultsFile.Read(Fs, DefaultsFile.Locate(Fs, defaultsFile)).Entries)
        {
            switch (key)
            {
                case "modelIdentCode": CreationSupport.Fill(ref mic, value); break;
                case "senderIdent": CreationSupport.Fill(ref senderIdent, value); break;
                case "receiverIdent": CreationSupport.Fill(ref receiverIdent, value); break;
                case "yearOfDataIssue": CreationSupport.Fill(ref year, value); break;
                case "seqNumber": CreationSupport.Fill(ref seq, value); break;
                case "authorization": CreationSupport.Fill(ref auth, value); break;
                case "brex": CreationSupport.Fill(ref brex, value); break;
                case "remarks": CreationSupport.FillNull(ref remarks, value); break;
                case "receiverCountry": CreationSupport.Fill(ref recvCountry, value); break;
                case "country": CreationSupport.Fill(ref sendCountry, value); break;
                case "originator": CreationSupport.Fill(ref sender, value); break;
                case "receiver": CreationSupport.Fill(ref receiver, value); break;
                case "receiverCity": CreationSupport.Fill(ref recvCity, value); break;
                case "city": CreationSupport.Fill(ref sendCity, value); break;
                case "securityClassification": CreationSupport.Fill(ref security, value); break;
                case "templates": CreationSupport.FillNull(ref templates, value); break;
                case "issue":
                    if (CreationSupport.Unset(issue))
                    {
                        if (!S1000dIssues.TryParse(value, out issueValue))
                        {
                            Error(io, $"Unsupported issue: {value}");
                            return ExitBadIssue;
                        }
                        issue = value;
                    }
                    break;
            }
        }

        if (code is not null)
        {
            string c = code.StartsWith("DDN-", StringComparison.Ordinal) ? code[4..] : code;
            var parts = c.Split('-');
            // Exactly the five parts: extra parts are not dropped.
            if (parts.Length != 5 || parts.Any(x => x.Length == 0))
            {
                Error(io, "Bad DDN code.");
                return ExitBadCode;
            }
            (mic, senderIdent, receiverIdent, year, seq) = (parts[0], parts[1], parts[2], parts[3], parts[4]);
        }
        string?[] codeParts = [mic, senderIdent, receiverIdent, year, seq];
        if (codeParts.Any(CreationSupport.Unset))
        {
            Error(io, $"Missing required DDN code components: DDN-{string.Join("-", codeParts.Select(x => CreationSupport.Unset(x) ? "???" : x))}");
            return ExitBadCode;
        }
        foreach (var message in CodeRules.CheckDdnCode(mic!, senderIdent!, receiverIdent!, year!, seq!, issueValue)) Warning(io, message);
        if (CreationSupport.Unset(security)) security = "01";

        XmlDocument doc;
        if (templates is not null)
        {
            var custom = Templates.LoadFrom(Fs, templates!, "ddn");
            if (custom is null)
            {
                Error(io, $"No schema ddn in template directory \"{templates}\".");
                return ExitNoTemplate;
            }
            doc = custom;
        }
        else doc = Templates.Load("ddn");

        if (TemplateEdit.First(doc, "//ddnIdent/ddnCode") is { } dc)
        {
            dc.SetAttribute("modelIdentCode", mic);
            dc.SetAttribute("senderIdent", senderIdent);
            dc.SetAttribute("receiverIdent", receiverIdent);
            dc.SetAttribute("yearOfDataIssue", year);
            dc.SetAttribute("seqNumber", seq);
        }
        (string, string, string) d;
        if (date is null) d = IssueDates.Today(RunOptions);
        else if (!IssueDates.TrySplit(date, exact: false, allowEmpty: false, out d)) return ExitBadDate;
        if (TemplateEdit.First(doc, "//ddnAddressItems/issueDate") is { } issueDate) IssueDates.Apply(issueDate, d);

        void Text(string xpath, string? value)
        {
            if (TemplateEdit.First(doc, xpath) is { } el) TemplateEdit.SetText(el, value ?? "");
        }
        Text("//dispatchTo/dispatchAddress/enterprise/enterpriseName", receiver);
        Text("//dispatchTo/dispatchAddress/address/city", recvCity);
        Text("//dispatchTo/dispatchAddress/address/country", recvCountry);
        Text("//dispatchFrom/dispatchAddress/enterprise/enterpriseName", sender);
        Text("//dispatchFrom/dispatchAddress/address/city", sendCity);
        Text("//dispatchFrom/dispatchAddress/address/country", sendCountry);
        TemplateEdit.First(doc, "//ddnStatus/security")?.SetAttribute("securityClassification", security);
        Text("//ddnStatus/authorization", auth);
        if (!CreationSupport.Unset(brex))
        {
            var parsed = DmCodeParsers.ParseNewddn(brex!);
            if (parsed is null)
            {
                Error(io, "Bad BREX data module code.");
                return ExitBadBrex;
            }
            if (TemplateEdit.First(doc, "//brexDmRef/dmRef/dmRefIdent/dmCode") is { } el) parsed.ApplyTo(el);
        }
        TemplateEdit.SetRemarks(doc, remarks);

        if (TemplateEdit.First(doc, "//ddnContent/deliveryList") is { } list)
        {
            if (files.Count == 0) TemplateEdit.Remove(list);
            foreach (var file in files)
            {
                var item = doc.CreateElement("deliveryListItem");
                TemplateEdit.AppendTextChild(item, "dispatchFileName", Path.GetFileName(file));
                list.AppendChild(item);
            }
        }

        if (issueValue != S1000dIssue.Issue70)
        {
            if (CreationSupport.Unset(brex)) DownIssue.SetDefaultBrex(doc, issueValue.DefaultBrex());
            doc = DownIssue.Transform(doc, issueValue);
        }
        else
        {
            if (CreationSupport.Unset(brex)) DownIssue.RefreshDefaultBrex(doc, issueValue.DefaultBrex());
        }

        string path = NewOutput.Resolve(Fs, $"DDN-{mic}-{senderIdent}-{receiverIdent}-{year}-{seq}.XML", outPath);
        return CreationSupport.Write(this, io, doc, path, overwrite, quiet, verbose) switch
        {
            CreationSupport.WriteOutcome.Exists => ExitExists,
            CreationSupport.WriteOutcome.Failed => ExitWrite,
            _ => 0,
        };
    }
}
