// SPDX-License-Identifier: MIT

using System.Collections;
using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;

namespace S1kdTools;

/// <summary>
/// A small XPath 2.0 subset on top of the XPath 1.0 engine, for BREX object paths: the variable-binding
/// expressions <c>for $v in E return R</c>, <c>let $v := E return R</c>, <c>some $v in E satisfies T</c>
/// and <c>every $v in E satisfies T</c> (several comma-separated bindings allowed), at the top level or in
/// trailing predicates of a path, with every other part an XPath 1.0 expression that may use the bound
/// variables. S1000D leaves the XPath version a project decision (Issue 7 Chap 4.10.2.2, BRDP-S1-00576)
/// and the Issue 7 default BREX itself has such a rule (BREX-S1-00285).
/// </summary>
internal static class XPathBinders
{
    /// <summary>The nodes <paramref name="path"/> selects, or null when it is not in the supported subset.</summary>
    public static List<XmlNode>? Select(XmlDocument doc, string path)
    {
        try
        {
            var nav = doc.CreateNavigator()!;
            if (Eval(path, nav, 1, new Dictionary<string, object>(StringComparer.Ordinal)) is not List<XPathNavigator> nodes)
                return null;
            var result = new List<XmlNode>();
            foreach (var n in nodes)
                if (n is IHasXmlNode h) result.Add(h.GetNode());
            return result;
        }
        catch (Exception e) when (e is XPathException or ArgumentException or InvalidOperationException
                                      or NotSupportedException or FormatException or KeyNotFoundException)
        {
            return null;
        }
    }

    // Values: List<XPathNavigator> (a node sequence in document order), double, string, bool, or Seq.
    private sealed class Seq(List<object> items)
    {
        public List<object> Items { get; } = items;
    }

    private static object Eval(string expr, XPathNavigator ctx, int position, Dictionary<string, object> vars)
    {
        string e = StripParens(expr.Trim());

        if (Binder(e) is { } b)
        {
            var bindings = SplitTopLevel(b.Bindings, ',');
            return EvalBinder(b.Keyword, bindings, 0, b.Body, ctx, position, vars);
        }

        // Plain XPath 1.0 (with the bound variables)?
        if (TryCompile(e, vars) is { } compiled) return Run(compiled, ctx);

        // A path whose last predicate uses the subset.
        if (TrailingPredicate(e) is { } split)
        {
            if (Eval(split.Base, ctx, position, vars) is not List<XPathNavigator> nodes)
                throw new InvalidOperationException("a predicate can only filter nodes");
            var kept = new List<XPathNavigator>();
            for (int i = 0; i < nodes.Count; i++)
            {
                object v = Eval(split.Predicate, nodes[i], i + 1, vars);
                bool keep = v is double d ? d == i + 1 : Ebv(v);
                if (keep) kept.Add(nodes[i]);
            }
            return kept;
        }

        throw new XPathException("unsupported expression: " + e);
    }

    private static object EvalBinder(string keyword, List<string> bindings, int index, string body,
                                     XPathNavigator ctx, int position, Dictionary<string, object> vars)
    {
        if (index == bindings.Count) return Eval(body, ctx, position, vars);

        string binding = bindings[index].Trim();
        if (!binding.StartsWith('$')) throw new XPathException("a binding must start with a variable");
        int sep = keyword == "let" ? binding.IndexOf(":=", StringComparison.Ordinal) : FindWord(binding, "in");
        if (sep < 0) throw new XPathException("malformed binding");
        string name = binding[1..sep].Trim();
        string source = binding[(sep + 2)..];
        object value = Eval(source, ctx, position, vars);

        var scope = new Dictionary<string, object>(vars, StringComparer.Ordinal);
        if (keyword == "let")
        {
            scope[name] = value;
            return EvalBinder(keyword, bindings, index + 1, body, ctx, position, scope);
        }

        var results = new List<object>();
        foreach (var item in Items(value))
        {
            scope[name] = item;
            object r = EvalBinder(keyword, bindings, index + 1, body, ctx, position, scope);
            switch (keyword)
            {
                case "some" when Ebv(r): return true;
                case "every" when !Ebv(r): return false;
                case "for":
                    if (r is Seq s) results.AddRange(s.Items);
                    else if (r is List<XPathNavigator> l) results.AddRange(l.Select(n => (object)new List<XPathNavigator> { n }));
                    else results.Add(r);
                    break;
            }
        }
        return keyword switch
        {
            "some" => false,
            "every" => true,
            _ => new Seq(results),
        };
    }

