// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Schema;

namespace S1kdTools.Editing;

/// <summary>
/// Answers "would this insert leave the parent's content valid?" against a compiled schema, one
/// parent at a time: the parent's own attributes and its children's names (their content is
/// skipped) are run through a partial <see cref="XmlSchemaValidator"/> for the parent's type, with
/// the new element — validated in full — at the insertion point. A parent whose type is not known,
/// or whose content is already invalid without the insert, gets no answer (null): the caller falls
/// back to the catalogue's own rules there.
/// </summary>
internal sealed class EditContentCheck
{
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    /// <summary>Typed text the check puts into a new element, besides trying it empty.</summary>
    private const string SampleText = "Text";

    private readonly XmlSchemaSet _schemas;
    private readonly EditTemplateCatalogue _templates;
    private readonly Dictionary<XmlElement, XmlSchemaType?> _types = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<XmlElement, bool> _baseline = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(XmlElement, XmlNode?, string), bool?> _answers = new(new AnswerKey());

    public EditContentCheck(XmlSchemaSet schemas, EditTemplateCatalogue templates)
    {
        _schemas = schemas;
        _templates = templates;
    }

    /// <summary>
    /// Whether inserting <paramref name="element"/> (as the catalogue creates it) into
    /// <paramref name="parent"/> before <paramref name="before"/> (null: at the end) keeps the
    /// parent valid; null when the schema cannot say.
    /// </summary>
    public bool? Allows(XmlElement parent, XmlNode? before, string element)
    {
        var key = (parent, before, element);
        if (_answers.TryGetValue(key, out var known)) return known;

        bool? answer = null;
        if (TypeOf(parent) is { } type && Baseline(parent, type))
        {
            answer = true;
            foreach (string text in (string[])["", SampleText])
            {
                XmlElement created;
                try
                {
                    // Created as an insert would create it (detached; the document is not changed).
                    created = _templates.Create(parent.OwnerDocument!, element, text, _schemas);
                }
                catch (Exception e) when (e is XmlException or EditCommandException or ArgumentException or InvalidOperationException)
                {
                    answer = false;
                    break;
                }
                if (!Valid(parent, type, before, created))
                {
                    answer = false;
                    break;
                }
            }
        }

        _answers[key] = answer;
        return answer;
    }

    private bool Baseline(XmlElement parent, XmlSchemaType type)
    {
        if (!_baseline.TryGetValue(parent, out bool valid))
            _baseline[parent] = valid = Valid(parent, type, null, null);
        return valid;
    }

    /// <summary>The schema type of <paramref name="e"/> in its context, or null when unknown.</summary>
    private XmlSchemaType? TypeOf(XmlElement e)
    {
        if (_types.TryGetValue(e, out var known)) return known;

        var name = new XmlQualifiedName(e.LocalName, e.NamespaceURI);
        XmlSchemaType? type = null;
        if (e.ParentNode is XmlElement parent && TypeOf(parent) is XmlSchemaComplexType { ContentTypeParticle: { } particle })
            type = Find(particle, name);
        type ??= (_schemas.GlobalElements[name] as XmlSchemaElement)?.ElementSchemaType;

        _types[e] = type;
        return type;
    }

    private static XmlSchemaType? Find(XmlSchemaParticle particle, XmlQualifiedName name)
    {
        switch (particle)
        {
            case XmlSchemaElement el:
                return el.QualifiedName == name ? el.ElementSchemaType : null;
            case XmlSchemaGroupBase group:
                foreach (var item in group.Items)
                    if (item is XmlSchemaParticle p && Find(p, name) is { } t) return t;
                return null;
            case XmlSchemaGroupRef groupRef when groupRef.Particle is { } inner:
                return Find(inner, name);
            default:
                return null;
        }
    }

