// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.Creation;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary>s1kd-defaults: manage .defaults, .dmtypes and .fmtypes files (specs/tools/defaults.md).</summary>
public sealed class DefaultsTool : Tool
{
    public override string Name => "defaults";
    public override string Description => ".defaults, .dmtypes and .fmtypes files management tool.";
    public override string VersionLine => "defaults (4.0.0)";

    private const int ExitNoFile = 2, ExitBadArg = 2, ExitBadDir = 3;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Arg('b', "--brex").Flag('D', "--dmtypes").Flag('d', "--defaults").Flag('F', "--fmtypes")
        .Flag('f', "--overwrite").Flag('h', "--help").Flag('?').Flag('i', "--init").Flag('J', "--dump-brexmap")
        .Arg('j', "--brexmap").Arg('n', "--name").Arg('o', "--dir").Flag('s', "--sort").Flag('t', "--text")
        .Arg('v', "--value").Long("--version", false, "--version");

    private static readonly UTF8Encoding Utf8 = new(false);

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        ConfigKind? kind = null;
        string fileName = ".defaults";
        bool fileNameFixed = false, overwrite = false, init = false, sort = false, text = false;
        string? dir = null;
        XmlDocument? brex = null, brexMap = null;
        bool brexGiven = false, mapGiven = false;
        var user = new List<(string Name, string? Value)>();
        var files = new List<string>();

        foreach (var a in Spec.ParseGetopt(args))
        {
            switch (a.Kind)
            {
                case ParsedKind.Unknown:
                    if (a.Name.StartsWith("--", StringComparison.Ordinal))
                    {
                        files.Add(a.Name);
                        continue;
                    }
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
            void Kind(ConfigKind k, string name)
            {
                kind = k;
                if (!fileNameFixed)
                {
                    fileName = name;
                    fileNameFixed = true;
                }
            }
            switch (a.Name)
            {
                case "-h" or "-?": io.Out.Write(CreationHelp.Defaults); return 0;
                case "--version": io.Out.WriteLine(VersionLine); return 0;
                case "-J": io.Out.Write(Utf8.GetString(Templates.BrexMap)); return 0;
                case "-b":
                    if (!brexGiven)
                    {
                        brexGiven = true;
                        brex = ReadXml(v);
                    }
                    break;
                case "-j":
                    if (!mapGiven)
                    {
                        mapGiven = true;
                        brexMap = ReadXml(v);
                    }
                    break;
                case "-D": Kind(ConfigKind.DmTypes, ".dmtypes"); break;
                case "-d": Kind(ConfigKind.Defaults, ".defaults"); break;
                case "-F": Kind(ConfigKind.FmTypes, ".fmtypes"); break;
                case "-f": overwrite = true; break;
                case "-i": init = true; break;
                case "-n": user.Add((v, null)); break;
                case "-v":
                    if (user.Count > 0) user[^1] = (user[^1].Name, v);
                    break;
                case "-o": dir = v; break;
                case "-s": sort = true; break;
                case "-t": text = true; break;
            }
        }

        string? savedDir = null;
        if (dir is not null)
        {
            try
            {
                if (!Fs.DirectoryExists(dir)) Fs.CreateDirectory(dir);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Error(io, $"Could not create directory {dir}: {e.Message}");
                return ExitBadDir;
            }
            try
            {
                savedDir = Fs.CurrentDirectory;
                if (!Fs.DirectoryExists(dir)) throw new DirectoryNotFoundException($"Could not find a part of the path '{Fs.GetFullPath(dir)}'.");
                RunOptions = RunOptions with { FileSystem = Fs.WithCurrentDirectory(dir) };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Error(io, $"Could not change to directory {dir}: {e.Message}");
                return ExitBadDir;
            }
        }
        try
        {
            if (brex is not null && brexMap is null)
                brexMap = (Csdb.FindConfig(Fs, ".brexmap", out var bm) ? ReadXml(bm) : null) ?? ConfigText.TryParseXml(Templates.BrexMap);

            if (init) return Init(brex, brexMap, user, text, overwrite);

            int status = 0;
            if (files.Count == 0) files.Add(fileName);
            foreach (var f in files)
            {
                int rc = Process(io, f, kind, brex, brexMap, user, sort, text, overwrite);
                if (rc != 0) status = rc;
            }
            return status;
        }
        finally
        {
            if (savedDir is not null) RunOptions = io.Options;
        }
    }

