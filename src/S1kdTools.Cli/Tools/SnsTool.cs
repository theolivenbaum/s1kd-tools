// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-sns</c>: organise data modules into a directory tree following the SNS of a BREX.</summary>
public sealed class SnsTool : Tool
{
    public override string Name => "sns";
    public override string Description => "Organize a CSDB into a directory structure based on an SNS.";
    public override string VersionLine => "s1kd-sns (s1kd-tools) 1.8.0";

    private const int ExitError = 2;
    private const int ExitBadBrex = 3;

    private const string Usage = """
        Usage: s1kd-sns [-D <dir>] [-d <dir>] [-cmnpsh?] [<BREX> ...]

        Options:
          -c, --copy          Copy files instead of linking.
          -D, --srcdir <dir>  Directory where DMs are stored. Default is current directory.
          -d, --outdir <dir>  Directory to organize DMs in to. Default is "SNS"
          -h, -?, --help      Show usage message.
          -m, --move          Move files instead of linking.
          -n, --only-code     Only use the SNS code to name directories.
          -p, --print         Print SNS instead of organizing.
          -s, --symlink       Use symbolic links.
          --version           Show version information.
          <BREX>              BREX data module to read SNS structure from.

        """;

    private enum Placement { HardLink, Copy, Move, Symlink }

    private sealed class SnsError(string message) : Exception(message);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        var placement = Placement.HardLink;
        bool onlyCode = false, print = false;
        string srcDir = Directory.GetCurrentDirectory();
        string outDir = "SNS";
        var operands = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-c": case "--copy": placement = Placement.Copy; break;
                case "-m": case "--move": placement = Placement.Move; break;
                case "-s": case "--symlink": placement = Placement.Symlink; break;
                case "-n": case "--only-code": onlyCode = true; break;
                case "-p": case "--print": print = true; break;
                case "-D":
                case "--srcdir":
                case "-d":
                case "--outdir":
                {
                    string letter = arg is "-D" or "--srcdir" ? "-D" : "-d";
                    if (i + 1 >= args.Count)
                    {
                        Error(io, $"{letter} requires an argument");
                        return ExitError;
                    }
                    string value = args[++i];
                    if (letter == "-D") srcDir = Path.GetFullPath(value);
                    else outDir = value;
                    break;
                }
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
                        return ExitError;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        if (operands.Count == 0) operands.Add("-");

        foreach (var path in operands)
        {
            XmlDocument brex;
            try
            {
                brex = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                Error(io, $"Could not read BREX data module: {path}");
                return ExitBadBrex;
            }

            if (brex.SelectSingleNode("//snsRules/snsDescr") is not XmlElement descr) continue;

            if (print)
            {
                var sb = new StringBuilder();
                Print(descr, -1, sb);
                io.Out.Write(sb.ToString());
                continue;
            }

            try
            {
                if (!Directory.Exists(outDir))
                {
                    MakeDir(outDir);
                    Build(descr, outDir, onlyCode);
                }
                Place(srcDir, outDir, placement);
            }
            catch (SnsError e)
            {
                Error(io, e.Message);
                return ExitError;
            }
        }

        return 0;
    }

    private static void Print(XmlElement element, int level, StringBuilder sb)
    {
        for (var c = element.FirstChild; c is not null; c = c.NextSibling)
        {
            if (c is not XmlElement e) continue;
            switch (e.Name)
            {
                case "snsCode":
                    sb.Append(' ', 4 * Math.Max(level, 0)).Append(e.InnerText);
                    break;
                case "snsTitle":
                    sb.Append(" - ").Append(e.InnerText).Append('\n');
                    break;
                default:
                    Print(e, level + 1, sb);
                    break;
            }
        }
    }

    private static void MakeDir(string path)
    {
        if (Directory.Exists(path)) return;
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new SnsError($"Cannot create directory {path}: {e.Message}");
        }
    }

    private static string CleanTitle(string title)
    {
        var sb = new StringBuilder(title.Length);
        foreach (char c in title) sb.Append(c is '/' or '<' or '>' or ':' or '"' or '\\' or '|' or '?' or '*' ? ' ' : c);
        return sb.ToString();
    }

    private static void Build(XmlElement container, string dir, bool onlyCode)
    {
        string current = dir;
        string? code = null;

        for (var c = container.FirstChild; c is not null; c = c.NextSibling)
        {
            if (c is not XmlElement e) continue;
            switch (e.Name)
            {
                case "snsCode":
                    code = e.InnerText;
                    current = dir + "/" + code;
                    MakeDir(current);
                    break;
                case "snsTitle":
                    if (onlyCode || code is null) break;
                    string renamed = dir + "/" + code + " - " + CleanTitle(e.InnerText);
                    if (renamed != current)
                    {
                        try
                        {
                            Directory.Move(current, renamed);
                        }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
                        {
                            throw new SnsError($"Cannot rename directory {current} to {renamed}: {ex.Message}");
                        }
                    }
                    current = renamed;
                    break;
                default:
                    Build(e, current, onlyCode);
                    break;
            }
        }
    }

    private static string? FindPrefixed(string dir, string prefix)
    {
        foreach (var sub in Directory.EnumerateDirectories(dir))
            if (Path.GetFileName(sub).StartsWith(prefix, StringComparison.Ordinal)) return sub;
        return null;
    }

    private static void Place(string srcDir, string outDir, Placement placement)
    {
        if (!Directory.Exists(srcDir)) return;

        foreach (var file in Directory.EnumerateFiles(srcDir).ToList())
        {
            string name = Path.GetFileName(file);
            if (!(name.StartsWith("DMC-", StringComparison.Ordinal) || name.StartsWith("DME-", StringComparison.Ordinal)) ||
                !name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase))
                continue;

            string[] fields = name[(name.IndexOf('-') + 1)..].Split('-');
            if (fields.Length < 5) continue;
            string sys = fields[2], sub = fields[3], assy = fields[4];
            if (sys.Length == 0 || assy.Length == 0 || sub.Length < 2) continue;

            string dest = outDir;
            foreach (var code in new[] { sys, sub[..1], sub.Substring(1, 1), assy })
            {
                var next = FindPrefixed(dest, code);
                if (next is null) break;
                dest = next;
            }

            string destFile = Path.Combine(dest, name);
            if (Path.GetFullPath(dest).TrimEnd('/') == Path.GetFullPath(srcDir).TrimEnd('/')) continue;

            try
            {
                if (File.Exists(destFile) || new FileInfo(destFile).LinkTarget is not null) File.Delete(destFile);
                switch (placement)
                {
                    case Placement.Move:
                        File.Move(file, destFile);
                        break;
                    case Placement.Symlink:
                        File.CreateSymbolicLink(destFile, Path.Combine(srcDir, name));
                        break;
                    default:
                        File.Copy(file, destFile);
                        break;
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new SnsError($"{e.Message}: {file} => {destFile}");
            }
        }
    }
}