    private bool Valid(XmlElement parent, XmlSchemaType type, XmlNode? before, XmlElement? inserted)
    {
        bool ok = true;
        var resolver = Namespaces(parent);
        var validator = new XmlSchemaValidator(parent.OwnerDocument?.NameTable ?? new NameTable(), _schemas, resolver, XmlSchemaValidationFlags.None);
        validator.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error) ok = false;
        };

        try
        {
            validator.Initialize(type);
            var info = new XmlSchemaInfo();
            validator.ValidateElement(parent.LocalName, parent.NamespaceURI, info);
            Attributes(validator, parent);
            validator.ValidateEndOfAttributes(null);

            for (var child = parent.FirstChild; child is not null && ok; child = child.NextSibling)
            {
                if (inserted is not null && ReferenceEquals(child, before)) Full(validator, inserted);
                Shallow(validator, child);
            }
            if (inserted is not null && before is null && ok) Full(validator, inserted);

            if (ok) validator.ValidateEndElement(null);
        }
        catch (Exception e) when (e is XmlSchemaException or InvalidOperationException or XmlException)
        {
            ok = false;
        }

        return ok;
    }

    /// <summary>An existing child: its name and attributes count; its content is skipped.</summary>
    private static void Shallow(XmlSchemaValidator validator, XmlNode node)
    {
        switch (node)
        {
            case XmlElement e:
                var info = new XmlSchemaInfo();
                validator.ValidateElement(e.LocalName, e.NamespaceURI, info);
                Attributes(validator, e);
                validator.ValidateEndOfAttributes(null);
                validator.SkipToEndElement(null);
                break;
            default:
                Text(validator, node);
                break;
        }
    }

    /// <summary>A new element: validated with everything in it.</summary>
    private static void Full(XmlSchemaValidator validator, XmlElement e)
    {
        validator.ValidateElement(e.LocalName, e.NamespaceURI, null);
        Attributes(validator, e);
        validator.ValidateEndOfAttributes(null);
        foreach (XmlNode child in e.ChildNodes)
        {
            if (child is XmlElement c) Full(validator, c);
            else Text(validator, child);
        }
        validator.ValidateEndElement(null);
    }

    private static void Text(XmlSchemaValidator validator, XmlNode node)
    {
        switch (node.NodeType)
        {
            case XmlNodeType.Text:
            case XmlNodeType.CDATA:
                validator.ValidateText(node.Value ?? "");
                break;
            case XmlNodeType.Whitespace:
            case XmlNodeType.SignificantWhitespace:
                validator.ValidateWhitespace(node.Value ?? "");
                break;
            case XmlNodeType.EntityReference:
                validator.ValidateText(node.InnerText.Length > 0 ? node.InnerText : "x");
                break;
        }
    }

    private static void Attributes(XmlSchemaValidator validator, XmlElement e)
    {
        foreach (XmlAttribute a in e.Attributes)
        {
            if (a.NamespaceURI == XmlnsNamespace) continue;
            validator.ValidateAttribute(a.LocalName, a.NamespaceURI, a.Value, null);
        }
    }

    private static XmlNamespaceManager Namespaces(XmlElement parent)
    {
        var manager = new XmlNamespaceManager(parent.OwnerDocument?.NameTable ?? new NameTable());
        var chain = new List<XmlElement>();
        for (XmlNode? n = parent; n is XmlElement e; n = n.ParentNode) chain.Add(e);
        chain.Reverse();
        foreach (var e in chain)
        {
            foreach (XmlAttribute a in e.Attributes)
            {
                if (a.NamespaceURI != XmlnsNamespace) continue;
                string prefix = a.Prefix.Length == 0 ? "" : a.LocalName;
                if (prefix is "xml" or "xmlns") continue;
                manager.AddNamespace(prefix, a.Value);
            }
        }
        return manager;
    }

    private sealed class AnswerKey : IEqualityComparer<(XmlElement, XmlNode?, string)>
    {
        public bool Equals((XmlElement, XmlNode?, string) x, (XmlElement, XmlNode?, string) y) =>
            ReferenceEquals(x.Item1, y.Item1) && ReferenceEquals(x.Item2, y.Item2) && string.Equals(x.Item3, y.Item3, StringComparison.Ordinal);

        public int GetHashCode((XmlElement, XmlNode?, string) k) =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(k.Item1), k.Item2 is null ? 0 : RuntimeHelpers.GetHashCode(k.Item2), k.Item3);
    }
}
