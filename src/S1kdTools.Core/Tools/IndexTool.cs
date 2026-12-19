// SPDX-License-Identifier: MIT

using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-index</c>: flag index keywords in data modules.</summary>
public sealed class IndexTool : Tool
{
    public override string Name => "index";
    public override string Description => "Flag index keywords in a data module.";
    public override string VersionLine => "s1kd-index (s1kd-tools) 1.10.0";

    private const int ExitNoFlags = 1;
    private const int ExitMissingArgument = 2;

    private const string Usage = """
        Usage:
          s1kd-index -h?
          s1kd-index [-I <index>] [-filqv] [<module>...]
          s1kd-index -D [-filqv] [<module>...]

        Options:
          -D, --delete              Delete current index flags.
          -f, --overwrite           Overwrite input module(s).
          -h, -?, --help            Show help/usage message.
          -I, --indexflags <index>  Specify a custom .indexflags file
          -i, --ignore-case         Ignore case when flagging terms.
          -l, --list                Input is a list of file names.
          -q, --quiet               Quiet mode.
          -v, --verbose             Verbose output.
          --version                 Show version information.

        """;

    private static readonly string[] Levels = ["indexLevelOne", "indexLevelTwo", "indexLevelThree", "indexLevelFour"];

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool delete = false, overwrite = false, ignoreCase = false, list = false;
        int verbosity = 1;
        XmlDocument? flags = null;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-D": case "--delete": delete = true; break;
                case "-f": case "--overwrite": overwrite = true; break;
                case "-i": case "--ignore-case": ignoreCase = true; break;
                case "-l": case "--list": list = true; break;
                case "-q": case "--quiet": verbosity--; break;
                case "-v": case "--verbose": verbosity++; break;
                case "-I":
                case "--indexflags":
                    if (i + 1 >= args.Count)
                    {
                        Error(io, "-I requires an argument");
                        return ExitMissingArgument;
                    }
                    string file = args[++i];
                    if (flags is null)
                    {
                        flags = ReadFlags(file);
                        if (flags is null)
                        {
                            if (verbosity >= 1) Error(io, $"Could not read index flags from {file}");
                            return ExitNoFlags;
                        }
                    }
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
                    // Unknown options are ignored.
                    if (arg.Length > 1 && arg[0] == '-') break;
                    operands.Add(arg);
                    break;
            }
        }

        if (flags is null && !delete)
        {
            Csdb.FindConfig(Fs, Csdb.IndexFlagsFileName, out var path);
            flags = ReadFlags(path);
            if (flags is null)
            {
                if (verbosity >= 1) Error(io, $"Could not read index flags from {path}");
                return ExitNoFlags;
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

        foreach (var path in paths)
        {
            if (verbosity >= 2)
                Info(io, delete ? $"Deleting index flags from {path}..." : $"Adding index flags to {path}...");

            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (verbosity >= 1) Error(io, $"Could not read file: {path}");
                continue;
            }

            if (delete) DeleteFlags(doc);
            else AddFlags(doc, flags!, ignoreCase);

            if (overwrite && path != "-")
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

    private XmlDocument? ReadFlags(string path)
    {
        try
        {
            return XmlUtils.ReadDoc(Fs, path);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    /// <summary>The term of a flag definition: its deepest present level attribute.</summary>
    private static string? TermOf(XmlElement flag)
    {
        for (int i = Levels.Length - 1; i >= 0; i--)
            if (flag.HasAttribute(Levels[i])) return flag.GetAttribute(Levels[i]);
        return null;
    }

    public static void AddFlags(XmlDocument doc, XmlDocument flags, bool ignoreCase)
    {
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        foreach (XmlElement flag in flags.SelectNodes("//indexFlag")!)
        {
            string? term = TermOf(flag);
            if (string.IsNullOrEmpty(term)) continue;

            var texts = doc.SelectNodes("//para/text()")!.Cast<XmlNode>().OfType<XmlCharacterData>().ToList();
            foreach (var text in texts) FlagText(text, term, flag, comparison);
        }

        var root = doc.DocumentElement;
        var first = root?.ChildNodes.Cast<XmlNode>().OfType<XmlElement>().FirstOrDefault();
        if (first?.Name == "idstatus") ConvertTo30(doc);
    }

    private static void FlagText(XmlCharacterData node, string term, XmlElement flag, StringComparison comparison)
    {
        var doc = node.OwnerDocument!;
        string text = node.Value ?? "";
        int i = 0;

        while (i + term.Length <= text.Length)
        {
            bool before = i == 0 || text[i - 1] == ' ';
            if (before && string.Compare(text, i, term, 0, term.Length, comparison) == 0)
            {
                int end = i + term.Length;
                bool after = end >= text.Length - 1 || text[end] is ' ' or '.' or ',';
                if (after)
                {
                    node.Value = text[..end];
                    var copy = doc.ImportNode(flag, true);
                    node.ParentNode!.InsertAfter(copy, node);
                    var rest = doc.CreateTextNode(text[end..]);
                    copy.ParentNode!.InsertAfter(rest, copy);
                    node = rest;
                    text = rest.Value ?? "";
                    i = 0;
                    continue;
                }
            }
            i++;
        }
    }

    private static void ConvertTo30(XmlDocument doc)
    {
        foreach (XmlElement flag in doc.SelectNodes("//indexFlag")!.Cast<XmlElement>().ToList())
        {
            var converted = doc.CreateElement("indxflag");
            for (int i = 0; i < Levels.Length; i++)
                if (flag.HasAttribute(Levels[i])) converted.SetAttribute("ref" + (i + 1), flag.GetAttribute(Levels[i]));
            foreach (XmlAttribute a in flag.Attributes)
                if (Array.IndexOf(Levels, a.Name) < 0) converted.SetAttributeNode((XmlAttribute)a.CloneNode(true));
            while (flag.FirstChild is { } child) converted.AppendChild(child);
            flag.ParentNode!.ReplaceChild(converted, flag);
        }
    }

    public static void DeleteFlags(XmlDocument doc)
    {
        foreach (XmlElement flag in doc.SelectNodes("//indexFlag")!.Cast<XmlElement>().ToList())
            flag.ParentNode!.RemoveChild(flag);
    }
}
