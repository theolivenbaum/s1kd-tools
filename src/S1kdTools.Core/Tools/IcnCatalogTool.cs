// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-icncatalog</c>: manage an ICN catalog and resolve ICN entities in CSDB objects.</summary>
public sealed class IcnCatalogTool : Tool
{
    public override string Name => "icncatalog";
    public override string Description => "Manage the catalog used to resolve ICNs.";
    public override string VersionLine => "s1kd-icncatalog (s1kd-tools) 3.3.2";

    private const int ExitBadCatalog = 1;
    private const int ExitBadOption = 2;

    /// <summary>
    /// An object whose DTD could not be rebuilt (a notation the catalog does not declare, or an
    /// entity name that is not an XML name). The original crashes here (exit 134); this build
    /// reports the object, skips it and carries on.
    /// </summary>
    private const int ExitUnresolvable = 3;

    private const string EmptyCatalog = "<?xml version=\"1.0\"?>\n<icnCatalog/>\n";

    private const string Usage = """
        Usage: s1kd-icncatalog [options] [<object>...]

        Options:
          -a, --add <icn>         Add an ICN to the catalog.
          -C, --create            Create a new ICN catalog.
          -c, --catalog <catalog> Use <catalog> as the ICN catalog.
          -d, --del <icn>         Delete an ICN from the catalog.
          -f, --overwrite         Overwrite input objects.
          -h, -?, --help          Show help/usage message.
          -l, --list              Treat input as list of objects.
          -m, --media <media>     Specify intended output media.
          -n, --ndata <notation>  Set the notation of the new ICN.
          -q, --quiet             Quiet mode.
          -t, --type <type>       Set the type of the new catalog entry.
          -u, --uri <uri>         Set the URI of the new ICN.
          -v, --verbose           Verbose output.
          --version               Show version information.

        """;

    private sealed class Entry(string ident, bool delete)
    {
        public string Ident { get; } = ident;
        public bool Delete { get; } = delete;
        public string? Type, Uri, Notation;
    }

