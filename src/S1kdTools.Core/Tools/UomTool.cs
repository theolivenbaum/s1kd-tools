// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using System.Xml;

using S1kdTools.IO;

namespace S1kdTools.Tools;

/// <summary><c>s1kd-uom</c>: convert and preformat units of measure in quantity data.</summary>
public sealed class UomTool : Tool
{
    public override string Name => "uom";
    public override string Description => "Convert units of measure in quantity data.";
    public override string VersionLine => "s1kd-uom (s1kd-tools) 1.20.0";

    private const int ExitBadOption = 2;
    private const string DuplicateElement = "s1kd-uom_DUPLICATE";
    private const string DefaultFormat = "0.##";

    private const string Usage = """
        Usage: s1kd-uom [-dflqv,.h?] [-D <fmt>] [-F <fmt>] [-u <uom> -t <uom> [-e <expr>] [-F <fmt>] ...] [-p <fmt> [-P <path>]] [-s <name>|-S <path> ...] [-U <path>] [<object>...]

          -D, --duplicate-format <fmt>  Custom format for duplicate quantities (-d).
          -d, --duplicate               Include conversions as duplicate quantities in parenthesis.
          -e, --formula <expr>          Specify formula for a conversion.
          -F, --format <fmt>            Number format for converted values.
          -f, --overwrite               Overwrite input objects.
          -h, -?, --help                Show help/usage message.
          -l, --list                    Treat input as list of CSDB objects.
          -P, --uomdisplay <path>       Use custom UOM display file.
          -p, --preformat <fmt>         Preformat quantity data.
          -q, --quiet                   Quiet mode.
          -S, --set <path>              Apply a custom set of conversions.
          -s, --preset <name>           Apply a predefined set of conversions.
          -t, --to <uom>                UOM to convert to.
          -U, --uom <path>              Use custom .uom file.
          -u, --from <uom>              UOM to convert from.
          -v, --verbose                 Verbose output.
          -,, --dump-uom                Dump default .uom file.
          -., --dump-uomdisplay         Dump default UOM preformatting file.
          --version                     Show version information.
          <object>                      CSDB object to convert quantities in.

        """;

    private const string ConversionSyntax = "Unit conversions must be specified as: -u <uom> -t <uom> [-e <expr>] [-F <fmt>]";

    /// <summary>The built-in presets (from → to; no formulas). Beyond the oracle's lists, a preset that
    /// converts an absolute temperature also converts the matching temperature difference and
    /// per-degree unit (review F07: those units now have their own linear formulas).</summary>
    private static readonly Dictionary<string, (string From, string To)[]> Presets = new(StringComparer.Ordinal)
    {
        ["SI"] =
        [
            ("degF", "degC"), ("ddegF", "ddegC"), ("1/degF", "1/degC"), ("ft", "m"), ("ft2", "m2"), ("ft3", "m3"), ("in", "cm"), ("in2", "cm2"), ("in3", "cm3"),
            ("in4", "cm4"), ("lbm", "kg"), ("mi", "km"), ("mi/h", "km/h"), ("mi2", "km2"), ("mi3", "km3"),
            ("lbf.ft", "N.m"), ("lbf.in", "N.m"), ("lbf/ft", "N/m"), ("lbf/in", "N/m"), ("tonUK", "kg"),
            ("tonUS", "kg"), ("yd", "m"), ("yd2", "m2"), ("yd3", "m3"),
        ],
        ["US"] =
        [
            ("cm", "in"), ("cm2", "in2"), ("cm3", "in3"), ("cm4", "in4"), ("degC", "degF"), ("ddegC", "ddegF"), ("1/degC", "1/degF"), ("kg", "lbm"), ("km", "mi"),
            ("km2", "mi2"), ("km3", "mi3"), ("km/h", "mi/h"), ("L", "galUS"), ("m", "ft"), ("m2", "ft2"), ("m3", "ft3"),
            ("mm", "in"), ("mm2", "in2"), ("mm3", "in3"), ("N.m", "lbf.ft"), ("N/m", "lbf/ft"),
        ],
        ["imperial"] =
        [
            ("cm", "in"), ("cm2", "in2"), ("cm3", "in3"), ("cm4", "in4"), ("degC", "degF"), ("ddegC", "ddegF"), ("1/degC", "1/degF"), ("kg", "lbm"), ("km", "mi"),
            ("km/h", "mi/h"), ("L", "galUK"), ("m", "ft"), ("m2", "ft2"), ("m3", "ft3"), ("mm", "in"), ("mm2", "in2"),
            ("mm3", "in3"), ("N.m", "lbf.ft"), ("N/m", "lbf/ft"),
        ],
    };

