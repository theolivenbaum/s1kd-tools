// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;

namespace S1kdTools.Xslt;

/// <summary>EXSLT functions for <see cref="XslCompiledTransform"/>, as extension objects.</summary>
public static class Exslt
{
    public const string StringsNamespace = "http://exslt.org/strings";
    public const string MathNamespace = "http://exslt.org/math";
    public const string DatesNamespace = "http://exslt.org/dates-and-times";
    public const string SetsNamespace = "http://exslt.org/sets";
    public const string CommonNamespace = "http://exslt.org/common";

    /// <summary>A new argument list with every module registered (dates by the options' clock).</summary>
    public static XsltArgumentList CreateArgumentList(S1kdToolsOptions? options = null)
    {
        var args = new XsltArgumentList();
        Register(args, options);
        return args;
    }

    /// <summary>Adds one extension object per EXSLT namespace (dates by the options' clock).</summary>
    public static void Register(XsltArgumentList args, S1kdToolsOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        args.AddExtensionObject(StringsNamespace, new ExsltStrings());
        args.AddExtensionObject(MathNamespace, new ExsltMath());
        args.AddExtensionObject(DatesNamespace, new ExsltDates(options.GetClock()));
        args.AddExtensionObject(SetsNamespace, new ExsltSets());
        args.AddExtensionObject(CommonNamespace, new ExsltCommon());
    }

    /// <summary>Compiles a stylesheet read from a stream (DTD ignored, no resolver).</summary>
    public static XslCompiledTransform Load(Stream stylesheet)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(stylesheet, settings);
        return Load(reader);
    }

    /// <summary>Compiles a stylesheet with document() disabled and script enabled, and no import resolver.</summary>
    public static XslCompiledTransform Load(XmlReader stylesheet)
    {
        var xslt = new XslCompiledTransform();
        xslt.Load(stylesheet, new XsltSettings(enableDocumentFunction: false, enableScript: true), null);
        return xslt;
    }

    /// <summary>Runs a transform with every module registered and the given parameters; parses the output.</summary>
    public static XmlDocument Transform(XslCompiledTransform xslt, IXPathNavigable input, params (string name, object value)[] params_) =>
        Transform(xslt, input, null, params_);

    /// <summary>As <see cref="Transform(XslCompiledTransform, IXPathNavigable, ValueTuple{string, object}[])"/>, with dates by the options' clock.</summary>
    public static XmlDocument Transform(XslCompiledTransform xslt, IXPathNavigable input, S1kdToolsOptions? options, params (string name, object value)[] params_)
    {
        var args = CreateArgumentList(options);
        foreach (var (name, value) in params_) args.AddParam(name, "", value);

        var sb = new StringBuilder();
        using (var writer = XmlWriter.Create(sb, new XmlWriterSettings { ConformanceLevel = ConformanceLevel.Auto, OmitXmlDeclaration = true }))
            xslt.Transform(input, args, writer);

        var doc = XmlUtils.NewDocument();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(sb.ToString()), settings);
        doc.Load(reader);
        return doc;
    }

    /// <summary>A node-set of new <c>token</c> elements holding <paramref name="values"/>.</summary>
    internal static XPathNodeIterator Tokens(IEnumerable<string> values)
    {
        var doc = new XmlDocument();
        var root = doc.CreateElement("tokens");
        doc.AppendChild(root);
        foreach (var v in values)
        {
            var token = doc.CreateElement("token");
            token.AppendChild(doc.CreateTextNode(v));
            root.AppendChild(token);
        }
        return doc.CreateNavigator()!.Select("/tokens/token");
    }

    internal static IEnumerable<string> Values(XPathNodeIterator nodes)
    {
        var list = new List<string>();
        var it = nodes.Clone();
        while (it.MoveNext()) list.Add(it.Current!.Value);
        return list;
    }
}

/// <summary>EXSLT strings (<c>http://exslt.org/strings</c>).</summary>
public sealed class ExsltStrings
{
    public string replace(string s, string search, string replacement) =>
        search.Length == 0 ? s : s.Replace(search, replacement, StringComparison.Ordinal);

    public XPathNodeIterator split(string s) => split(s, " ");

    public XPathNodeIterator split(string s, string separator)
    {
        if (s.Length == 0) return Exslt.Tokens([]);
        if (separator.Length == 0) return Exslt.Tokens(s.Select(c => c.ToString()));
        return Exslt.Tokens(s.Split(separator));
    }

    public XPathNodeIterator tokenize(string s) => tokenize(s, " \t\n\r");

    public XPathNodeIterator tokenize(string s, string delimiters)
    {
        if (delimiters.Length == 0) return Exslt.Tokens(s.Select(c => c.ToString()));
        return Exslt.Tokens(s.Split(delimiters.ToCharArray(), StringSplitOptions.RemoveEmptyEntries));
    }

    public string padding(double n) => padding(n, " ");

