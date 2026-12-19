// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-syncrefs</c>: rebuild a data module's references table from the references it uses.</summary>
public sealed class SyncrefsTool : Tool
{
    public override string Name => "syncrefs";
    public override string Description => "Synchronize references in a data module.";
    public override string VersionLine => "s1kd-syncrefs (s1kd-tools) 1.9.0";

    private const int ExitInvalid = 1;
    private const int ExitBadOption = 2;

    private const string Usage = """
        Usage: s1kd-syncrefs [-dflqvh?] [-o <out>] [<dms>]

        Options:
          -d, --delete     Delete the references table.
          -f, --overwrite  Overwrite the data modules automatically.
          -h, -?, --help   Show help/usage message.
          -l, --list       Treat input as list of CSDB objects.
          -o, --out <out>  Output to <out> instead of stdout.
          -q, --quiet      Quiet mode.
          -v, --verbose    Verbose output.
              --version    Show version information.
          <dms>            Any number of data modules. Otherwise, read from stdin.

        """;

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool delete = false, overwrite = false, list = false;
        int verbosity = 1;
        string? output = null;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-d": case "--delete": delete = true; break;
                case "-f": case "--overwrite": overwrite = true; break;
                case "-l": case "--list": list = true; break;
                case "-q": case "--quiet": verbosity--; break;
                case "-v": case "--verbose": verbosity++; break;
                case "-o":
                case "--out":
                    if (i + 1 >= args.Count)
                    {
                        Error(io, "-o requires an argument");
                        return ExitBadOption;
                    }
                    output = args[++i];
                    break;
                case "-h":
                case "-?":
                case "--help":
                    io.Out.Write(Usage);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitBadOption;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        var paths = new List<string>();
        if (list)
        {
            foreach (var listFile in operands.Count == 0 ? ["-"] : operands)
            {
                var listed = CliCommon.ReadListFile(listFile, io);
                if (listed is null)
                {
                    if (verbosity >= 1) Error(io, $"Could not read list: {listFile}");
                    continue;
                }
                paths.AddRange(listed);
            }
        }
        else if (operands.Count == 0)
        {
            paths.Add("-");
        }
        else
        {
            paths.AddRange(operands);
        }

        int status = 0;
        foreach (var path in paths)
        {
            if (verbosity >= 2)
                Info(io, delete ? $"Deleting refs table in {path}..." : $"Synchronizing references in {path}...");

            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                continue;
            }

            if (!Sync(doc, delete))
            {
                if (verbosity >= 1) Error(io, "Invalid data module.");
                status = ExitInvalid;
                continue;
            }