    private XmlDocument? ReadXml(string path)
    {
        try { return Fs.FileExists(path) ? ConfigText.TryParseXml(Fs.ReadAllBytes(path)) : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private byte[]? ReadInput(string f, ToolIO io)
    {
        try
        {
            if (f == "-")
            {
                using var stdin = io.OpenStdin();
                using var ms = new MemoryStream();
                stdin.CopyTo(ms);
                return ms.ToArray();
            }
            return Fs.ReadAllBytes(f);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private int Process(ToolIO io, string f, ConfigKind? kind, XmlDocument? brex, XmlDocument? brexMap,
        List<(string Name, string? Value)> user, bool sort, bool text, bool overwrite)
    {
        if (kind is not null && (brex is null || kind == ConfigKind.FmTypes) && f != "-" && !Fs.FileExists(f))
        {
            Error(io, $"Could not open file: {f}");
            return ExitNoFile;
        }

        string output;
        if (kind is null)
        {
            var doc = DefaultsDocument(brex, brexMap, user, RunOptions);
            output = text ? ConfigConvert.ToText(doc, ConfigKind.Defaults) : ConfigConvert.ToXml(doc);
        }
        else
        {
            var k = kind.Value;
            bool derived = brex is not null && brexMap is not null && k != ConfigKind.FmTypes;
            XmlDocument doc;
            byte[] input = ReadInput(f, io) ?? [];
            XmlDocument? asXml = text && f != "-" ? ConfigText.TryParseXml(input) : null;
            if (asXml?.DocumentElement is not null)
            {
                doc = asXml;
                if (k == ConfigKind.Defaults) ConfigConvert.ApplyUserDefaults(doc, user);
            }
            else
            {
                if (derived) doc = ConfigConvert.FromBrex(k, brex!, brexMap!);
                else
                {
                    doc = ConfigConvert.ParseText(k, input);
                    if (sort) ConfigConvert.Sort(doc);
                    if (k == ConfigKind.Defaults) ConfigConvert.ApplyUserDefaults(doc, user);
                }
            }
            output = text ? ConfigConvert.ToText(doc, k) : ConfigConvert.ToXml(doc);
            if (text && output.Length == 0) return 0;
        }

        if (overwrite && f != "-") Fs.WriteAllBytes(f, Utf8.GetBytes(output));
        else io.Out.Write(output);
        return 0;
    }

    private static XmlDocument DefaultsDocument(XmlDocument? brex, XmlDocument? brexMap, List<(string Name, string? Value)> user, S1kdToolsOptions options)
    {
        if (brex is not null && brexMap is not null) return ConfigConvert.FromBrex(ConfigKind.Defaults, brex, brexMap);
        var doc = ConfigConvert.BuiltInDefaults(options);
        ConfigConvert.ApplyUserDefaults(doc, user);
        return doc;
    }

    private int Init(XmlDocument? brex, XmlDocument? brexMap, List<(string Name, string? Value)> user, bool text, bool overwrite)
    {
        void Put(string name, Func<byte[]> make)
        {
            if (overwrite || !Fs.FileExists(name)) Fs.WriteAllBytes(name, make());
        }
        bool derived = brex is not null && brexMap is not null;
        Put(".defaults", () =>
        {
            var doc = DefaultsDocument(brex, brexMap, user, RunOptions);
            return Utf8.GetBytes(text ? ConfigConvert.ToText(doc, ConfigKind.Defaults) : ConfigConvert.ToXml(doc));
        });
        Put(".dmtypes", () =>
        {
            if (!derived) return text ? Templates.DmTypesText : Templates.DmTypesXml;
            var doc = ConfigConvert.FromBrex(ConfigKind.DmTypes, brex!, brexMap!);
            return Utf8.GetBytes(text ? ConfigConvert.ToText(doc, ConfigKind.DmTypes) : ConfigConvert.ToXml(doc));
        });
        Put(".fmtypes", () => text ? Templates.FmTypesText : Templates.FmTypesXml);
        return 0;
    }
}
