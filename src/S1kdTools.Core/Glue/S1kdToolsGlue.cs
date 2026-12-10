using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Xsl;
using S1kdTools.Editing;

[assembly: S1kdTools.S1kdToolsProvider(typeof(S1kdTools.Glue.S1kdToolsGlue))]

namespace S1kdTools.Glue;

/// <summary>
/// This library behind <see cref="IS1kdTools"/>: what <see cref="S1kdToolsRuntime"/> finds, so an application compiled
/// against S1kdTools.Interfaces alone uses it where it is installed.
/// </summary>
public sealed class S1kdToolsGlue : IS1kdToolsProvider, IS1kdTools
{
    /// <inheritdoc />
    public IS1kdTools Create() => new S1kdToolsGlue();

    /// <inheritdoc />
    public string Version { get; } = typeof(S1kdToolsGlue).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
                                     ?? typeof(S1kdToolsGlue).Assembly.GetName().Version?.ToString() ?? "";

    /// <inheritdoc />
    public IS1kdEditing Editing { get; } = new EditingGlue();

    /// <inheritdoc />
    public IS1kdBrex Brex { get; } = new BrexGlue();

    /// <inheritdoc />
    public IS1kdRendering Rendering { get; } = new RenderingGlue();
}

internal sealed class EditingGlue : IS1kdEditing
{
    public IS1kdEditProfile DefaultProfile => EditProfile.Default;

    public IS1kdEditProfile CreateProfile(Stream stylesheet, string name, IResourceResolver? imports = null)
        => EditProfile.Default.With(EditStylesheet.FromStream(stylesheet, name, imports: imports));

    public IS1kdEditView Project(string xml, IS1kdEditProfile? profile = null)
    {
        var session = EditSession.Parse(xml, Profile(profile));

        return new View(session.Model, session.Xml);
    }

    public string Normalize(string xml) => EditSession.Parse(xml).Xml;

    public string Apply(string xml, string commandsJson, IS1kdEditProfile? profile = null)
    {
        var commands = Commands(commandsJson);

        XmlDocument doc;

        try
        {
            doc = XmlUtils.ReadMem(xml);
        }
        catch (XmlException e)
        {
            throw new EditCommandException("The source is not well-formed XML, so blocks cannot be edited until it is: " + e.Message);
        }

        EditCommands.ApplyAll(doc, commands, Profile(profile));

        using var ms = new MemoryStream();

        XmlUtils.SaveDoc(doc, ms);

        return Encoding.UTF8.GetString(ms.ToArray());
    }

    public string Describe(string commandsJson) => EditSession.Label(Commands(commandsJson));

    public string PaletteJson(string xml, IS1kdEditProfile? profile = null)
    {
        var p = Profile(profile);

        return JsonSerializer.Serialize(EditPalette.Build(EditSession.Parse(xml, p).Model, p), EditJson.Options);
    }

    public string Revision(string text) => EditRevision.Of(text);

    public string Merge(string baseText, string editedText, string currentText) => EditRebase.Merge(baseText, editedText, currentText);

    private static EditProfile Profile(IS1kdEditProfile? profile) => profile switch
    {
        null => EditProfile.Default,
        EditProfile p => p,
        _ => throw new ArgumentException($"{profile.GetType().FullName} is not a profile this library made; use {nameof(CreateProfile)} or {nameof(DefaultProfile)}.", nameof(profile)),
    };

    private static List<EditCommand> Commands(string commandsJson)
    {
        if (string.IsNullOrWhiteSpace(commandsJson)) return new List<EditCommand>();

        try
        {
            return JsonSerializer.Deserialize<List<EditCommand>>(commandsJson, EditJson.Options) ?? new List<EditCommand>();
        }
        catch (JsonException e)
        {
            throw new EditCommandException("The edit commands are not what the editor sends: " + e.Message);
        }
    }

    private sealed class View(EditDocument model, string xml) : IS1kdEditView
    {
        private string? _json;

        public string Code => model.Code;
        public string Title => model.Title;
        public string ObjectType => model.ObjectType;
        public string Schema => model.Schema;
        public string Xml => xml;
        public string ModelJson => _json ??= JsonSerializer.Serialize(model, EditJson.Options);
    }
}

internal sealed class BrexGlue : IS1kdBrex
{
    public string DefaultBrexCode(XmlDocument document) => BrexCheck.DefaultBrexDmc(document);

    public XmlDocument CheckDefault(XmlDocument document, bool checkValues = true, bool checkNotations = true)
    {
        var options = BrexCheckOptions.None;

        if (checkValues) options |= BrexCheckOptions.Values;
        if (checkNotations) options |= BrexCheckOptions.Notations;

        BrexCheck.CheckDefault(document, options, out var report);

        return report;
    }
}

internal sealed class RenderingGlue : IS1kdRendering
{
    public XslCompiledTransform CompileStylesheet(string name, IResourceResolver stylesheets)
    {
        ArgumentNullException.ThrowIfNull(stylesheets);

        using var stream = stylesheets.Open(name) ?? throw new FileNotFoundException($"There is no stylesheet called '{name}'.", name);

        //A stylesheet from a resolver has no address: its hrefs go back through the same resolver, by name.
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }, ResourceXmlResolver.OpaqueBaseUri + Uri.EscapeDataString(name));

        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.Default, new ResourceXmlResolver(stylesheets, allowFileSystem: false));

        return xslt;
    }

    public void Render(Stream fo, Stream output, S1kdRenderFormat format, IResourceResolver? resources = null)
        => FoRenderer.Render(fo, output, (RenderFormat)(int)format, resources: resources);
}
