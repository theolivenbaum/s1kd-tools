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

/// <summary>Where an editing projection comes from. Compiled on first use, once.</summary>
public sealed class EditStylesheet
{
    public const string DefaultResource = "editing/edit.xsl";

    private static readonly Lazy<EditStylesheet> DefaultSheet = new(() => Embedded(DefaultResource));

    private readonly Lazy<XslCompiledTransform> _compiled;

    private EditStylesheet(string name, Func<XslCompiledTransform> compile)
    {
        Name = name;
        _compiled = new Lazy<XslCompiledTransform>(compile, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public static EditStylesheet Default => DefaultSheet.Value;

    public string Name { get; }

    internal XslCompiledTransform Compiled => _compiled.Value;

    public static EditStylesheet Embedded(string resourcePath, IResourceResolver? imports = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourcePath);
        return new EditStylesheet(resourcePath, () =>
        {
            var stream = EmbeddedResources.Open(resourcePath)
                ?? throw new FileNotFoundException($"Embedded editing stylesheet not found: {resourcePath}", resourcePath);
            using (stream)
                return Compile(stream, OpaqueUri(resourcePath), new ImportResolver(imports, null));
        });
    }

    public static EditStylesheet FromFile(string path, IResourceResolver? imports = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string full = Path.GetFullPath(path);
        return new EditStylesheet(full, () =>
        {
            if (!File.Exists(full)) throw new FileNotFoundException($"Editing stylesheet not found: {full}", full);
            using var stream = File.OpenRead(full);
            return Compile(stream, new Uri(full).AbsoluteUri, new ImportResolver(imports, null));
        });
    }

    public static EditStylesheet FromXml(string xml, string? baseDirectory = null, string name = "(inline)", IResourceResolver? imports = null)
    {
        ArgumentNullException.ThrowIfNull(xml);
        return FromText(xml, name, imports, baseDirectory);
    }

    public static EditStylesheet FromStream(Stream stream, string name = "(stream)", IResourceResolver? imports = null, string? baseDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        string text;
        using (stream)
        using (var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true))
            text = reader.ReadToEnd();
        return FromText(text, name, imports, baseDirectory);
    }

    private static EditStylesheet FromText(string text, string name, IResourceResolver? imports, string? baseDirectory) =>
        new(name, () =>
        {
            using var reader = new StringReader(text);
            return Compile(reader, OpaqueUri(name), new ImportResolver(imports, baseDirectory));
        });

    public static EditStylesheet FromTransform(XslCompiledTransform compiled, string name = "(compiled)")
    {
        ArgumentNullException.ThrowIfNull(compiled);
        return new EditStylesheet(name, () => compiled);
    }

    public override string ToString() => Name;

    private static string OpaqueUri(string name) => ResourceXmlResolver.OpaqueBaseUri + Uri.EscapeDataString(name);

