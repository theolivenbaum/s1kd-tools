// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-mvref</c>: change references to one object into references to another.</summary>
public sealed class MvrefTool : Tool
{
    public override string Name => "mvref";
    public override string Description => "Change one reference into another in S1000D CSDB objects.";
    public override string VersionLine => "s1kd-mvref (s1kd-tools) 2.6.0";

    private const int ExitError = 2;

    private const string Usage = """
        Usage: s1kd-mvref [-d <dir>] [-s <source>] [-t <target>] [-cflqvh?] [<object>...]

        Options:
          -c, --content          Only move references in content section of targets.
          -d, --dir <dir>        Update data modules in directory <dir>.
          -f, --overwrite        Overwrite input objects.
          -h, -?, --help         Show help/usage message.
          -l, --list             Input is a list of data module filenames.
          -q, --quiet            Quiet mode.
          -s, --source <source>  Source object.
          -t, --target <target>  Change refs to <source> into refs to <target>.
          -v, --verbose          Verbose output.
              --version          Show version information.
          <object>...            Objects to change refs in.

        """;

    private static readonly string[] S1000DPrefixes =
        ["DMC-", "DME-", "PMC-", "PME-", "COM-", "IMF-", "DDN-", "DML-", "UPF-", "UPE-", "SMC-", "SME-"];

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool content = false, overwrite = false, list = false;
        int verbosity = 1;
        string? dir = null, source = null, target = null;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-c": case "--content": content = true; break;
                case "-f": case "--overwrite": overwrite = true; break;
                case "-l": case "--list": list = true; break;
                case "-q": case "--quiet": verbosity--; break;
                case "-v": case "--verbose": verbosity++; break;
                case "-h":
                case "-?":
                case "--help":
                    io.Out.Write(Usage);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                case "-d": case "--dir":
                case "-s": case "--source":
                case "-t": case "--target":
                {
                    string letter = arg.Length == 2 ? arg : "-" + arg[2];
                    if (i + 1 >= args.Count)
                    {
                        Error(io, $"{letter} requires an argument");
                        return ExitError;
                    }
                    string value = args[++i];
                    switch (letter)
                    {
                        case "-d": dir ??= value; break;
                        case "-s": source ??= value; break;
                        default: target ??= value; break;
                    }
                    break;
                }
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitError;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        if (target is not null && source is null)
        {
            if (verbosity >= 1) Error(io, "Source object must be specified with -s to be moved with -m.");
            return ExitError;
        }

        var registered = new List<XmlElement>();

        void Register(string path)
        {
            var doc = Load(path, io);
            if (doc is null) return;
            if (verbosity >= 2) io.Err.WriteLine($"Registering {path}...");
            if (doc.SelectSingleNode("(//dmAddress|//dmaddres|//pmAddress|//pmaddres)[1]") is XmlElement address)
                registered.Add(address);
        }

