// SPDX-License-Identifier: MIT

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-metadata</c>: view and edit S1000D metadata on CSDB objects.</summary>
public sealed class MetadataTool : Tool
{
    public override string Name => "metadata";
    public override string Description => "View and edit S1000D metadata on CSDB objects.";
    public override string VersionLine => "s1kd-metadata (s1kd-tools) 4.8.0";

    private const int ExitInvalidName = 1;
    private const int ExitInvalidValue = 2;
    private const int ExitMissingArgument = 2;
    private const int ExitNoData = 4;
    private const int ExitCannotEdit = 5;
    private const int ExitCannotRead = 7;
    private const int ExitConditionUnmet = 8;

    private const int NameWidth = 31;

    private const string Usage = """
        Usage: s1kd-metadata [options] [<object>...]

        Options:
          -0, --null               Use null-delimited fields.
          -c, --set <file>         Set metadata using definitions in <file> (- for stdin).
          -d, --date-format <fmt>  Format to use for printing dates.
          -E, --editable           Include only editable metadata when showing all.
          -e, --exec <cmd>         Execute <cmd> for each CSDB object.
          -F, --format <fmt>       Print a formatted line for each CSDB object.
          -f, --overwrite          Overwrite modules when editing metadata.
          -H, --info               List information on available metadata.
          -l, --list               Input is a list of filenames.
          -m, --matches <regex>    Use a pattern instead of a literal value (-v) with -w/-W.
          -n, --name <name>        Specific metadata name to view/edit.
          -q, --quiet              Quiet mode, do not show non-fatal errors.
          -T, --raw                Do not format columns in output.
          -t, --tab                Use tab-delimited fields.
          -v, --value <value>      The value to set or match.
          -W, --where-not <name>   Only list/edit objects where metadata <name> does not equal a value.
          -w, --where <name>       Only list/edit objects where metadata <name> equals a value.
              --version            Show version information.
          <object>                 CSDB object(s) to view/edit metadata on.

        """;

    private static readonly string[] FileKeys = ["path", "format", "modified"];

    private sealed class KeyArg(string name)
    {
        public string Name { get; } = name;
        public string? Value { get; set; }
    }

    private sealed class Condition(string name, bool negate)
    {
        public string Name { get; } = name;
        public bool Negate { get; } = negate;
        public string? Value { get; set; }
        public string? Regex { get; set; }
    }

    private sealed class Options
    {
        public readonly List<KeyArg> Keys = [];
        public readonly List<Condition> Conditions = [];
        public readonly List<string> Operands = [];
        public string Separator = "\n";
        public bool Raw;
        public bool EditableOnly;
        public bool Overwrite;
        public bool Info;
        public bool List;
        public bool Quiet;
        public string? DateFormat;
        public string? SetFile;
        public string? Exec;
        public string? Format;
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var o = new Options();
        object? lastTarget = null;

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];

            string? Next()
            {
                if (i + 1 >= args.Count) return null;
                return args[++i];
            }

