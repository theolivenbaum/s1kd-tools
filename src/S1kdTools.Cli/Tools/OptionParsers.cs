// SPDX-License-Identifier: MIT

namespace S1kdTools.Tools;

/// <summary>What one step of an option parser produced.</summary>
public enum ParsedKind
{
    /// <summary>A recognised option (short or long); <see cref="ParsedArg.Value"/> holds its argument if it takes one.</summary>
    Option,
    /// <summary>A non-option argument.</summary>
    Operand,
    /// <summary>An unrecognised option; <see cref="ParsedArg.Name"/> is the spelling to report.</summary>
    Unknown,
    /// <summary>An option that needs an argument and has none; <see cref="ParsedArg.Name"/> is the option's spelling.</summary>
    MissingArgument,
}

/// <summary>One parsed item.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Name">For an option: its canonical key (see <see cref="OptionSpec"/>). For an operand: the argument. For errors: the spelling to report.</param>
/// <param name="Value">The option's argument, or null.</param>
/// <param name="Spelling">How the option was written (<c>-x</c> or <c>--long</c>).</param>
public readonly record struct ParsedArg(ParsedKind Kind, string Name, string? Value = null, string? Spelling = null);

/// <summary>
/// The options a tool knows: short letters and long spellings, each mapped to a key, each with
/// or without an argument. The key is what <see cref="ParsedArg.Name"/> reports for a recognised
/// option, so a tool can switch on one name per option whichever spelling was used.
/// </summary>
public sealed class OptionSpec
{
    private readonly Dictionary<char, (string Key, bool HasArg)> _short = [];
    private readonly Dictionary<string, (string Key, bool HasArg)> _long = new(StringComparer.Ordinal);

    /// <summary>Adds an option. <paramref name="shortName"/> is a letter or <c>'\0'</c>; <paramref name="longNames"/> are spelled with their dashes.</summary>
    public OptionSpec Add(string key, char shortName, bool hasArg, params string[] longNames)
    {
        if (shortName != '\0') _short[shortName] = (key, hasArg);
        foreach (var l in longNames) _long[l] = (key, hasArg);
        return this;
    }

    /// <summary>Adds a short option whose key is <c>-x</c>, with optional long spellings.</summary>
    public OptionSpec Flag(char shortName, params string[] longNames) => Add("-" + shortName, shortName, false, longNames);

    /// <summary>Adds a short option with an argument whose key is <c>-x</c>, with optional long spellings.</summary>
    public OptionSpec Arg(char shortName, params string[] longNames) => Add("-" + shortName, shortName, true, longNames);

    /// <summary>Adds long-only spellings mapped to <paramref name="key"/>.</summary>
    public OptionSpec Long(string key, bool hasArg, params string[] longNames) => Add(key, '\0', hasArg, longNames);

    internal bool TryShort(char c, out (string Key, bool HasArg) o) => _short.TryGetValue(c, out o);
    internal bool TryLong(string s, out (string Key, bool HasArg) o) => _long.TryGetValue(s, out o);

    /// <summary>
    /// Matches each argument literally (<c>-x</c> or a long spelling); an option with an argument
    /// takes the next argument. Anything starting with <c>-</c>, longer than one character, that is
    /// not a spelling, is unknown (reported whole).
    /// </summary>
    public IEnumerable<ParsedArg> ParseLiteral(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            (string Key, bool HasArg) o;
            bool found = a.Length == 2 && a[0] == '-' && TryShort(a[1], out o) || TryLong(a, out o);
            if (found)
            {
                if (!o.HasArg) yield return new ParsedArg(ParsedKind.Option, o.Key, null, a);
                else if (i + 1 < args.Count) yield return new ParsedArg(ParsedKind.Option, o.Key, args[++i], a);
                else yield return new ParsedArg(ParsedKind.MissingArgument, o.Key, null, a);
            }
            else if (a.Length > 1 && a[0] == '-') yield return new ParsedArg(ParsedKind.Unknown, a, null, a);
            else yield return new ParsedArg(ParsedKind.Operand, a);
        }
    }

    /// <summary>
    /// getopt-style (cli.md §7.2): an argument starting with <c>--</c> is a long option, matched literally
    /// (an option with an argument takes the next argument; unknown → reported whole). Any other argument
    /// starting with <c>-</c> (not <c>-</c> itself) is a cluster of short letters, left to right; a letter
    /// that takes an argument takes the rest of the cluster, else the next argument. An unknown letter is
    /// reported as <c>-letter</c>, and the rest of its cluster is still parsed.
    /// </summary>
    public IEnumerable<ParsedArg> ParseGetopt(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            if (a.StartsWith("--", StringComparison.Ordinal))
            {
                if (TryLong(a, out var o))
                {
                    if (!o.HasArg) yield return new ParsedArg(ParsedKind.Option, o.Key, null, a);
                    else if (i + 1 < args.Count) yield return new ParsedArg(ParsedKind.Option, o.Key, args[++i], a);
                    else yield return new ParsedArg(ParsedKind.MissingArgument, o.Key, null, a);
                }
                else yield return new ParsedArg(ParsedKind.Unknown, a, null, a);
                continue;
            }
            if (a.Length < 2 || a[0] != '-')
            {
                yield return new ParsedArg(ParsedKind.Operand, a);
                continue;
            }
            for (int j = 1; j < a.Length; j++)
            {
                char c = a[j];
                string spelling = "-" + c;
                if (!TryShort(c, out var o))
                {
                    yield return new ParsedArg(ParsedKind.Unknown, spelling, null, spelling);
                    continue;
                }
                if (!o.HasArg)
                {
                    yield return new ParsedArg(ParsedKind.Option, o.Key, null, spelling);
                    continue;
                }
                if (j + 1 < a.Length) yield return new ParsedArg(ParsedKind.Option, o.Key, a[(j + 1)..], spelling);
                else if (i + 1 < args.Count) yield return new ParsedArg(ParsedKind.Option, o.Key, args[++i], spelling);
                else yield return new ParsedArg(ParsedKind.MissingArgument, o.Key, null, spelling);
                break;
            }
        }
    }

    /// <summary>
    /// Flag-cluster (cli.md §7.2): literal matching, except that an argument that is not a spelling,
    /// starts with <c>-</c> and is longer than two characters is a cluster when every letter is a
    /// short flag without an argument; the flags are produced left to right. Otherwise the whole
    /// argument is unknown.
    /// </summary>
    public IEnumerable<ParsedArg> ParseFlagCluster(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            (string Key, bool HasArg) o;
            bool found = a.Length == 2 && a[0] == '-' && TryShort(a[1], out o) || TryLong(a, out o);
            if (found)
            {
                if (!o.HasArg) yield return new ParsedArg(ParsedKind.Option, o.Key, null, a);
                else if (i + 1 < args.Count) yield return new ParsedArg(ParsedKind.Option, o.Key, args[++i], a);
                else yield return new ParsedArg(ParsedKind.MissingArgument, o.Key, null, a);
                continue;
            }
            if (a.Length > 2 && a[0] == '-' && !a.StartsWith("--", StringComparison.Ordinal)
                && a.Skip(1).All(c => TryShort(c, out var f) && !f.HasArg))
            {
                foreach (char c in a.AsSpan(1).ToArray())
                {
                    TryShort(c, out var f);
                    yield return new ParsedArg(ParsedKind.Option, f.Key, null, "-" + c);
                }
                continue;
            }
            if (a.Length > 1 && a[0] == '-') yield return new ParsedArg(ParsedKind.Unknown, a, null, a);
            else yield return new ParsedArg(ParsedKind.Operand, a);
        }
    }
}