            if (overwrite && path != "-") XmlUtils.SaveDoc(doc, Fs, path);
            else if (output is not null) XmlUtils.SaveDoc(doc, Fs, output);
            else
            {
                CliCommon.WriteXml(io.Out, doc);
                io.Out.Write('\n');
            }
        }

        return status;
    }

    private static XmlElement? Child(XmlNode parent, string name)
    {
        for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement e && e.Name == name) return e;
        return null;
    }

    /// <summary>Rebuilds (or, with <paramref name="delete"/>, removes) the references table; false for an invalid DM.</summary>
    private static bool Sync(XmlDocument doc, bool delete)
    {
        var root = doc.DocumentElement;
        var content = root is null ? null : Child(root, "content");
        if (content is null) return delete;

        bool issue30 = false;
        if (Child(content, "refs") is { } old)
        {
            issue30 = old.ChildNodes.Cast<XmlNode>().Any(n => n is XmlElement e && e.Name is "norefs" or "refdms" or "reftp" or "rdandrt");
            content.RemoveChild(old);
        }

        if (delete) return true;

        XmlElement? search = null;
        for (var c = content.LastChild; c is not null; c = c.PreviousSibling)
            if (c is XmlElement e) { search = e; break; }
        if (search is null) return false;

        var refs = new List<(string Key, XmlElement Ref)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        Collect(search, refs, seen);
        if (refs.Count == 0) return true;

        var sorted = refs.OrderBy(r => r.Key, StringComparer.Ordinal).ToList();

        var table = doc.CreateElement("refs");
        content.PrependChild(table);

        if (!issue30)
        {
            foreach (var (_, r) in sorted) table.AppendChild(Copy(doc, r));
            return true;
        }

        var refdms = doc.CreateElement("refdms");
        var reftp = doc.CreateElement("reftp");
        var rdandrt = doc.CreateElement("rdandrt");
        table.AppendChild(refdms);
        table.AppendChild(reftp);
        table.AppendChild(rdandrt);

        foreach (var (_, r) in sorted)
        {
            if (r.Name == "refdm")
            {
                refdms.AppendChild(Copy(doc, r));
                rdandrt.AppendChild(Copy(doc, r));
            }
            else if (r.Name == "reftp")
            {
                // The original copies a reftp into the grouped table twice.
                reftp.AppendChild(Copy(doc, r));
                reftp.AppendChild(Copy(doc, r));
            }
        }

        if (!refdms.HasChildNodes)
        {
            table.RemoveChild(refdms);
            table.RemoveChild(rdandrt);
        }
        else if (!reftp.HasChildNodes)
        {
            table.RemoveChild(reftp);
            table.RemoveChild(rdandrt);
        }
        else
        {
            table.RemoveChild(rdandrt);
        }
        return true;
    }

    private static XmlElement Copy(XmlDocument doc, XmlElement r)
    {
        var copy = (XmlElement)r.CloneNode(true);
        copy.RemoveAttribute("id");
        return copy;
    }

    private static void Collect(XmlElement parent, List<(string, XmlElement)> refs, HashSet<string> seen)
    {
        for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
        {
            if (c is not XmlElement e) continue;
            string? key = e.Name switch
            {
                "dmRef" or "refdm" => DmKey(e),
                "pmRef" or "reftp" => PmKey(e),
                "externalPubRef" => EprKey(e),
                _ => null,
            };
            if (key is null)
            {
                Collect(e, refs, seen);
                continue;
            }
            if (seen.Add(key)) refs.Add((key, e));
        }
    }

    private static string ChildText(XmlElement e, string name) => Child(e, name)?.InnerText ?? "";

    private static string DmKey(XmlElement r)
    {
        var sb = new StringBuilder("0");
        if (r.SelectSingleNode(".//dmCode") is XmlElement c)
        {
            sb.Append(c.GetAttribute("modelIdentCode")).Append('-')
              .Append(c.GetAttribute("systemDiffCode")).Append('-')
              .Append(c.GetAttribute("systemCode")).Append('-')
              .Append(c.GetAttribute("subSystemCode")).Append(c.GetAttribute("subSubSystemCode")).Append('-')
              .Append(c.GetAttribute("assyCode")).Append('-')
              .Append(c.GetAttribute("disassyCode")).Append(c.GetAttribute("disassyCodeVariant")).Append('-')
              .Append(c.GetAttribute("infoCode")).Append(c.GetAttribute("infoCodeVariant")).Append('-')
              .Append(c.GetAttribute("itemLocationCode"));
            string learn = c.GetAttribute("learnCode"), ev = c.GetAttribute("learnEventCode");
            if (learn.Length > 0 && ev.Length > 0) sb.Append('-').Append(learn).Append(ev);
        }
        else if (r.SelectSingleNode(".//avee") is XmlElement a)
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
        else
        {
            sb.Append("-------");
        }
        return sb.ToString();
    }

    private static string PmKey(XmlElement r)
    {
        var c = r.SelectSingleNode(".//pmCode|.//pmc") as XmlElement;
        return "1" + Attr(c, "modelIdentCode") + "-" + Attr(c, "pmIssuer") + "-" + Attr(c, "pmNumber") + "-" + Attr(c, "pmVolume");
    }

    private static string Attr(XmlElement? e, string name) => e?.GetAttribute(name) ?? "";

    private static string EprKey(XmlElement r)
    {
        if (r.SelectSingleNode(".//externalPubCode") is { } code) return "2" + code.InnerText;
        if (r.SelectSingleNode(".//externalPubTitle") is { } title) return "2" + title.InnerText;
        return "2";
    }
}
