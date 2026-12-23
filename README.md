# S1kdTools

S1kdTools is a C# / .NET toolkit for manipulating [S1000D](https://s1000d.org)
data, compatible with [s1kd-tools](http://github.com/kibook/s1kd-tools), the
original C code base by khzae.net. It keeps the original tools' commands, options,
exit codes and output, and is available as a NuGet library (`S1kdTools.Core`), a
set of interfaces over it (`S1kdTools.Interfaces`), the editor's server and browser
halves, and a single `s1kd` executable whose sub-commands are the familiar tools:

```
s1kd metadata -n issueInfo FILE.XML
```

Invoked through a link named after an original tool (`s1kd-metadata`, …), the
executable behaves as that tool, so existing scripts keep working.

**Everything under `src/` is MIT-licensed.** `S1kdTools.Core` and `S1kdTools.Cli` are
an independent, clean-room implementation: they were written from a behavioural
specification (`specs/`) and checked against the earlier GPL port's observable
behaviour, by implementers who never saw that port's source. The GPL port and the
upstream C code it came from are kept, frozen, under `original/` as the behavioural
reference. See [Licensing](#licensing) and `CLAUDE.md`; per-tool status and every
deliberate difference from the original are in `PROGRESS.md`.

## Building

The .NET 11 SDK is needed: the library, the CLI and the tests target net11.0
(`S1kdTools.Interfaces` and `S1kdTools.Schemas` target net8.0).

```
dotnet build              # build the solution (S1kdTools.slnx)
dotnet test               # run the test suite
dotnet run --project src/S1kdTools.Cli -- metadata -n issueInfo FILE.XML
```

## Packaging

The core library (`S1kdTools.Core`) is published as a NuGet package and the
`s1kd` CLI as a single self-contained (or framework-dependent) executable:

```
# Build the S1kdTools.Core NuGet package (.nupkg lands in bin/Release/)
dotnet pack src/S1kdTools.Core/S1kdTools.Core.csproj -c Release

# Build a single-file CLI executable for a runtime (RID), self-contained:
dotnet publish src/S1kdTools.Cli -c Release -r linux-x64 \
    -p:PublishSingleFile=true --self-contained

# ...or framework-dependent (smaller; requires the .NET runtime to be present):
dotnet publish src/S1kdTools.Cli -c Release -r linux-x64 \
    -p:PublishSingleFile=true --self-contained=false
```

Supported RIDs include `linux-x64`, `linux-arm64`, `win-x64`, `win-arm64`,
`osx-x64`, `osx-arm64`. The published single file (`s1kd` / `s1kd.exe`) lands
in `src/S1kdTools.Cli/bin/Release/net11.0/<RID>/publish/`. The embedded XSLT,
templates and data resources are read from the assembly's manifest, so they
resolve correctly when bundled into the single-file host.

## Using S1kdTools from an application

Reference `S1kdTools.Core` and call its API directly, or reference only
`S1kdTools.Interfaces` and look for an implementation when the application runs
(useful for plug-in hosts that load the implementation separately):

```csharp
IS1kdTools? tools = S1kdToolsRuntime.TryCreate();   // null unless S1kdTools.Core is loaded
string merged = tools!.Editing.Merge(baseText, editedText, currentText);
```

`S1kdTools.Core` names its implementation with
`[assembly: S1kdToolsProvider(typeof(S1kdToolsGlue))]`, and the runtime finds it
by reflection among the loaded assemblies or by loading `S1kdTools.Core` by name.
The editing model (`EditDocument`, `EditBlock`, `EditRun`), edit commands and the
component palette are types in the interfaces package, so a host passes them
across typed; `EditJson.Options` serializes them as the `S1kdTools.Editor`
browser components read them.

### Options, file systems and schemas

The library takes nothing from its surroundings — no environment variable, current directory,
clock or file of its own. A host passes an `S1kdToolsOptions` (in `S1kdTools.Interfaces`): the
file system paths belong to (`PhysicalFileSystem.Default`, `.At(dir)`, `.Rooted(dir)`, or an
`InMemoryFileSystem` for documents in and out of memory), the schema provider, extra resources,
the language/country defaults of new objects and the clock. Every tool runs in-process on them:

```csharp
var fs = new InMemoryFileSystem().AddFile("/csdb/.defaults", "languageIsoCode en\ncountryIsoCode GB\n");
fs.CurrentDirectory = "/csdb";
var options = new S1kdToolsOptions { FileSystem = fs };
ToolResult r = ToolRegistry.Find("newdm")!.Run(["-#", "EX-A-00-00-00-00A-040A-D", "-t", "Bicycle", "-v"], options);
IS1kdTools tools = new S1kdToolsGlue(options);          // or S1kdToolsRuntime.Create(options)
```

The official flat XML schemas of every S1000D issue hosted at s1000d.org (2.3 to 7) ship in
the **`S1kdTools.Schemas`** package (embedded, Brotli-compressed, about 0.6 MB), which
`S1kdTools.Core` depends on: `validate`, `appcheck` and the editor's insert check use them for
objects that cite `http://www.s1000d.org/S1000D_<issue>/xml_schema_flat/<name>.xsd`, with no
schema files beside the objects and no network. The schema files are copyright ASD and the
S1000D organisations; their notices are in that package's `NOTICE.md` and `README.md`. See
`src/S1kdTools.Core/README.md` for the API.

## Rendering (`s1kd-render`)

`s1kd-render` (new in this edition) renders CSDB objects to a presentation
format in-process, using the [FOP.Sharp](https://www.nuget.org/packages/FOP.Sharp) engine (the C# port of
Apache FOP). A presentation stylesheet transforms the object into XSL-FO,
which is then rendered to one of FOP's output targets: **PDF**, plain
**text**, **Markdown** or **HTML**.

```
# Transform a data module with a presentation stylesheet, then render to PDF:
s1kd render -s presentation.xsl -o DM.pdf DMC-EXAMPLE-….XML

# Render an existing XSL-FO document to Markdown (format inferred from -o):
s1kd render -F -o out.md document.fo

# Pass stylesheet parameters and pick the format explicitly:
s1kd render -s style.xsl -p lang=en -t html -o DM.html DMC-….XML

# Merge a whole set of data modules into ONE combined PDF:
s1kd render -s presentation.xsl -o manual.pdf DMC-*.XML
```

**Multiple inputs.** With an explicit `-o`, every input object is transformed
to XSL-FO and the results are *merged into a single document* — the page
masters are unioned and each object's `fo:page-sequence`s are concatenated, so
a set of data modules renders as one continuous PDF (one publication). Without
`-o`, each input renders to its own file named after it; a lone object on
stdin renders to stdout.

Run `s1kd render --help` for the full option list (`-F` for XSL-FO input,
`-t` format, `-d` font directories, `-n` native PDF renderer, `-p`
stylesheet parameters).

## Comparing renderings (`s1kd-pdfdiff`, `s1kd-pdfdump`)

Two further tools new in this edition, for the job of **reverse engineering a
presentation stylesheet**: you have a PDF built by a toolchain you do not have,
the S1000D source it was built from, and a stylesheet of your own that does not
yet produce the same thing.

```
# Describe the target: paper, margins, body font, leading, indents, running heads.
s1kd pdfdump -s reference.pdf

# Compare your rendering against it and write a report plus diff images.
s1kd pdfdiff -o report.md -I diff-images mine.pdf reference.pdf

# One line for a build log or a progress table.
s1kd pdfdiff -f summary mine.pdf reference.pdf
# parity=81.5 pages=3/3 words=638/644 text=0.991 ink=0.872 place=0.438 firstdiff=1
```

`pdfdiff` measures the whole document — page count, words per page, ink per
page, and how much of the ink lands in the same place — into a single parity
score out of 100 built to be tracked across iterations, then takes the **first
divergent page** apart: clustered regions of differing ink with a guess at what
each one is, a line-by-line diff with displacements and style changes, a
structure dump of both sides, and the document-wide style differences stated as
the XSL-FO properties that set them. Detail stops at the first divergent page
by default because differences cascade; `-a` details them all.

Both tools are pure C# — [X-Ray.Pdf](https://github.com/curiosity-ai/x-ray-others/tree/main/XRay.Pdf) parses
the PDF, and the rasterisation, clustering and PNG output are in
`S1kdTools.Core/Pdf/`. No native rasteriser, no external process.

See **[doc/PDFDIFF.md](doc/PDFDIFF.md)** for what each metric means and how to
read a report, and
[`samples/datasets/pdfdiff-demo/`](samples/datasets/pdfdiff-demo/README.md) for
a worked example.

## Editing (the WYSIWYG editor)

This edition also adds an **editor**: a data module open in a browser, drawn as the
page it will be published as and typed into in place, with its source and its
rendered PDF beside it and a rail of components to drag into it.

```
dotnet build S1kdTools.Editor.slnx
dotnet run --project samples/editor/S1kdTools.EditorServer   # then open localhost:5000
```

It rests on a second stylesheet family alongside the presentation ones.
`Resources/editing/edit.xsl` projects a CSDB object into an **addressed tree of
editable blocks** — every paragraph, step and field paired with the XPath of the
element it came from, and the number the page will print beside it — and
`S1kdTools.Core/Editing/` turns an edit made against a block back into a change
to that element. Programmatically:

```csharp
var session = EditSession.Open("DMC-….XML");
EditBlock step = session.Model.AllBlocks().First(b => b.Kind == "step");
session.Apply(EditCommand.Insert(step.Path, EditPositions.LastChild, "warning"));
session.Undo();
```

The XML stays the document of record: a command mutates it and the model is
re-projected from the result, so there is no second representation that can be
right when the file is wrong. A reference the author did not retype is *moved*
back into place rather than rebuilt, so it survives an edit to the sentence
around it with everything on it intact.

Standing one up is two packages and about ten lines — the back-end is
[`S1kdTools.Editor.Server`](src/S1kdTools.Editor.Server), the browser half is
[`S1kdTools.Editor`](src/S1kdTools.Editor):

```csharp
builder.Services.AddS1kdEditor(new EditorOptions { CsdbDirectory = "csdb" });
app.MapS1kdEditor();
```

The front-end holds no S1000D knowledge at all, and the vocabulary it speaks is a
stylesheet away from being a different one: a project passes an `EditProfile`
whose stylesheet imports ours and overrides the templates it disagrees with. Nor
does any of it assume a name is a path — stylesheets, their imports and
illustrations all go through an `IResourceResolver`, so a CSDB held in a content
management system, an object store or a zip is a resolver rather than a fork.

See **[doc/EDITOR.md](doc/EDITOR.md)** for the design and
[`samples/editor/`](samples/editor/README.md) for the running sample.

## Licensing

| what | licence |
|---|---|
| `src/` — Interfaces, Core, Cli, Editor, Editor.Server — and `tests/S1kdTools.Tests` | MIT (`LICENSE`) |
| `original/` — the earlier C# port and the upstream C s1kd-tools | GPL-3.0-or-later (`original/COPYING`) |
| upstream user documentation (`INTRO.md`, `TUTORIAL.md`, `DEFAULTS.md`, `EXAMPLE.md`, `COMPATIBILITY.md`, `doc/`) | from s1kd-tools, GPL-3.0-or-later |
| `specs/` | written for this project; behavioural descriptions and captured program output |
| `specs/s1000d/` | S1000D-issued material (default BREX modules; schemas fetched from s1000d.org, not committed) |
| `samples/datasets/` | third-party data; see `samples/README.md` |

Nothing in `src/` is derived from `original/`. The process that keeps it that way is
described in `CLAUDE.md` and `specs/README.md`.