    private static XmlReaderSettings ReaderSettings() => new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };

    private static XslCompiledTransform Compile(Stream stream, string baseUri, XmlResolver resolver)
    {
        using var reader = XmlReader.Create(stream, ReaderSettings(), baseUri);
        return Compile(reader, resolver);
    }

    private static XslCompiledTransform Compile(TextReader text, string baseUri, XmlResolver resolver)
    {
        using var reader = XmlReader.Create(text, ReaderSettings(), baseUri);
        return Compile(reader, resolver);
    }

    private static XslCompiledTransform Compile(XmlReader reader, XmlResolver resolver)
    {
        var xslt = new XslCompiledTransform();
        xslt.Load(reader, XsltSettings.Default, resolver);
        return xslt;
    }

    /// <summary>
    /// Resolves an editing stylesheet's imports by leaf name: the caller's resolver, then a file
    /// beside the importing stylesheet, then the base directory, then the stylesheets embedded here.
    /// </summary>
    private sealed class ImportResolver(IResourceResolver? imports, string? baseDirectory) : XmlResolver
    {
        public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
        {
            var b = baseUri is { IsAbsoluteUri: true } ? baseUri : new Uri(ResourceXmlResolver.OpaqueBaseUri);
            return new Uri(b, relativeUri ?? "");
        }

        public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
        {
            ArgumentNullException.ThrowIfNull(absoluteUri);
            string leaf = LeafOf(absoluteUri);

            if (leaf.Length > 0 && imports?.Open(leaf) is { } fromResolver) return fromResolver;

            if (absoluteUri.IsAbsoluteUri && absoluteUri.IsFile && File.Exists(absoluteUri.LocalPath))
                return File.OpenRead(absoluteUri.LocalPath);

            if (baseDirectory is not null && leaf.Length > 0)
            {
                string candidate = Path.Combine(baseDirectory, leaf);
                if (File.Exists(candidate)) return File.OpenRead(candidate);
            }

            if (leaf.Length > 0 && EmbeddedResources.Open("editing/" + leaf) is { } embedded) return embedded;

            throw new FileNotFoundException(
                $"Editing stylesheet '{leaf}' was not found by the import resolver, beside the stylesheet that references it, or among the ones this library embeds.",
                leaf);
        }

        private static string LeafOf(Uri uri)
        {
            string local;
            if (uri.IsAbsoluteUri)
                local = uri.IsFile ? uri.LocalPath : Uri.UnescapeDataString(uri.AbsolutePath);
            else
                local = uri.OriginalString;
            int cut = Math.Max(local.LastIndexOf('/'), local.LastIndexOf('\\'));
            return cut >= 0 ? local[(cut + 1)..] : local;
        }
    }
}

/// <summary>What new elements are made of, and what may be inserted where. Members are virtual.</summary>
public class EditTemplateCatalogue
{
    public readonly record struct PaletteContext(string Parent, string Scaffold);

    private static readonly Lazy<EditTemplateCatalogue> DefaultCatalogue = new(() => new EditTemplateCatalogue());

    public static EditTemplateCatalogue Default => DefaultCatalogue.Value;

    public EditTemplateCatalogue() { }

    // The named options.
    private static readonly InsertOption Para = new("para", "Paragraph", "para");
    private static readonly InsertOption Step = new("proceduralStep", "Step", "step");
    private static readonly InsertOption Warning = new("warning", "Warning", "warning");
    private static readonly InsertOption Caution = new("caution", "Caution", "caution");
    private static readonly InsertOption Note = new("note", "Note", "note");
    private static readonly InsertOption Title = new("title", "Title", "title");
    private static readonly InsertOption Figure = new("figure", "Figure", "figure");
    private static readonly InsertOption Table = new("table", "Table", "table");
    private static readonly InsertOption RandomList = new("randomList", "Bulleted list", "list");
    private static readonly InsertOption SequentialList = new("sequentialList", "Numbered list", "list");
    private static readonly InsertOption ListItem = new("listItem", "List item", "listItem");
    private static readonly InsertOption LevelledPara = new("levelledPara", "Section", "section");
    private static readonly InsertOption Condition = new("reqCondNoRef", "Condition", "requirement");
    private static readonly InsertOption SupportEquip = new("supportEquipDescr", "Support equipment", "requirement");
    private static readonly InsertOption Supply = new("supplyDescr", "Consumable", "requirement");
    private static readonly InsertOption Spare = new("spareDescr", "Spare", "requirement");
    private static readonly InsertOption Row = new("row", "Table row", "row");

    private static readonly InsertOption[] InStep = [Para, Step, Warning, Caution, Note, Figure, Table, RandomList, SequentialList];
    private static readonly InsertOption[] InDescription = [Para, LevelledPara, Warning, Caution, Note, Figure, Table, RandomList, SequentialList];

    public virtual IReadOnlyList<InsertOption> SiblingOptions(string parentElement) => parentElement switch
    {
        "proceduralStep" or "isolationStep" or "crewDrillStep" => InStep,
        "mainProcedure" or "correctiveProcedure" or "isolationMainProcedure" => [Step],
        "commonInfo" or "description" or "levelledPara" => InDescription,
        "safetyRqmts" => [Warning, Caution, Note],
        "reqCondGroup" or "closeRqmts" => [Condition],
        "supportEquipDescrGroup" => [SupportEquip],
        "supplyDescrGroup" => [Supply],
        "spareDescrGroup" => [Spare],
        "randomList" or "sequentialList" => [ListItem],
        "listItem" => [Para, RandomList, SequentialList, Note, Figure],
        "tbody" or "thead" or "tfoot" => [Row],
        "entry" => [Para],
        "figure" => [Title],
        _ => [],
    };

