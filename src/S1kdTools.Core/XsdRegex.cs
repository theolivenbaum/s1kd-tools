// SPDX-License-Identifier: MIT

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace S1kdTools;

/// <summary>A pattern that is not an XML Schema regular expression (or uses a construct this translator cannot express).</summary>
public sealed class XsdRegexException(string message) : Exception(message);

/// <summary>
/// Regular expressions in the dialect of XML Schema Part 2 (Appendix F), as S1000D prescribes for BREX
/// <c>valueForm="pattern"</c> values (Issue 7 Chap 4.10.2.2 Para 2.1.3: "in accordance with REC-xmlschema-2"),
/// translated to .NET regular expressions. The pattern always matches the whole value; <c>^</c> and
/// <c>$</c> are ordinary characters; <c>.</c>, <c>\s</c>, <c>\w</c>, <c>\d</c>, <c>\i</c>, <c>\c</c> and their
/// complements have their XSD meanings; character-class subtraction (<c>[a-z-[aeiou]]</c>) is supported.
/// Constructs that XSD does not have (lazy quantifiers, groups with <c>?</c>, anchors, back-references,
/// <c>\b</c>, …) are rejected. One extension: <c>\ </c> (backslash-space) is a literal space, because the
/// S1000D-issued default BREX modules use it.
/// </summary>
public static class XsdRegex
{
    private static readonly ConcurrentDictionary<string, (Regex? Regex, string? Error)> Cache = new(StringComparer.Ordinal);

    /// <summary>Compiles <paramref name="pattern"/>; on failure <paramref name="error"/> says why.</summary>
    public static bool TryCompile(string pattern, out Regex? regex, out string? error)
    {
        var entry = Cache.GetOrAdd(pattern, p =>
        {
            try
            {
                return (Compile(p), null);
            }
            catch (XsdRegexException e)
            {
                return (null, e.Message);
            }
        });
        regex = entry.Regex;
        error = entry.Error;
        return regex is not null;
    }

    /// <summary>Whether <paramref name="value"/> as a whole matches the XSD pattern (throws <see cref="XsdRegexException"/>).</summary>
    public static bool IsMatch(string pattern, string value)
    {
        if (!TryCompile(pattern, out var regex, out var error)) throw new XsdRegexException(error!);
        return regex!.IsMatch(value);
    }

    /// <summary>Translates and compiles <paramref name="pattern"/> (throws <see cref="XsdRegexException"/>).</summary>
    public static Regex Compile(string pattern)
    {
        string body = Translate(pattern);
        try
        {
            return new Regex(@"\A(?:" + body + @")\z", RegexOptions.CultureInvariant);
        }
        catch (ArgumentException e)
        {
            throw new XsdRegexException(e.Message);
        }
    }

    /// <summary>The .NET equivalent of an XSD pattern, without the whole-value anchors.</summary>
    public static string Translate(string pattern) => new Parser(pattern).Run();

    // Multi-character escapes: the form used outside a class, and the fragment used inside one
    // (null where a complement cannot be written as a class fragment).
    private const string NameStart = @"\p{L}\p{Nl}_:";
    private const string NameChar = @"\p{L}\p{Nl}\p{Nd}\p{Mn}\p{Mc}\-._:\u00B7";
    private const string Space = @"\x20\t\n\r";

    private static (string Outside, string? Inside) MultiEscape(char c) => c switch
    {
        's' => ("[" + Space + "]", Space),
        'S' => ("[^" + Space + "]", @"\x00-\x08\x0B\x0C\x0E-\x1F\x21-\uFFFF"),
        'i' => ("[" + NameStart + "]", NameStart),
        'I' => ("[^" + NameStart + "]", null),
        'c' => ("[" + NameChar + "]", NameChar),
        'C' => ("[^" + NameChar + "]", null),
        'd' => (@"\p{Nd}", @"\p{Nd}"),
        'D' => (@"\P{Nd}", @"\P{Nd}"),
        // XSD \w is every character except punctuation, separators and "other".
        'w' => (@"[\p{L}\p{M}\p{N}\p{S}]", @"\p{L}\p{M}\p{N}\p{S}"),
        'W' => (@"[\p{P}\p{Z}\p{C}]", @"\p{P}\p{Z}\p{C}"),
        _ => throw new InvalidOperationException(),
    };