        List<string> dirFiles = [];
        if (dir is not null)
        {
            if (!Fs.DirectoryExists(dir))
            {
                if (verbosity >= 1) Error(io, $"Directory {dir} does not exist.");
                return ExitError;
            }
            foreach (var entry in Fs.EnumerateFiles(dir))
            {
                string name = Path.GetFileName(entry);
                if (S1000DPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)) &&
                    name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase))
                    dirFiles.Add(dir + "/" + name);
            }
            foreach (var f in dirFiles) Register(f);
        }

        var objects = new List<string>();
        if (source is not null)
        {
            Register(source);
            if (!list) objects.AddRange(operands);
        }
        else
        {
            if (list)
            {
                foreach (var listFile in operands.Count == 0 ? ["-"] : operands)
                {
                    var paths = CliCommon.ReadListFile(listFile, io);
                    if (paths is null)
                    {
                        if (verbosity >= 1) Error(io, $"Could not read list: {listFile}");
                        continue;
                    }
                    objects.AddRange(paths);
                }
            }
            else
            {
                objects.AddRange(operands);
            }
            foreach (var p in objects) Register(p);
        }

        if (dir is not null) objects = dirFiles;

        XmlElement? recode = null;
        if (target is not null)
            recode = Load(target, io)?.SelectSingleNode("(//dmAddress|//dmaddres|//pmAddress|//pmaddres)[1]") as XmlElement;

        foreach (var path in objects)
        {
            var doc = Load(path, io);
            if (doc is null) continue;
            if (verbosity >= 2) io.Err.WriteLine($"Checking refs in {path}...");

            string xpath = content
                ? "//content//dmRef|//content//refdm[*]|//content//pmRef|//content/refpm"
                : "//dmRef|//pmRef|//refdm[*]|//refpm";
            foreach (XmlElement reference in doc.SelectNodes(xpath)!.Cast<XmlElement>().ToList())
                Update(reference, registered, recode, verbosity, io);

            if (overwrite)
            {
                XmlUtils.SaveDoc(doc, Fs, path);
            }
            else
            {
                CliCommon.WriteXml(io.Out, doc);
                io.Out.Write('\n');
            }
        }

        return 0;
    }

    private XmlDocument? Load(string path, ToolIO io)
    {
        if (path == "-") return null;
        try
        {
            return XmlUtils.ReadDoc(Fs, path);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private static bool IsDm(XmlElement e) => e.Name is "dmRef" or "refdm" or "dmAddress" or "dmaddres";

    private static XmlElement? First(XmlNode context, string xpath) => context.SelectSingleNode(xpath) as XmlElement;

    private static XmlElement? Child(XmlNode parent, params string[] names)
    {
        for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement e && Array.IndexOf(names, e.Name) >= 0) return e;
        return null;
    }

    /// <summary>The ident of a reference or address: the 4.x ident child, or the 3.0 element itself.</summary>
    private static XmlElement IdentOf(XmlElement e) =>
        Child(e, "dmRefIdent", "dmIdent", "pmRefIdent", "pmIdent") ?? e;

    private static string ChildText(XmlElement? e, string name) => e is null ? "" : Child(e, name)?.InnerText ?? "";

    private static string Code(XmlElement ident, bool dm, bool withIssue, bool withLanguage)
    {
        var sb = new StringBuilder();

        if (First(ident, ".//identExtension") is { } ext)
            sb.Append(ext.GetAttribute("extensionProducer")).Append('-').Append(ext.GetAttribute("extensionCode")).Append('-');
        else if (First(ident, ".//dmcextension") is { } ext3)
            sb.Append(ChildText(ext3, "dmeproducer")).Append('-').Append(ChildText(ext3, "dmecode")).Append('-');

        if (dm)
        {
            if (First(ident, ".//dmCode") is { } c)
            {
                sb.Append(c.GetAttribute("modelIdentCode")).Append('-')
                  .Append(c.GetAttribute("systemDiffCode")).Append('-')
                  .Append(c.GetAttribute("systemCode")).Append('-')
                  .Append(c.GetAttribute("subSystemCode")).Append(c.GetAttribute("subSubSystemCode")).Append('-')
                  .Append(c.GetAttribute("assyCode")).Append('-')
                  .Append(c.GetAttribute("disassyCode")).Append(c.GetAttribute("disassyCodeVariant")).Append('-')
                  .Append(c.GetAttribute("infoCode")).Append(c.GetAttribute("infoCodeVariant")).Append('-')
                  .Append(c.GetAttribute("itemLocationCode"));
                if (c.HasAttribute("learnCode") && c.HasAttribute("learnEventCode"))
                    sb.Append('-').Append(c.GetAttribute("learnCode")).Append(c.GetAttribute("learnEventCode"));
            }
            else if (First(ident, ".//avee") is { } a)
            {
                sb.Append(ChildText(a, "modelic")).Append('-')
                  .Append(ChildText(a, "sdc")).Append('-')
                  .Append(ChildText(a, "chapnum")).Append('-')
                  .Append(ChildText(a, "section")).Append(ChildText(a, "subsect")).Append('-')
                  .Append(ChildText(a, "subject")).Append('-')
                  .Append(ChildText(a, "discode")).Append(ChildText(a, "discodev")).Append('-')
                  .Append(ChildText(a, "incode")).Append(ChildText(a, "incodev")).Append('-')
                  .Append(ChildText(a, "itemloc"));
            }
        }
        else
        {
            if (First(ident, ".//pmCode") is { } c)
            {
                sb.Append(c.GetAttribute("modelIdentCode")).Append('-')
                  .Append(c.GetAttribute("pmIssuer")).Append('-')
                  .Append(c.GetAttribute("pmNumber")).Append('-')
                  .Append(c.GetAttribute("pmVolume"));
            }
            else if (First(ident, ".//pmc") is { } p)
            {
                sb.Append(ChildText(p, "modelic")).Append('-')
                  .Append(ChildText(p, "pmissuer")).Append('-')
                  .Append(ChildText(p, "pmnumber")).Append('-')
                  .Append(ChildText(p, "pmvolume"));
            }
        }

        if (withIssue && First(ident, ".//issueInfo|.//issno") is { } issue)
        {
            string number = issue.HasAttribute("issueNumber") ? issue.GetAttribute("issueNumber") : issue.GetAttribute("issno");
            string inWork = issue.HasAttribute("inWork") ? issue.GetAttribute("inWork") :
                issue.HasAttribute("inwork") ? issue.GetAttribute("inwork") : "00";
            sb.Append('_').Append(number).Append('-').Append(inWork);
        }

        if (withLanguage && First(ident, ".//language") is { } lang)
        {
            string language = lang.HasAttribute("languageIsoCode") ? lang.GetAttribute("languageIsoCode") : lang.GetAttribute("language");
            string country = lang.HasAttribute("countryIsoCode") ? lang.GetAttribute("countryIsoCode") : lang.GetAttribute("country");
            sb.Append('_').Append(language).Append('-').Append(country);
        }

        return sb.ToString();
    }

    private static void Update(XmlElement reference, List<XmlElement> registered, XmlElement? recode, int verbosity, ToolIO io)
    {
        bool dm = IsDm(reference);
        var ident = IdentOf(reference);

        bool withIssue, withLanguage;
        if (dm)
        {
            withIssue = First(reference, ".//issueInfo|.//issno") is not null;
            withLanguage = First(reference, ".//language") is not null;
        }
        else
        {
            withIssue = Child(ident, "issueInfo", "issno") is not null;
            withLanguage = Child(ident, "language") is not null;
        }

        string refCode = Code(ident, dm, withIssue, withLanguage);

        XmlElement? match = null;
        string matchCode = "";
        foreach (var address in registered)
        {
            if (IsDm(address) != dm) continue;
            string code = Code(IdentOf(address), dm, withIssue, withLanguage);
            if (code == refCode)
            {
                match = address;
                matchCode = code;
                break;
            }
        }
        if (match is null) return;

        // A target of the other kind (a DM target for a PM reference) counts as no target.
        if (recode is not null && IsDm(recode) != dm) recode = null;

        if (verbosity >= 2)
        {
            io.Err.WriteLine($"    Updating reference to {(dm ? "data module" : "pub module")} {matchCode}...");
            if (recode is not null)
                io.Err.WriteLine($"      Recoding to {Code(IdentOf(recode), IsDm(recode), withIssue, withLanguage)}...");
        }

        var items = Child(reference, dm ? "dmRefAddressItems" : "pmRefAddressItems") ?? reference;

        if (dm)
        {
            Replace(First(ident, ".//dmCode|.//avee"), recode, ".//dmCode|.//avee");
            Replace(Child(ident, "issueInfo", "issno"), recode, ".//issueInfo|.//issno");
            Replace(Child(ident, "language"), recode, ".//language");
            Replace(Child(items, "issueDate", "issdate"), recode, ".//issueDate|.//issdate");
            Replace(Child(items, "dmTitle", "dmtitle"), recode, ".//dmTitle|.//dmtitle");
        }
        else
        {
            Replace(First(ident, ".//pmCode|.//pmc"), recode, ".//pmCode|.//pmc");
            Replace(Child(ident, "issueInfo", "issno"), recode, ".//issueInfo|.//issno");
            Replace(Child(ident, "language"), recode, ".//language");
            Replace(Child(items, "issueDate", "issdate"), recode, ".//issueDate|.//issdate");
            Replace(Child(items, "pmTitle", "pmtitle"), recode, ".//pmTitle|.//pmtitle");
        }
    }

    /// <summary>Replaces a part of a reference by the target's (renamed to the part's name), or removes it.</summary>
    private static void Replace(XmlElement? part, XmlElement? recode, string xpath)
    {
        if (part is null) return;
        var parent = part.ParentNode!;
        var source = recode is null ? null : First(recode, xpath);
        if (source is null)
        {
            parent.RemoveChild(part);
            return;
        }

        var doc = part.OwnerDocument;
        XmlElement copy;
        if (source.Name == part.Name)
        {
            copy = (XmlElement)doc.ImportNode(source, true);
        }
        else
        {
            copy = doc.CreateElement(part.Name);
            foreach (XmlAttribute a in source.Attributes) copy.SetAttributeNode((XmlAttribute)doc.ImportNode(a, true));
            foreach (XmlNode c in source.ChildNodes) copy.AppendChild(doc.ImportNode(c, true));
        }
        parent.ReplaceChild(copy, part);
    }
}
