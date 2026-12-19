// SPDX-License-Identifier: MIT

using System.Text;
using System.Xml;
using S1kdTools.IO;

namespace S1kdTools.Creation;

/// <summary>A <c>.defaults</c> file: its entries in file order (new-common.md §3).</summary>
public sealed class DefaultsFile
{
    private DefaultsFile(List<KeyValuePair<string, string>> entries) => Entries = entries;

    /// <summary>The entries, in file order (duplicates kept).</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Entries { get; }

    /// <summary>No entries.</summary>
    public static DefaultsFile Empty { get; } = new([]);

    /// <summary>The first value for <paramref name="key"/>, or null.</summary>
    public string? Get(string key)
    {
        foreach (var e in Entries)
            if (e.Key == key) return e.Value;
        return null;
    }

    /// <summary>The entries of a <c>.defaults</c> file's content (XML or text, as <see cref="Read"/>) — for project defaults that are not files.</summary>
    public static DefaultsFile Parse(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        return FromBytes(bytes);
    }

    /// <summary>Entries given directly (key, value), in order — project defaults as data.</summary>
    public static DefaultsFile FromEntries(IEnumerable<KeyValuePair<string, string>> entries) =>
        new((entries ?? throw new ArgumentNullException(nameof(entries))).ToList());

    /// <summary>
    /// Reads a file: as XML (element children of the root with <c>ident</c> and <c>value</c>) if it
    /// parses, else as text (key, whitespace, value = rest of line). A missing file gives no entries.
    /// </summary>
    public static DefaultsFile Read(IS1kdFileSystem fileSystem, string? path)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        if (path is null || !fileSystem.FileExists(path)) return Empty;
        byte[] bytes;
        try { bytes = fileSystem.ReadAllBytes(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Empty; }
        return FromBytes(bytes);
    }

    private static DefaultsFile FromBytes(byte[] bytes)
    {
        var entries = new List<KeyValuePair<string, string>>();
        if (ConfigText.TryParseXml(bytes) is { DocumentElement: { } root })
        {
            foreach (XmlNode n in root.ChildNodes)
            {
                if (n is XmlElement el && el.HasAttribute("ident") && el.HasAttribute("value"))
                    entries.Add(new(el.GetAttribute("ident"), el.GetAttribute("value")));
            }
            return new DefaultsFile(entries);
        }
        foreach (var line in ConfigText.Lines(bytes))
        {
            var (key, rest) = ConfigText.KeyAndRest(line);
            if (key.Length == 0 || rest.Length == 0) continue;
            entries.Add(new(key, rest));
        }
        return new DefaultsFile(entries);
    }

    /// <summary>
    /// The <c>.defaults</c> file a tool uses: <paramref name="explicitPath"/> if given (whether or not it
    /// exists), else the first <c>.defaults</c> in the file system's current directory or an ancestor, else null.
    /// </summary>
    public static string? Locate(IS1kdFileSystem fileSystem, string? explicitPath)
    {
        if (explicitPath is not null) return explicitPath;
        return Csdb.FindConfig(fileSystem, ".defaults", out var p) ? p : null;
    }
}

/// <summary>Shared helpers for the configuration text formats.</summary>
public static class ConfigText
{
    /// <summary>Parses bytes as XML, or null when they are not well-formed.</summary>
    public static XmlDocument? TryParseXml(byte[] bytes)
    {
        try
        {
            using var ms = new MemoryStream(bytes);
            return XmlUtils.ReadStream(ms);
        }
        catch (Exception e) when (e is XmlException or IOException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    /// <summary>The lines of a UTF-8 text (terminators removed).</summary>
    public static IEnumerable<string> Lines(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false), true);
        string? line;
        while ((line = reader.ReadLine()) is not null) yield return line;
    }

    /// <summary>The C locale's white space: space, TAB, CR, LF, VT, FF.</summary>
    internal static bool IsSpace(char c) => c is ' ' or '\t' or '\r' or '\n' or '\v' or '\f';

    /// <summary>The first whitespace-delimited token and the rest of the line after the whitespace following it.</summary>
    public static (string Key, string Tail) KeyAndRest(string line)
    {
        int i = 0;
        while (i < line.Length && IsSpace(line[i])) i++;
        int start = i;
        while (i < line.Length && !IsSpace(line[i])) i++;
        string key = line[start..i];
        while (i < line.Length && IsSpace(line[i])) i++;
        return (key, line[i..]);
    }

    /// <summary>Splits a line into whitespace-separated tokens.</summary>
    public static List<string> Tokens(string line)
    {
        var list = new List<string>();
        int i = 0;
        while (i < line.Length)
        {
            while (i < line.Length && IsSpace(line[i])) i++;
            int s = i;
            while (i < line.Length && !IsSpace(line[i])) i++;
            if (i > s) list.Add(line[s..i]);
        }
        return list;
    }
}

