// SPDX-License-Identifier: MIT

using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-flatten</c>: flatten a publication module for distribution.</summary>
public sealed class FlattenTool : Tool
{
    public override string Name => "flatten";
    public override string Description => "Flatten a publication module for distribution.";
    public override string VersionLine => "flatten (s1kd-tools) 4.0.0";

    private const int ExitBadPm = 1;
    private const int ExitBadArg = 2;

    private const string XiNs = "http://www.w3.org/2001/XInclude";

    private const string Usage = """
        Usage: s1kd-flatten [-d <dir>] [-I <path>] [-cDfilmNPpqRruvxh?] <pubmodule> [<dmodule>...]

        Options:
          -c, --containers      Flatten referenced container data modules.
          -D, --remove          Remove unresolved references.
          -d, --dir <dir>       Directory to start search in.
          -f, --overwrite       Overwrite publication module.
          -h, -?, --help        Show help/usage message.
          -I, --include <path>  Search <path> for referenced objects.
          -i, --ignore-issue    Always match the latest issue of an object found.
          -l, --list            Treat input as a list of objects.
          -m, --modify          Modiy references without flattening them.
          -N, --omit-issue      Assume issue/inwork numbers are omitted.
          -P, --only-pm-refs    Only flatten PM refs.
          -p, --simple          Output a simple, flat XML file.
          -q, --quiet           Quiet mode.
          -R, --recursively     Recursively flatten referenced PMs.
          -r, --recursive       Search directories recursively.
          -u, --unique          Remove duplicate references.
          -v, --verbose         Verbose output.
          -x, --use-xinclude    Use XInclude references.
              --version          Show version information.

        """;

    private bool _containers, _remove, _overwrite, _ignoreIssue, _list, _modify, _omitIssue, _onlyPmRefs, _simple;
    private bool _recursivePm, _recursiveSearch, _unique, _xinclude;
    private string _dir = ".";
    private readonly List<string> _includes = [];
    private int _verbosity = 1;
    private ToolIO _io = null!;

    public override int Run(IReadOnlyList<string> args, ToolIO io)
    {
        _io = io;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-h": case "-?": case "--help": io.Out.Write(Usage); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-c": case "--containers": _containers = true; break;
                case "-D": case "--remove": _remove = true; break;
                case "-d": case "--dir":
                case "-I": case "--include":
                    if (i + 1 >= args.Count)
                    {
                        Error(io, $"{arg} requires an argument");
                        return ExitBadArg;
                    }
                    if (arg is "-d" or "--dir") _dir = args[++i];
                    else _includes.Add(args[++i]);
                    break;
                case "-f": case "--overwrite": _overwrite = true; break;
                case "-i": case "--ignore-issue": _ignoreIssue = true; break;
                case "-l": case "--list": _list = true; _simple = true; break;
                case "-m": case "--modify": _modify = true; break;
                case "-N": case "--omit-issue": _omitIssue = true; break;
                case "-P": case "--only-pm-refs": _onlyPmRefs = true; break;
                case "-p": case "--simple": _simple = true; break;
                case "-q": case "--quiet": _verbosity--; break;
                case "-R": case "--recursively": _recursivePm = true; break;
                case "-r": case "--recursive": _recursiveSearch = true; break;
                case "-u": case "--unique": _unique = true; break;
                case "-v": case "--verbose": _verbosity++; break;
                case "-x": case "--use-xinclude": _xinclude = true; break;
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        Error(io, $"Unknown option: {arg}");
                        return ExitBadArg;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        return _simple ? RunSimple(operands) : RunPm(operands);
    }

    private void Inf(string text) { if (_verbosity >= 2) Info(_io, text); }
    private void Debug(string text) { if (_verbosity >= 3) Info(_io, text); }

    // ------------------------------------------------------------------ simple / list mode