    private static readonly HashSet<string> Categories = new(StringComparer.Ordinal)
    {
        "L", "Lu", "Ll", "Lt", "Lm", "Lo", "M", "Mn", "Mc", "Me", "N", "Nd", "Nl", "No",
        "P", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po", "Z", "Zs", "Zl", "Zp",
        "S", "Sm", "Sc", "Sk", "So", "C", "Cc", "Cf", "Co", "Cn",
    };

    private static string Char(char c) => "\\u" + ((int)c).ToString("X4", CultureInfo.InvariantCulture);

    private sealed class Parser(string s)
    {
        private int _pos;
        private readonly StringBuilder _out = new();

        private XsdRegexException Fail(string what) =>
            new($"Invalid XML Schema regular expression '{s}' at position {_pos + 1}: {what}.");

        private bool End => _pos >= s.Length;
        private char Peek => s[_pos];

        public string Run()
        {
            RegExp();
            if (!End) throw Fail("unmatched ')'");
            return _out.ToString();
        }

        private void RegExp()
        {
            Branch();
            while (!End && Peek == '|')
            {
                _pos++;
                _out.Append('|');
                Branch();
            }
        }

        private void Branch()
        {
            while (!End && Peek != '|' && Peek != ')') Piece();
        }

        private void Piece()
        {
            Atom();
            if (End) return;
            char c = Peek;
            if (c is '?' or '*' or '+')
            {
                _pos++;
                _out.Append(c);
            }
            else if (c == '{')
            {
                _pos++;
                int min = Number() ?? throw Fail("a quantity must start with a number");
                int? max = min;
                bool open = false;
                if (!End && Peek == ',')
                {
                    _pos++;
                    max = Number();
                    open = max is null;
                }
                if (End || Peek != '}') throw Fail("unterminated quantifier");
                _pos++;
                if (max is not null && max < min) throw Fail("the quantifier's maximum is less than its minimum");
                _out.Append('{').Append(min.ToString(CultureInfo.InvariantCulture));
                if (open) _out.Append(',');
                else if (max != min) _out.Append(',').Append(max!.Value.ToString(CultureInfo.InvariantCulture));
                _out.Append('}');
            }
        }

