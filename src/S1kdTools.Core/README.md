# S1kdTools.Core

A .NET library for [S1000D](http://www.s1000d.org) technical-publication data: data
modules, publication modules and the other objects of a common source database (CSDB).

This is an **independent, MIT-licensed implementation**. It was written from written
specifications and by comparing its behaviour with a compiled reference program; it shares no
code with the original s1kd-tools. It is the library behind the `s1kd` command-line program
([S1kdTools.Cli](https://www.nuget.org/packages/S1kdTools.Cli)) and the implementation that
[S1kdTools.Interfaces](https://www.nuget.org/packages/S1kdTools.Interfaces) finds at run time.

Target: net11.0. Dependencies: `S1kdTools.Interfaces`, `S1kdTools.Schemas` (the official
S1000D schemas, embedded), `FOP.Sharp` (XSL-FO rendering), `X-Ray.Pdf` (PDF reading). All
stylesheets, templates and data files are embedded resources.

## The library takes nothing from its surroundings

Core reads **no environment variable, no current directory, no clock and no file** of its own.
Everything it would otherwise take from the process is in `S1kdToolsOptions`
(`S1kdTools.Interfaces`), which a host passes in:

| option | what it is | when null |
|---|---|---|
| `FileSystem` (`IS1kdFileSystem`) | where every path an operation is given, and every file it looks for (`.defaults`, `.dmtypes`, `.brexmap`, …), lives | the machine's disk, relative paths against the process's current directory (`PhysicalFileSystem.Default`) |
| `Schemas` (`IS1kdSchemaProvider`) | where the schemas objects cite come from | the official S1000D schemas embedded in `S1kdTools.Schemas` |
| `Resources` (`IResourceResolver`) | named resources (illustrations) for operations given no resolver of their own | none |
| `Language`, `Country` | the language/country of new objects when neither the request nor the project defaults give one | `und` / `ZZ` |
| `TempDirectory` | a directory of `FileSystem` for files an external program must read (appcheck `-e`) | the file system's current directory |
| `Clock` (`TimeProvider`) | "today" (issue dates, EXSLT dates) and the local time zone | the system clock |

The command-line program is the only place that reads its surroundings: it builds the options
from `LANG`, the system temporary directory and the disk (`Program.OptionsFromEnvironment`).

### File systems (`S1kdTools.IO`)

`IS1kdFileSystem` (in `S1kdTools.Interfaces`) is a small file system: existence, read, create,
delete, move, enumerate, timestamps, read-only flags, directories; paths are strings with `/`
(or the platform's separator), relative ones resolved against its `CurrentDirectory`.

```csharp
using S1kdTools.IO;

IS1kdFileSystem disk   = PhysicalFileSystem.Default;              // the disk, as System.IO sees it
IS1kdFileSystem fixedd = PhysicalFileSystem.At("/srv/csdb");      // relative paths against a fixed directory
IS1kdFileSystem jail   = PhysicalFileSystem.Rooted("/srv/csdb");  // "/" is /srv/csdb; ".." never climbs out
var memory = new InMemoryFileSystem()                             // documents in, documents out
    .AddFile("/csdb/.defaults", "languageIsoCode en\ncountryIsoCode GB\n")
    .AddFile("/csdb/DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-GB.XML", xml);
memory.CurrentDirectory = "/csdb";
```

Extension methods give the `File.ReadAll…`/`WriteAll…` conveniences (`ReadAllText`,
`WriteAllBytes`, `CopyFile`, …), `LoadXml` (an XML document read as `XmlDocument.Load` reads one,
base URI = the file's URI), `UriOf`/`PathOf`; `FileSystems.WithCurrentDirectory` views a file
system from another directory; `FileSystemXmlResolver` resolves stylesheet imports and
`document()` back into a file system and never to the network.

### Schemas (`S1kdTools.Schemas`)

```csharp
using S1kdTools.Schemas;

var compiler = new SchemaCompiler(options);            // the options' file system and schema provider
XmlSchemaSet? set = compiler.For(doc);                 // the schema doc's xsi:noNamespaceSchemaLocation names
SchemaValidationResult r = SchemaValidation.Validate(doc, options);
bool ok = r.IsValid;                                    // r.Findings: line, error/warning, message

// A project's own schemas in front of the official ones:
var mine = SchemaProviders.FromFileSystem(fs, ["/project/schemas"]);   // mirror or flat layout
var options2 = options with { Schemas = SchemaProviders.Compose(mine, SchemaProviders.Official) };
```

`SchemaCompiler.Load(location, documentBaseUri)` looks a location up as a file of the file
system (relative ones beside the citing document, then against the current directory), then —
for any other URL, such as the `http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd` an
object cites — through the provider. Imports resolve the same way; the W3C `xml.xsd` is answered
locally. Schemas from a provider are compiled once per provider.

## Usage

```csharp
using S1kdTools;
using S1kdTools.Editing;
using S1kdTools.IO;
using S1kdTools.Tools;

var options = new S1kdToolsOptions { FileSystem = memory, Clock = TimeProvider.System };

// Read and write objects the way the command-line tools do.
XmlDocument dm = XmlUtils.ReadDoc(memory, "DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-GB.XML");
XmlUtils.SaveDoc(dm, memory, "copy.xml");

// Metadata, by the same key names as `s1kd metadata`.
string? issue = Metadata.Get(dm, "issueNumber");

// Check against the default BREX of the object's issue; the report is the brexcheck XML report.
BrexCheck.CheckDefault(dm, BrexCheckOptions.Values | BrexCheckOptions.Notations, out XmlDocument report);

// Any of the 35 tools, in-process, on the options' file system (here: in memory).
ToolResult created = ToolRegistry.Find("newdm")!.Run(["-#", "EX-A-00-00-00-00A-520A-A", "-t", "Wheel", "-v"], options);
ToolResult valid   = ToolRegistry.Find("validate")!.Run(["-v", created.Stdout.Trim()], options);
ToolResult refs    = ToolRegistry.Find("refs")!.Run(["PMC-EX-12345-00001-00_000-01_EN-GB.XML"], options);

// Render XSL-FO to PDF, text, Markdown or HTML; illustrations from the CSDB.
var icns = ResourceResolvers.Directory(memory, ["/csdb"], [".png", ".cgm"]);
FoRenderer.Render(foStream, pdfStream, RenderFormat.Pdf, resources: icns, options: options);

// Edit by blocks: project, apply a command, undo. Inserts are checked against the embedded schema.
var session = EditSession.Open("DMC-….XML", EditProfile.Default.With(options));
EditDocument model = session.Model;
```

(See the XML documentation of each type for the exact signatures.)

Applications that must not take a compile-time dependency on this package reference
`S1kdTools.Interfaces` alone and call `S1kdToolsRuntime.TryCreate(options)`; Core registers its
implementation with `[assembly: S1kdToolsProvider(typeof(S1kdTools.Glue.S1kdToolsGlue))]`, whose
`new S1kdToolsGlue(options)` is the same thing with a compile-time reference.

## Public API at a glance

| namespace | types | what for |
|---|---|---|
| `S1kdTools` | `S1kdToolsOptions` (Interfaces), `S1kdToolsOptionsExtensions` | the options and this implementation's defaults for them |
| `S1kdTools.IO` | `IS1kdFileSystem` (Interfaces), `PhysicalFileSystem`, `InMemoryFileSystem`, `FileSystems`, `FileSystemExtensions`, `FileSystemXmlResolver` | the file-system abstraction |
| `S1kdTools.Schemas` | `IS1kdSchemaProvider` (Interfaces), `S1000DSchemas` (S1kdTools.Schemas), `SchemaProviders`, `SchemaCompiler`, `SchemaValidation` | schemas by location, compiled and cached; validation as a call |
| `S1kdTools.Tools` | `Tool`, `ToolRegistry`, `ToolIO`, `ToolResult`, the 35 tool classes | every `s1kd` tool, runnable in-process with options |
| `S1kdTools` | `XmlUtils`, `Csdb`, `LineInfo`, `EmbeddedResources`, `ResourceResolvers`, `ResourceXmlResolver` | reading/writing XML as the tools do, `XPathOf`, CSDB file names and codes, ranges and sets, configuration-file lookup, resources by name |
| `S1kdTools` | `Applicability` | evaluating applicability annotations against assigned values; CCT dependencies |
| `S1kdTools` | `Metadata`, `MetadataKey` | getting, setting and creating metadata by key |
| `S1kdTools` | `BrexCheck`, `BrexCheckOptions`, `BrexSeverityLevels` | business-rule (BREX) checking, default BREX per issue |
| `S1kdTools` | `Instance`, `FilterMode`, `Aspp`, `DispTextConfig`, `FrontMatter`, `Neutralizer`, `Icn` | filtered instances and CIR resolution, applicability preprocessing and display text, front-matter generation, IETP-neutral metadata, ICN entity/notation declarations |
| `S1kdTools` | `FoRenderer`, `RenderFormat` | in-process XSL-FO rendering through FOP.Sharp, merging FO documents |
| `S1kdTools.Creation` | `Templates`, `DefaultsFile`, `DmTypes`, `DmCodeParsers`, `SnsTitles`, `DownIssue`, `ConfigConvert`, … | creating new objects from built-in templates, `.defaults`/`.dmtypes`/`.fmtypes`, conversion to older issues |
| `S1kdTools.Editing` | `EditProfile`, `EditStylesheet`, `EditProjection`, `EditCommands`, `EditSession`, `EditPalette`, `EditTemplateCatalogue`, `EditRevision`, `TextMerge`, `EditRebase` | the WYSIWYG editing engine: an object projected into addressed blocks, edit commands applied back to the XML, undo/redo, palettes, three-way merges |
| `S1kdTools.Pdf` | `PdfExtractor`, `PdfComparer`, `InkRaster`, `InkDiff`, `StructureDiff`, `StyleAnalyser`, `MarkdownReport`, `JsonReport`, `PngWriter` | reading rendered PDFs back and comparing two of them (parity score, regions, style findings) |
| `S1kdTools.Xslt` | `Exslt` | EXSLT extension objects for `XslCompiledTransform` (dates by a clock) |
| `S1kdTools.Glue` | `S1kdToolsGlue` | the `IS1kdTools` implementation found by `S1kdToolsRuntime` |

## Licence

MIT. The embedded S1000D schemas (through `S1kdTools.Schemas`) are copyright ASD and the
S1000D organisations; see that package's `NOTICE.md`.