            switch (arg)
            {
                case "-0":
                case "--null":
                    o.Separator = "\0";
                    break;
                case "-t":
                case "--tab":
                    o.Separator = "\t";
                    break;
                case "-T":
                case "--raw":
                    o.Raw = true;
                    break;
                case "-E":
                case "--editable":
                    o.EditableOnly = true;
                    break;
                case "-f":
                case "--overwrite":
                    o.Overwrite = true;
                    break;
                case "-H":
                case "--info":
                    o.Info = true;
                    break;
                case "-l":
                case "--list":
                    o.List = true;
                    break;
                case "-q":
                case "--quiet":
                    o.Quiet = true;
                    break;
                case "-h":
                case "-?":
                case "--help":
                    io.Out.Write(Usage);
                    return 0;
                case "--version":
                    io.Out.WriteLine(VersionLine);
                    return 0;
                case "-c":
                case "--set":
                case "-d":
                case "--date-format":
                case "-e":
                case "--exec":
                case "-F":
                case "--format":
                case "-m":
                case "--matches":
                case "-n":
                case "--name":
                case "-v":
                case "--value":
                case "-W":
                case "--where-not":
                case "-w":
                case "--where":
                {
                    string? value = Next();
                    if (value is null)
                    {
                        Error(io, $"{arg} requires an argument");
                        return ExitMissingArgument;
                    }

                    switch (arg)
                    {
                        case "-c" or "--set": o.SetFile = value; break;
                        case "-d" or "--date-format": o.DateFormat = value; break;
                        case "-e" or "--exec": o.Exec = value; break;
                        case "-F" or "--format": o.Format = value; break;
                        case "-m" or "--matches":
                            if (lastTarget is Condition mc) mc.Regex = value;
                            break;
                        case "-n" or "--name":
                        {
                            var key = new KeyArg(value);
                            o.Keys.Add(key);
                            lastTarget = key;
                            break;
                        }
                        case "-v" or "--value":
                            if (lastTarget is KeyArg k) k.Value = value;
                            else if (lastTarget is Condition c) c.Value = value;
                            break;
                        case "-W" or "--where-not":
                        case "-w" or "--where":
                        {
                            var cond = new Condition(value, arg is "-W" or "--where-not");
                            o.Conditions.Add(cond);
                            lastTarget = cond;
                            break;
                        }
                    }
                    break;
                }
                default:
                    if (arg.Length > 1 && arg[0] == '-')
                    {
                        io.Out.Write(Usage);
                        return 0;
                    }
                    o.Operands.Add(arg);
                    break;
            }
        }

        if (o.Info)
        {
            ShowInfo(o, io);
            return 0;
        }

        var files = new List<string>();
        if (o.List)
        {
            var lists = o.Operands.Count == 0 ? ["-"] : o.Operands;
            foreach (var list in lists)
            {
                var paths = CliCommon.ReadListFile(list, io);
                if (paths is null)
                {
                    Error(io, $"Could not read list file '{list}'.");
                    return ExitCannotRead;
                }
                files.AddRange(paths);
            }
        }
        else
        {
            files.AddRange(o.Operands.Count == 0 ? ["-"] : o.Operands);
        }

        int total = 0;
        foreach (var file in files) total += ProcessObject(file, o, io);
        return total;
    }

    // ----- -H -----

    private void ShowInfo(Options o, ToolIO io)
    {
        var names = o.Keys.Select(k => k.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var key in Metadata.Keys)
        {
            if (names.Count > 0 && !names.Contains(key.Name)) continue;
            if (o.EditableOnly && !key.Editable) continue;
            io.Out.Write(o.Raw ? key.Name + "\t" : key.Name.PadRight(NameWidth));
            io.Out.Write(key.Description);
            io.Out.Write('\n');
        }
    }

    // ----- one object -----

    private sealed class Subject
    {
        public required string Path { get; init; }
        public XmlDocument? Doc { get; init; }
        public bool IsIcn => Doc is null;
    }

    private int ProcessObject(string path, Options o, ToolIO io)
    {
        Subject subject;
        string baseName = System.IO.Path.GetFileName(path);

        if (path != "-" && Csdb.IsIcn(baseName))
        {
            subject = new Subject { Path = path };
        }
        else
        {
            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Error(io, $"Could not read {path}: {e.Message}");
                return ExitCannotRead;
            }
            subject = new Subject { Path = path, Doc = doc };
        }

        foreach (var condition in o.Conditions)
            if (!Holds(subject, condition, o)) return ExitConditionUnmet;

        if (o.Exec is not null)
        {
            int status = CliCommon.Shell(o.Exec.Replace("{}", path), io) == 0 ? 0 : 1;
            // With -F as well, the oracle ends the object's (empty) formatted line after the command's output.
            if (o.Format is not null) io.Out.Write('\n');
            return status;
        }

        if (o.Format is not null)
        {
            PrintFormat(subject, o, io);
            return 0;
        }

        bool edit = o.Keys.Any(k => k.Value is not null) || (o.SetFile is not null && o.Keys.Count == 0);

        if (edit) return Edit(subject, o, io);

        if (o.Keys.Count == 0)
        {
            ShowAll(subject, o, io);
            return 0;
        }

        int code = 0;
        foreach (var key in o.Keys)
        {
            code = ShowKey(subject, key.Name, o, io);
            io.Out.Write(o.Separator);
        }
        if (o.Separator != "\n") io.Out.Write('\n');
        return code;
    }

    private void NonFatal(ToolIO io, Options o, string text)
    {
        if (!o.Quiet) Error(io, text);
    }

    /// <summary>The value of a key on a subject; null with an exit code when there is none.</summary>
    private string? ValueOf(Subject s, string name, Options o, out int code)
    {
        code = 0;

        if (s.IsIcn)
        {
            if (name is "path" or "format" or "modified") return FileValue(s, name, o, Fs, RunOptions.GetClock());
            if (!Metadata.IcnKeys.Contains(name))
            {
                code = ExitInvalidName;
                return null;
            }
            string? v = Metadata.GetIcn(s.Path, name);
            if (v is null) code = ExitNoData;
            return v;
        }

        if (FileKeys.Contains(name)) return FileValue(s, name, o, Fs, RunOptions.GetClock());

        if (!Metadata.IsKnown(name))
        {
            code = ExitInvalidName;
            return null;
        }

        if (!Metadata.HasNode(s.Doc!, name))
        {
            code = ExitNoData;
            return null;
        }

        return Metadata.Get(s.Doc!, name, o.DateFormat) ?? "";
    }

    private static string FileValue(Subject s, string name, Options o, IS1kdFileSystem fs, TimeProvider clock) => name switch
    {
        "path" => s.Path,
        "format" => s.Path == "-" ? "" : System.IO.Path.GetExtension(s.Path).TrimStart('.'),
        _ => Metadata.Strftime(o.DateFormat ?? Metadata.DefaultDateFormat, TimeZoneInfo.ConvertTime(fs.GetLastWriteTime(s.Path), clock.LocalTimeZone).DateTime),
    };

    /// <summary>Prints a key's value (no separator); on error prints the message and one separator.</summary>
    private int ShowKey(Subject s, string name, Options o, ToolIO io)
    {
        string? value = ValueOf(s, name, o, out int code);
        if (value is not null)
        {
            io.Out.Write(value);
            return 0;
        }

        ReportShowError(name, code, o, io);
        io.Out.Write(o.Separator);
        return code;
    }

    private void ReportShowError(string name, int code, Options o, ToolIO io)
    {
        if (code == ExitInvalidName) NonFatal(io, o, $"Invalid metadata name: {name}");
        else NonFatal(io, o, $"Data has no metadata: {name}");
    }

    private void ShowAll(Subject s, Options o, ToolIO io)
    {
        var rows = new List<(string Name, string Value)>();

        if (s.IsIcn)
        {
            foreach (var key in Metadata.IcnKeys)
                if (Metadata.GetIcn(s.Path, key) is { } v) rows.Add((key, v));
        }
        else
        {
            foreach (var key in Metadata.Keys)
            {
                if (o.EditableOnly && !key.Editable) continue;
                if (!Metadata.HasNode(s.Doc!, key.Name)) continue;
                rows.Add((key.Name, Metadata.Get(s.Doc!, key.Name, o.DateFormat) ?? ""));
            }
        }

        if (o.Separator != "\n")
        {
            foreach (var (_, value) in rows) io.Out.Write(value + o.Separator);
            io.Out.Write('\n');
            return;
        }

        foreach (var (name, value) in rows)
        {
            io.Out.Write(o.Raw ? name + "\t" : name.PadRight(NameWidth));
            io.Out.Write(value);
            io.Out.Write('\n');
        }
    }

    // ----- conditions -----

    private bool Holds(Subject s, Condition c, Options o)
    {
        string? content;

        if (s.IsIcn)
        {
            content = Metadata.GetIcn(s.Path, c.Name);
        }
        else if (FileKeys.Contains(c.Name))
        {
            content = FileValue(s, c.Name, o, Fs, RunOptions.GetClock());
        }
        else
        {
            if (!Metadata.IsKnown(c.Name)) return false;
            content = Metadata.GetConditionContent(s.Doc!, c.Name, o.DateFormat);
        }

        bool matched;
        if (content is null) matched = false;
        else if (c.Regex is not null) matched = FullMatch(c.Regex, content);
        else if (c.Value is not null) matched = content == c.Value;
        else matched = true;

        return c.Negate ? !matched : matched;
    }

    private static bool FullMatch(string pattern, string content)
    {
        try
        {
            return Regex.IsMatch(content, "^(?:" + pattern + ")$");
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    // ----- -F -----

    private void PrintFormat(Subject s, Options o, ToolIO io)
    {
        string fmt = o.Format!;
        var sb = new StringBuilder();

        for (int i = 0; i < fmt.Length; i++)
        {
            char c = fmt[i];

            if (c == '%')
            {
                if (i + 1 < fmt.Length && fmt[i + 1] == '%')
                {
                    sb.Append('%');
                    i++;
                    continue;
                }

                int end = fmt.IndexOf('%', i + 1);
                if (end < 0) break;

                string name = fmt[(i + 1)..end];
                string? value = ValueOf(s, name, o, out int code);
                if (value is not null) sb.Append(value);
                else
                {
                    io.Out.Write(sb.ToString());
                    sb.Clear();
                    ReportShowError(name, code, o, io);
                }
                i = end;
                continue;
            }

            if (c == '\\' && i + 1 < fmt.Length && (fmt[i + 1] == 'n' || fmt[i + 1] == 't'))
            {
                sb.Append(fmt[i + 1] == 'n' ? '\n' : '\t');
                i++;
                continue;
            }

            sb.Append(c);
        }

        sb.Append('\n');
        io.Out.Write(sb.ToString());
    }

    // ----- editing -----

    private int Edit(Subject s, Options o, ToolIO io)
    {
        if (s.IsIcn)
        {
            int icnCode = 0;
            for (int i = 0; i < o.Keys.Count; i++)
            {
                var key = o.Keys[i];
                if (key.Value is not null)
                {
                    NonFatal(io, o, $"Cannot edit metadata: {key.Name}");
                    icnCode = ExitCannotEdit;
                }
                else
                {
                    icnCode = ShowKey(s, key.Name, o, io);
                    if (i < o.Keys.Count - 1) io.Out.Write(o.Separator);
                }
            }
            return icnCode;
        }

        var doc = s.Doc!;

        if (o.SetFile is not null)
        {
            List<(string Name, string Value)> defs;
            try
            {
                defs = ReadDefinitions(o.SetFile, io);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Error(io, $"Could not read {o.SetFile}: {e.Message}");
                return ExitCannotRead;
            }

            foreach (var (name, value) in defs)
                if (Metadata.IsKnown(name)) Metadata.Set(doc, name, value);
        }

        int code = 0;
        for (int i = 0; i < o.Keys.Count; i++)
        {
            var key = o.Keys[i];

            if (key.Value is null)
            {
                code = ShowKey(s, key.Name, o, io);
                if (i < o.Keys.Count - 1) io.Out.Write(o.Separator);
                continue;
            }

            if (!Metadata.IsKnown(key.Name))
            {
                NonFatal(io, o, $"Cannot edit metadata: {key.Name}");
                code = ExitInvalidName;
                continue;
            }

            switch (Metadata.SetDetailed(doc, key.Name, key.Value))
            {
                case Metadata.SetResult.Applied:
                    code = 0;
                    break;
                case Metadata.SetResult.InvalidValue:
                    NonFatal(io, o, $"Invalid value for {key.Name}: {key.Value}");
                    code = ExitInvalidValue;
                    break;
                default:
                    NonFatal(io, o, $"Cannot edit metadata: {key.Name}");
                    code = ExitCannotEdit;
                    break;
            }
        }

        if (code != 0) return code;

        if (o.Overwrite && s.Path != "-")
        {
            XmlUtils.SaveDoc(doc, Fs, s.Path);
        }
        else
        {
            CliCommon.WriteXml(io.Out, doc);
            io.Out.Write('\n');
        }

        return 0;
    }

    private List<(string, string)> ReadDefinitions(string file, ToolIO io)
    {
        string text;
        if (file == "-")
        {
            using var stdin = io.StdinText();
            text = stdin.ReadToEnd();
        }
        else
        {
            text = Fs.ReadAllText(file);
        }

        var defs = new List<(string, string)>();
        foreach (var raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            int ws = line.IndexOfAny([' ', '\t']);
            if (ws < 0) continue;
            string name = line[..ws];
            int start = ws;
            while (start < line.Length && (line[start] == ' ' || line[start] == '\t')) start++;
            defs.Add((name, line[start..]));
        }
        return defs;
    }
}