    /// <summary>The items of a value: each node on its own, each member of a sequence, or the atomic value.</summary>
    private static IEnumerable<object> Items(object value) => value switch
    {
        List<XPathNavigator> nodes => nodes.Select(n => (object)new List<XPathNavigator> { n }),
        Seq s => s.Items,
        _ => [value],
    };

    /// <summary>Effective boolean value (XPath 2.0 §2.4.3, as far as these values go).</summary>
    private static bool Ebv(object v) => v switch
    {
        bool b => b,
        double d => d != 0 && !double.IsNaN(d),
        string s => s.Length > 0,
        List<XPathNavigator> n => n.Count > 0,
        Seq { Items.Count: 0 } => false,
        Seq { Items: [var only] } => Ebv(only),
        Seq s when s.Items[0] is List<XPathNavigator> => true,
        _ => throw new XPathException("the effective boolean value of a sequence of several atomic values is undefined"),
    };

    private static XPathExpression? TryCompile(string e, Dictionary<string, object> vars)
    {
        XPathExpression compiled;
        try
        {
            compiled = XPathExpression.Compile(e);
        }
        catch (XPathException)
        {
            return null;
        }
        compiled.SetContext(new Context(vars));
        return compiled;
    }

    private static object Run(XPathExpression compiled, XPathNavigator ctx)
    {
        object r = ctx.Evaluate(compiled);
        if (r is XPathNodeIterator it)
        {
            var nodes = new List<XPathNavigator>();
            while (it.MoveNext()) nodes.Add(it.Current!.Clone());
            return nodes;
        }
        return r;
    }

    // ---- lexical helpers (string literals and brackets are skipped) ----

    private static int SkipLiteral(string s, int i)
    {
        char q = s[i];
        int end = s.IndexOf(q, i + 1);
        if (end < 0) throw new XPathException("unterminated string literal");
        return end;
    }

    private static bool IsNameChar(char c) => char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or ':' or '$' or '@';