    private sealed class Unresolvable(string message) : Exception(message);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool create = false, overwrite = false, list = false, quiet = false, verbose = false;
        string? catalogPath = null, media = null;
        var entries = new List<Entry>();
        Entry? current = null;
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];

            bool Value(out string value)
            {
                if (i + 1 < args.Count)
                {
                    value = args[++i];
                    return true;
                }
                Error(io, $"{arg} requires an argument.");
                value = "";
                return false;
            }

            switch (arg)
            {
                case "-a":
                case "--add":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    current = new Entry(v, false);
                    entries.Add(current);
                    break;
                }
                case "-d":
                case "--del":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    current = new Entry(v, true);
                    entries.Add(current);
                    break;
                }
                case "-C": case "--create": create = true; break;
                case "-c":
                case "--catalog":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    catalogPath ??= v;
                    break;
                }
                case "-f": case "--overwrite": overwrite = true; break;
                case "-l": case "--list": list = true; break;
                case "-m":
                case "--media":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    media ??= v;
                    break;
                }
                case "-n":
                case "--ndata":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    if (current is not null) current.Notation = v;
                    break;
                }
                case "-t":
                case "--type":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    if (current is not null) current.Type = v;
                    break;
                }
                case "-u":
                case "--uri":
                {
                    if (!Value(out var v)) return ExitBadOption;
                    if (current is not null) current.Uri = v;
                    break;
                }
                case "-q": case "--quiet": quiet = true; break;
                case "-v": case "--verbose": verbose = true; break;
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
                        if (!quiet) Error(io, $"Unknown option: {arg}");
                        return ExitBadOption;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        if (catalogPath is null)
        {
            Csdb.FindConfig(Fs, Csdb.IcnCatalogFileName, out var found);
            catalogPath = found;
        }

        XmlDocument catalog;
        if (create || !Fs.FileExists(catalogPath))
        {
            catalog = XmlUtils.ReadMem(EmptyCatalog);
        }
        else
        {
            try
            {
                catalog = XmlUtils.ReadDoc(Fs, catalogPath);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (!quiet) Error(io, $"Could not read catalog {catalogPath}: {e.Message}");
                return ExitBadCatalog;
            }
        }

        if (entries.Count > 0)
        {
            foreach (var e in entries.Where(e => !e.Delete)) Add(catalog, e, media);
            foreach (var e in entries.Where(e => e.Delete)) Delete(catalog, e, media);
            WriteCatalog(catalog, overwrite ? catalogPath : null, io);
            return 0;
        }

        if (operands.Count == 0 && create)
        {
            WriteCatalog(catalog, overwrite ? catalogPath : null, io);
            return 0;
        }

        var paths = new List<string>();
        if (list)
        {
            foreach (var listFile in operands.Count == 0 ? ["-"] : operands)
            {
                var listed = ReadList(listFile, io);
                if (listed is null)
                {
                    if (!quiet) Error(io, $"Could not read list: {listFile}");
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
            if (verbose) Info(io, $"Resolving ICN references in {path}...");

            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                if (!quiet) Error(io, $"Could not read {path}: {e.Message}");
                continue;
            }

            string text;
            try
            {
                text = Resolve(doc, catalog, media, quiet, io);
            }
            catch (Unresolvable e)
            {
                if (!quiet) Error(io, $"Could not resolve ICN references in {path}: {e.Message}");
                status = ExitUnresolvable;
                continue;
            }

            if (overwrite && path != "-")
            {
                Fs.WriteAllText(path, text, new UTF8Encoding(false));
            }
            else
            {
                io.Out.Write(text);
                io.Out.Write('\n');
            }
        }

        return status;
    }

    /// <summary>A list file: each line trimmed of spaces, TABs, CR and LF; blank lines skipped.</summary>
    private static List<string>? ReadList(string path, ToolIO io)
    {
        try
        {
            using TextReader reader = path == "-" ? io.StdinText() : new StreamReader(io.FileSystem.OpenRead(path), new UTF8Encoding(false));
            var paths = new List<string>();
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                string p = line.Trim(' ', '\t', '\r', '\n');
                if (p.Length > 0) paths.Add(p);
            }
            return paths;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private void WriteCatalog(XmlDocument catalog, string? path, ToolIO io)
    {
        if (path is not null)
        {
            XmlUtils.SaveDoc(catalog, Fs, path);
            return;
        }
        CliCommon.WriteXml(io.Out, catalog);
        io.Out.Write('\n');
    }

    private static string Unquote(string s) => s.Replace("'", "");

    private static XmlElement? MediaElement(XmlDocument catalog, string name)
    {
        string wanted = Unquote(name);
        foreach (XmlElement m in catalog.SelectNodes("/icnCatalog/media")!)
            if (m.GetAttribute("name") == wanted) return m;
        return null;
    }

    private static void Add(XmlDocument catalog, Entry entry, string? media)
    {
        XmlElement? parent = media is null ? catalog.DocumentElement : MediaElement(catalog, media);
        if (parent is null) return;

        var icn = catalog.CreateElement("icn");
        icn.SetAttribute("infoEntityIdent", entry.Ident);
        if (entry.Type is not null) icn.SetAttribute("type", entry.Type);
        if (entry.Uri is not null) icn.SetAttribute("uri", entry.Uri);
        if (entry.Notation is not null) icn.SetAttribute("notation", entry.Notation);
        parent.AppendChild(icn);
    }

    private static void Delete(XmlDocument catalog, Entry entry, string? media)
    {
        XmlElement? parent = media is null
            ? (catalog.DocumentElement?.Name == "icnCatalog" ? catalog.DocumentElement : null)
            : MediaElement(catalog, media);
        if (parent is null) return;

        string ident = Unquote(entry.Ident);
        foreach (XmlNode c in parent.ChildNodes)
        {
            if (c is XmlElement e && e.Name == "icn" && e.GetAttribute("infoEntityIdent") == ident)
            {
                parent.RemoveChild(e);
                return;
            }
        }
    }

    // ---- resolving ------------------------------------------------------------------

    /// <summary>Resolves the object's ICN entities against the catalog; returns the serialised object.</summary>
    private string Resolve(XmlDocument doc, XmlDocument catalog, string? media, bool quiet, ToolIO io)
    {
        var decls = Icn.ParseInternalSubset(doc, out string dtdName);
        bool hadDoctype = doc.DocumentType is not null;
        bool changed = false;

        IEnumerable<XmlElement> icns;
        if (media is null)
        {
            icns = catalog.SelectNodes("/icnCatalog/icn")!.Cast<XmlElement>();
        }
        else
        {
            var m = MediaElement(catalog, media);
            icns = m is null ? [] : m.SelectNodes("icn")!.Cast<XmlElement>();
        }

        void DeclareNotation(string name)
        {
            if (decls.HasNotation(name)) return;
            var n = catalog.SelectNodes("/icnCatalog/notation")!.Cast<XmlElement>().FirstOrDefault(x => x.GetAttribute("name") == name);
            if (n is null || (!n.HasAttribute("publicId") && !n.HasAttribute("systemId")))
                throw new Unresolvable($"notation '{name}' has no public or system identifier in the ICN catalog.");
            decls.Notations.Add(new NotationDecl(name,
                n.HasAttribute("publicId") ? n.GetAttribute("publicId") : null,
                n.HasAttribute("systemId") ? n.GetAttribute("systemId") : null));
        }

        void SetEntity(string name, string uri, string? notation)
        {
            decls.Entities.RemoveAll(e => e.Name == name);
            decls.Entities.Add(new EntityDecl(name, uri, notation));
            changed = true;
        }

        void FromFileName(string uri)
        {
            string baseName = Icn.BaseName(uri);
            int dot = baseName.IndexOf('.');
            string ident = dot < 0 ? baseName : baseName[..dot];
            string? notation = dot < 0 ? null : baseName[(dot + 1)..];
            if (notation is not null && !decls.HasNotation(notation))
                decls.Notations.Add(new NotationDecl(notation, null, notation));
            SetEntity(ident, uri, notation);
        }

        void Apply(string ident, string uri, string? notation, bool fromName)
        {
            var existing = decls.Entities.FirstOrDefault(e => e.Name == ident);
            if (existing is not null)
            {
                if (notation is not null) DeclareNotation(notation);
                SetEntity(ident, uri, notation ?? existing.Notation);
            }
            else if (notation is not null)
            {
                DeclareNotation(notation);
                SetEntity(ident, uri, notation);
            }
            else if (fromName)
            {
                FromFileName(uri);
            }
        }

        foreach (var entry in icns)
        {
            string ident = entry.GetAttribute("infoEntityIdent");
            string uri = entry.GetAttribute("uri");
            string? notation = entry.HasAttribute("notation") ? entry.GetAttribute("notation") : null;

            if (entry.GetAttribute("type") != "pattern")
            {
                bool exists = decls.Entities.Any(e => e.Name == ident);
                if (exists || AnyAttributeEquals(doc, ident)) Apply(ident, uri, notation, true);
                continue;
            }

            foreach (XmlAttribute attr in doc.SelectNodes("//@infoEntityIdent")!)
            {
                Match m;
                try
                {
                    m = Regex.Match(attr.Value, ident);
                }
                catch (ArgumentException)
                {
                    if (!quiet) Error(io, $"Invalid regular expression: {ident}");
                    continue;
                }
                if (!m.Success) continue;
                string built = Expand(uri, m, quiet, io);
                Apply(attr.Value, built, notation, true);
            }
        }

        if (!hadDoctype && !changed) return XmlUtils.ToXmlString(doc);

        foreach (var e in decls.Entities)
        {
            try
            {
                XmlConvert.VerifyName(e.Name);
            }
            catch (XmlException)
            {
                throw new Unresolvable($"'{e.Name}' is not a valid entity name.");
            }
        }

        try
        {
            Icn.ApplyInternalSubset(doc, dtdName, decls);
        }
        catch (XmlException e)
        {
            throw new Unresolvable(e.Message);
        }
        return Icn.SerializeWithDtd(doc);
    }

    private static bool AnyAttributeEquals(XmlDocument doc, string value)
    {
        foreach (XmlNode node in doc.SelectNodes("//@*")!)
            if (node.Value == value) return true;
        return false;
    }

    /// <summary>Expands <c>\0</c>…<c>\9</c> in a URI template with the match's groups.</summary>
    private static string Expand(string template, Match m, bool quiet, ToolIO io)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < template.Length; i++)
        {
            char c = template[i];
            if (c != '\\' || i + 1 >= template.Length)
            {
                sb.Append(c);
                continue;
            }
            char d = template[++i];
            int group = d - '0';
            if (d is >= '0' and <= '9' && group < m.Groups.Count)
            {
                sb.Append(m.Groups[group].Value);
            }
            else if (!quiet)
            {
                // The original names itself after its class in this one message.
                io.Err.WriteLine($"s1kd-IcnCatalogTool: ERROR: Undefined reference in URI template: \\{d}");
            }
        }
        return sb.ToString();
    }
}
