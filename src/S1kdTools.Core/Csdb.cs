// SPDX-License-Identifier: MIT

using System.Globalization;

using S1kdTools.IO;

namespace S1kdTools;

/// <summary>CSDB naming conventions and S1000D value helpers.</summary>
public static class Csdb
{
    public const string DefaultsFileName = ".defaults";
    public const string DmTypesFileName = ".dmtypes";
    public const string FmTypesFileName = ".fmtypes";
    public const string IcnCatalogFileName = ".icncatalog";
    public const string AcronymsFileName = ".acronyms";
    public const string IndexFlagsFileName = ".indexflags";
    public const string BrexMapFileName = ".brexmap";
    public const string BrSeverityLevelsFileName = ".brseveritylevels";
    public const string UomFileName = ".uom";
    public const string UomDisplayFileName = ".uomdisplay";
    public const string ExternalPubsFileName = ".externalpubs";
    public const string DispTextFileName = ".disptext";

    private static bool IsXmlObject(string name, string prefix) =>
        name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".XML", StringComparison.OrdinalIgnoreCase);

    public static bool IsDataModule(string name) => IsXmlObject(name, "DMC-");
    public static bool IsPublicationModule(string name) => IsXmlObject(name, "PMC-");
    public static bool IsComment(string name) => IsXmlObject(name, "COM-");
    public static bool IsIcnMetadataFile(string name) => IsXmlObject(name, "IMF-");
    public static bool IsDataDispatchNote(string name) => IsXmlObject(name, "DDN-");
    public static bool IsDataManagementList(string name) => IsXmlObject(name, "DML-");
    public static bool IsIcn(string name) => name.StartsWith("ICN-", StringComparison.Ordinal);
    public static bool IsScormContentPackage(string name) => IsXmlObject(name, "SMC-") || IsXmlObject(name, "SME-");
    public static bool IsDataUpdateFile(string name) => IsXmlObject(name, "UPF-") || IsXmlObject(name, "UPE-");

    /// <summary>Prefix wildcard match: <c>?</c> matches any character, the rest case-insensitively.</summary>
    public static bool StrMatch(string pattern, string value)
    {
        for (int i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] == '?') continue;
            if (i >= value.Length) return false;
            if (char.ToLowerInvariant(pattern[i]) != char.ToLowerInvariant(value[i])) return false;
        }
        return true;
    }

    private static bool TryNumber(string s, out double d) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d);

    /// <summary>Whether <paramref name="value"/> lies in <paramref name="range"/> (<c>a~b</c>, inclusive, or one value).</summary>
    public static bool IsInRange(string value, string range)
    {
        int tilde = range.IndexOf('~');
        if (tilde < 0) return string.Equals(value, range, StringComparison.Ordinal);

        string first = range[..tilde];
        string last = range[(tilde + 1)..];

        if (TryNumber(first, out var f) && TryNumber(last, out var l) && TryNumber(value, out var v))
            return f <= v && v <= l;

        return string.CompareOrdinal(first, value) <= 0 && string.CompareOrdinal(value, last) <= 0;
    }

    /// <summary>Whether <paramref name="value"/> is in any member of the <c>|</c>-separated <paramref name="set"/>.</summary>
    public static bool IsInSet(string value, string set)
    {
        if (!set.Contains('|')) return IsInRange(value, set);
        foreach (var member in set.Split('|'))
            if (IsInRange(value, member)) return true;
        return false;
    }

    /// <summary>
    /// <see cref="IsInSet(string, string)"/> for a property of the declared S1000D <c>valueDataType</c>
    /// (<c>integer</c>, <c>real</c>, <c>boolean</c>, <c>string</c>; null = undeclared). Integer and real
    /// values are compared as numbers, so <c>007</c> equals <c>7</c> and <c>1.0</c> equals <c>1</c>
    /// (S1000D Chap 7.8 §2.2.1.2: values are tested according to the declared data type).
    /// </summary>
    public static bool IsInSet(string value, string set, string? dataType)
    {
        if (!IsNumericType(dataType)) return IsInSet(value, set);
        foreach (var member in set.Split('|'))
            if (IsInRange(value, member, dataType)) return true;
        return false;
    }

    /// <summary><see cref="IsInRange(string, string)"/> for a property of the declared <c>valueDataType</c>.</summary>
    public static bool IsInRange(string value, string range, string? dataType)
    {
        if (!IsNumericType(dataType) || range.Contains('~')) return IsInRange(value, range);
        if (TryDecimal(value, out var v) && TryDecimal(range, out var r)) return v == r;
        if (TryNumber(value, out var dv) && TryNumber(range, out var dr)) return dv == dr;
        return string.Equals(value, range, StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether two values/ranges/sets are written the same for the declared <c>valueDataType</c>:
    /// piece by piece, numbers compared as numbers for integer and real.
    /// </summary>
    public static bool ValuesEqual(string a, string b, string? dataType)
    {
        if (string.Equals(a, b, StringComparison.Ordinal)) return true;
        if (!IsNumericType(dataType)) return false;
        var pa = a.Split('|', '~');
        var pb = b.Split('|', '~');
        if (pa.Length != pb.Length) return false;
        for (int i = 0; i < pa.Length; i++)
        {
            if (!IsInRange(pa[i], pb[i], dataType)) return false;
        }
        // The separators must be in the same places.
        return a.Where(c => c is '|' or '~').SequenceEqual(b.Where(c => c is '|' or '~'));
    }

    /// <summary>
    /// Whether <paramref name="value"/> is lexically a value of the S1000D data type (Chap 3.9.5.3.1:
    /// boolean "true"/"false"; integer numeric without a decimal point; real numeric). A string or an
    /// undeclared type accepts anything.
    /// </summary>
    public static bool IsValidOfType(string value, string? dataType) => dataType switch
    {
        "boolean" => value is "true" or "false",
        "integer" => value.Length > 0 && value.All(c => char.IsAsciiDigit(c) || c is '+' or '-')
                     && TryDecimal(value, out _),
        "real" => TryDecimal(value, out _) || TryNumber(value, out _),
        _ => true,
    };

    private static bool IsNumericType(string? dataType) => dataType is "integer" or "real";

    private static bool TryDecimal(string s, out decimal d) =>
        decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d);

    /// <summary>Compares the base names of two paths, ordinal ignore-case.</summary>
    public static int CompareBaseName(string a, string b) =>
        string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);

    private static string CodeOf(string path)
    {
        string name = Path.GetFileName(path);
        int u = name.IndexOf('_');
        return u < 0 ? name : name[..u];
    }

    /// <summary>One path per object code: the last (latest) of each run of issues.</summary>
    public static List<string> ExtractLatestObjects(IReadOnlyList<string> files)
    {
        var result = new List<string>();
        string? previous = null;

        foreach (var file in files)
        {
            string code = CodeOf(file);
            if (previous is not null && result.Count > 0 && SameCode(previous, code))
                result[^1] = file;
            else
                result.Add(file);
            previous = code;
        }

        return result;
    }

    private static bool SameCode(string a, string b) =>
        a.Length == b.Length && string.Equals(a, b, StringComparison.Ordinal);

    /// <summary>The files that are not the latest issue of their code.</summary>
    public static List<string> RemoveLatestObjects(IReadOnlyList<string> files)
    {
        var result = new List<string>();

        for (int i = 0; i + 1 < files.Count; i++)
        {
            string name = Path.GetFileName(files[i]);
            if (name.Count(c => c == '_') < 2) continue;
            string code = CodeOf(files[i]);
            string next = Path.GetFileName(files[i + 1]);
            if (next.StartsWith(code, StringComparison.Ordinal)) result.Add(files[i]);
        }

        return result;
    }

    /// <summary>Whether a file name's in-work number is <c>00</c> (true when it cannot tell).</summary>
    public static bool IsOfficialIssue(string fileName)
    {
        string name = Path.GetFileName(fileName);
        int u = name.IndexOf('_');
        if (u < 0 || name.Length < u + 7 || name[u + 4] != '-') return true;
        return name[u + 5] == '0' && name[u + 6] == '0';
    }

    /// <summary>Finds <paramref name="name"/> in the start directory (default: the file system's current directory) or any ancestor.</summary>
    public static bool FindConfig(IS1kdFileSystem fileSystem, string name, out string path, string? startDir = null)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        string? dir = fileSystem.GetFullPath(startDir ?? fileSystem.CurrentDirectory);

        while (dir is not null)
        {
            string candidate = Path.Combine(dir, name);
            if (fileSystem.FileExists(candidate))
            {
                path = candidate;
                return true;
            }
            dir = Path.GetDirectoryName(dir);
        }

        path = name;
        return false;
    }
}