    public string padding(double n, string pad)
    {
        if (double.IsNaN(n)) return "";
        int count = (int)Math.Truncate(Math.Min(n, int.MaxValue / 2));
        if (count <= 0) return "";
        if (pad.Length == 0) pad = " ";
        var sb = new StringBuilder(count);
        while (sb.Length < count) sb.Append(pad);
        return sb.ToString(0, count);
    }

    public string concat(XPathNodeIterator nodes) => string.Concat(Exslt.Values(nodes));

    public string align(string s, string padding) => align(s, padding, "left");

    public string align(string s, string padding, string alignment)
    {
        int width = padding.Length;
        if (s.Length >= width) return s[..width];
        int slack = width - s.Length;
        switch (alignment)
        {
            case "right":
                return padding[..slack] + s;
            case "center":
            {
                int before = slack / 2;
                return padding[..before] + s + padding[(before + s.Length)..];
            }
            default:
                return s + padding[s.Length..];
        }
    }
}

/// <summary>EXSLT math (<c>http://exslt.org/math</c>).</summary>
public sealed class ExsltMath
{
    private static List<double>? Numbers(XPathNodeIterator nodes)
    {
        var list = new List<double>();
        foreach (var v in Exslt.Values(nodes))
        {
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return null;
            list.Add(d);
        }
        return list;
    }

    public double max(XPathNodeIterator nodes)
    {
        var n = Numbers(nodes);
        return n is null || n.Count == 0 ? double.NaN : n.Max();
    }

    public double min(XPathNodeIterator nodes)
    {
        var n = Numbers(nodes);
        return n is null || n.Count == 0 ? double.NaN : n.Min();
    }

    public double abs(double x) => Math.Abs(x);
    public double sqrt(double x) => Math.Sqrt(x);
    public double power(double b, double e) => Math.Pow(b, e);

    public double constant(string name, double precision)
    {
        double value = name switch
        {
            "PI" => Math.PI,
            "E" => Math.E,
            "SQRT2" => Math.Sqrt(2),
            "SQRT1_2" => Math.Sqrt(0.5),
            "LN2" => Math.Log(2),
            "LN10" => Math.Log(10),
            "LOG2E" => 1 / Math.Log(2),
            "LOG10E" => 1 / Math.Log(10),
            _ => double.NaN,
        };
        if (double.IsNaN(value)) return value;
        int digits = double.IsNaN(precision) ? 0 : (int)Math.Clamp(precision, 0, 15);
        return Math.Round(value, digits, MidpointRounding.AwayFromZero);
    }
}

/// <summary>EXSLT dates and times (<c>http://exslt.org/dates-and-times</c>); "now" is the given clock's local time.</summary>
public sealed class ExsltDates(TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    private DateTime Now => _clock.GetLocalNow().DateTime;

    private DateTime Parse(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return Now;
        return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var d) ? d : Now;
    }

    public string datetime() => _clock.GetLocalNow().ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);
    public string date() => date("");
    public string date(string dt) => Parse(dt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public string time() => time("");
    public string time(string dt) => Parse(dt).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
    public double year() => Now.Year;
    public double year(string dt) => Parse(dt).Year;
    public double month() => Now.Month;
    public double month(string dt) => Parse(dt).Month;
    public double day() => Now.Day;
    public double day(string dt) => Parse(dt).Day;
    public double hour(string dt) => Parse(dt).Hour;
    public double minute(string dt) => Parse(dt).Minute;
    public double second(string dt) => Parse(dt).Second;
}

/// <summary>EXSLT sets (<c>http://exslt.org/sets</c>), by string value.</summary>
public sealed class ExsltSets
{
    public XPathNodeIterator distinct(XPathNodeIterator nodes)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return Exslt.Tokens(Exslt.Values(nodes).Where(seen.Add).ToList());
    }

    public XPathNodeIterator difference(XPathNodeIterator a, XPathNodeIterator b)
    {
        var exclude = Exslt.Values(b).ToHashSet(StringComparer.Ordinal);
        return Exslt.Tokens(Exslt.Values(a).Where(v => !exclude.Contains(v)).ToList());
    }

    public XPathNodeIterator intersection(XPathNodeIterator a, XPathNodeIterator b)
    {
        var include = Exslt.Values(b).ToHashSet(StringComparer.Ordinal);
        return Exslt.Tokens(Exslt.Values(a).Where(include.Contains).ToList());
    }
}

/// <summary>EXSLT common (<c>http://exslt.org/common</c>): identifier-friendly aliases of the native functions.</summary>
public sealed class ExsltCommon
{
    public XPathNodeIterator nodeSet(object value) => value switch
    {
        XPathNodeIterator nodes => nodes,
        XPathNavigator fragment => fragment.Select("/node()"),
        _ => Exslt.Tokens([Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""]),
    };

    public string objectType(object value) => value switch
    {
        XPathNodeIterator => "node-set",
        bool => "boolean",
        double => "number",
        string => "string",
        _ => "RTF",
    };
}