    public virtual InsertOption Another(string element, string kind) =>
        new(element, WordsOf(element), string.IsNullOrEmpty(kind) ? "unknown" : kind);

    public virtual IReadOnlyList<InsertOption> ChildOptions(string element) => element switch
    {
        "proceduralStep" or "isolationStep" or "crewDrillStep" => [Para, Step, Warning, Caution, Note, Figure, Table, Title],
        "mainProcedure" or "correctiveProcedure" => [Step],
        "randomList" or "sequentialList" => [ListItem],
        "listItem" => [Para],
        "description" => [LevelledPara, Para],
        "levelledPara" => [Para, LevelledPara],
        "reqCondGroup" or "closeRqmts" => [Condition],
        "safetyRqmts" => [Warning, Caution],
        _ => [Para],
    };

    public virtual XmlElement Create(XmlDocument doc, string element, string text = "")
    {
        ArgumentNullException.ThrowIfNull(doc);
        if (string.IsNullOrWhiteSpace(element)) throw new EditCommandException("The insert command names no element.");
        text ??= "";

        switch (element)
        {
            case "warning":
            case "caution":
                return Wrap(doc, element, Text(doc, "warningAndCautionPara", text));
            case "note":
                return Wrap(doc, element, Text(doc, "notePara", text));
            case "attention":
                return Wrap(doc, element, Text(doc, "attentionListItemPara", text));
            case "proceduralStep":
            case "isolationStep":
            case "crewDrillStep":
                return Wrap(doc, element, Text(doc, "para", text));
            case "levelledPara":
                return Wrap(doc, element, Text(doc, "title", text), doc.CreateElement("para"));
            case "randomList":
            case "sequentialList":
                return Wrap(doc, element, Create(doc, "listItem", text));
            case "listItem":
                return Wrap(doc, element, Text(doc, "para", text));
            case "definitionList":
                return Wrap(doc, element, Create(doc, "definitionListItem", text));
            case "definitionListItem":
                return Wrap(doc, element, Text(doc, "listItemTerm", text), doc.CreateElement("listItemDefinition"));
            case "figure":
                return Wrap(doc, element, Text(doc, "title", text), doc.CreateElement("graphic"));
            case "table":
            {
                var tgroup = doc.CreateElement("tgroup");
                tgroup.SetAttribute("cols", "2");
                var c1 = doc.CreateElement("colspec");
                c1.SetAttribute("colname", "col1");
                var c2 = doc.CreateElement("colspec");
                c2.SetAttribute("colname", "col2");
                tgroup.AppendChild(c1);
                tgroup.AppendChild(c2);
                tgroup.AppendChild(Wrap(doc, "thead", EmptyRow(doc)));
                tgroup.AppendChild(Wrap(doc, "tbody", EmptyRow(doc)));
                return Wrap(doc, element, Text(doc, "title", text), tgroup);
            }
            case "row":
                return EmptyRow(doc);
            case "reqCondNoRef":
                return Wrap(doc, element, Text(doc, "reqCond", text));
            case "supportEquipDescr":
            case "supplyDescr":
            case "spareDescr":
                return Wrap(doc, element,
                    Text(doc, "name", text),
                    Wrap(doc, "identNumber",
                        doc.CreateElement("manufacturerCode"),
                        Wrap(doc, "partAndSerialNumber", doc.CreateElement("partNumber"))),
                    Text(doc, "reqQuantity", "1"));
            default:
                // para, simplePara, notePara, warningAndCautionPara, title, reqCond, name,
                // shortName, reqQuantity, descrForPart, and anything else.
                return Text(doc, element, text);
        }
    }

    private static XmlElement EmptyRow(XmlDocument doc) =>
        Wrap(doc, "row", doc.CreateElement("entry"), doc.CreateElement("entry"));

