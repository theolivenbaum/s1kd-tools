// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Xsl;

namespace S1kdTools.Editing;

/// <summary>Which S1000D dialect an editor speaks: an editing stylesheet and a template catalogue.</summary>
public sealed class EditProfile : IS1kdEditProfile
{
    private static readonly Lazy<EditProfile> DefaultProfile = new(() => new EditProfile());

    public static EditProfile Default => DefaultProfile.Value;

    public EditProfile(EditStylesheet? stylesheet = null, EditTemplateCatalogue? templates = null)
    {
        Stylesheet = stylesheet ?? EditStylesheet.Default;
        Templates = templates ?? EditTemplateCatalogue.Default;
    }

    public EditStylesheet Stylesheet { get; }
    public EditTemplateCatalogue Templates { get; }
    public string Name => Stylesheet.Name;

    public EditProfile With(EditStylesheet stylesheet) => new(stylesheet, Templates);
    public EditProfile With(EditTemplateCatalogue templates) => new(Stylesheet, templates);
}

/// <summary>Where an editing projection comes from. Compiled on first use.</summary>
public sealed class EditStylesheet
{
    public const string DefaultResource = "editing/edit.xsl";

    private static readonly Lazy<EditStylesheet> DefaultSheet = new(() => Embedded(DefaultResource));

    private readonly Func<XslCompiledTransform> _compile;
    private readonly Lazy<XslCompiledTransform> _compiled;

    private EditStylesheet(string name, Func<XslCompiledTransform> compile)
    {
        Name = name;
        _compile = compile;
        _compiled = new Lazy<XslCompiledTransform>(_compile, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public static EditStylesheet Default => DefaultSheet.Value;

    public string Name { get; }

    internal XslCompiledTransform Compiled => _compiled.Value;

    private static XslCompiledTransform NotYet() =>
        throw new NotImplementedException("Editing stylesheets are not implemented yet (later wave).");

    public static EditStylesheet Embedded(string resourcePath, IResourceResolver? imports = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourcePath);
        return new EditStylesheet(resourcePath, NotYet);
    }

    public static EditStylesheet FromFile(string path, IResourceResolver? imports = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new EditStylesheet(Path.GetFullPath(path), NotYet);
    }

    public static EditStylesheet FromXml(string xml, string? baseDirectory = null, string name = "(inline)", IResourceResolver? imports = null)
    {
        ArgumentNullException.ThrowIfNull(xml);
        return new EditStylesheet(name, NotYet);
    }

    public static EditStylesheet FromStream(Stream stream, string name = "(stream)", IResourceResolver? imports = null, string? baseDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using (stream)
        using (var reader = new StreamReader(stream))
            _ = reader.ReadToEnd();
        return new EditStylesheet(name, NotYet);
    }

    public static EditStylesheet FromTransform(XslCompiledTransform compiled, string name = "(compiled)")
    {
        ArgumentNullException.ThrowIfNull(compiled);
        return new EditStylesheet(name, () => compiled);
    }

    public override string ToString() => Name;
}

/// <summary>What new elements are made of, and what may be inserted where. Members are virtual.</summary>
public class EditTemplateCatalogue
{
    public readonly record struct PaletteContext(string Parent, string Scaffold);

    private static readonly Lazy<EditTemplateCatalogue> DefaultCatalogue = new(() => new EditTemplateCatalogue());

    public static EditTemplateCatalogue Default => DefaultCatalogue.Value;

    public EditTemplateCatalogue() { }

    public virtual IReadOnlyList<InsertOption> SiblingOptions(string parentElement) =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    public virtual InsertOption Another(string element, string kind) =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    public virtual IReadOnlyList<InsertOption> ChildOptions(string element) =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    public virtual XmlElement Create(XmlDocument doc, string element, string text = "") =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    public virtual IReadOnlyList<PaletteContext> PaletteContexts =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    public virtual string Summary(string element) =>
        throw new NotImplementedException("The template catalogue is not implemented yet (later wave).");

    protected static string WordsOf(string element)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < element.Length; i++)
        {
            char c = element[i];
            if (i > 0 && char.IsUpper(c)) sb.Append(' ');
            sb.Append(i == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    protected static XmlElement Text(XmlDocument doc, string name, string text)
    {
        var e = doc.CreateElement(name);
        if (text.Length > 0) e.AppendChild(doc.CreateTextNode(text));
        return e;
    }

    protected static XmlElement Wrap(XmlDocument doc, string name, params XmlNode[] children)
    {
        var e = doc.CreateElement(name);
        foreach (var c in children) e.AppendChild(c);
        return e;
    }
}
