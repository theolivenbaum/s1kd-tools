# S1kdTools.Core

A .NET library for [S1000D](http://www.s1000d.org) technical-publication data: data
modules, publication modules and the other objects of a common source database (CSDB).

This is an **independent, MIT-licensed implementation**. It was written from written
specifications and by comparing its behaviour with a compiled reference program; it shares no
code with the original s1kd-tools. It is the library behind the `s1kd` command-line program
([S1kdTools.Cli](https://www.nuget.org/packages/S1kdTools.Cli)) and the implementation that
[S1kdTools.Interfaces](https://www.nuget.org/packages/S1kdTools.Interfaces) finds at run time.

Target: net10.0. Dependencies: `S1kdTools.Interfaces`, `FOP.Sharp` (XSL-FO rendering),
`PdfPig` (PDF reading). All stylesheets, templates and data files are embedded resources.

## Usage

```csharp
using S1kdTools;
using S1kdTools.Editing;

// Read and write objects the way the command-line tools do.
XmlDocument dm = XmlUtils.ReadDoc("DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML");

// Metadata, by the same key names as `s1kd metadata`.
string? issue = Metadata.Get(dm, "issueNumber");

// Check against the default BREX of the object's issue; the report is the brexcheck XML report.
BrexCheck.CheckDefault(dm, BrexCheckOptions.Values | BrexCheckOptions.Notations, out XmlDocument report);

// Render XSL-FO (from a presentation stylesheet) to PDF, text, Markdown or HTML.
using var fo = File.OpenRead("dm.fo");
using var pdf = File.Create("dm.pdf");
FoRenderer.Render(fo, pdf, RenderFormat.Pdf);

// Edit by blocks: project, apply a command, undo.
var session = EditSession.Parse(File.ReadAllText("DMC-….XML"));
EditDocument model = session.Model;
```

(See the XML documentation of each type for the exact signatures.)

Applications that must not take a compile-time dependency on this package reference
`S1kdTools.Interfaces` alone and call `S1kdToolsRuntime.TryCreate()`; Core registers its
implementation with `[assembly: S1kdToolsProvider(typeof(S1kdTools.Glue.S1kdToolsGlue))]`.

## Public API at a glance

| namespace | types | what for |
|---|---|---|
| `S1kdTools` | `XmlUtils`, `Csdb`, `LineInfo`, `EmbeddedResources`, `ResourceResolvers`, `ResourceXmlResolver` | reading/writing XML as the tools do, `XPathOf`, CSDB file names and codes, ranges and sets, configuration-file lookup, resources by name |
| `S1kdTools` | `Applicability` | evaluating applicability annotations against assigned values; CCT dependencies |
| `S1kdTools` | `Metadata`, `MetadataKey` | getting, setting and creating metadata by key |
| `S1kdTools` | `BrexCheck`, `BrexCheckOptions`, `BrexSeverityLevels` | business-rule (BREX) checking, default BREX per issue |
| `S1kdTools` | `Instance`, `FilterMode`, `Aspp`, `DispTextConfig`, `FrontMatter`, `Neutralizer`, `Icn` | filtered instances and CIR resolution, applicability preprocessing and display text, front-matter generation, IETP-neutral metadata, ICN entity/notation declarations |
| `S1kdTools` | `FoRenderer`, `RenderFormat` | in-process XSL-FO rendering through FOP.Sharp, merging FO documents |
| `S1kdTools.Creation` | `Templates`, `DefaultsFile`, `DmTypes`, `DmCodeParsers`, `SnsTitles`, `DownIssue`, `ConfigConvert`, … | creating new objects from built-in templates, `.defaults`/`.dmtypes`/`.fmtypes`, conversion to older issues |
| `S1kdTools.Editing` | `EditProfile`, `EditStylesheet`, `EditProjection`, `EditCommands`, `EditSession`, `EditPalette`, `EditTemplateCatalogue`, `EditRevision`, `TextMerge`, `EditRebase` | the WYSIWYG editing engine: an object projected into addressed blocks, edit commands applied back to the XML, undo/redo, palettes, three-way merges |
| `S1kdTools.Pdf` | `PdfExtractor`, `PdfComparer`, `InkRaster`, `InkDiff`, `StructureDiff`, `StyleAnalyser`, `MarkdownReport`, `JsonReport`, `PngWriter` | reading rendered PDFs back and comparing two of them (parity score, regions, style findings) |
| `S1kdTools.Xslt` | `Exslt` | EXSLT extension objects for `XslCompiledTransform` |
| `S1kdTools.Glue` | `S1kdToolsGlue` | the `IS1kdTools` implementation found by `S1kdToolsRuntime` |

## Licence

MIT.
