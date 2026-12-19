// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using System.Xml.Xsl;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-acronyms</c>: list, mark up and remove acronyms in data modules.</summary>
public sealed class AcronymsTool : Tool
{
    public override string Name => "acronyms";
    public override string Description => "Manage acronyms in S1000D data modules.";
    public override string VersionLine => "s1kd-acronyms (s1kd-tools) 2.0.0";

    private const int ExitNoList = 1;
    private const int ExitMissingArgument = 2;

    private const string Usage = """
        Usage:
          s1kd-acronyms -h?
          s1kd-acronyms [-dlpqtvx^] [-n <#>] [-o <file>] [-T <types>] [<dmodule>...]
          s1kd-acronyms [-flqv] [-i|-I|-!] [-m|-M <list>] [-o <file>] [-X <xpath>] [<dmodule>...]
          s1kd-acronyms [-D|-P] [-flqv] [-o <file>] [<dmodule>...]

        Options:
          -D, --delete               Remove acronym markup.
          -d, --deflist              Format XML output as definitionList.
          -f, --overwrite            Overwrite data modules when marking up acronyms.
          -h, -?, --help             Show usage message.
          -I, --always-ask           Prompt for all acronyms in interactive mode.
          -i, --interactive          Markup acronyms in interactive mode.
          -l, --list                 Input is a list of file names.
          -M, --acronym-list <list>  Markup acronyms from specified list.
          -m, --markup               Markup acronyms from .acronyms file.
          -n, --width <#>            Minimum spaces after term in pretty printed output.
          -o, --out <file>           Output to <file> instead of stdout.
          -P, --preformat            Remove acronym markup by preformatting it.
          -p, --pretty               Pretty print text/XML output.
          -q, --quiet                Quiet mode.
          -T, --types <types>        Only search for acronyms of these types.
          -t, --table                Format XML output as table.
          -v, --verbose              Verbose output.
          -X, --select <xpath>       Use custom XPath to markup elements.
          -x, --xml                  Output XML instead of text.
          -^, --remove-deleted       List acronyms with elements marked as "delete" removed.
          --version                  Show version information.
          <dmodule>                  Data module(s) to process.

        """;

    private const string DefaultSelect =
        "//para/text()|//notePara/text()|//warningAndCautionPara/text()|//attentionListItemPara/text()|//title/text()|" +
        "//listItemTerm/text()|//term/text()|//termTitle/text()|//emphasis/text()|//changeInline/text()|//change/text()";

    private enum XmlFormat { None, Acronyms, DefList, Table }

    private enum Interactive { Off, Ask, AlwaysAsk, Defer }

    private sealed class Options
    {
        public bool Delete, Preformat, Overwrite, List, Pretty, Markup, RemoveDeleted;
        public int Verbosity = 1;
        public int Width = 2;
        public string? Out, Types, Select, MarkupList;
        public XmlFormat Format;
        public Interactive Mode;
        public readonly List<string> Operands = [];
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];

            bool Value(string letter, out string value)
            {
                if (i + 1 < args.Count)
                {
                    value = args[++i];
                    return true;
                }
                Error(io, $"{letter} requires an argument");
                value = "";
                return false;
            }