    private sealed class Request(string from)
    {
        public string From { get; } = from;
        public string? To, Formula, Format;
        public bool Consumed;
    }

    protected override int Execute(IReadOnlyList<string> args, ToolIO io)
    {
        bool duplicate = false, overwrite = false, list = false, dumpUom = false, dumpDisplay = false;
        int verbosity = 1;
        string? duplicateFormat = null, globalFormat = null, displayPath = null, uomPath = null, preformat = null;
        var requests = new List<Request>();
        Request? current = null;
        var operands = new List<string>();
        var warnings = new List<string>();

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
                case "-D":
                case "--duplicate-format":
                {
                    if (!Value("-D", out var v)) return ExitBadOption;
                    duplicateFormat ??= v;
                    duplicate = true;
                    break;
                }
                case "-d": case "--duplicate": duplicate = true; break;
                case "-e":
                case "--formula":
                {
                    if (!Value("-e", out var v)) return ExitBadOption;
                    if (current is null)
                    {
                        if (verbosity >= 1) Error(io, "-e: " + ConversionSyntax);
                        return ExitBadOption;
                    }
                    current.Formula = v;
                    break;
                }
                case "-F":
                case "--format":
                {
                    if (!Value("-F", out var v)) return ExitBadOption;
                    if (current is null) globalFormat = v;
                    else current.Format = v;
                    break;
                }
                case "-f": case "--overwrite": overwrite = true; break;
                case "-l": case "--list": list = true; break;
                case "-P":
                case "--uomdisplay":
                {
                    if (!Value("-P", out var v)) return ExitBadOption;
                    displayPath = v;
                    break;
                }
                case "-p":
                case "--preformat":
                {
                    if (!Value("-p", out var v)) return ExitBadOption;
                    preformat = v;
                    break;
                }
                case "-q": case "--quiet": verbosity--; break;
                case "-v": case "--verbose": verbosity++; break;
                case "-S":
                case "--set":
                {
                    if (!Value("-S", out var v)) return ExitBadOption;
                    XmlDocument? set = null;
                    try { set = XmlUtils.ReadDoc(Fs, v); }
                    catch (Exception e) when (CliCommon.IsReadError(e)) { }
                    if (set?.DocumentElement is { } root) AddSet(root, requests);
                    else if (verbosity >= 1) Warning(io, $"Could not read set of conversions: {v}");
                    break;
                }
                case "-s":
                case "--preset":
                {
                    if (!Value("-s", out var v)) return ExitBadOption;
                    if (Presets.TryGetValue(v, out var preset))
                    {
                        foreach (var (from, to) in preset) requests.Add(new Request(from) { To = to });
                    }
                    else if (verbosity >= 1)
                    {
                        Warning(io, $"No such preset: {v}.");
                    }
                    break;
                }
                case "-t":
                case "--to":
                {
                    if (!Value("-t", out var v)) return ExitBadOption;
                    if (current is null)
                    {
                        if (verbosity >= 1) Error(io, "-t: " + ConversionSyntax);
                        return ExitBadOption;
                    }
                    current.To = v;
                    break;
                }
                case "-U":
                case "--uom":
                {
                    if (!Value("-U", out var v)) return ExitBadOption;
                    uomPath = v;
                    break;
                }
                case "-u":
                case "--from":
                {
                    if (!Value("-u", out var v)) return ExitBadOption;
                    current = new Request(v);
                    requests.Add(current);
                    break;
                }
                case "-,": case "--dump-uom": dumpUom = true; break;
                case "-.": case "--dump-uomdisplay": dumpDisplay = true; break;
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
                        return ExitBadOption;
                    }
                    operands.Add(arg);
                    break;
            }
        }

        if (dumpUom)
        {
            var builtin = EmbeddedResources.LoadXml("uom/uom.xml");
            if (requests.Count > 0) Narrow(builtin, requests, verbosity, io);
            CliCommon.WriteXml(io.Out, builtin);
            io.Out.Write('\n');
            return 0;
        }
        if (dumpDisplay)
        {
            CliCommon.WriteXml(io.Out, EmbeddedResources.LoadXml("uom/uomdisplay.xml"));
            io.Out.Write('\n');
            return 0;
        }

        var table = LoadConfig(uomPath, Csdb.UomFileName, "uom/uom.xml");
        if (requests.Count > 0) Narrow(table, requests, verbosity, io);
        var display = preformat is null ? null : LoadConfig(displayPath, Csdb.UomDisplayFileName, "uom/uomdisplay.xml");

        var converter = new Converter(table, globalFormat ?? DefaultFormat);
        (string Prefix, string Postfix) affixes = duplicateFormat is null ? (" (", ")") : SplitDuplicateFormat(duplicateFormat);

        var paths = new List<string>();
        if (list)
        {
            foreach (var listFile in operands.Count == 0 ? ["-"] : operands)
            {
                var listed = ReadList(listFile, io);
                if (listed is null)
                {
                    if (verbosity >= 1) Warning(io, $"Could not read list: {listFile}");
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

        foreach (var path in paths)
        {
            if (verbosity >= 2) Info(io, $"Converting units in {path}...");

            XmlDocument doc;
            try
            {
                doc = CliCommon.LoadXml(path, io);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                continue;
            }

            if (duplicate) Duplicate(doc, converter, affixes);
            else if (doc.DocumentElement is { } root) converter.Convert(root);

            if (display is not null) Preformat(doc, display, preformat!);

            if (overwrite && path != "-")
            {
                XmlUtils.SaveDoc(doc, Fs, path);
            }
            else
            {
                CliCommon.WriteXml(io.Out, doc);
                io.Out.Write('\n');
            }
        }

        return 0;
    }

    private List<string>? ReadList(string path, ToolIO io)
    {
        try
        {
            using TextReader reader = path == "-" ? io.StdinText() : new StreamReader(Fs.OpenRead(path), new UTF8Encoding(false));
            var paths = new List<string>();
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                string p = line.TrimEnd('\t', '\r', '\n');
                if (p.Length > 0) paths.Add(p);
            }
            return paths;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private XmlDocument LoadConfig(string? explicitPath, string configName, string resource)
    {
        string? path = explicitPath;
        if (path is null && Csdb.FindConfig(Fs, configName, out var found)) path = found;
        if (path is not null)
        {
            try
            {
                return XmlUtils.ReadDoc(Fs, path);
            }
            catch (Exception e) when (CliCommon.IsReadError(e))
            {
                // Falls back to the built-in table.
            }
        }
        return EmbeddedResources.LoadXml(resource);
    }

    private static void AddSet(XmlElement root, List<Request> requests)
    {
        foreach (XmlNode c in root.ChildNodes)
        {
            if (c is not XmlElement e || e.Name != "convert") continue;
            requests.Add(new Request(e.GetAttribute("from"))
            {
                To = e.HasAttribute("to") ? e.GetAttribute("to") : null,
                Formula = e.HasAttribute("formula") ? e.GetAttribute("formula") : null,
                Format = e.HasAttribute("format") ? e.GetAttribute("format") : null,
            });
        }
    }

    /// <summary>Keeps only the rules that were requested, applying the requests' formulas and formats.</summary>
    private void Narrow(XmlDocument table, List<Request> requests, int verbosity, ToolIO io)
    {
        var root = table.DocumentElement;
        if (root is null) return;

        foreach (var r in requests) r.Consumed = false;

        foreach (var child in root.ChildNodes.Cast<XmlNode>().ToList())
        {
            if (child is not XmlElement rule || rule.Name != "convert")
            {
                root.RemoveChild(child);
                continue;
            }

            string from = rule.GetAttribute("from"), to = rule.GetAttribute("to");
            var request = requests.FirstOrDefault(r => !r.Consumed && r.From == from && (r.To ?? r.From) == to);
            if (request is null)
            {
                root.RemoveChild(rule);
                continue;
            }

            request.Consumed = true;
            if (request.Formula is not null) rule.SetAttribute("formula", request.Formula);
            if (request.Format is not null) rule.SetAttribute("format", request.Format);
        }

        foreach (var r in requests.Where(r => !r.Consumed))
        {
            if (r.Formula is not null)
            {
                var rule = table.CreateElement("convert");
                rule.SetAttribute("from", r.From);
                rule.SetAttribute("to", r.To ?? r.From);
                rule.SetAttribute("formula", r.Formula);
                if (r.Format is not null) rule.SetAttribute("format", r.Format);
                root.AppendChild(rule);
            }
            else if (verbosity >= 1)
            {
                Warning(io, r.To is null ? $"No target UOM given for {r.From}." : $"No conversion defined for {r.From} -> {r.To}.");
            }
        }
    }

    private static (string, string) SplitDuplicateFormat(string format)
    {
        int pct = format.IndexOf('%');
        if (pct < 0) return (Unescape(format), "");
        string after = pct + 2 <= format.Length ? format[(pct + 2)..] : "";
        return (Unescape(format[..pct]), Unescape(after));
    }

    private static string Unescape(string s)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                char c = s[++i];
                sb.Append(c switch { 'n' => '\n', 't' => '\t', _ => c });
            }
            else
            {
                sb.Append(s[i]);
            }
        }
        return sb.ToString();
    }

    private static List<XmlElement> OutermostQuantities(XmlNode root) =>
        root.SelectNodes("//quantity[not(ancestor::quantity)]")!.Cast<XmlElement>().ToList();

    private static void Duplicate(XmlDocument doc, Converter converter, (string Prefix, string Postfix) affixes)
    {
        foreach (var quantity in OutermostQuantities(doc))
        {
            var copy = (XmlElement)quantity.CloneNode(true);
            if (!converter.Convert(copy)) continue;

            var wrapper = doc.CreateElement(DuplicateElement);
            if (affixes.Prefix.Length > 0) wrapper.AppendChild(doc.CreateTextNode(affixes.Prefix));
            wrapper.AppendChild(copy);
            if (affixes.Postfix.Length > 0) wrapper.AppendChild(doc.CreateTextNode(affixes.Postfix));
            quantity.ParentNode!.InsertAfter(wrapper, quantity);
        }
    }

    // ---- conversion ---------------------------------------------------------------

    private sealed class Converter
    {
        private readonly Dictionary<string, XmlElement> _rules = new(StringComparer.Ordinal);
        private readonly string _format;

        public Converter(XmlDocument table, string format)
        {
            _format = format;
            if (table.DocumentElement is null) return;
            foreach (XmlNode c in table.DocumentElement.ChildNodes)
                if (c is XmlElement e && e.Name == "convert") _rules.TryAdd(e.GetAttribute("from"), e);
        }

        private static bool IsValueElement(XmlElement e) => e.Name switch
        {
            "quantityValue" or "qtyvalue" or "quantityTolerance" or "qtytolerance" => true,
            "quantity" => !e.ChildNodes.Cast<XmlNode>().Any(n => n is XmlElement),
            _ => false,
        };

        private static string? UnitOf(XmlElement e)
        {
            if (e.HasAttribute("quantityUnitOfMeasure")) return e.GetAttribute("quantityUnitOfMeasure");
            if (e.HasAttribute("qtyuom")) return e.GetAttribute("qtyuom");
            if (e.ParentNode is XmlElement p)
            {
                if (p.Name == "quantityGroup" && p.HasAttribute("quantityUnitOfMeasure")) return p.GetAttribute("quantityUnitOfMeasure");
                if (p.Name == "qtygrp" && p.HasAttribute("qtyuom")) return p.GetAttribute("qtyuom");
            }
            for (XmlNode? a = e; a is XmlElement q; a = a.ParentNode)
                if (q.Name == "quantity") return q.HasAttribute("quantityTypeSpecifics") ? q.GetAttribute("quantityTypeSpecifics") : null;
            return null;
        }

        /// <summary>Converts the values and unit attributes in <paramref name="root"/>'s subtree; true when a value changed unit.</summary>
        public bool Convert(XmlElement root)
        {
            bool changed = false;
            var elements = new List<XmlElement> { root };
            elements.AddRange(root.SelectNodes(".//*")!.Cast<XmlElement>());

            foreach (var e in elements)
            {
                if (!IsValueElement(e)) continue;
                string? unit = UnitOf(e);
                if (unit is null || !_rules.TryGetValue(unit, out var rule) || !rule.HasAttribute("formula")) continue;
                if (!double.TryParse(e.InnerText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) continue;

                double result = Formula.Evaluate(rule.GetAttribute("formula"), value);
                string format = rule.HasAttribute("format") ? rule.GetAttribute("format") : _format;
                e.InnerText = result.ToString(format, CultureInfo.InvariantCulture);
                if (rule.GetAttribute("from") != rule.GetAttribute("to")) changed = true;
            }

            foreach (var e in elements)
            {
                foreach (var name in (string[])["quantityUnitOfMeasure", "qtyuom", "quantityTypeSpecifics"])
                {
                    if (e.GetAttributeNode(name) is { } attr && _rules.TryGetValue(attr.Value, out var rule))
                        attr.Value = rule.GetAttribute("to");
                }
            }

            return changed;
        }
    }

    // ---- preformatting ------------------------------------------------------------

    private static void Preformat(XmlDocument doc, XmlDocument display, string formatName)
    {
        string decimalSep = ".", groupSep = ",";
        foreach (XmlElement f in display.SelectNodes("/*/format")!)
        {
            if (f.GetAttribute("name") != formatName) continue;
            if (f.HasAttribute("decimalSeparator")) decimalSep = f.GetAttribute("decimalSeparator");
            if (f.HasAttribute("groupingSeparator")) groupSep = f.GetAttribute("groupingSeparator");
            break;
        }

        var units = new Dictionary<string, XmlElement>(StringComparer.Ordinal);
        foreach (XmlElement u in display.SelectNodes("/*/uoms/uom")!) units.TryAdd(u.GetAttribute("name"), u);

        string? Prefix(string name) => (display.SelectSingleNode("/*/groupTypePrefixes/" + name) as XmlElement)?.InnerText;

        void UnitDisplay(XmlElement e, XmlNode target)
        {
            if (!e.HasAttribute("quantityUnitOfMeasure")) return;
            string unit = e.GetAttribute("quantityUnitOfMeasure");
            if (units.TryGetValue(unit, out var u))
                foreach (XmlNode c in u.ChildNodes) target.AppendChild(doc.ImportNode(c, true));
            else
                target.AppendChild(doc.CreateTextNode(" " + unit));
        }

        void Value(XmlElement e, XmlNode target)
        {
            if (e.Name == "quantityTolerance")
            {
                string sign = e.GetAttribute("quantityToleranceType") switch { "plus" => "+", "minus" => "-", _ => "± " };
                target.AppendChild(doc.CreateTextNode(sign));
            }
            target.AppendChild(doc.CreateTextNode(FormatValue(e.InnerText, decimalSep, groupSep)));
            UnitDisplay(e, target);
        }

        foreach (var quantity in OutermostQuantities(doc))
        {
            var fragment = doc.CreateDocumentFragment();
            XmlNode target = fragment;

            var wrap = quantity.ChildNodes.Cast<XmlNode>().OfType<XmlElement>().FirstOrDefault(e => e.Name == "wrapInto");
            if (wrap?.ChildNodes.Cast<XmlNode>().OfType<XmlElement>().FirstOrDefault() is { } wrapper)
            {
                var shallow = doc.ImportNode(wrapper, false);
                fragment.AppendChild(shallow);
                target = shallow;
            }

            foreach (XmlNode c in quantity.ChildNodes)
            {
                if (c is XmlElement e)
                {
                    switch (e.Name)
                    {
                        case "quantityGroup":
                        {
                            string type = e.GetAttribute("quantityGroupType");
                            bool later = e.SelectSingleNode("following-sibling::quantityGroup") is not null;
                            bool earlier = e.SelectSingleNode("preceding-sibling::quantityGroup") is not null;
                            string? prefix = type switch
                            {
                                "minimum" => Prefix(later ? "minimumRange" : "minimum"),
                                "maximum" => Prefix(earlier ? "maximumRange" : "maximum"),
                                _ => null,
                            };
                            if (!string.IsNullOrEmpty(prefix)) target.AppendChild(doc.CreateTextNode(prefix));

                            bool first = true;
                            foreach (XmlNode v in e.ChildNodes)
                            {
                                if (v is not XmlElement ve || ve.Name is not ("quantityValue" or "quantityTolerance")) continue;
                                if (!first) target.AppendChild(doc.CreateTextNode(" "));
                                first = false;
                                Value(ve, target);
                            }
                            UnitDisplay(e, target);
                            break;
                        }
                        case "quantityValue":
                        case "quantityTolerance":
                            Value(e, target);
                            break;
                        case "wrapInto":
                            break;
                        default:
                            target.AppendChild(e.CloneNode(true));
                            break;
                    }
                }
                else if (c is XmlCharacterData t && c.NodeType is XmlNodeType.Text or XmlNodeType.CDATA
                         && !string.IsNullOrWhiteSpace(t.Value))
                {
                    target.AppendChild(doc.CreateTextNode(t.Value!));
                }
            }

            if (quantity.HasAttribute("quantityTypeSpecifics"))
                target.AppendChild(doc.CreateTextNode(" " + quantity.GetAttribute("quantityTypeSpecifics")));

            quantity.ParentNode!.ReplaceChild(fragment, quantity);
        }
    }

    /// <summary>Formats a plain decimal number with the display separators; anything else is returned unchanged.</summary>
    private static string FormatValue(string text, string decimalSep, string groupSep)
    {
        string t = text.Trim();
        bool negative = t.StartsWith('-');
        string body = negative ? t[1..] : t;
        int dot = body.IndexOf('.');
        string integer = dot < 0 ? body : body[..dot];
        string fraction = dot < 0 ? "" : body[(dot + 1)..];

        static bool Digits(string s) => s.All(c => c is >= '0' and <= '9');
        if (integer.Length == 0 || !Digits(integer) || !Digits(fraction)) return text;

        integer = integer.TrimStart('0');
        if (integer.Length == 0) integer = "0";

        var sb = new StringBuilder();
        if (negative) sb.Append('-');
        if (integer.Length > 3)
        {
            int head = integer.Length % 3;
            if (head > 0) sb.Append(integer, 0, head);
            for (int i = head; i < integer.Length; i += 3)
            {
                if (i > 0) sb.Append(groupSep);
                sb.Append(integer, i, 3);
            }
        }
        else
        {
            sb.Append(integer);
        }
        if (fraction.Length > 0) sb.Append(decimalSep).Append(fraction);
        return sb.ToString();
    }

    // ---- formulas -----------------------------------------------------------------

    /// <summary>XPath 1.0 arithmetic over <c>$value</c> and <c>$pi</c> (other variables are 0).</summary>
    internal static class Formula
    {
        public static double Evaluate(string expr, double value)
        {
            var p = new Parser(expr, value);
            try
            {
                return p.Additive();
            }
            catch (FormatException)
            {
                return double.NaN;
            }
        }

        private sealed class Parser(string s, double value)
        {
            private int _pos;

            private void Skip()
            {
                while (_pos < s.Length && s[_pos] is ' ' or '\t' or '\n' or '\r') _pos++;
            }

            private bool Peek(string token)
            {
                Skip();
                if (string.CompareOrdinal(s, _pos, token, 0, token.Length) != 0) return false;
                if (char.IsLetter(token[0]))
                {
                    int end = _pos + token.Length;
                    if (end < s.Length && IsNameChar(s[end])) return false;
                }
                return true;
            }

            private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-' or '.';

            public double Additive()
            {
                double left = Multiplicative();
                while (true)
                {
                    if (Peek("+")) { _pos++; left += Multiplicative(); }
                    else if (Peek("-")) { _pos++; left -= Multiplicative(); }
                    else return left;
                }
            }

            private double Multiplicative()
            {
                double left = Unary();
                while (true)
                {
                    if (Peek("*")) { _pos++; left *= Unary(); }
                    else if (Peek("div")) { _pos += 3; left /= Unary(); }
                    else if (Peek("mod")) { _pos += 3; left %= Unary(); }
                    else return left;
                }
            }

            private double Unary()
            {
                if (Peek("-"))
                {
                    _pos++;
                    return -Unary();
                }
                return Primary();
            }

            private double Primary()
            {
                Skip();
                if (_pos >= s.Length) throw new FormatException();
                char c = s[_pos];

                if (c == '(')
                {
                    _pos++;
                    double v = Additive();
                    if (Peek(")")) _pos++;
                    return v;
                }

                if (c == '$')
                {
                    int start = ++_pos;
                    while (_pos < s.Length && IsNameChar(s[_pos])) _pos++;
                    return s[start.._pos] switch
                    {
                        "value" => value,
                        "pi" => 3.14159265359,
                        _ => 0,
                    };
                }

                if (char.IsDigit(c) || c == '.')
                {
                    int start = _pos;
                    while (_pos < s.Length && char.IsDigit(s[_pos])) _pos++;
                    if (_pos < s.Length && s[_pos] == '.')
                    {
                        _pos++;
                        while (_pos < s.Length && char.IsDigit(s[_pos])) _pos++;
                    }
                    if (_pos < s.Length && s[_pos] is 'e' or 'E')
                    {
                        int save = _pos++;
                        if (_pos < s.Length && s[_pos] is '+' or '-') _pos++;
                        if (_pos < s.Length && char.IsDigit(s[_pos]))
                            while (_pos < s.Length && char.IsDigit(s[_pos])) _pos++;
                        else
                            _pos = save;
                    }
                    return double.TryParse(s[start.._pos], NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : double.NaN;
                }

                throw new FormatException();
            }
        }
    }
}
