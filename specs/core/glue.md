# Core: the Interfaces glue (`S1kdTools.Glue`)

> **Since the options/file-system/schemas wave** (see `PROGRESS.md`, "Options, file system and
> embedded schemas"): every path-taking API takes an `IS1kdFileSystem` (or reads it from
> `S1kdToolsOptions`), `EditSchemas` is replaced by `SchemaCompiler`/`EditProfile.Schemas`,
> `IS1kdToolsProvider.Create` takes options, and the 35 tool classes live in Core. Where this
> file shows an older signature, the clean room's README files and PROGRESS.md are current.

Status: complete for the behaviour of the original as of this writing.
The contract is MIT and visible to you: `src/S1kdTools.Interfaces` (`IS1kdTools.cs`,
`S1kdToolsRuntime.cs`, `IResourceResolver.cs`, `Exceptions.cs`, `Editing/*`). This
spec says how Core implements it. Related: `specs/core/editing.md`,
`specs/core/rendering.md`, `specs/core/brexcheck.md`, `specs/core/foundation.md` §6.

## 1. Purpose

An application compiles against `S1kdTools.Interfaces` only (originally so that it
need not link the GPL-licensed Core) and obtains an `IS1kdTools` at run time with `S1kdToolsRuntime.TryCreate()`. Core supplies
the implementation and names it with an assembly attribute.

## 2. Requirements on the Core assembly

* **Assembly name `S1kdTools.Core`** — `S1kdToolsRuntime.ImplementationAssemblyName`;
  `TryCreate()` falls back to `Assembly.Load("S1kdTools.Core")` when no loaded assembly
  qualifies. (`S1kdTools.Editor.Server` also references `S1kdTools.Core.csproj` by that
  path.)
* Exactly one assembly-level attribute:
  `[assembly: S1kdTools.S1kdToolsProvider(typeof(S1kdTools.Glue.S1kdToolsGlue))]`.
* The named class must implement `IS1kdToolsProvider`, be public, and have a public
  parameterless constructor (`S1kdToolsRuntime` instantiates it with
  `Activator.CreateInstance` and calls `Create()`). A class that does not implement the
  interface makes `TryCreate(assembly)` throw `InvalidOperationException` (Interfaces
  code, not yours).
* Adding a member to an interface is a breaking change for every Core built before it;
  ship both packages together.

## 3. Public API (signatures only)

```
namespace S1kdTools.Glue
public sealed class S1kdToolsGlue : IS1kdToolsProvider, IS1kdTools
    public S1kdToolsGlue()
    public IS1kdTools Create()                 // a new S1kdToolsGlue
    public string Version { get; }
    public IS1kdEditing Editing { get; }
    public IS1kdBrex Brex { get; }
    public IS1kdRendering Rendering { get; }
```

The three feature objects are internal classes (`EditingGlue`, `BrexGlue`,
`RenderingGlue` in the original — names not observable), created once per
`S1kdToolsGlue` instance. Nothing is cached across instances; `S1kdToolsRuntime`
itself caches nothing either.

## 4. Members

### 4.1 `Version`

The Core assembly's `AssemblyInformationalVersion` with any `+…` suffix (source-link
commit hash) removed; if that attribute is missing, the assembly version's string;
otherwise `""`. The original reports `0.1.0`. Tests only require it to be non-empty.

### 4.2 `Editing` (`IS1kdEditing`)

Profiles are `EditProfile` instances; every member taking `IS1kdEditProfile? profile`
maps null → `EditProfile.Default`, an `EditProfile` → itself, and any other
implementation → `ArgumentException("{that type's full name} is not a profile this library made; use CreateProfile or DefaultProfile.", "profile")`.