    private int RunSimple(List<string> operands)
    {
        var files = new List<string>();
        if (_list)
        {
            foreach (var l in operands.Count == 0 ? ["-"] : operands)
            {
                var lines = ReadList(l);
                if (lines is null)
                {
                    if (_verbosity >= 1) Error(_io, $"Could not read list: {l}");
                    continue;
                }
                files.AddRange(lines);
            }
        }
        else
        {
            files.AddRange(operands.Count == 0 ? ["-"] : operands);
        }

        var doc = XmlUtils.NewDocument();
        var pub = doc.CreateElement("publication");
        doc.AppendChild(pub);

        foreach (var f in files)
        {
            if (_xinclude)
            {
                pub.AppendChild(XInclude(doc, f));
            }
            else
            {
                // Deliberate fix: an unreadable input crashes the oracle; here it is reported and skipped.
                XmlDocument d;
                try { d = CliCommon.LoadXml(f, _io); }
                catch (Exception e) when (CliCommon.IsReadError(e))
                {
                    if (_verbosity >= 1) Error(_io, $"Could not read {f}: {e.Message}");
                    continue;
                }
                if (d.DocumentElement is not null) pub.AppendChild(doc.ImportNode(d.DocumentElement, true));
            }
        }

        if (_unique) RemoveDuplicates(doc);
        CliCommon.WriteXml(_io.Out, doc);
        _io.Out.Write('\n');
        return 0;
    }

    private List<string>? ReadList(string path)
    {
        try
        {
            string text;
            if (path == "-")
            {
                using var r = _io.StdinText();
                text = r.ReadToEnd();
            }
            else
            {
                text = File.ReadAllText(path);
            }
            var result = new List<string>();
            foreach (var raw in text.Split('\n'))
            {
                string line = raw;
                int tab = line.IndexOf('\t');
                if (tab >= 0) line = line[..tab];
                line = line.TrimEnd('\r', '\n');
                if (line.Length > 0) result.Add(line);
            }
            return result;
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            return null;
        }
    }

    private static XmlElement XInclude(XmlDocument doc, string href)
    {
        var xi = doc.CreateElement("xi", "include", XiNs);
        xi.SetAttribute("href", href);
        return xi;
    }

    // ------------------------------------------------------------------ PM mode

