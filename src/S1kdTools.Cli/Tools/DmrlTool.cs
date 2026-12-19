// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary>s1kd-dmrl: create CSDB objects from a DML (specs/tools/dmrl.md).</summary>
public sealed class DmrlTool : Tool
{
    public override string Name => "dmrl";
    public override string Description => "Create CSDB objects from a DMRL.";
    public override string VersionLine => "dmrl (1.12.0)";

    private const int ExitBadArg = 2;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('$', "--issue").Arg('@', "--out").Arg('%', "--templates").Arg('D', "--dmtypes").Arg('d', "--defaults")
        .Flag('F', "--fail").Flag('f', "--overwrite").Flag('h', "--help").Flag('?').Flag('m', "--use-remarks")
        .Flag('N', "--omit-issue").Flag('q', "--quiet").Flag('s', "--commands").Flag('v', "--verbose")
        .Long("--version", false, "--version");

    private sealed class Settings
    {
        public string? Issue, Out, Templates, DmTypes, Defaults;
        public bool Fail, Overwrite, Remarks, OmitIssue, Quiet, Commands, Verbose;
    }

    public override int Run(IReadOnlyList<string> args, ToolIO io)
    {
        var s = new Settings();
        var files = new List<string>();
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
                    files.Add(a.Name);
                    continue;
            }
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Dmrl); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-$": s.Issue = a.Value; break;
                case "-@": s.Out = a.Value; break;
                case "-%": s.Templates = a.Value; break;
                case "-D": s.DmTypes = a.Value; break;
                case "-d": s.Defaults = a.Value; break;
                case "-F": s.Fail = true; break;
                case "-f": s.Overwrite = true; break;
                case "-m": s.Remarks = true; break;
                case "-N": s.OmitIssue = true; break;
                case "-q": s.Quiet = true; break;
                case "-s": s.Commands = true; break;
                case "-v": s.Verbose = true; break;
            }
        }

        int sum = 0;
        foreach (var file in files)
        {
            XmlDocument dml;
            try
            {
                dml = CliCommon.LoadXml(file, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Error(io, $"Could not read {file}: {e.Message}");
                continue;
            }
            foreach (var entry in dml.SelectNodes("//*[local-name()='dmlEntry' or local-name()='dmentry']")!.OfType<XmlElement>())
            {
                if (Command(entry, s) is not { } cmd) continue;
                if (s.Commands)
                {
                    io.Out.WriteLine(Format(cmd.Tool, cmd.Args));
                    continue;
                }
                var tool = ToolRegistry.Find(cmd.Tool);
                sum += tool?.Run(cmd.Args, io) ?? 127;
                if (s.Fail && sum != 0) return sum;
            }
        }
        return sum;
    }

    /// <summary>The <c>s1kd-new*</c> command for an entry (dmrl.md §4.1–4.2), or null for an unknown entry.</summary>
    private static (string Tool, List<string> Args)? Command(XmlElement entry, Settings s)
    {
        bool Has(string name) => entry.ChildNodes.OfType<XmlElement>().Any(c => c.Name == name);
        string? tool = Has("dmRef") || Has("addresdm") ? "newdm"
            : Has("pmRef") ? "newpm"
            : Has("commentRef") ? "newcom"
            : Has("dmlRef") ? "newdml"
            : Has("infoEntityRef") ? "newimf"
            : null;
        if (tool is null) return null;

        var args = new List<string>();
        if (s.OmitIssue && tool is "newdm" or "newpm" or "newdml") args.Add("-N");
        if (s.DmTypes is not null && tool == "newdm") args.AddRange(["-D", s.DmTypes]);
        if (s.Issue is not null) args.AddRange(["-$", s.Issue]);
        if (s.Overwrite) args.Add("-f");
        if (s.Quiet) args.Add("-q");
        if (s.Verbose) args.Add("-v");
        if (s.Templates is not null) args.AddRange(["-%", s.Templates]);
        if (s.Out is not null) args.AddRange(["-@", s.Out]);
        if (s.Defaults is not null) args.AddRange(["-d", s.Defaults]);
        foreach (var child in entry.ChildNodes.OfType<XmlElement>()) Walk(child, args, s);
        return (tool, args);
    }

    private static string Attr(XmlElement e, string name) => e.GetAttribute(name);

    private static XmlElement? Child(XmlElement e, params string[] names) =>
        e.ChildNodes.OfType<XmlElement>().FirstOrDefault(c => names.Contains(c.Name));

    private static void Walk(XmlElement el, List<string> args, Settings s)
    {
        switch (el.Name)
        {
            case "dmCode":
            {
                string code = $"{Attr(el, "modelIdentCode")}-{Attr(el, "systemDiffCode")}-{Attr(el, "systemCode")}-{Attr(el, "subSystemCode")}{Attr(el, "subSubSystemCode")}-{Attr(el, "assyCode")}-{Attr(el, "disassyCode")}{Attr(el, "disassyCodeVariant")}-{Attr(el, "infoCode")}{Attr(el, "infoCodeVariant")}-{Attr(el, "itemLocationCode")}";
                if (el.HasAttribute("learnCode")) code += $"-{Attr(el, "learnCode")}{Attr(el, "learnEventCode")}";
                args.AddRange(["-#", code]);
                return;
            }
            case "dmc":
            {
                var avee = Child(el, "avee") ?? el;
                string C(string attr, string child) =>
                    avee.HasAttribute(attr) ? avee.GetAttribute(attr) : Child(avee, child)?.InnerText ?? "";
                string code = $"{C("modelIdentCode", "modelic")}-{C("systemDiffCode", "sdc")}-{C("systemCode", "chapnum")}-{C("subSystemCode", "section")}{C("subSubSystemCode", "subsect")}-{C("assyCode", "subject")}-{C("disassyCode", "discode")}{C("disassyCodeVariant", "discodev")}-{C("infoCode", "incode")}{C("infoCodeVariant", "incodev")}-{C("itemLocationCode", "itemloc")}";
                args.AddRange(["-#", code]);
                return;
            }
            case "pmCode":
                args.AddRange(["-#", $"{Attr(el, "modelIdentCode")}-{Attr(el, "pmIssuer")}-{Attr(el, "pmNumber")}-{Attr(el, "pmVolume")}"]);
                return;
            case "commentCode":
                args.AddRange(["-#", $"{Attr(el, "modelIdentCode")}-{Attr(el, "senderIdent")}-{Attr(el, "yearOfDataIssue")}-{Attr(el, "seqNumber")}-{Attr(el, "commentType").ToUpperInvariant()}"]);
                return;
            case "dmlCode":
                args.AddRange(["-#", $"{Attr(el, "modelIdentCode")}-{Attr(el, "senderIdent")}-{Attr(el, "dmlType").ToUpperInvariant()}-{Attr(el, "yearOfDataIssue")}-{Attr(el, "seqNumber")}"]);
                return;
            case "infoEntityRef":
                args.Add(Attr(el, "infoEntityRefIdent"));
                return;
            case "issueInfo":
                args.AddRange(["-n", Attr(el, "issueNumber"), "-w", Attr(el, "inWork")]);
                return;
            case "issno":
                args.AddRange(["-n", Attr(el, "issno")]);
                if (el.HasAttribute("inwork")) args.AddRange(["-w", Attr(el, "inwork")]);
                return;
            case "language":
                args.AddRange(["-L", el.HasAttribute("languageIsoCode") ? Attr(el, "languageIsoCode") : Attr(el, "language"),
                    "-C", el.HasAttribute("countryIsoCode") ? Attr(el, "countryIsoCode") : Attr(el, "country")]);
                return;
            case "issueDate" or "issdate":
                args.AddRange(["-I", $"{Attr(el, "year")}-{Attr(el, "month")}-{Attr(el, "day")}"]);
                return;
            case "dmTitle" or "dmtitle":
            {
                if (Child(el, "techName", "techname") is { } t) args.AddRange(["-t", t.InnerText]);
                if (Child(el, "infoName", "infoname") is { } i) args.AddRange(["-i", i.InnerText]);
                else args.Add("-!");
                if (Child(el, "infoNameVariant") is { } v) args.AddRange(["-V", v.InnerText]);
                return;
            }
            case "pmTitle":
                args.AddRange(["-t", el.InnerText]);
                return;
            case "shortPmTitle":
                args.AddRange(["-s", el.InnerText]);
                return;
            case "responsiblePartnerCompany":
                if (el.HasAttribute("enterpriseCode")) args.AddRange(["-R", Attr(el, "enterpriseCode")]);
                if (Child(el, "enterpriseName") is { } n) args.AddRange(["-r", n.InnerText]);
                return;
            case "rpc":
                if (el.InnerText.Length > 0) args.AddRange(["-R", el.InnerText]);
                if (el.HasAttribute("rpcname")) args.AddRange(["-r", Attr(el, "rpcname")]);
                return;
            case "security":
                args.AddRange(["-c", el.HasAttribute("securityClassification") ? Attr(el, "securityClassification") : Attr(el, "class")]);
                return;
            case "remarks":
                if (s.Remarks) args.AddRange(["-m", Child(el, "simplePara", "p")?.InnerText ?? ""]);
                return;
        }
        foreach (var child in el.ChildNodes.OfType<XmlElement>()) Walk(child, args, s);
    }

    /// <summary>A command line as <c>-s</c> prints it.</summary>
    private static string Format(string tool, List<string> args)
    {
        var sb = new StringBuilder("s1kd-").Append(tool);
        foreach (var a in args)
        {
            sb.Append(' ');
            if (a.Length == 0 || a.Any(c => char.IsWhiteSpace(c) || c == '"'))
                sb.Append('"').Append(a.Replace("\"", "\\\"")).Append('"');
            else sb.Append(a);
        }
        return sb.ToString();
    }
}