| member | implementation |
|---|---|
| `DefaultProfile` | `EditProfile.Default` |
| `CreateProfile(stylesheet, name, imports)` | `EditProfile.Default.With(EditStylesheet.FromStream(stylesheet, name, imports: imports))` — the default catalogue with a stream-loaded stylesheet; the stream is read and closed during the call; its imports resolve through `imports`, then the embedded stylesheets (editing.md §6.3). `profile.Name` = `name`. Compilation (and any XSLT error) happens on first use |
| `Project(xml, profile)` | `EditSession.Parse(xml, profile)`; returns a view whose `Model` is the session's **decorated** model and whose `Xml` is `session.Xml` (the normalised serialisation). Malformed `xml` → the parser's `XmlException` (not wrapped) |
| `Normalize(xml)` | `EditSession.Parse(xml).Xml` (default profile; serialisation as in editing.md §12). Malformed → `XmlException` |
| `Apply(xml, commands, profile)` | `commands` null → `ArgumentNullException`. Parse `xml` with `XmlUtils.ReadMem`; an `XmlException` becomes `EditCommandException("The source is not well-formed XML, so blocks cannot be edited until it is: " + parser message)`. Then `EditCommands.ApplyAll` on that private document (a failure part-way throws, and nothing is returned, so the caller's text is untouched); returns the document serialised by `XmlUtils.SaveDoc` as UTF-8 text. Command errors are those of editing.md §10 (mostly `EditCommandException`; see B5 there for the exceptions that escape unwrapped). An empty command list returns the normalised text |
| `Describe(commands)` | `EditSession.Label(commands)` (`Edit text`, `Insert para`, `2 edits`, …) |
| `Palette(xml, profile)` | `EditPalette.Build(EditSession.Parse(xml, p).Model, p)` — the catalogue narrowed to what this object accepts. Malformed → `XmlException` |
| `Revision(text)` | `EditRevision.Of(text)` (16 lower-case hex digits) |
| `Merge(baseText, editedText, currentText)` | `EditRebase.Merge(...)`: `EditConflictException` on overlap or on a non-well-formed result |

`IS1kdEditView` is a simple immutable pair (`Model`, `Xml`).

Scenarios (original tests): the glue's `Project(x).Model` serialises with
`EditJson.Options` to the same JSON as `EditSession.Parse(x).Model`, has a `sections`
property, and `Xml` equals `EditSession.Parse(x).Xml`; `Apply` of a setText on the first
`para` block returns text containing the new words; `Apply` with path `/nowhere[9]`, and
`Apply("<dmodule>", [])`, both throw `EditCommandException`; `Merge` equals
`EditRebase.Merge` and throws `EditConflictException` when both sides replace the same
word differently; a profile created from a stream holding a stylesheet that only
imports `edit.xsl` (resolver `ResourceResolvers.None`) is named as given, projects
exactly like the default, and yields a non-empty palette.

### 4.3 `Brex` (`IS1kdBrex`)

| member | implementation |
|---|---|
| `DefaultBrexCode(document)` | `BrexCheck.DefaultBrexDmc(document)` — the DMC of the S1000D default BREX for the object's issue (`specs/core/brexcheck.md`) |
| `CheckDefault(document, checkValues = true, checkNotations = true)` | options = `BrexCheckOptions.None`, plus `Values` when `checkValues`, plus `Notations` when `checkNotations`; `BrexCheck.CheckDefault(document, options, out report)`; returns `report` — the s1kd-brexcheck XML report document (root element `brexCheck`). The integer result of the check is discarded |

### 4.4 `Rendering` (`IS1kdRendering`)

**`CompileStylesheet(name, stylesheets)`**

* `stylesheets` null → `ArgumentNullException`.
* `stylesheets.Open(name)` null → `FileNotFoundException("There is no stylesheet called '{name}'.", name)`.
* The stream is read with DTD processing ignored and no XML resolver, with base URI
  `ResourceXmlResolver.OpaqueBaseUri + Uri.EscapeDataString(name)` (i.e.
  `s1kd-resource:///main.xsl`), and compiled by `XslCompiledTransform` with
  `XsltSettings.Default` (no `document()`, no script) and
  `new ResourceXmlResolver(stylesheets, allowFileSystem: false)` — so every
  `xsl:import`/`xsl:include` href goes back through the same resolver **by leaf name**
  and never to the file system; a missing one fails compilation with
  `'{leaf}' was not found by the resource resolver.` (foundation §6.2). The stream is
  disposed. Returns the compiled transform.

**`Render(fo, output, format, resources = null)`** →
`FoRenderer.Render(fo, output, (RenderFormat)(int)format, fontDirs: null, native: false, resources)`
(rendering.md §4). `S1kdRenderFormat` and `RenderFormat` have the same names in the
same order (`Pdf`, `Text`, `Markdown`, `Html`), and a test asserts it.

Scenario (original test): a resolver holding `main.xsl` (which imports `common.xsl`
and calls its named template to print `//techName`) and `common.xsl` compiles;
transforming a data module and rendering the FO as `Text` gives text containing the
tech name; `CompileStylesheet("missing.xsl", resolver)` throws `FileNotFoundException`.

## 5. What `S1kdToolsRuntime` relies on

(Behaviour of the MIT code, restated so that Core satisfies it.)

* `TryCreate()` searches `AppDomain.CurrentDomain.GetAssemblies()` in order (any load
  context), skipping dynamic assemblies and assemblies whose attribute cannot be read;
  the first assembly carrying `S1kdToolsProviderAttribute` wins. If none, it loads
  `S1kdTools.Core` by name; `FileNotFoundException`, `FileLoadException` or
  `BadImageFormatException` there → null.
* `TryCreate(assembly)` → null for an assembly without the attribute (e.g. the
  Interfaces assembly itself, or `System.Private.CoreLib`).
* `Create()` → like `TryCreate()` but throws `S1kdToolsNotAvailableException` when null.

Scenarios: `TryCreate(typeof(EditProfile).Assembly)` returns an `S1kdToolsGlue` with a
non-empty `Version`; after Core is loaded, `TryCreate()` and `Create()` both return an
`S1kdToolsGlue`; `TryCreate(typeof(IS1kdTools).Assembly)` and
`TryCreate([typeof(string).Assembly, typeof(IS1kdTools).Assembly])` return null.