    private int RunPm(List<string> operands)
    {
        string path = operands.Count > 0 ? operands[0] : "-";
        XmlDocument pm;
        try
        {
            pm = CliCommon.LoadXml(path, _io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (_verbosity >= 1) Error(_io, $"Bad publication module: {path}");
            return ExitBadPm;
        }

        var content = pm.DocumentElement is null ? null : Instance.FirstChild(pm.DocumentElement, "content");
        if (content is null)
        {
            if (_verbosity >= 1) Error(_io, $"Bad publication module: {path}");
            return ExitBadPm;
        }

        foreach (var entry in Instance.ChildElementsList(content))
            if (entry.Name is "pmEntry" or "pmentry") ProcessEntry(entry);

        if (_unique) RemoveDuplicates(pm);

        if (_overwrite && path != "-")
        {
            try
            {
                XmlUtils.SaveDoc(pm, path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (_verbosity >= 1) Error(_io, $"{path} does not have write permission.");
                return ExitBadArg;
            }
            return 0;
        }

        CliCommon.WriteXml(_io.Out, pm);
        _io.Out.Write('\n');
        return 0;
    }

    private void ProcessEntry(XmlElement entry)
    {
        XmlNode? cur = entry.FirstChild;
        while (cur is not null)
        {
            var next = cur.NextSibling;
            if (cur is XmlElement e)
            {
                switch (e.Name)
                {
                    case "dmRef": case "refdm": ProcessDmRef(e); break;
                    case "pmRef": case "refpm": ProcessPmRef(e); break;
                    case "pmEntry": case "pmentry": ProcessEntry(e); break;
                }
            }
            cur = next;
        }

        if (IsEmptyEntry(entry)) entry.ParentNode?.RemoveChild(entry);
    }

    private static bool IsEmptyEntry(XmlElement entry)
    {
        var last = Instance.ChildElements(entry).LastOrDefault();
        return last is null || last.Name is "pmEntryTitle" or "title";
    }

    private void ProcessDmRef(XmlElement dmRef)
    {
        if (_onlyPmRefs) return;
        if (_modify && !_remove && !_containers) return;

        string name = BuildName(dmRef, false);
        string? file = Find(name, false);
        var doc = dmRef.OwnerDocument;

        if (file is null)
        {
            Unresolved(dmRef, name);
            return;
        }

        if (_containers)
        {
            XmlDocument? target = null;
            try { target = XmlUtils.ReadDoc(file); }
            catch (Exception e) when (CliCommon.IsReadError(e)) { }
            var refs = target is null ? null : Instance.Descendants(target)
                .FirstOrDefault(r => r.Name == "refs" && r.ParentNode is XmlElement p && p.Name == "container");
            if (refs is not null)
            {
                ProcessEntry(refs);
                XmlNode anchor = dmRef;
                foreach (var child in Instance.ChildElementsList(refs))
                {
                    var copy = doc.ImportNode(child, true);
                    dmRef.ParentNode!.InsertAfter(copy, anchor);
                    anchor = copy;
                }
            }
        }

        if (_modify) return;

        Inf($"Including {file}...");
        if (_xinclude)
        {
            dmRef.ParentNode!.InsertBefore(XInclude(doc, file), dmRef);
        }
        else
        {
            XmlDocument target;
            try { target = XmlUtils.ReadDoc(file); }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Unresolved(dmRef, name);
                return;
            }
            if (target.DocumentElement is not null)
            {
                var root = (XmlElement)doc.ImportNode(target.DocumentElement, true);
                string applic = dmRef.GetAttribute("applicRefId");
                if (applic.Length > 0) root.SetAttribute("applicRefId", applic);
                dmRef.ParentNode!.InsertBefore(root, dmRef);
            }
        }
        dmRef.ParentNode!.RemoveChild(dmRef);
    }

    private void ProcessPmRef(XmlElement pmRef)
    {
        if (_modify && !_remove && !_recursivePm) return;

        string name = BuildName(pmRef, true);
        string? file = Find(name, true);
        var doc = pmRef.OwnerDocument;

        if (file is null)
        {
            Unresolved(pmRef, name);
            return;
        }

        if (!_modify)
        {
            Inf($"Including {file}...");
            if (_xinclude && !_recursivePm)
            {
                pmRef.ParentNode!.InsertBefore(XInclude(doc, file), pmRef);
            }
            else
            {
                XmlDocument sub;
                try { sub = XmlUtils.ReadDoc(file); }
                catch (Exception e) when (CliCommon.IsReadError(e))
                {
                    Unresolved(pmRef, name);
                    return;
                }
                if (_recursivePm && Instance.FirstDescendant(sub, "content") is { } subContent) ProcessEntry(subContent);
                if (sub.DocumentElement is not null) pmRef.ParentNode!.InsertBefore(doc.ImportNode(sub.DocumentElement, true), pmRef);
            }
            pmRef.ParentNode!.RemoveChild(pmRef);
        }
        else if (_recursivePm)
        {
            pmRef.ParentNode!.RemoveChild(pmRef);
        }
    }

    private void Unresolved(XmlElement reference, string name)
    {
        if (_remove)
        {
            Inf($"Removing {name}...");
            reference.ParentNode?.RemoveChild(reference);
        }
        else if (_verbosity >= 1)
        {
            Warning(_io, $"Could not read referenced object: {name}");
        }
    }

    // ------------------------------------------------------------------ names and searching

    private string BuildName(XmlElement reference, bool pm)
    {
        string name;
        if (pm)
        {
            var code = Instance.FirstDescendant(reference, "pmCode", "pmc");
            if (code is null) name = "PMC-";
            else if (code.Name == "pmCode")
                name = $"PMC-{code.GetAttribute("modelIdentCode")}-{code.GetAttribute("pmIssuer")}-{code.GetAttribute("pmNumber")}-{code.GetAttribute("pmVolume")}";
            else
            {
                string C(string n) => Instance.FirstChild(code, n)?.InnerText ?? "";
                name = $"PMC-{C("modelic")}-{C("pmissuer")}-{C("pmnumber")}-{C("pmvolume")}";
            }
        }
        else
        {
            var code = Instance.FirstDescendant(reference, "dmCode", "avee");
            if (code is null) name = "DMC-";
            else if (code.Name == "dmCode")
            {
                string A(string n) => code.GetAttribute(n);
                name = $"DMC-{A("modelIdentCode")}-{A("systemDiffCode")}-{A("systemCode")}-{A("subSystemCode")}{A("subSubSystemCode")}-{A("assyCode")}-{A("disassyCode")}{A("disassyCodeVariant")}-{A("infoCode")}{A("infoCodeVariant")}-{A("itemLocationCode")}";
            }
            else
            {
                string C(string n) => Instance.FirstChild(code, n)?.InnerText ?? "";
                name = $"DMC-{C("modelic")}-{C("sdc")}-{C("chapnum")}-{C("section")}{C("subsect")}-{C("subject")}-{C("discode")}{C("discodev")}-{C("incode")}{C("incodev")}-{C("itemloc")}";
            }
        }

        var issue = Instance.FirstDescendant(reference, "issueInfo", "issno");
        var lang = Instance.FirstDescendant(reference, "language");
        if (!_omitIssue)
        {
            if (issue is not null && !_ignoreIssue)
            {
                string n = issue.GetAttributeNode("issueNumber")?.Value ?? issue.GetAttribute("issno");
                string w = issue.GetAttributeNode("inWork")?.Value ?? issue.GetAttribute("inwork");
                if (w.Length == 0) w = "00";
                name += $"_{n}-{w}";
            }
            else if (lang is not null)
            {
                name += "_???-??";
            }
        }
        if (lang is not null)
        {
            string l = lang.GetAttributeNode("languageIsoCode")?.Value ?? lang.GetAttribute("language");
            string c = lang.GetAttributeNode("countryIsoCode")?.Value ?? lang.GetAttribute("country");
            name += $"_{l.ToUpperInvariant()}-{c}";
        }
        return name;
    }

    private string? Find(string name, bool pm)
    {
        foreach (var path in _includes.Append(_dir))
        {
            Debug($"Searching for {name} in '{path}' ...");
            string? best = null;
            Search(path, path == "." ? "" : path + "/", name, pm, ref best);
            if (best is not null)
            {
                Debug($"Found {best}");
                return best;
            }
        }
        return null;
    }

    private void Search(string dir, string prefix, string name, bool pm, ref string? best)
    {
        IEnumerable<string> entries;
        try
        {
            entries = Directory.EnumerateFileSystemEntries(dir).Select(e => Path.GetFileName(e)).ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return;
        }

        var subdirs = new List<string>();
        foreach (var entry in entries)
        {
            string full = Path.Combine(dir, entry);
            if (Directory.Exists(full))
            {
                subdirs.Add(entry);
                continue;
            }
            bool kind = pm ? entry.StartsWith("PMC-", StringComparison.Ordinal) : entry.StartsWith("DMC-", StringComparison.Ordinal);
            if (!kind || !entry.EndsWith(".XML", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Csdb.StrMatch(name, entry)) continue;
            string candidate = prefix + entry;
            if (best is null || Csdb.CompareBaseName(candidate, best) > 0) best = candidate;
        }

        if (!_recursiveSearch) return;
        foreach (var sub in subdirs) Search(Path.Combine(dir, sub), prefix + sub + "/", name, pm, ref best);
    }

    // ------------------------------------------------------------------ -u

    private void RemoveDuplicates(XmlDocument doc)
    {
        Inf("Removing duplicate references...");
        if (doc.DocumentElement is null) return;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in Instance.Descendants(doc.DocumentElement).ToList())
        {
            if (e.Name is not ("dmRef" or "pmRef" or "refdm" or "refpm")) continue;
            if (e.ParentNode is null) continue;
            if (!seen.Add(e.Name + "\u0000" + e.OuterXml)) e.ParentNode.RemoveChild(e);
        }

        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (var e in Instance.Descendants(doc.DocumentElement).Where(x => x.Name is "pmEntry" or "pmentry").ToList())
            {
                if (e.ParentNode is not null && IsEmptyEntry(e))
                {
                    e.ParentNode.RemoveChild(e);
                    changed = true;
                }
            }
        }
    }
}
