// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.XPath;
using System.Xml.Xsl;

namespace S1kdTools;

/// <summary>
/// An XPath context that binds string variables (<c>$name</c>) and namespace prefixes, for
/// evaluating user-supplied XPath expressions with <see cref="XmlNode.SelectNodes(string, XmlNamespaceManager)"/>.
/// </summary>
public sealed class XPathVariables : XsltContext
{
    private readonly Dictionary<string, object> _variables = new(StringComparer.Ordinal);

    public XPathVariables() : base(new NameTable()) { }

    /// <summary>Binds <c>$name</c> to a string, number or boolean value.</summary>
    public XPathVariables Set(string name, object value)
    {
        _variables[name] = value;
        return this;
    }

    /// <summary>Evaluates <paramref name="xpath"/> against <paramref name="context"/>; null when it cannot be compiled or evaluated.</summary>
    public XmlNodeList? Select(XmlNode context, string xpath)
    {
        try
        {
            return context.SelectNodes(xpath, this);
        }
        catch (Exception e) when (e is XPathException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    public override bool Whitespace => true;
    public override bool PreserveWhitespace(XPathNavigator node) => true;
    public override int CompareDocument(string baseUri, string nextbaseUri) => string.CompareOrdinal(baseUri, nextbaseUri);

    public override IXsltContextFunction ResolveFunction(string prefix, string name, XPathResultType[] argTypes) =>
        throw new XPathException($"Unknown function {name}.");

    public override IXsltContextVariable ResolveVariable(string prefix, string name)
    {
        if (prefix.Length == 0 && _variables.TryGetValue(name, out var value)) return new Variable(value);
        throw new XPathException($"Undefined variable ${name}.");
    }

    private sealed class Variable(object value) : IXsltContextVariable
    {
        public bool IsLocal => false;
        public bool IsParam => false;
        public XPathResultType VariableType => value switch
        {
            double => XPathResultType.Number,
            bool => XPathResultType.Boolean,
            _ => XPathResultType.String,
        };
        public object Evaluate(XsltContext xsltContext) => value;
    }
}
