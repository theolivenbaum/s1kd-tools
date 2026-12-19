// SPDX-License-Identifier: MIT

using System.Xml;
using System.Xml.Schema;
using System.Xml.Xsl;
using S1kdTools.IO;
using S1kdTools.Schemas;

namespace S1kdTools.Editing;

/// <summary>
/// Which S1000D dialect an editor speaks — an editing stylesheet and a template catalogue — and
/// the options it works with: the file system <see cref="EditSession.Open"/> reads from and the
/// schemas inserts are checked against (<see cref="S1kdToolsOptions.Schemas"/>, by default the
/// official S1000D schemas, so an object citing an S1000D schema URL is checked out of the box).
/// </summary>
public sealed class EditProfile : IS1kdEditProfile
{
    private static readonly Lazy<EditProfile> DefaultProfile = new(() => new EditProfile());

    /// <summary>The default stylesheet and catalogue, with default options.</summary>
    public static EditProfile Default => DefaultProfile.Value;

    private readonly Lazy<SchemaCompiler> _schemas;

    public EditProfile(EditStylesheet? stylesheet = null, EditTemplateCatalogue? templates = null, S1kdToolsOptions? options = null)
    {
        Stylesheet = stylesheet ?? EditStylesheet.Default;
        Templates = templates ?? EditTemplateCatalogue.Default;
        Options = options ?? S1kdToolsOptions.Default;
        _schemas = new Lazy<SchemaCompiler>(() => new SchemaCompiler(Options), LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public EditStylesheet Stylesheet { get; }
    public EditTemplateCatalogue Templates { get; }

    /// <summary>The options: file system, schemas, clock.</summary>
    public S1kdToolsOptions Options { get; }

    /// <summary>Finds and compiles the schemas objects cite (through <see cref="Options"/>; compiled schemas are kept).</summary>
    public SchemaCompiler Schemas => _schemas.Value;

    public string Name => Stylesheet.Name;

    public EditProfile With(EditStylesheet stylesheet) => new(stylesheet, Templates, Options);
    public EditProfile With(EditTemplateCatalogue templates) => new(Stylesheet, templates, Options);
    public EditProfile With(S1kdToolsOptions options) => new(Stylesheet, Templates, options ?? throw new ArgumentNullException(nameof(options)));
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

    /// <summary>
    /// A stylesheet file of <paramref name="fileSystem"/>; its imports resolve through
    /// <paramref name="imports"/>, then beside it in the same file system, then the embedded stylesheets.
    /// </summary>
    public static EditStylesheet FromFile(IS1kdFileSystem fileSystem, string path, IResourceResolver? imports = null)
    {
        ArgumentNullException.ThrowIfNull(fileSystem);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string full = fileSystem.GetFullPath(path);
        return new EditStylesheet(full, () =>
        {
            if (!fileSystem.FileExists(full)) throw new FileNotFoundException($"Editing stylesheet not found: {full}", full);
            using var stream = fileSystem.OpenRead(full);
            return Compile(stream, fileSystem.UriOf(full).AbsoluteUri, new ImportResolver(imports, null, fileSystem));
        });
    }

    /// <summary>
    /// A stylesheet given as text. Its imports resolve through <paramref name="imports"/>, then in
    /// <paramref name="baseDirectory"/> of <paramref name="fileSystem"/> when both are given (the
    /// machine's disk when only the directory is), then the embedded stylesheets.
    /// </summary>
    public static EditStylesheet FromXml(string xml, string? baseDirectory = null, string name = "(inline)", IResourceResolver? imports = null, IS1kdFileSystem? fileSystem = null)
    {
        ArgumentNullException.ThrowIfNull(xml);
        return FromText(xml, name, imports, baseDirectory, fileSystem);
    }

    /// <summary>A stylesheet read (and closed) from a stream; imports as <see cref="FromXml"/>.</summary>
    public static EditStylesheet FromStream(Stream stream, string name = "(stream)", IResourceResolver? imports = null, string? baseDirectory = null, IS1kdFileSystem? fileSystem = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        string text;
        using (stream)
        using (var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true))
            text = reader.ReadToEnd();
        return FromText(text, name, imports, baseDirectory, fileSystem);
    }

    private static EditStylesheet FromText(string text, string name, IResourceResolver? imports, string? baseDirectory, IS1kdFileSystem? fileSystem) =>
        new(name, () =>
        {
            using var reader = new StringReader(text);
            var fs = fileSystem ?? (baseDirectory is not null ? PhysicalFileSystem.Default : null);
            return Compile(reader, OpaqueUri(name), new ImportResolver(imports, baseDirectory, fs));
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
    /// beside the importing stylesheet, then the base directory (both in <paramref name="fs"/>, when
    /// there is one), then the stylesheets embedded here.
    /// </summary>
    private sealed class ImportResolver(IResourceResolver? imports, string? baseDirectory, IS1kdFileSystem? fs = null) : XmlResolver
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

            if (fs is not null && fs.PathOf(absoluteUri) is { } beside && fs.FileExists(beside))
                return fs.OpenRead(beside);

            if (fs is not null && baseDirectory is not null && leaf.Length > 0)
            {
                string candidate = Path.Combine(baseDirectory, leaf);
                if (fs.FileExists(candidate)) return fs.OpenRead(candidate);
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

    // Lists are not offered beside a paragraph: from Issue 4.0 on, randomList and sequentialList
    // are content of para, not of a step, a description or a list item (REVIEW-data F14).
    private static readonly InsertOption[] InStep = [Para, Step, Warning, Caution, Note, Figure, Table];
    private static readonly InsertOption[] InDescription = [Para, LevelledPara, Warning, Caution, Note, Figure, Table];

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
        "listItem" => [Para, Note],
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

    /// <summary>
    /// The schema an object's inserts are checked against: by default the one its
    /// <c>xsi:noNamespaceSchemaLocation</c> names, found through <paramref name="schemas"/> (the
    /// profile's <see cref="EditProfile.Schemas"/>); null leaves the decision to <see cref="Fits"/>.
    /// </summary>
    public virtual XmlSchemaSet? Schema(XmlDocument doc, SchemaCompiler schemas) =>
        (schemas ?? throw new ArgumentNullException(nameof(schemas))).For(doc);

    /// <summary>
    /// The catalogue's own order rules, used where the object's schema is not available: may
    /// <paramref name="element"/> go into <paramref name="parent"/> between the child elements
    /// <paramref name="previous"/> and <paramref name="next"/> (null: the start / the end)?
    /// Elements and parents it has no rule for are allowed.
    /// </summary>
    public virtual bool Fits(XmlElement parent, XmlElement? previous, XmlElement? next, string element)
    {
        ArgumentNullException.ThrowIfNull(parent);
        string p = parent.Name;

        // From Issue 4.0 on, closeRqmts holds a reqCondGroup, not the conditions themselves; and
        // the isolation main procedure is made of isolation steps, not procedural steps.
        if (p == "closeRqmts" && element.StartsWith("reqCond", StringComparison.Ordinal) && element != "reqCondGroup") return false;
        if (p == "isolationMainProcedure" && element == "proceduralStep") return false;

        if (p is "reqCondGroup" or "closeRqmts")
        {
            // noConds stands alone; the conditions are a list of their own.
            bool hasNoConds = parent.ChildNodes.OfType<XmlElement>().Any(c => c.Name == "noConds");
            bool hasOthers = parent.ChildNodes.OfType<XmlElement>().Any(c => c.Name != "noConds");
            return element == "noConds" ? !hasNoConds && !hasOthers : !hasNoConds;
        }

        int rank = Rank(p, element);
        if (rank == Unranked)
        {
            // The catalogue offers a paragraph inside any container; without a schema, only those
            // known to hold paragraphs, or already holding one, are taken at their word.
            if (element == "para")
                return p is "description" or "commonInfo" or "listItem" or "entry"
                    || parent.ChildNodes.OfType<XmlElement>().Any(c => c.Name == "para");
            return true;
        }
        if (rank == Never) return false;
        if (rank == 0 && parent.ChildNodes.OfType<XmlElement>().Any(c => c.Name == element)) return false;

        int before = previous is null ? Unranked : Rank(p, previous.Name);
        int after = next is null ? Unranked : Rank(p, next.Name);
        if (before >= 0 && before > rank) return false;
        if (after >= 0 && after < rank) return false;
        return true;
    }

    private const int Unranked = -1;
    private const int Never = -2;

    /// <summary>
    /// Where a child goes in the parents whose order matters most (rank 0 = a single heading;
    /// lower ranks come first). The S1000D content models of Issue 4.0 to 7: a step is title?,
    /// warning*, caution*, then notes, paragraphs, figures and tables, then its sub-steps; a
    /// levelled paragraph is title?, warning*, caution*, content, then levelled paragraphs; common
    /// information is title?, figures, notes and paragraphs, then commonInfoDescrPara* (a
    /// commonInfoDescrPara: title?, content, commonInfoDescrPara*); safety requirements are
    /// warning*, caution*, note*; a figure is title, graphic+, legend?.
    /// </summary>
    private static int Rank(string parent, string child) => parent switch
    {
        "proceduralStep" => child switch
        {
            "title" => 0,
            "warning" => 1,
            "caution" => 2,
            "proceduralStep" or "proceduralStepAlts" => 4,
            "crewDrillStep" or "isolationStep" or "if" or "elseIf" or "case" => Never,
            _ => 3,
        },
        "crewDrillStep" => child switch
        {
            "title" => 0,
            "warning" => 1,
            "caution" => 2,
            "crewDrillStep" or "if" or "elseIf" or "case" => 4,
            "proceduralStep" or "isolationStep" => Never,
            _ => 3,
        },
        "isolationStep" => child switch
        {
            "title" => 0,
            "warning" => 1,
            "caution" => 2,
            "isolationStepQuestion" => 4,
            "isolationStepAnswer" => 5,
            "para" or "proceduralStep" or "crewDrillStep" => Never,
            _ => 3,
        },
        "levelledPara" => child switch
        {
            "title" => 0,
            "captionGroup" => 1,
            "warning" => 2,
            "caution" => 3,
            "levelledPara" or "levelledParaAlts" => 5,
            _ => 4,
        },
        "commonInfo" => child switch
        {
            "title" => 0,
            "figure" or "figureAlts" => 1,
            "note" or "para" => 2,
            "commonInfoDescrPara" or "commonInfoDescrParaAlts" => 3,
            _ => Never,
        },
        "commonInfoDescrPara" => child switch
        {
            "title" => 0,
            "commonInfoDescrPara" or "commonInfoDescrParaAlts" => 2,
            "warning" or "caution" or "levelledPara" => Never,
            _ => 1,
        },
        "safetyRqmts" => child switch
        {
            "warning" => 1,
            "caution" => 2,
            "note" => 3,
            _ => Never,
        },
        "figure" => child switch
        {
            "title" => 0,
            "graphic" => 1,
            "legend" => 2,
            _ => Unranked,
        },
        _ => Unranked,
    };

    public virtual XmlElement Create(XmlDocument doc, string element, string text = "", XmlSchemaSet? schema = null)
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
                return Wrap(doc, element, Create(doc, "listItem", text, schema));
            case "listItem":
                return Wrap(doc, element, Text(doc, "para", text));
            case "definitionList":
                return Wrap(doc, element, Create(doc, "definitionListItem", text, schema));
            case "definitionListItem":
                return Wrap(doc, element, Text(doc, "listItemTerm", text), doc.CreateElement("listItemDefinition"));
            case "figure":
            {
                // graphic/@infoEntityIdent is required and is an xs:ENTITY: it must name an unparsed
                // entity of the document. The new figure points at a placeholder ICN (CAGE-code form,
                // Chap 4.4 Para 2.1), which the insert command declares, for the author to replace.
                var graphic = doc.CreateElement("graphic");
                graphic.SetAttribute("infoEntityIdent", PlaceholderIcn);
                return Wrap(doc, element, Text(doc, "title", text), graphic);
            }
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
                // shortName, reqQuantity, descrForPart, and anything else. Where the object's schema
                // says the element holds no text (element-only or empty content), the text is left out.
                return Text(doc, element, text.Length > 0 && !HoldsText(schema, element) ? "" : text);
        }
    }

    /// <summary>The ICN a new figure's graphic points at until the author gives the real one.</summary>
    public const string PlaceholderIcn = "ICN-00000-00000-001-01";

    private const string PlaceholderNotation = "cgm";

    /// <summary>
    /// Whether the object's schema lets <paramref name="element"/> (its global declaration) hold
    /// text; true when there is no schema or no such declaration.
    /// </summary>
    private static bool HoldsText(XmlSchemaSet? schema, string element)
    {
        if (schema is null) return true;
        if (schema.GlobalElements[new XmlQualifiedName(element)] is not XmlSchemaElement { ElementSchemaType: { } type }) return true;
        return type is not XmlSchemaComplexType complex
            || complex.IsMixed
            || complex.ContentType is XmlSchemaContentType.TextOnly or XmlSchemaContentType.Mixed;
    }

    /// <summary>
    /// After an insert: when the inserted element (or one inside it) points at
    /// <see cref="PlaceholderIcn"/>, the document declares that entity.
    /// </summary>
    internal static void DeclarePlaceholders(XmlDocument doc, XmlElement inserted)
    {
        bool uses = inserted.GetAttribute("infoEntityIdent") == PlaceholderIcn
            || inserted.SelectSingleNode(".//*[@infoEntityIdent='" + PlaceholderIcn + "']") is not null;
        if (uses) DeclarePlaceholderIcn(doc);
    }

    /// <summary>
    /// Declares <see cref="PlaceholderIcn"/> as an unparsed entity (and its notation) in the internal
    /// DTD subset of <paramref name="doc"/>, appending to what is there, unless it is declared already.
    /// </summary>
    protected static void DeclarePlaceholderIcn(XmlDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var old = doc.DocumentType;
        string subset = old?.InternalSubset ?? "";
        if (old?.Entities?.GetNamedItem(PlaceholderIcn) is not null) return;

        var sb = new System.Text.StringBuilder(subset.TrimEnd());
        sb.Append('\n');
        if (old?.Notations?.GetNamedItem(PlaceholderNotation) is null)
            sb.Append("<!NOTATION ").Append(PlaceholderNotation).Append(" SYSTEM \"").Append(PlaceholderNotation).Append("\">\n");
        sb.Append("<!ENTITY ").Append(PlaceholderIcn).Append(" SYSTEM \"").Append(PlaceholderIcn).Append(".CGM\" NDATA ")
          .Append(PlaceholderNotation).Append(">\n");

        string name = old?.Name ?? doc.DocumentElement?.Name ?? "dmodule";
        var created = doc.CreateDocumentType(name, old?.PublicId, old?.SystemId, sb.ToString());
        if (old is not null) doc.ReplaceChild(created, old);
        else if (doc.DocumentElement is { } root) doc.InsertBefore(created, root);
        else doc.AppendChild(created);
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
