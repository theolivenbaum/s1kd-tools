// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-addicn</c>: add ICN entity and notation declarations to an object.</summary>
public sealed class AddicnTool : Tool
{
    public override string Name => "addicn";
    public override string Description => "Add entity/notation declarations for an ICN.";
    public override string VersionLine => "s1kd-addicn (s1kd-tools) 1.5.1";

    private const int ExitBadOption = 2;

    private const string Usage = """
        Usage: s1kd-addicn [-o <file>] [-s <src>] [-fh?] <ICN>...

        Options:
          -F, --full-path     Include full ICN file path.
          -f, --overwrite     Overwrite source file.
          -h, -?, --help      Show help/usage message.
          -o, --out <file>    Output filename.
          -s, --source <src>  Source filename.
          --version           Show version information.
          <ICN>...            ICNs to add.

        """;

    private static readonly OptionSpec Spec = new OptionSpec()
        .Flag('F', "--full-path").Flag('f', "--overwrite").Flag('h', "--help").Flag('?')
        .Arg('o', "--out").Arg('s', "--source").Long("--version", false, "--version");

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        string src = "-";
        string? output = null;
        bool fullPath = false, overwrite = false;
        var icns = new List<string>();

        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            bool exact = a.Length == 2 && a[0] == '-' && Spec.TryShort(a[1], out var o) || Spec.TryLong(a, out o);
            if (exact)
            {
                string? value = null;
                if (o.HasArg)
                {
                    if (i + 1 >= args.Count) return MissingValue(io, a);
                    value = args[++i];
                }
                if (Apply(o.Key, value, io, ref src, ref output, ref fullPath, ref overwrite) is int code) return code;
                continue;
            }

            if (a.Length > 2 && a[0] == '-' && a[1] != '-')
            {
                // A cluster, left to right; a value letter takes the rest of it, or the next argument.
                for (int j = 1; j < a.Length; j++)
                {
                    if (!Spec.TryShort(a[j], out var f))
                    {
                        Error(io, $"Unknown option: {a}");
                        return ExitBadOption;
                    }
                    string? value = null;
                    if (f.HasArg)
                    {
                        if (j + 1 < a.Length) value = a[(j + 1)..];
                        else if (i + 1 < args.Count) value = args[++i];
                        else return MissingValue(io, "-" + a[j]);
                        j = a.Length;
                    }
                    if (Apply(f.Key, value, io, ref src, ref output, ref fullPath, ref overwrite) is int code) return code;
                }
                continue;
            }

            if (a.Length > 1 && a[0] == '-')
            {
                Error(io, $"Unknown option: {a}");
                return ExitBadOption;
            }
            icns.Add(a);
        }

        XmlDocument doc;
        try
        {
            doc = CliCommon.LoadXml(src, io);
        }
        catch (Exception e) when (CliCommon.IsReadError(e))
        {
            Error(io, $"Could not read {src}: {e.Message}");
            return 0;
        }

        foreach (string icn in icns)
        {
            try
            {
                Icn.AddIcn(doc, icn, fullPath);
            }
            catch (XmlException e)
            {
                // The original dies with an unhandled exception here (e.g. an ICN named "-"
                // is not a valid entity name); this build reports it.
                Error(io, $"Could not add ICN {icn}: {e.Message}");
                return ExitBadOption;
            }
        }

        if (overwrite && src != "-")
        {
            XmlUtils.SaveDoc(doc, Fs, src);
            return 0;
        }

        string text = doc.DocumentType is not null ? Icn.SerializeWithDtd(doc) : XmlUtils.ToXmlString(doc);
        if (output is not null)
            Fs.WriteAllText(output, text, new UTF8Encoding(false));
        else
        {
            io.Out.Write(text);
            io.Out.Write('\n');
        }
        return 0;
    }

    private int MissingValue(ToolIO io, string spelling)
    {
        Error(io, $"{spelling} requires an argument.");
        return ExitBadOption;
    }

    private int? Apply(string key, string? value, ToolIO io, ref string src, ref string? output, ref bool fullPath, ref bool overwrite)
    {
        switch (key)
        {
            case "-F": fullPath = true; break;
            case "-f": overwrite = true; break;
            case "-h" or "-?": io.Out.Write(Usage); return 0;
            case "-o": output = value; break;
            case "-s": src = value!; break;
            case "--version": io.Out.WriteLine(VersionLine); return 0;
        }
        return null;
    }
}