    /// <summary>The position of <paramref name="word"/> as a whole word at bracket depth 0, or -1.</summary>
    private static int FindWord(string s, string word)
    {
        int depth = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c is '"' or '\'') { i = SkipLiteral(s, i); continue; }
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (depth == 0 && IsWordAt(s, i, word)) return i;
        }
        return -1;
    }

    private static bool IsWordAt(string s, int i, string word) =>
        string.CompareOrdinal(s, i, word, 0, word.Length) == 0
        && (i == 0 || !IsNameChar(s[i - 1]))
        && (i + word.Length == s.Length || !IsNameChar(s[i + word.Length]));

    private static readonly string[] Keywords = ["for", "let", "some", "every"];

    /// <summary>A binder expression split into keyword, bindings and body; null when <paramref name="e"/> is none.</summary>
    private static (string Keyword, string Bindings, string Body)? Binder(string e)
    {
        string? keyword = Keywords.FirstOrDefault(k => IsWordAt(e, 0, k) && e[k.Length..].TrimStart().StartsWith('$'));
        if (keyword is null) return null;

        // Find the matching return/satisfies at depth 0, skipping those of nested binders.
        var pending = new Stack<string>();
        int depth = 0;
        for (int i = keyword.Length; i < e.Length; i++)
        {
            char c = e[i];
            if (c is '"' or '\'') { i = SkipLiteral(e, i); continue; }
            if (c is '(' or '[') { depth++; continue; }
            if (c is ')' or ']') { depth--; continue; }
            if (depth != 0) continue;
            foreach (var k in Keywords)
            {
                if (IsWordAt(e, i, k) && e[(i + k.Length)..].TrimStart().StartsWith('$'))
                    pending.Push(k is "for" or "let" ? "return" : "satisfies");
            }
            foreach (var end in new[] { "return", "satisfies" })
            {
                if (!IsWordAt(e, i, end)) continue;
                if (pending.Count == 0)
                {
                    string expected = keyword is "for" or "let" ? "return" : "satisfies";
                    if (end != expected) throw new XPathException($"'{keyword}' needs '{expected}'");
                    return (keyword, e[keyword.Length..i], e[(i + end.Length)..]);
                }
                pending.Pop();
            }
        }
        throw new XPathException($"'{keyword}' without its body");
    }

    private static List<string> SplitTopLevel(string s, char sep)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c is '"' or '\'') { i = SkipLiteral(s, i); continue; }
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']') depth--;
            else if (depth == 0 && c == sep)
            {
                parts.Add(s[start..i]);
                start = i + 1;
            }
        }
        parts.Add(s[start..]);
        return parts;
    }

    /// <summary>Removes parentheses that enclose the whole expression.</summary>
    private static string StripParens(string e)
    {
        while (e.Length >= 2 && e[0] == '(' && Matching(e, 0) == e.Length - 1) e = e[1..^1].Trim();
        return e;
    }

    private static int Matching(string s, int open)
    {
        int depth = 0;
        for (int i = open; i < s.Length; i++)
        {
            char c = s[i];
            if (c is '"' or '\'') { i = SkipLiteral(s, i); continue; }
            if (c is '(' or '[') depth++;
            else if (c is ')' or ']')
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    /// <summary><paramref name="e"/> as base[predicate] when its last top-level part is a predicate.</summary>
    private static (string Base, string Predicate)? TrailingPredicate(string e)
    {
        if (!e.EndsWith(']')) return null;
        int depth = 0;
        int lastOpen = -1;
        for (int i = 0; i < e.Length; i++)
        {
            char c = e[i];
            if (c is '"' or '\'') { i = SkipLiteral(e, i); continue; }
            if (c is '(' or '[')
            {
                if (depth == 0 && c == '[') lastOpen = i;
                depth++;
            }
            else if (c is ')' or ']') depth--;
        }
        if (lastOpen <= 0 || Matching(e, lastOpen) != e.Length - 1) return null;
        return (e[..lastOpen], e[(lastOpen + 1)..^1]);
    }

    // ---- variables for the XPath 1.0 engine ----

    private sealed class Context(Dictionary<string, object> vars) : XsltContext
    {
        public override IXsltContextVariable ResolveVariable(string prefix, string name) =>
            prefix.Length == 0 && vars.TryGetValue(name, out var v)
                ? new Variable(v)
                : throw new XPathException($"undefined variable ${name}");

        public override IXsltContextFunction ResolveFunction(string prefix, string name, XPathResultType[] argTypes) =>
            throw new XPathException($"unknown function {name}()");

        public override bool Whitespace => true;
        public override bool PreserveWhitespace(XPathNavigator node) => true;
        public override int CompareDocument(string baseUri, string nextbaseUri) => 0;
    }

    private sealed class Variable(object value) : IXsltContextVariable
    {
        public bool IsLocal => true;
        public bool IsParam => false;

        public XPathResultType VariableType => value switch
        {
            double => XPathResultType.Number,
            string => XPathResultType.String,
            bool => XPathResultType.Boolean,
            List<XPathNavigator> => XPathResultType.NodeSet,
            _ => XPathResultType.Any,
        };

        public object Evaluate(XsltContext xsltContext) => value switch
        {
            List<XPathNavigator> nodes => new ListIterator(nodes),
            Seq => throw new XPathException("a sequence cannot be used in an XPath 1.0 expression"),
            _ => value,
        };
    }

    private sealed class ListIterator(List<XPathNavigator> nodes, int index = -1) : XPathNodeIterator
    {
        private int _index = index;

        public override XPathNodeIterator Clone() => new ListIterator(nodes, _index);
        public override XPathNavigator? Current => _index >= 0 && _index < nodes.Count ? nodes[_index] : null;
        public override int CurrentPosition => _index + 1;
        public override int Count => nodes.Count;

        public override bool MoveNext()
        {
            if (_index + 1 >= nodes.Count) return false;
            _index++;
            return true;
        }

        public override IEnumerator GetEnumerator()
        {
            for (int i = 0; i < nodes.Count; i++) yield return nodes[i];
        }
    }
}