            switch (arg)
            {
                case "-D": case "--delete": o.Delete = true; break;
                case "-d": case "--deflist": o.Format = XmlFormat.DefList; break;
                case "-f": case "--overwrite": o.Overwrite = true; break;
                case "-I": case "--always-ask": o.Mode = Interactive.AlwaysAsk; break;
                case "-i": case "--interactive": o.Mode = Interactive.Ask; break;
                case "-!": case "--defer-choice": o.Mode = Interactive.Defer; break;
                case "-l": case "--list": o.List = true; break;
                case "-M":
                case "--acronym-list":
                {
                    if (!Value("-M", out var v)) return ExitMissingArgument;
                    o.MarkupList = v;
                    o.Markup = true;
                    break;
                }
                case "-m":
                case "--markup":
                    o.MarkupList = null;
                    o.Markup = true;
                    break;
                case "-n":
                case "--width":
                {
                    if (!Value("-n", out var v)) return ExitMissingArgument;
                    o.Width = int.TryParse(v, out int w) ? w : 0;
                    break;
                }
                case "-o":
                case "--out":
                {
                    if (!Value("-o", out var v)) return ExitMissingArgument;
                    o.Out = v;
                    break;
                }
                case "-P": case "--preformat": o.Preformat = true; break;
                case "-p": case "--pretty": o.Pretty = true; break;
                case "-q": case "--quiet": o.Verbosity--; break;
                case "-T":
                case "--types":
                {
                    if (!Value("-T", out var v)) return ExitMissingArgument;
                    o.Types = v;
                    break;
                }
                case "-t": case "--table": o.Format = XmlFormat.Table; break;
                case "-v": case "--verbose": o.Verbosity++; break;
                case "-X":
                case "--select":
                {
                    if (!Value("-X", out var v)) return ExitMissingArgument;
                    o.Select ??= v;
                    break;
                }
                case "-x":
                case "--xml":
                    if (o.Format == XmlFormat.None) o.Format = XmlFormat.Acronyms;
                    break;
                case "-^": case "--remove-deleted": o.RemoveDeleted = true; break;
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
                    o.Operands.Add(arg);
                    break;
            }
        }

        var paths = new List<string>();
        if (o.List)
        {
            foreach (var listFile in o.Operands.Count == 0 ? ["-"] : o.Operands)
            {
                var listed = CliCommon.ReadListFile(listFile, io);
                if (listed is null)
                {
                    if (o.Verbosity >= 1) Error(io, $"Could not read list file: {listFile}");
                    continue;
                }
                paths.AddRange(listed);
            }
        }
        else if (o.Operands.Count == 0)
        {
            paths.Add("-");
        }
        else
        {
            paths.AddRange(o.Operands);
        }

        if (o.Preformat || o.Delete)
        {
            foreach (var path in paths)
            {
                if (o.Verbosity >= 2)
                    Info(io, o.Preformat ? $"Preformatting acronyms in {path}..." : $"Deleting acronym markup in {path}...");
                var doc = Load(path, o, io);
                if (doc is null) continue;
                RemoveMarkup(doc, o.Preformat);
                WriteResult(doc, path, o, io);
            }
            return 0;
        }

        if (o.Markup)
        {
            string listPath = o.MarkupList ?? (Csdb.FindConfig(Fs, Csdb.AcronymsFileName, out var found) ? found : Csdb.AcronymsFileName);
            XmlDocument list;
            try
            {
                list = XmlUtils.ReadDoc(Fs, listPath);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (o.Verbosity >= 1) Error(io, $"Could not read acronyms list: {listPath}");
                return ExitNoList;
            }

            var marker = new Marker(list, o, io);
            foreach (var path in paths)
            {
                if (o.Verbosity >= 2) Info(io, $"Marking up acronyms in {path}...");
                var doc = Load(path, o, io);
                if (doc is null) continue;
                marker.MarkUp(doc);
                WriteResult(doc, path, o, io);
            }
            return 0;
        }

        // List mode.
        var acronyms = new List<XmlElement>();
        var listDoc = XmlUtils.NewDocument();
        foreach (var path in paths)
        {
            if (o.Verbosity >= 2) Info(io, $"Searching for acronyms in {path}...");
            var doc = Load(path, o, io);
            if (doc is null) continue;
            if (o.RemoveDeleted) XmlUtils.RemoveDeleteElements(doc);
            foreach (XmlElement a in doc.SelectNodes("//acronym")!) acronyms.Add(Normalise(listDoc, a));
        }

        var unique = Unique(acronyms);
        if (o.Types is not null)
            unique = unique.Where(a => a.HasAttribute("acronymType") && o.Types.Contains(a.GetAttribute("acronymType"), StringComparison.Ordinal)).ToList();

        string output;
        if (o.Format == XmlFormat.None)
        {
            output = TextList(unique, o);
        }
        else
        {
            var result = BuildXml(listDoc, unique, o.Format);
            output = o.Pretty ? Indented(result) : XmlUtils.ToXmlString(result);
            if (o.Out is null) output += "\n";
        }

        if (o.Out is not null) Fs.WriteAllText(o.Out, output, new UTF8Encoding(false));
        else io.Out.Write(output);
        return 0;
    }

    private XmlDocument? Load(string path, Options o, ToolIO io)
    {
        try
        {
            return CliCommon.LoadXml(path, io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            if (o.Verbosity >= 1) Error(io, $"Could not read file: {path}");
            return null;
        }
    }

    private void WriteResult(XmlDocument doc, string path, Options o, ToolIO io)
    {
        if (o.Overwrite && path != "-")
        {
            XmlUtils.SaveDoc(doc, Fs, path);
        }
        else if (o.Out is not null)
        {
            XmlUtils.SaveDoc(doc, Fs, o.Out);
        }
        else
        {
            CliCommon.WriteXml(io.Out, doc);
            io.Out.Write('\n');
        }
    }

    private static XmlElement? Child(XmlNode parent, params string[] names)
    {
        for (var c = parent.FirstChild; c is not null; c = c.NextSibling)
            if (c is XmlElement e && Array.IndexOf(names, e.Name) >= 0) return e;
        return null;
    }

    // ---- list mode ----------------------------------------------------------------

    /// <summary>An acronym reduced to its type, term and definition (Issue 3.0 names converted).</summary>
    private static XmlElement Normalise(XmlDocument target, XmlElement a)
    {
        var acronym = target.CreateElement("acronym");
        if (a.HasAttribute("acronymType")) acronym.SetAttribute("acronymType", a.GetAttribute("acronymType"));
        else if (a.HasAttribute("acrotype")) acronym.SetAttribute("acronymType", ""); // the reference loses the value

        // The reference copies the acronym element, which carries its in-scope namespace declarations.
        foreach (var (name, uri) in InScopeNamespaces(a))
        {
            var decl = target.CreateAttribute(name, "http://www.w3.org/2000/xmlns/");
            decl.Value = uri;
            acronym.SetAttributeNode(decl);
        }

        foreach (var (name4, name3) in new[] { ("acronymTerm", "acroterm"), ("acronymDefinition", "acrodef") })
        {
            if (Child(a, name4) is { } e4)
            {
                acronym.AppendChild(target.ImportNode(e4, true));
            }
            else if (Child(a, name3) is { } e3)
            {
                var e = target.CreateElement(name4);
                foreach (XmlNode c in e3.ChildNodes) e.AppendChild(target.ImportNode(c, true));
                acronym.AppendChild(e);
            }
        }

        return acronym;
    }

    /// <summary>The namespace declarations in scope on an element, outermost first (xmlns:p or xmlns).</summary>
    private static List<(string Name, string Uri)> InScopeNamespaces(XmlElement element)
    {
        var chain = new List<XmlElement>();
        for (XmlNode? n = element; n is XmlElement e; n = n.ParentNode) chain.Add(e);
        chain.Reverse();

        var result = new List<(string Name, string Uri)>();
        foreach (var e in chain)
        {
            foreach (XmlAttribute attr in e.Attributes)
            {
                if (attr.Prefix != "xmlns" && attr.Name != "xmlns") continue;
                int existing = result.FindIndex(r => r.Name == attr.Name);
                if (existing >= 0) result[existing] = (attr.Name, attr.Value);
                else result.Add((attr.Name, attr.Value));
            }
        }
        result.RemoveAll(r => r.Name == "xmlns" && r.Uri.Length == 0);
        return result;
    }

    private static string TermText(XmlElement a) => Child(a, "acronymTerm", "acroterm")?.InnerText ?? "";
    private static string DefText(XmlElement a) => Child(a, "acronymDefinition", "acrodef")?.InnerText ?? "";

    private static List<XmlElement> Unique(List<XmlElement> all)
    {
        var terms = new HashSet<string>(StringComparer.Ordinal);
        var defs = new HashSet<string>(StringComparer.Ordinal);
        var types = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<XmlElement>();

        foreach (var a in all)
        {
            string term = TermText(a), def = DefText(a);
            bool hasType = a.HasAttribute("acronymType");
            string type = a.GetAttribute("acronymType");

            bool duplicate = terms.Contains(term) && defs.Contains(def) && (!hasType || types.Contains(type));
            if (!duplicate) kept.Add(a);

            terms.Add(term);
            defs.Add(def);
            if (hasType) types.Add(type);
        }

        return kept
            .OrderBy(TermText, StringComparer.Ordinal)
            .ThenBy(a => a.GetAttribute("acronymType"), StringComparer.Ordinal)
            .ThenBy(DefText, StringComparer.Ordinal)
            .ToList();
    }

    private static string TextList(List<XmlElement> acronyms, Options o)
    {
        var sb = new StringBuilder();
        int longest = acronyms.Count == 0 ? 0 : acronyms.Max(a => TermText(a).Length);
        foreach (var a in acronyms)
        {
            string term = TermText(a);
            string type = a.HasAttribute("acronymType") ? a.GetAttribute("acronymType") : "    ";
            string def = DefText(a);
            if (o.Pretty)
            {
                sb.Append(term).Append(' ', Math.Max(0, longest - term.Length + o.Width))
                  .Append(type).Append(' ', Math.Max(0, o.Width)).Append(def).Append('\n');
            }
            else
            {
                sb.Append(term).Append('\t').Append(type).Append('\t').Append(def).Append('\n');
            }
        }
        return sb.ToString();
    }

    private static XmlDocument BuildXml(XmlDocument source, List<XmlElement> acronyms, XmlFormat format)
    {
        var doc = XmlUtils.NewDocument();
        XmlElement El(XmlNode parent, string name)
        {
            var e = doc.CreateElement(name);
            parent.AppendChild(e);
            return e;
        }

        switch (format)
        {
            case XmlFormat.DefList:
            {
                var root = El(doc, "definitionList");
                foreach (var a in acronyms)
                {
                    var item = El(root, "definitionListItem");
                    El(item, "listItemTerm").InnerText = TermText(a);
                    El(El(item, "listItemDefinition"), "para").InnerText = DefText(a);
                }
                break;
            }
            case XmlFormat.Table:
            {
                var root = El(doc, "table");
                var tgroup = El(root, "tgroup");
                tgroup.SetAttribute("cols", "2");
                var tbody = El(tgroup, "tbody");
                foreach (var a in acronyms)
                {
                    var row = El(tbody, "row");
                    El(El(row, "entry"), "para").InnerText = TermText(a);
                    El(El(row, "entry"), "para").InnerText = DefText(a);
                }
                break;
            }
            default:
            {
                var root = El(doc, "acronyms");
                foreach (var a in acronyms) root.AppendChild(doc.ImportNode(a, true));
                break;
            }
        }

        doc.InsertBefore(doc.CreateXmlDeclaration("1.0", "utf-8", null), doc.DocumentElement);
        return doc;
    }

    private static string Indented(XmlDocument doc)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            Encoding = new UTF8Encoding(false),
            NewLineChars = "\n",
        };
        using var ms = new MemoryStream();
        using (var w = XmlWriter.Create(ms, settings)) doc.Save(w);
        return new UTF8Encoding(false).GetString(ms.ToArray());
    }

    // ---- markup ------------------------------------------------------------------

    private sealed class Marker
    {
        private readonly Options _o;
        private readonly ToolIO _io;
        private readonly List<XmlElement> _entries;
        private readonly bool _terminology;
        private readonly Dictionary<string, XmlElement?> _recorded = new(StringComparer.Ordinal);
        private TextReader? _answers;

        public Marker(XmlDocument list, Options o, ToolIO io)
        {
            _o = o;
            _io = io;
            _terminology = list.SelectSingleNode("//terminologyRepository") is not null;
            var entries = _terminology
                ? list.SelectNodes("//terminologyRepository/terminologySpec")!.Cast<XmlElement>()
                : (list.DocumentElement?.Name == "acronyms"
                    ? list.DocumentElement.ChildNodes.Cast<XmlNode>().OfType<XmlElement>().Where(e => e.Name == "acronym")
                    : []);
            _entries = entries.OrderByDescending(e => Term(e).Length).ToList();
        }

        private string Term(XmlElement entry) =>
            (_terminology ? Child(entry, "terminologyTerm") : Child(entry, "acronymTerm"))?.InnerText ?? "";

        public void MarkUp(XmlDocument doc)
        {
            string select = _o.Select ?? DefaultSelect;
            foreach (var entry in _entries)
            {
                string term = Term(entry);
                if (term.Length == 0) continue;

                XmlNodeList? nodes;
                try
                {
                    nodes = doc.SelectNodes(select);
                }
                catch (System.Xml.XPath.XPathException)
                {
                    return;
                }
                if (nodes is null) continue;

                // An XPath text node over a document is the first physical node of a run of
                // character data (text, CDATA, entity-reference text); only that node is scanned.
                foreach (var text in nodes.Cast<XmlNode>().OfType<XmlCharacterData>().Where(IsCharacterData).ToList())
                    MarkText(text, term, entry);
            }

            Resolve(doc);
        }

        private static bool Before(char c) => c is ' ' or '(' or '/' or '"' or '\'' or '\n';
        private static bool After(char c) => c is ' ' or '.' or ',' or ')' or '/' or '?' or '!' or ':' or '"' or '\'' or '\n';

        private static bool IsCharacterData(XmlNode n) => n.NodeType is XmlNodeType.Text or XmlNodeType.CDATA
            or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace;

        /// <summary>Whether <paramref name="text"/> holds a delimited occurrence of <paramref name="term"/>.</summary>
        private static bool HasMatch(string text, string term)
        {
            for (int i = 0; i + term.Length <= text.Length; i++)
            {
                if (!Before(i == 0 ? ' ' : text[i - 1]) || string.CompareOrdinal(text, i, term, 0, term.Length) != 0) continue;
                int end = i + term.Length;
                if (After(end >= text.Length ? ' ' : text[end])) return true;
            }
            return false;
        }

        /// <summary>Whether the node is below an entity reference (and so read-only).</summary>
        private static bool InEntity(XmlNode node)
        {
            for (var p = node.ParentNode; p is not null; p = p.ParentNode)
                if (p is XmlEntityReference) return true;
            return false;
        }

        /// <summary>
        /// Text inside an entity reference is read-only (the original crashes trying to split it).
        /// This build replaces the reference(s) around the node by a copy of their content, which
        /// the output would have expanded anyway, and returns the copy of the node to split.
        /// </summary>
        private static XmlNode Detach(XmlNode node)
        {
            while (true)
            {
                // The outermost entity reference around the node, and the node's path below it.
                XmlEntityReference? outer = null;
                for (var p = node.ParentNode; p is not null; p = p.ParentNode)
                    if (p is XmlEntityReference er) outer = er;
                if (outer?.ParentNode is not { } parent) return node;

                var path = new List<int>();
                for (var n = node; n != outer; n = n.ParentNode!)
                {
                    int index = 0;
                    for (var c = n.ParentNode!.FirstChild; c is not null && c != n; c = c.NextSibling) index++;
                    path.Insert(0, index);
                }

                var copies = new List<XmlNode>();
                foreach (XmlNode c in outer.ChildNodes) copies.Add(parent.InsertBefore(c.CloneNode(true), outer)!);
                parent.RemoveChild(outer);

                XmlNode found = copies[path[0]];
                for (int k = 1; k < path.Count; k++) found = found.ChildNodes[path[k]]!;
                node = found;
            }
        }

        private void MarkText(XmlCharacterData node, string term, XmlElement entry)
        {
            var doc = node.OwnerDocument!;
            string text = node.Value ?? "";
            if (InEntity(node))
            {
                if (!HasMatch(text, term)) return;
                node = (XmlCharacterData)Detach(node);
            }
            int i = 0;

            while (i + term.Length <= text.Length)
            {
                char before = i == 0 ? ' ' : text[i - 1];
                if (Before(before) && string.CompareOrdinal(text, i, term, 0, term.Length) == 0)
                {
                    int end = i + term.Length;
                    char after = end >= text.Length ? ' ' : text[end];
                    if (After(after))
                    {
                        var insert = Choose(doc, entry, term, text);
                        node.Value = text[..i];
                        node.ParentNode!.InsertAfter(insert, node);
                        var rest = doc.CreateTextNode(text[end..]);
                        insert.ParentNode!.InsertAfter(rest, insert);
                        node = rest;
                        text = rest.Value ?? "";
                        i = 0;
                        continue;
                    }
                }
                i++;
            }
        }

        private XmlNode Ignored(XmlDocument doc, string term)
        {
            var e = doc.CreateElement("ignoredAcronym");
            e.InnerText = term;
            return e;
        }

        private XmlNode Choose(XmlDocument doc, XmlElement entry, string term, string context)
        {
            if (_o.Mode == Interactive.Off || _terminology) return doc.ImportNode(entry, true);

            if (_recorded.TryGetValue(term, out var recorded))
                return recorded is null ? Ignored(doc, term) : doc.ImportNode(recorded, true);

            var candidates = _entries.Where(e => Term(e) == term).ToList();

            if (_o.Mode == Interactive.Defer)
            {
                var choose = doc.CreateElement("chooseAcronym");
                foreach (var c in candidates) choose.AppendChild(doc.ImportNode(c, true));
                return choose;
            }

            if (_o.Mode != Interactive.AlwaysAsk && candidates.Count <= 1) return doc.ImportNode(entry, true);

            var shown = candidates.Take(9).ToList();
            var sb = new StringBuilder();
            sb.Append("Found acronym term ").Append(term).Append(" in the following context:\n\n")
              .Append(context).Append("\n\nChoose definition:\n");
            for (int k = 0; k < shown.Count; k++)
                sb.Append(k + 1).Append(") ").Append(Child(shown[k], "acronymDefinition")?.InnerText ?? "").Append('\n');
            sb.Append("s) Ignore this one\n\nAdd 'a' after your choice to apply to all remaining occurrences of this acronym\n\nChoice: ");
            _io.Out.Write(sb.ToString());
            _io.Out.Flush();

            _answers ??= _io.StdinText();
            string? line = _answers.ReadLine();
            _io.Out.Write('\n');

            XmlElement? chosen = null;
            if (!string.IsNullOrEmpty(line) && line[0] is >= '1' and <= '9')
            {
                int k = line[0] - '0';
                if (k <= shown.Count) chosen = shown[k - 1];
            }
            if (line is { Length: > 1 } && line[1] == 'a') _recorded[term] = chosen;

            return chosen is null ? Ignored(doc, term) : doc.ImportNode(chosen, true);
        }

        /// <summary>The resolution pass: first occurrences get definition ids, repeats become references.</summary>
        private void Resolve(XmlDocument doc)
        {
            var all = doc.SelectNodes("//acronym")!.Cast<XmlElement>().ToList();
            var firstIds = new List<(string Term, string Def, string? Type, XmlElement Acronym)>();
            var ids = new Dictionary<XmlElement, string>();
            int ordinal = 0;

            foreach (var a in all)
            {
                string term = TermText(a), def = DefText(a);
                string? type = a.HasAttribute("acronymType") ? a.GetAttribute("acronymType") : null;
                var first = firstIds.FirstOrDefault(f => f.Term == term && f.Def == def && f.Type == type);

                if (first.Acronym is not null)
                {
                    var termEl = Child(a, "acronymTerm", "acroterm");
                    var repeat = doc.CreateElement("acronymTerm");
                    repeat.SetAttribute("internalRefId", ids[first.Acronym]);
                    if (termEl is not null)
                    {
                        foreach (XmlAttribute attr in termEl.Attributes) repeat.SetAttributeNode((XmlAttribute)attr.CloneNode(true));
                        while (termEl.FirstChild is { } c) repeat.AppendChild(c);
                    }
                    a.ParentNode!.ReplaceChild(repeat, a);
                    continue;
                }

                ordinal++;
                var defEl = Child(a, "acronymDefinition", "acrodef");
                string id = defEl is not null && defEl.HasAttribute("id") ? defEl.GetAttribute("id") : $"acr-{ordinal:D4}";
                ids[a] = id;
                firstIds.Add((term, def, type, a));

                var rebuilt = doc.CreateElement("acronym");
                foreach (XmlAttribute attr in a.Attributes) rebuilt.SetAttributeNode((XmlAttribute)attr.CloneNode(true));
                if (Child(a, "acronymTerm", "acroterm") is { } t) rebuilt.AppendChild(t.CloneNode(true));
                var newDef = doc.CreateElement("acronymDefinition");
                newDef.SetAttribute("id", id);
                if (defEl is not null) while (defEl.FirstChild is { } c) newDef.AppendChild(c);
                rebuilt.AppendChild(newDef);
                a.ParentNode!.ReplaceChild(rebuilt, a);
            }

            foreach (var ignored in doc.SelectNodes("//ignoredAcronym")!.Cast<XmlElement>().ToList())
                ignored.ParentNode!.ReplaceChild(doc.CreateTextNode(ignored.InnerText), ignored);

            foreach (var spec in doc.SelectNodes("//terminologySpec")!.Cast<XmlElement>().ToList())
            {
                var reference = doc.CreateElement("terminologyRef");
                var ident = spec.SelectSingleNode("terminologyIdent") as XmlElement;
                reference.SetAttribute("terminologyIdentNumber", ident?.GetAttribute("terminologyIdentNumber") ?? "");
                spec.ParentNode!.ReplaceChild(reference, spec);
            }

            var root = doc.DocumentElement;
            var firstChild = root?.ChildNodes.Cast<XmlNode>().OfType<XmlElement>().FirstOrDefault();
            if (firstChild?.Name == "idstatus") ToIssue30(doc);

            Retransform(doc);
        }

        private static void ToIssue30(XmlDocument doc)
        {
            foreach (var e in doc.SelectNodes("//acronymTerm|//acronymDefinition")!.Cast<XmlElement>().ToList())
                Rename(doc, e, e.Name == "acronymTerm" ? "acroterm" : "acrodef");

            // The original's Issue 3.0 conversion loses the values of the renamed attributes.
            foreach (var e in doc.SelectNodes("//*[@acronymType or @internalRefId]")!.Cast<XmlElement>().ToList())
            {
                var rebuilt = doc.CreateElement(e.Name);
                foreach (XmlAttribute a in e.Attributes)
                {
                    if (a.Name == "acronymType") rebuilt.SetAttribute("acrotype", "");
                    else if (a.Name == "internalRefId") rebuilt.SetAttribute("xrefid", "");
                    else rebuilt.SetAttributeNode((XmlAttribute)a.CloneNode(true));
                }
                while (e.FirstChild is { } c) rebuilt.AppendChild(c);
                e.ParentNode!.ReplaceChild(rebuilt, e);
            }
        }

        private static void Rename(XmlDocument doc, XmlElement e, string name)
        {
            var rebuilt = doc.CreateElement(name);
            foreach (XmlAttribute a in e.Attributes) rebuilt.SetAttributeNode((XmlAttribute)a.CloneNode(true));
            while (e.FirstChild is { } c) rebuilt.AppendChild(c);
            e.ParentNode!.ReplaceChild(rebuilt, e);
        }
    }

    // ---- delete / preformat -------------------------------------------------------

    private static void RemoveMarkup(XmlDocument doc, bool preformat)
    {
        if (doc.DocumentElement is { } root) Rewrite(root, preformat);
        Retransform(doc);
    }

    /// <summary>The replacement nodes of an acronym: its term's content, or "definition (term)".</summary>
    private static List<XmlNode> AcronymReplacement(XmlElement acronym, bool preformat)
    {
        var doc = acronym.OwnerDocument;
        var nodes = new List<XmlNode>();
        void Content(XmlElement? e)
        {
            if (e is null) return;
            var frag = doc.CreateDocumentFragment();
            foreach (XmlNode c in e.ChildNodes) frag.AppendChild(c.CloneNode(true));
            Rewrite(frag, preformat);
            nodes.AddRange(frag.ChildNodes.Cast<XmlNode>().ToList());
        }

        var term = Child(acronym, "acronymTerm", "acroterm");
        if (preformat)
        {
            Content(Child(acronym, "acronymDefinition", "acrodef"));
            nodes.Add(doc.CreateTextNode(" ("));
            Content(term);
            nodes.Add(doc.CreateTextNode(")"));
        }
        else
        {
            Content(term);
        }
        return nodes;
    }

    private static void Rewrite(XmlNode parent, bool preformat)
    {
        foreach (var child in parent.ChildNodes.Cast<XmlNode>().ToList())
        {
            if (child is not XmlElement e) continue;

            List<XmlNode>? replacement = null;
            switch (e.Name)
            {
                case "acronym":
                    replacement = AcronymReplacement(e, preformat);
                    break;
                case "chooseAcronym":
                    replacement = Child(e, "acronym") is { } first ? AcronymReplacement(first, preformat) : [];
                    break;
                case "acronymTerm":
                case "acroterm":
                case "acronymDefinition" when preformat:
                case "acrodef" when preformat:
                {
                    Rewrite(e, preformat);
                    replacement = e.ChildNodes.Cast<XmlNode>().ToList();
                    break;
                }
            }

            if (replacement is null)
            {
                Rewrite(e, preformat);
                continue;
            }

            foreach (var n in replacement) parent.InsertBefore(n, e);
            parent.RemoveChild(e);
        }
    }

    // ---- the stylesheet pass -----------------------------------------------------

    private static readonly Lazy<XslCompiledTransform> Identity = new(() =>
    {
        const string xsl = """
            <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
              <xsl:template match="@*|node()">
                <xsl:copy>
                  <xsl:apply-templates select="@*|node()"/>
                </xsl:copy>
              </xsl:template>
            </xsl:stylesheet>
            """;
        var t = new XslCompiledTransform();
        using var reader = XmlReader.Create(new StringReader(xsl));
        t.Load(reader);
        return t;
    });

    /// <summary>
    /// The original rewrites the root through XSLT; doing the same reproduces what that pass does
    /// to a document (entities expanded, CDATA as text, empty elements collapsed, namespace
    /// declarations after the attributes, redundant ones dropped). DOCTYPE and prolog are kept.
    /// </summary>
    private static void Retransform(XmlDocument doc)
    {
        var root = doc.DocumentElement;
        if (root is null) return;

        var result = XmlUtils.NewDocument();
        using (var writer = result.CreateNavigator()!.AppendChild())
            Identity.Value.Transform(root.CreateNavigator()!, writer);

        if (result.DocumentElement is { } transformed)
            doc.ReplaceChild(doc.ImportNode(transformed, true), root);
    }
}