/// <summary>Language and country defaults (new-common.md §4): from the request, else the options (the CLI fills them from <c>LANG</c>).</summary>
public static class LocaleDefaults
{
    /// <summary>
    /// The language and country <c>LANG</c> gives, unprocessed: the part before the first <c>_</c> (or
    /// all of it), and the part between the first <c>_</c> and the next <c>.</c>. Empty parts are null.
    /// </summary>
    public static (string? Language, string? Country) FromLang(string? lang)
    {
        if (string.IsNullOrEmpty(lang)) return (null, null);
        int u = lang.IndexOf('_');
        string language = u < 0 ? lang : lang[..u];
        string? country = null;
        if (u >= 0)
        {
            string rest = lang[(u + 1)..];
            int dot = rest.IndexOf('.');
            country = dot < 0 ? rest : rest[..dot];
        }
        return (language.Length == 0 ? null : language, string.IsNullOrEmpty(country) ? null : country);
    }

    /// <summary>
    /// Fills a missing language/country as the <c>new*</c> tools do: from
    /// <see cref="S1kdToolsOptions.Language"/>/<see cref="S1kdToolsOptions.Country"/> (truncated to
    /// 3 and 2 characters), else <c>und</c>/<c>ZZ</c>; then lower-cases the language and upper-cases the country.
    /// </summary>
    public static (string Language, string Country) Resolve(string? language, string? country, S1kdToolsOptions? options)
    {
        if (string.IsNullOrEmpty(language) || string.IsNullOrEmpty(country))
        {
            string? l = string.IsNullOrEmpty(options?.Language) ? null : options.Language;
            string? c = string.IsNullOrEmpty(options?.Country) ? null : options.Country;
            if (string.IsNullOrEmpty(language)) language = l is null ? "und" : Truncate(l, 3);
            if (string.IsNullOrEmpty(country)) country = c is null ? "ZZ" : Truncate(c, 2);
        }
        return (language.ToLowerInvariant(), country.ToUpperInvariant());
    }

    /// <summary>The first <paramref name="n"/> characters.</summary>
    public static string Truncate(string s, int n) => s.Length <= n ? s : s[..n];
}

/// <summary>Issue dates (new-common.md §5).</summary>
public static class IssueDates
{
    /// <summary>Today's local date by the options' clock, as year, month, day strings (4, 2, 2 digits).</summary>
    public static (string Year, string Month, string Day) Today(S1kdToolsOptions? options)
    {
        var now = options.LocalNow();
        return (now.Year.ToString("D4"), now.Month.ToString("D2"), now.Day.ToString("D2"));
    }

    /// <summary>
    /// Split style: the value split at every <c>-</c>; at least (or, with <paramref name="exact"/>,
    /// exactly) three parts, each non-empty unless <paramref name="allowEmpty"/>; year cut to 4, month
    /// and day to 2 characters.
    /// </summary>
    public static bool TrySplit(string value, bool exact, bool allowEmpty, out (string Year, string Month, string Day) date)
    {
        date = default;
        var parts = value.Split('-');
        if (parts.Length < 3 || exact && parts.Length != 3) return false;
        if (!allowEmpty && (parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0)) return false;
        date = (LocaleDefaults.Truncate(parts[0], 4), LocaleDefaults.Truncate(parts[1], 2), LocaleDefaults.Truncate(parts[2], 2));
        return true;
    }

    /// <summary>
    /// scanf style (newcom): leading whitespace skipped; up to 4 non-whitespace characters, <c>-</c>, up
    /// to 2, <c>-</c>, up to 2.
    /// </summary>
    public static bool TryScanf(string value, out (string Year, string Month, string Day) date)
    {
        date = default;
        int i = 0;
        static bool Ws(char c) => c is ' ' or '\t' or '\r' or '\n' or '\v' or '\f';
        string? Field(int width)
        {
            while (i < value.Length && Ws(value[i])) i++;
            int s = i;
            while (i < value.Length && i - s < width && !Ws(value[i])) i++;
            return i > s ? value[s..i] : null;
        }
        bool Dash()
        {
            if (i < value.Length && value[i] == '-') { i++; return true; }
            return false;
        }
        string? y = Field(4);
        if (y is null || !Dash()) return false;
        string? m = Field(2);
        if (m is null || !Dash()) return false;
        string? d = Field(2);
        if (d is null) return false;
        date = (y, m, d);
        return true;
    }

    /// <summary>Sets <c>year</c>, <c>month</c>, <c>day</c> on an <c>issueDate</c> element.</summary>
    public static void Apply(XmlElement issueDate, (string Year, string Month, string Day) date)
    {
        issueDate.SetAttribute("year", date.Year);
        issueDate.SetAttribute("month", date.Month);
        issueDate.SetAttribute("day", date.Day);
    }
}