    private const string Slot = "{0}";

    private static readonly PaletteContext[] DefaultContexts =
    [
        new("proceduralStep", "<content><procedure><mainProcedure><proceduralStep><para/>" + Slot + "</proceduralStep></mainProcedure></procedure></content>"),
        new("mainProcedure", "<content><procedure><mainProcedure>" + Slot + "</mainProcedure></procedure></content>"),
        new("description", "<content><description>" + Slot + "</description></content>"),
        new("safetyRqmts", "<content><procedure><preliminaryRqmts><reqSafety><safetyRqmts>" + Slot + "</safetyRqmts></reqSafety></preliminaryRqmts></procedure></content>"),
        new("reqCondGroup", "<content><procedure><preliminaryRqmts><reqCondGroup>" + Slot + "</reqCondGroup></preliminaryRqmts></procedure></content>"),
        new("supportEquipDescrGroup", "<content><procedure><preliminaryRqmts><reqSupportEquips><supportEquipDescrGroup>" + Slot + "</supportEquipDescrGroup></reqSupportEquips></preliminaryRqmts></procedure></content>"),
        new("supplyDescrGroup", "<content><procedure><preliminaryRqmts><reqSupplies><supplyDescrGroup>" + Slot + "</supplyDescrGroup></reqSupplies></preliminaryRqmts></procedure></content>"),
        new("spareDescrGroup", "<content><procedure><preliminaryRqmts><reqSpares><spareDescrGroup>" + Slot + "</spareDescrGroup></reqSpares></preliminaryRqmts></procedure></content>"),
        new("randomList", "<content><description><randomList>" + Slot + "</randomList></description></content>"),
        new("figure", "<content><description><figure>" + Slot + "<graphic/></figure></description></content>"),
        new("tbody", "<content><description><table><tgroup cols=\"2\"><tbody>" + Slot + "</tbody></tgroup></table></description></content>"),
    ];

    public virtual IReadOnlyList<PaletteContext> PaletteContexts => DefaultContexts;

    public virtual string Summary(string element) => element switch
    {
        "para" => "A paragraph of prose.",
        "proceduralStep" => "A numbered step. Steps nest, and the numbering follows.",
        "warning" => "A hazard to a person. Boxed, and printed before the step it applies to.",
        "caution" => "A hazard to the equipment. Boxed, like a warning.",
        "note" => "Information that is neither an instruction nor a hazard.",
        "attention" => "A notice the reader must attend to.",
        "title" => "The heading of the step or section it is added to.",
        "levelledPara" => "A numbered section with a title, which can hold further sections.",
        "figure" => "An illustration with a title and an ICN.",
        "table" => "A table with a title, a head row and a body row.",
        "randomList" => "A bulleted list.",
        "sequentialList" => "A numbered list.",
        "listItem" => "One more item in the list.",
        "reqCondNoRef" => "A condition that must hold before the task starts.",
        "supportEquipDescr" => "A tool or a piece of ground equipment the task needs.",
        "supplyDescr" => "A consumable, material or expendable the task needs.",
        "spareDescr" => "A spare part the task needs.",
        "row" => "One more row of the table.",
        _ => "",
    };

    protected static string WordsOf(string element)
    {
        if (string.IsNullOrEmpty(element)) return "Item";
        var sb = new System.Text.StringBuilder(element.Length + 4);
        sb.Append(char.ToUpperInvariant(element[0]));
        for (int i = 1; i < element.Length; i++)
        {
            char c = element[i];
            if (char.IsUpper(c)) sb.Append(' ').Append(char.ToLowerInvariant(c));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    protected static XmlElement Text(XmlDocument doc, string name, string text)
    {
        var e = doc.CreateElement(name);
        if (!string.IsNullOrEmpty(text)) e.AppendChild(doc.CreateTextNode(text));
        return e;
    }

    protected static XmlElement Wrap(XmlDocument doc, string name, params XmlNode[] children)
    {
        var e = doc.CreateElement(name);
        foreach (var c in children) e.AppendChild(c);
        return e;
    }
}
