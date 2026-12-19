// SPDX-License-Identifier: MIT

using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Xsl;
using S1kdTools.Editing;

[assembly: S1kdTools.S1kdToolsProvider(typeof(S1kdTools.Glue.S1kdToolsGlue))]

namespace S1kdTools.Glue;

/// <summary>
/// Core's implementation of the <see cref="IS1kdTools"/> contract. Everything it does goes through
/// its <see cref="Options"/>: the default editing profile checks inserts against the options'
/// schemas, rendering resolves graphics through the options' resources when given none.
/// </summary>
public sealed class S1kdToolsGlue : IS1kdToolsProvider, IS1kdTools, IS1kdEditing, IS1kdBrex, IS1kdRendering
{
    private readonly EditProfile _defaultProfile;

    /// <summary>An instance with the default options (what <see cref="S1kdToolsRuntime"/> creates first).</summary>
    public S1kdToolsGlue() : this(S1kdToolsOptions.Default) { }

    /// <summary>An instance working with <paramref name="options"/>.</summary>
    public S1kdToolsGlue(S1kdToolsOptions options)
    {
        Options = options ?? throw new ArgumentNullException(nameof(options));
        _defaultProfile = ReferenceEquals(options, S1kdToolsOptions.Default) ? EditProfile.Default : EditProfile.Default.With(options);
    }

    /// <summary>A new instance with <paramref name="options"/>, or this instance's options when null.</summary>
    public IS1kdTools Create(S1kdToolsOptions? options = null) => new S1kdToolsGlue(options ?? Options);

    /// <inheritdoc />
    public S1kdToolsOptions Options { get; }

    public string Version
    {
        get
        {
            var asm = typeof(S1kdToolsGlue).Assembly;
            string? info = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrEmpty(info))
            {
                int plus = info.IndexOf('+');
                return plus < 0 ? info : info[..plus];
            }
            return asm.GetName().Version?.ToString() ?? "";
        }
    }

    public IS1kdEditing Editing => this;
    public IS1kdBrex Brex => this;
    public IS1kdRendering Rendering => this;

    // ----- editing -----

    private EditProfile ProfileOf(IS1kdEditProfile? profile) => profile switch
    {
        null => _defaultProfile,
        EditProfile p => p,
        _ => throw new ArgumentException(
            $"{profile.GetType().FullName} is not a profile this library made; use {nameof(IS1kdEditing.CreateProfile)} or {nameof(IS1kdEditing.DefaultProfile)}.",
            nameof(profile)),
    };

    private sealed class View(EditDocument model, string xml) : IS1kdEditView
    {
        public EditDocument Model { get; } = model;
        public string Xml { get; } = xml;
    }

    public IS1kdEditProfile DefaultProfile => _defaultProfile;

    public IS1kdEditProfile CreateProfile(Stream stylesheet, string name, IResourceResolver? imports = null) =>
        _defaultProfile.With(EditStylesheet.FromStream(stylesheet, name, imports: imports));

    public IS1kdEditView Project(string xml, IS1kdEditProfile? profile = null)
    {
        var session = EditSession.Parse(xml, ProfileOf(profile));
        return new View(session.Model, session.Xml);
    }

    public string Normalize(string xml) => EditSession.Parse(xml, _defaultProfile).Xml;

    public string Apply(string xml, IReadOnlyList<EditCommand> commands, IS1kdEditProfile? profile = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var p = ProfileOf(profile);
        XmlDocument doc;
        try
        {
            doc = XmlUtils.ReadMem(xml);
        }
        catch (XmlException e)
        {
            throw new EditCommandException("The source is not well-formed XML, so blocks cannot be edited until it is: " + e.Message);
        }
        EditCommands.ApplyAll(doc, commands, p);
        using var ms = new MemoryStream();
        XmlUtils.SaveDoc(doc, ms);
        return new UTF8Encoding(false).GetString(ms.ToArray());
    }

    public string Describe(IReadOnlyList<EditCommand> commands) => EditSession.Label(commands);

    public IReadOnlyList<PaletteEntry> Palette(string xml, IS1kdEditProfile? profile = null)
    {
        var p = ProfileOf(profile);
        return EditPalette.Build(EditSession.Parse(xml, p).Model, p);
    }

    public string Revision(string text) => EditRevision.Of(text);

    public string Merge(string baseText, string editedText, string currentText) =>
        EditRebase.Merge(baseText, editedText, currentText);

    // ----- BREX -----

    public string DefaultBrexCode(XmlDocument document) => BrexCheck.DefaultBrexDmc(document);

    public XmlDocument CheckDefault(XmlDocument document, bool checkValues = true, bool checkNotations = true)
    {
        var opts = BrexCheckOptions.None;
        if (checkValues) opts |= BrexCheckOptions.Values;
        if (checkNotations) opts |= BrexCheckOptions.Notations;
        BrexCheck.CheckDefault(document, opts, out var report);
        return report;
    }

    // ----- rendering -----

    public XslCompiledTransform CompileStylesheet(string name, IResourceResolver stylesheets)
    {
        ArgumentNullException.ThrowIfNull(stylesheets);
        using var stream = stylesheets.Open(name) ?? throw new FileNotFoundException($"There is no stylesheet called '{name}'.", name);

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(stream, settings, ResourceXmlResolver.OpaqueBaseUri + Uri.EscapeDataString(name));

        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.Default, new ResourceXmlResolver(stylesheets));
        return xslt;
    }

    public void Render(Stream fo, Stream output, S1kdRenderFormat format, IResourceResolver? resources = null) =>
        FoRenderer.Render(fo, output, (RenderFormat)(int)format, resources: resources, options: Options);
}