        private int? Number()
        {
            int start = _pos;
            while (!End && Peek is >= '0' and <= '9') _pos++;
            if (_pos == start) return null;
            if (!int.TryParse(s.AsSpan(start, _pos - start), NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                throw Fail("quantity too large");
            return n;
        }

        private void Atom()
        {
            char c = Peek;
            switch (c)
            {
                case '(':
                    _pos++;
                    _out.Append("(?:");
                    RegExp();
                    if (End || Peek != ')') throw Fail("missing ')'");
                    _pos++;
                    _out.Append(')');
                    return;
                case '[':
                    _out.Append(CharClassExpr());
                    return;
                case '.':
                    _pos++;
                    _out.Append(@"[^\n\r]");
                    return;
                case '\\':
                    _pos++;
                    var (single, outside, _) = Escape();
                    _out.Append(single is { } ch ? Char(ch) : outside);
                    return;
                case '?' or '*' or '+' or '{':
                    throw Fail($"quantifier '{c}' does not follow an atom");
                case '}' or ']':
                    throw Fail($"'{c}' must be escaped");
            }
            _pos++;
            if (char.IsHighSurrogate(c) && !End && char.IsLowSurrogate(Peek))
            {
                _out.Append("(?:").Append(Char(c)).Append(Char(Peek)).Append(')');
                _pos++;
                return;
            }
            _out.Append(Char(c));
        }

        /// <summary>After a backslash: a single character, or a class (outside form and inside fragment).</summary>
        private (char? Single, string Outside, string? Inside) Escape()
        {
            if (End) throw Fail("'\\' at the end of the pattern");
            char c = s[_pos++];
            switch (c)
            {
                case 'n': return ('\n', "", null);
                case 'r': return ('\r', "", null);
                case 't': return ('\t', "", null);
                case '\\' or '|' or '.' or '?' or '*' or '+' or '(' or ')' or '{' or '}' or '-' or '[' or ']' or '^':
                    return (c, "", null);
                case ' ':
                    // Not an XSD escape, but the S1000D-issued default BREX modules write a space as "\ " in
                    // "(\ )+" (three patterns); accepted as a literal space so S1000D's own rules are checked.
                    return (' ', "", null);
                case 's' or 'S' or 'i' or 'I' or 'c' or 'C' or 'd' or 'D' or 'w' or 'W':
                    var (o, i) = MultiEscape(c);
                    return (null, o, i);
                case 'p' or 'P':
                    if (End || Peek != '{') throw Fail($"'\\{c}' must be followed by '{{'");
                    int close = s.IndexOf('}', _pos);
                    if (close < 0) throw Fail("unterminated character property");
                    string name = s.Substring(_pos + 1, close - _pos - 1);
                    bool block = name.StartsWith("Is", StringComparison.Ordinal) && name.Length > 2
                        && name.Skip(2).All(x => char.IsAsciiLetterOrDigit(x) || x == '-');
                    if (!Categories.Contains(name) && !block) throw Fail($"unknown character property '{name}'");
                    _pos = close + 1;
                    string esc = "\\" + c + "{" + name + "}";
                    return (null, esc, esc);
                default:
                    throw Fail($"'\\{c}' is not an XML Schema escape");
            }
        }

        /// <summary>A bracketed class starting at '['; returns its .NET form.</summary>
        private string CharClassExpr()
        {
            _pos++; // '['
            var sb = new StringBuilder("[");
            if (!End && Peek == '^')
            {
                _pos++;
                sb.Append('^');
            }
            int items = 0;
            while (true)
            {
                if (End) throw Fail("unterminated character class");
                char c = Peek;
                if (c == ']')
                {
                    if (items == 0) throw Fail("empty character class");
                    _pos++;
                    break;
                }
                if (c == '-' && items > 0 && _pos + 1 < s.Length && s[_pos + 1] == '[')
                {
                    _pos++;
                    string sub = CharClassExpr();
                    if (End || Peek != ']') throw Fail("a subtraction must end the character class");
                    _pos++;
                    sb.Append('-').Append(sub);
                    break;
                }
                if (c == '[') throw Fail("'[' must be escaped inside a character class");
                if (c == '-' && items > 0 && !(_pos + 1 < s.Length && s[_pos + 1] == ']'))
                    throw Fail("'-' must be escaped inside a character class");

                char? first;
                if (c == '\\')
                {
                    _pos++;
                    var (single, _, inside) = Escape();
                    if (single is null)
                    {
                        sb.Append(inside ?? throw Fail("this escape cannot be used inside a character class here"));
                        items++;
                        continue;
                    }
                    first = single;
                }
                else
                {
                    _pos++;
                    if (char.IsSurrogate(c)) throw Fail("characters outside the Basic Multilingual Plane are not supported in a class");
                    first = c;
                }
                items++;

                // A range?
                if (!End && Peek == '-' && _pos + 1 < s.Length && s[_pos + 1] != ']' && s[_pos + 1] != '[')
                {
                    _pos++;
                    char last;
                    if (Peek == '\\')
                    {
                        _pos++;
                        var (single, _, _) = Escape();
                        last = single ?? throw Fail("a range cannot end with a class escape");
                    }
                    else
                    {
                        last = s[_pos++];
                        if (last == '[') throw Fail("'[' must be escaped inside a character class");
                        if (char.IsSurrogate(last)) throw Fail("characters outside the Basic Multilingual Plane are not supported in a class");
                    }
                    if (last < first) throw Fail("range out of order");
                    sb.Append(Char(first.Value)).Append('-').Append(Char(last));
                }
                else sb.Append(Char(first.Value));
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
