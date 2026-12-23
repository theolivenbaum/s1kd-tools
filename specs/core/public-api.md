# Core: the public API surface consumers rely on

> **Since the options/file-system/schemas wave** (see `PROGRESS.md`, "Options, file system and
> embedded schemas"): every path-taking API takes an `IS1kdFileSystem` (or reads it from
> `S1kdToolsOptions`), `EditSchemas` is replaced by `SchemaCompiler`/`EditProfile.Schemas`,
> `IS1kdToolsProvider.Create` takes options, and the 35 tool classes live in Core. Where this
> file shows an older signature, the clean room's README files and PROGRESS.md are current.

What `S1kdTools.Core` must expose so that the MIT code in this repository — the interfaces'
run-time discovery (`src/S1kdTools.Interfaces`), the editor back-end
(`src/S1kdTools.Editor.Server`) and, through it, the sample host
(`samples/editor/S1kdTools.EditorServer`) — compiles and behaves unchanged against the
reimplementation. Signatures only; semantics are summarised here and specified in the
referenced files. Members used only by the original's own tests or tools are listed in the
area files (`foundation.md`, `applicability.md`, `metadata.md`), not here.

---

## 1. Assembly, namespaces, package

| item | value | why it matters |
|---|---|---|
| Assembly name | **`S1kdTools.Core`** | `S1kdToolsRuntime.ImplementationAssemblyName` is `"S1kdTools.Core"`: an application compiled against the interfaces alone loads Core by this name. |
| Project path | `src/S1kdTools.Core/S1kdTools.Core.csproj` | `src/S1kdTools.Editor.Server/S1kdTools.Editor.Server.csproj` has a `ProjectReference` to `..\S1kdTools.Core\S1kdTools.Core.csproj`. |
| Target framework | **net11.0** (the original: net10.0) | `X-Ray.Pdf` needs it. Core, Cli, Editor.Server, the tests and the sample host move together; Interfaces and Schemas stay net8.0. |
| Root namespace | `S1kdTools` | — |
| Namespaces | `S1kdTools` (XML, CSDB, metadata, applicability, BREX, rendering, resources), `S1kdTools.Editing` (editing engine), `S1kdTools.Pdf` (PDF comparison), `S1kdTools.Xslt` (EXSLT shim), `S1kdTools.Glue` (the provider) | Editor.Server writes `using S1kdTools;` and `using S1kdTools.Editing;` and uses the types below unqualified. Note `S1kdTools.IResourceResolver`, `S1kdTools.Editing.EditCommand`, `EditDocument`, `PaletteEntry`, the exceptions etc. live in the **interfaces** assembly under these same namespaces; Core must not redefine them. |
| Project reference | `src/S1kdTools.Interfaces` | Core implements its contract. |
| NuGet: rendering | **`FOP.Sharp` 26.12.9693** (C# port of Apache FOP; ≥ 26.8.4328 is required for the resource hook used by `FoRenderer.Render(..., resources)`) | third-party, may be used by the clean room |
| NuGet: PDF reading | **`X-Ray.Pdf` 26.12.9842** (MIT, pure managed; the original uses PdfPig 0.1.15) | for `pdfdiff` / `pdfdump` (`specs/core/pdf.md`) |
| Embedded resources | everything under the project's `Resources/` folder, addressed as `"<folder>/<file>"` | `foundation.md` §5; `EditStylesheet.DefaultResource = "editing/edit.xsl"` |
| Package metadata (original) | PackageId `S1kdTools.Core`, version 0.1.0 | the reimplementation is MIT, so its licence expression differs |

## 2. The glue contract with `S1kdTools.Interfaces`

The interfaces assembly (MIT, readable by the clean room) defines `IS1kdToolsProvider`,
`S1kdToolsProviderAttribute`, `IS1kdTools`, `IS1kdEditing`, `IS1kdEditProfile`,
`IS1kdEditView`, `IS1kdBrex`, `IS1kdRendering`, `S1kdRenderFormat` and
`S1kdToolsRuntime`. Read them there. Core's obligations:

1. Carry exactly one assembly attribute
   `[assembly: S1kdTools.S1kdToolsProvider(typeof(<provider>))]`.
   The original names `S1kdTools.Glue.S1kdToolsGlue`.
2. The provider type is public, has a public parameterless constructor and implements
   `IS1kdToolsProvider` (`IS1kdTools Create()`). The original's provider also implements
   `IS1kdTools` itself and `Create()` returns a new instance.
3. `IS1kdTools.Version` — the informational version of the Core assembly with any `+metadata`
   suffix removed, else the assembly version, else `""`.
4. `IS1kdTools.Editing`, `.Brex`, `.Rendering` implemented as below. Their detailed semantics
   are specified in `specs/core/editing.md` (editing) and `specs/core/rendering.md` (rendering);
   this is the mapping onto Core.

| interface member | implemented as |
|---|---|
| `IS1kdEditing.DefaultProfile` | `EditProfile.Default` |
| `CreateProfile(Stream stylesheet, string name, IResourceResolver? imports)` | `EditProfile.Default.With(EditStylesheet.FromStream(stylesheet, name, imports: imports))` |
| `Project(string xml, IS1kdEditProfile? profile)` | `EditSession.Parse(xml, profile)` → view of (`Model`, `Xml`) |
| `Normalize(string xml)` | `EditSession.Parse(xml).Xml` |
| `Apply(string xml, IReadOnlyList<EditCommand> commands, IS1kdEditProfile? profile)` | null commands → `ArgumentNullException`; parse with `XmlUtils.ReadMem` — a parse failure becomes `EditCommandException("The source is not well-formed XML, so blocks cannot be edited until it is: " + parserMessage)`; then `EditCommands.ApplyAll`; result = `XmlUtils.SaveDoc` bytes decoded as UTF-8 |
| `Describe(commands)` | `EditSession.Label(commands)` |
| `Palette(string xml, profile)` | `EditPalette.Build(EditSession.Parse(xml, p).Model, p)` |
| `Revision(string text)` | `EditRevision.Of(text)` |
| `Merge(base, edited, current)` | `EditRebase.Merge(base, edited, current)` |
| (any profile argument) | null → `EditProfile.Default`; an `EditProfile` → itself; any other implementation → `ArgumentException` saying the type is not a profile this library made and to use `CreateProfile` or `DefaultProfile` |
| `IS1kdBrex.DefaultBrexCode(XmlDocument)` | `BrexCheck.DefaultBrexDmc(doc)` |
| `IS1kdBrex.CheckDefault(doc, bool checkValues = true, bool checkNotations = true)` | `BrexCheck.CheckDefault(doc, opts, out report)` with `Values`/`Notations` set from the flags; returns the report |
| `IS1kdRendering.CompileStylesheet(string name, IResourceResolver stylesheets)` | null resolver → `ArgumentNullException`; `stylesheets.Open(name)` or `FileNotFoundException("There is no stylesheet called '<name>'.")`; read with DTD ignored and no resolver, base URI `ResourceXmlResolver.OpaqueBaseUri + Uri.EscapeDataString(name)`; compile with `XsltSettings.Default` and `new ResourceXmlResolver(stylesheets, allowFileSystem: false)` |
| `IS1kdRendering.Render(Stream fo, Stream output, S1kdRenderFormat format, IResourceResolver? resources)` | `FoRenderer.Render(fo, output, (RenderFormat)(int)format, resources: resources)` — so `RenderFormat` and `S1kdRenderFormat` must have the same numeric values |

Adding a member to an interface is a breaking change for every Core built before it; the two
packages move together.

## 3. Types and members used by `S1kdTools.Editor.Server`

### 3.1 `S1kdTools.XmlUtils` (static) — `foundation.md` §2

```
public static XmlDocument ReadMem(string xml);                 // DocumentCheck: parse the text being checked
public static void SaveDoc(XmlDocument doc, Stream stream);    // glue
```

### 3.2 Resource resolution — `foundation.md` §6

```
namespace S1kdTools;
public static class ResourceResolvers {
    public static IResourceResolver None { get; }
    public static IResourceResolver Directory(IEnumerable<string> directories, IEnumerable<string>? extensions = null);
    public static IResourceResolver Directory(params string[] directories);
    public static IResourceResolver Embedded(string prefix = "");
    public static IResourceResolver Compose(params IResourceResolver?[] resolvers);
    public static IResourceResolver FromDelegate(Func<string, Stream?> open);
}
public sealed class ResourceXmlResolver : System.Xml.XmlResolver {
    public ResourceXmlResolver(IResourceResolver resources, bool allowFileSystem = true);
    public const string OpaqueBaseUri = "s1kd-resource:///";
    public override Uri ResolveUri(Uri? baseUri, string? relativeUri);
    public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn);
}
```

Editor.Server calls `ResourceResolvers.Directory([dir])` and
`ResourceResolvers.Directory([graphicsDir], GraphicExtensions)` (collection expressions — so the
`IEnumerable<string>` overload must be the one a `string[]`/collection literal binds to, with the
optional `extensions`), `new ResourceXmlResolver(resolver)` and `ResourceXmlResolver.OpaqueBaseUri`.

### 3.3 BREX — `specs/core/brexcheck.md` (the library; the CLI is `specs/tools/brexcheck.md`)

```
namespace S1kdTools;
[Flags] public enum BrexCheckOptions {
    None = 0, Values = 1, Sns = 2, StrictSns = 4, UnstrictSns = 8,
    Notations = 16, NormalLog = 32, VerboseLog = 64 }
public static class BrexCheck {
    public static int CheckDefault(XmlDocument doc, BrexCheckOptions opts, out XmlDocument report);
    public static string DefaultBrexDmc(XmlDocument doc);
    public static XmlDocument? LoadDefaultBrex(string code);
    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, out XmlDocument report);
    public static int Check(XmlDocument doc, XmlDocument brex, BrexCheckOptions opts, string docPath, string brexPath, out XmlDocument report);
    // + chain overloads taking IReadOnlyList<BrexModule> (see brexcheck.md)
}
```

- `DefaultBrexDmc(doc)` — from the root's `xsi:noNamespaceSchemaLocation` (empty if absent):
  empty or containing `S1000D_7` → `DMC-S1000D-J-04-10-0301-00A-022A-D`; `S1000D_6` → `…-H-…`;
  `S1000D_5-0` → `…-G-…`; `S1000D_4-2` → `…-F-…`; `S1000D_4-1` → `…-E-…`; `S1000D_4-0` → `…-D-…`
  (also matches `4-0-1`); anything else → `DMC-AE-A-04-10-0301-00A-022A-D`. Tested in that order.
- `LoadDefaultBrex(code)` — the embedded default BREX for one of those codes or for
  `DMC-S1000D-A-04-10-0301-00A-022A-D`; null for any other code. Files:
  `specs/s1000d/default-brex/` (J → `_001-00_EN-US`, H `_001-00`, G `_001-00`, F `_001-00`,
  E `_012-00`, D `_006-00`, A `_005-00`, AE `_003-00`).
- `CheckDefault` — `LoadDefaultBrex(DefaultBrexDmc(doc))` (throws `InvalidOperationException`
  `No default BREX found for <code>.` if null — cannot happen for the codes above), then `Check`
  with document path `doc.BaseURI` and BREX path = the code. Returns the error count (0 =
  conforms) and the XML report (`brexCheck` root; format in `specs/core/brexcheck.md`). Editor.Server reads
  the report to produce findings.

### 3.4 Rendering — `specs/core/rendering.md`

```
namespace S1kdTools;
public enum RenderFormat { Pdf = 0, Text = 1, Markdown = 2, Html = 3 }
public static class FoRenderer {
    public static void Render(Stream foInput, Stream output, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null);
    public static byte[] Render(string foXml, RenderFormat format,
        IReadOnlyList<string>? fontDirs = null, bool native = false, IResourceResolver? resources = null);
    public static XmlDocument MergeFo(IReadOnlyList<XmlDocument> foDocs);
    public static MemoryStream SerializeFo(XmlDocument fo);
}
```

Editor.Server calls `FoRenderer.Render(input, output, RenderFormat.Pdf, resources: …)`.

### 3.5 Editing — `specs/core/editing.md`

```
namespace S1kdTools.Editing;

public sealed class EditProfile : IS1kdEditProfile {
    public static EditProfile Default { get; }
    public EditProfile(EditStylesheet? stylesheet = null, EditTemplateCatalogue? templates = null);
    public EditStylesheet Stylesheet { get; }
    public EditTemplateCatalogue Templates { get; }
    public string Name { get; }                                  // Stylesheet.Name
    public EditProfile With(EditStylesheet stylesheet);
    public EditProfile With(EditTemplateCatalogue templates);
}

public sealed class EditStylesheet {
    public const string DefaultResource = "editing/edit.xsl";
    public static EditStylesheet Default { get; }
    public string Name { get; }
    public static EditStylesheet Embedded(string resourcePath, IResourceResolver? imports = null);
    public static EditStylesheet FromFile(string path, IResourceResolver? imports = null);
    public static EditStylesheet FromXml(string xml, string? baseDirectory = null, string name = "(inline)", IResourceResolver? imports = null);
    public static EditStylesheet FromStream(Stream stream, string name = "(stream)", IResourceResolver? imports = null, string? baseDirectory = null);
    public static EditStylesheet FromTransform(XslCompiledTransform compiled, string name = "(compiled)");
}

public class EditTemplateCatalogue {                              // overridable: members are virtual
    public static EditTemplateCatalogue Default { get; }
    // SiblingOptions, Another, ChildOptions, Create, PaletteContexts, Summary — see editing.md
}

public sealed class EditSession {
    public EditSession(XmlDocument doc, EditProfile? profile = null);
    public static EditSession Open(string path, EditProfile? profile = null);
    public static EditSession Parse(string xml, EditProfile? profile = null);
    public EditProfile Profile { get; }
    public XmlDocument Document { get; }
    public EditDocument Model { get; }
    public string Xml { get; }
    public int UndoDepth { get; }
    public int RedoDepth { get; }
    public string? UndoLabel { get; }
    public string? RedoLabel { get; }
    public EditDocument Apply(IReadOnlyList<EditCommand> commands);
    public EditDocument Apply(EditCommand command);
    public EditDocument SetXml(string xml, string label = "Edit source");
    public bool Undo();
    public bool Redo();
    public static string Label(IReadOnlyList<EditCommand> commands);
}

public static class EditCommands {
    public static void Apply(XmlDocument doc, EditCommand command, EditProfile? profile = null);
    public static void ApplyAll(XmlDocument doc, IEnumerable<EditCommand> commands, EditProfile? profile = null);
    public static XmlElement Resolve(XmlDocument doc, string path);
}

public static class EditPalette {
    public static IReadOnlyList<PaletteEntry> Build(EditProfile? profile = null);
    public static IReadOnlyList<PaletteEntry> Build(EditDocument document, EditProfile? profile = null);
    public static IReadOnlyList<PaletteEntry> Offered(IEnumerable<PaletteEntry> catalogue, EditDocument document);
}

public static class EditRevision { public static string Of(string? xml); }

public static class EditRebase {
    public static string Apply(string baseXml, IReadOnlyList<EditCommand> commands, string currentXml, EditProfile? profile = null);
    public static string Merge(string baseXml, string editedXml, string currentXml);
}
```

What Editor.Server uses of these: `EditProfile.Default` and `EditProfile?` parameters (in
`EditorOptions.Profile`, `CsdbLibrary`); `EditSession.Open`, `.Model`, `.Xml`, `.Apply(commands)`,
`.SetXml(xml)` and `.SetXml(xml, label)`, `.Undo()`, `.Redo()`, `.UndoDepth`, `.UndoLabel`,
`.RedoDepth`, `.RedoLabel`, `EditSession.Label(commands)`; `EditPalette.Build(profile)` and
`Build(model, profile)`; `EditRevision.Of`; `EditRebase.Apply` and `Merge`. The glue
additionally uses `EditSession.Parse`, `EditCommands.ApplyAll`, `EditStylesheet.FromStream` and
`EditProfile.With`.

Exceptions the server catches and maps to HTTP results are defined in the interfaces assembly
(`EditCommandException` → 400, `EditConflictException` → 409, plus standard
`FileNotFoundException`/`KeyNotFoundException` → 404, `XmlException` → 400). Core's editing
members must throw those types in the situations `editing.md` describes, because the HTTP status
is chosen by type.

## 4. Other public Core types (not used by the MIT consumers)

Present in the original and used by its tools and tests; the clean room provides whatever its
own CLI needs, and should keep these names where it provides them so tests can be written the
same way:

| type | spec |
|---|---|
| `Csdb`, `XmlUtils` (rest), `LineInfo`, `EmbeddedResources`, `Icn` | `foundation.md` |
| `Applicability` | `applicability.md` |
| `Metadata`, `MetadataKey` | `metadata.md` |
| `Instance` (applicability filtering: `Filter`, `FilterMode`, `DefineApplicValue`, …) | `specs/core/instance.md` |
| `BrexCheck` (rest), `BrexModule`, `BrexSeverityLevels` | `specs/core/brexcheck.md` |
| `S1kdTools.Pdf.*` (`PdfExtractor`, `PdfComparer`/`PdfComparison`, reports, …) | `specs/core/pdf.md` |
| `S1kdTools.Xslt.Exslt` and module classes | `foundation.md` §8 |
| `S1kdTools.Editing.*` (rest: `EditProjection`, `EditInsertOptions`, `TextMerge`) | `editing.md` |

The CLI tool classes are **not** in Core (they are in `S1kdTools.Cli`, namespace
`S1kdTools.Tools`), and nothing in the MIT code references them.

## 5. Test scenarios

1. Build `src/S1kdTools.Editor.Server` against the new `src/S1kdTools.Core` with no source change.
2. `S1kdToolsRuntime.TryCreate()` in a process that has loaded `S1kdTools.Core` returns an
   `IS1kdTools`; with only the interfaces assembly deployed it returns null and `Create()` throws
   `S1kdToolsNotAvailableException`.
3. `IS1kdTools.Version` equals the Core package version (e.g. `0.1.0`).
4. Glue: `Editing.Apply(xml, [], null)` on well-formed XML returns it re-serialised
   (`<?xml version="1.0" encoding="utf-8"?>…`); on malformed XML throws `EditCommandException`
   whose message starts `The source is not well-formed XML, so blocks cannot be edited until it is: `.
5. Glue: passing a foreign `IS1kdEditProfile` implementation → `ArgumentException`.
6. `Brex.DefaultBrexCode` for a doc citing `S1000D_4-2` → `DMC-S1000D-F-04-10-0301-00A-022A-D`;
   with no schema → `…-J-…`; citing `S1000D_3-0` → `DMC-AE-A-04-10-0301-00A-022A-D`.
7. `Rendering.CompileStylesheet("missing.xsl", resolver)` → `FileNotFoundException` "There is no
   stylesheet called 'missing.xsl'."; a stylesheet that imports `common.xsl` compiles when the
   resolver has it and fails (file system not consulted) when it does not.
8. `(int)RenderFormat.X == (int)S1kdRenderFormat.X` for Pdf, Text, Markdown, Html.
