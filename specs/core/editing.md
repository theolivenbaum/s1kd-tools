# Core: the editing subsystem (`S1kdTools.Editing`)

Status: complete for the behaviour of the original as of this writing.
Consumers: `src/S1kdTools.Editor.Server` (MIT, visible to you), the glue
(`specs/core/glue.md`), the editor sample (`samples/editor`). User-facing background:
`doc/EDITOR.md` (visible to you; it is accurate except where noted in §16).
Examples: `specs/examples/editing/` (see its `README.md`) — **the oracle has no
editing sub-command**, so those captured files are the only oracle for this area.
Treat them as normative.

Related specs: `specs/core/foundation.md` (`XmlUtils.XPathOf`, `ReadMem`, `ReadDoc`,
`SaveDoc`, `EmbeddedResources`), `specs/core/rendering.md` (`ResourceResolvers`,
`IResourceResolver` usage), `specs/core/glue.md` (`IS1kdEditing`).

---

## 1. Purpose and shape

The editing subsystem lets a front end edit a CSDB object (data module, publication
module, any S1000D XML) as a tree of *blocks* — paragraphs, steps, warnings, cells,
labelled metadata fields — without ever holding a second model of the document.

1. **Projection.** An XSLT 1.0 *editing stylesheet* (`edit.xsl`, embedded in Core)
   turns the object into an intermediate XML vocabulary (§3). `EditProjection` reads
   that into the MIT model `EditDocument` / `EditSection` / `EditBlock` / `EditRun` /
   `EditAttribute` (defined in `src/S1kdTools.Interfaces/Editing/EditModel.cs`).
2. **Decoration.** `EditInsertOptions.Decorate` fills each block's `InsertSiblings`
   and `InsertChildren` from the profile's `EditTemplateCatalogue` (§7, §8).
3. **Commands.** `EditCommands` applies an `EditCommand` (MIT,
   `EditCommand.cs`) to the XML, addressed by the block's path (§10).
4. **Session.** `EditSession` holds one document, applies batches atomically, keeps
   undo/redo snapshots, re-projects after every change (§11).
5. **Concurrency.** `EditRevision` names a text; `TextMerge` / `EditRebase` carry an
   edit made against an older revision over to the current text by a three-way text
   merge (§13, §14).
6. **Profiles.** `EditProfile` = (`EditStylesheet`, `EditTemplateCatalogue`). Every
   API takes an optional profile and defaults to `EditProfile.Default` (§6).
7. **Palette.** `EditPalette` builds one projected preview block per insertable
   component, and narrows it to what a given object can accept (§9).

The XML is always the document of record: every change mutates the XML and the model
is re-derived from it.

**The projection must be implemented as an XSLT 1.0 stylesheet run by
`System.Xml.Xsl.XslCompiledTransform`**, embedded in Core under the resource path
`editing/edit.xsl` (and `editing/edit-common.xsl`, §5.12). This is not an
implementation preference: house stylesheets `xsl:import` it by file name and call its
named templates (§5.12), and that is a public extension contract documented in
`doc/EDITOR.md`.

---

## 2. Public API (signatures only)

All types are in namespace `S1kdTools.Editing`, assembly `S1kdTools.Core`, unless
stated. Model types (`EditDocument`, `EditSection`, `EditBlock`, `EditRun`,
`EditAttribute`, `EditMode`, `InsertOption`, `PaletteEntry`, `EditCommand`, `EditOps`,
`EditPositions`, `EditJson`, `EditCommandException`, `EditConflictException`) come from
`S1kdTools.Interfaces` and must not be redefined.

```
public static class EditProjection
    public static EditDocument Project(XmlDocument doc, EditProfile? profile = null)
    public static XmlDocument  Transform(XmlDocument doc, EditProfile? profile = null)
    public static EditDocument Parse(XmlDocument projected)

public static class EditInsertOptions
    public static EditDocument Decorate(EditDocument document, EditProfile? profile = null)
    public static string ParentElement(string path)
    public static string LeafElement(string path)

public class EditTemplateCatalogue
    public readonly record struct PaletteContext(string Parent, string Scaffold)
    public static EditTemplateCatalogue Default { get; }
    public EditTemplateCatalogue()                                    // public parameterless
    public virtual IReadOnlyList<InsertOption> SiblingOptions(string parentElement)
    public virtual InsertOption Another(string element, string kind)
    public virtual IReadOnlyList<InsertOption> ChildOptions(string element)
    public virtual XmlElement Create(XmlDocument doc, string element, string text = "")
    public virtual IReadOnlyList<PaletteContext> PaletteContexts { get; }
    public virtual string Summary(string element)
    protected static string WordsOf(string element)
    protected static XmlElement Text(XmlDocument doc, string name, string text)
    protected static XmlElement Wrap(XmlDocument doc, string name, params XmlNode[] children)

public static class EditPalette
    public static IReadOnlyList<PaletteEntry> Build(EditProfile? profile = null)
    public static IReadOnlyList<PaletteEntry> Build(EditDocument document, EditProfile? profile = null)
    public static IReadOnlyList<PaletteEntry> Offered(IEnumerable<PaletteEntry> catalogue, EditDocument document)

public sealed class EditProfile : IS1kdEditProfile        // IS1kdEditProfile is namespace S1kdTools
    public static EditProfile Default { get; }
    public EditProfile(EditStylesheet? stylesheet = null, EditTemplateCatalogue? templates = null)
    public EditStylesheet Stylesheet { get; }
    public EditTemplateCatalogue Templates { get; }
    public string Name { get; }
    public EditProfile With(EditStylesheet stylesheet)
    public EditProfile With(EditTemplateCatalogue templates)

public sealed class EditStylesheet
    public const string DefaultResource = "editing/edit.xsl";
    public static EditStylesheet Default { get; }
    public string Name { get; }
    public static EditStylesheet Embedded(string resourcePath, IResourceResolver? imports = null)
    public static EditStylesheet FromFile(string path, IResourceResolver? imports = null)
    public static EditStylesheet FromXml(string xml, string? baseDirectory = null,
                                         string name = "(inline)", IResourceResolver? imports = null)
    public static EditStylesheet FromStream(Stream stream, string name = "(stream)",
                                            IResourceResolver? imports = null, string? baseDirectory = null)
    public static EditStylesheet FromTransform(XslCompiledTransform compiled, string name = "(compiled)")
    public override string ToString()
    internal XslCompiledTransform Compiled { get; }           // internal: how projection gets it

public static class EditCommands
    public static void Apply(XmlDocument doc, EditCommand command, EditProfile? profile = null)
    public static void ApplyAll(XmlDocument doc, IEnumerable<EditCommand> commands, EditProfile? profile = null)
    public static XmlElement Resolve(XmlDocument doc, string path)

public sealed class EditSession
    public EditSession(XmlDocument doc, EditProfile? profile = null)
    public static EditSession Open(string path, EditProfile? profile = null)
    public static EditSession Parse(string xml, EditProfile? profile = null)
    public EditProfile Profile { get; }
    public XmlDocument Document { get; }
    public int UndoDepth { get; }
    public int RedoDepth { get; }
    public string? UndoLabel { get; }
    public string? RedoLabel { get; }
    public EditDocument Model { get; }
    public string Xml { get; }
    public EditDocument Apply(IReadOnlyList<EditCommand> commands)
    public EditDocument Apply(EditCommand command)
    public EditDocument SetXml(string xml, string label = "Edit source")
    public bool Undo()
    public bool Redo()
    public static string Label(IReadOnlyList<EditCommand> commands)

public static class EditRevision
    public static string Of(string? xml)

public static class EditRebase
    public static string Apply(string baseXml, IReadOnlyList<EditCommand> commands,
                               string currentXml, EditProfile? profile = null)
    public static string Merge(string baseXml, string editedXml, string currentXml)

public static class TextMerge
    public readonly record struct Hunk(int Start, int Length, string Text) { public int End { get; } }
    public static bool TryMerge(string baseText, string ours, string theirs, out string? merged)
    public static List<Hunk> Diff(string a, string b)
```

Members used by `S1kdTools.Editor.Server` (must exist with exactly these shapes):
`EditProfile.Default`, `new EditProfile(...)` (via `EditorOptions.Profile`),
`EditSession.Open`, `.Apply(IReadOnlyList<EditCommand>)`, `.SetXml(string)` and
`.SetXml(string, string)`, `.Undo()`, `.Redo()`, `.Model`, `.Xml`, `.UndoDepth`,
`.UndoLabel`, `.RedoDepth`, `.RedoLabel`, `EditSession.Label`, `EditRevision.Of`,
`EditRebase.Apply`, `EditRebase.Merge`, `EditPalette.Build(EditProfile)`,
`EditPalette.Build(EditDocument, EditProfile)`. `doc/EDITOR.md` additionally shows
`EditStylesheet.FromFile`, `EditStylesheet.FromStream(stream, name, imports: …)`,
subclassing `EditTemplateCatalogue` with `SiblingOptions`, `Create`, `Wrap`, `Text`.

---

## 3. The intermediate vocabulary (stylesheet output)

An editing stylesheet emits a plain, un-namespaced XML tree. `EditProjection.Parse`
reads it. This vocabulary is a contract: a house stylesheet may emit these elements
directly.

```
editDocument  @root @schema @objectType @code @title
  section     @key @label                      (any number; read in order)
    blocks
      block   @path @element @kind @label @heading @level @editable @placeholder
              @attrName @value @options @canDelete @canMove
        runs
          run @text @style @atomic @element @refKind @target @src  (@kind ignored)
        attrs
          attr @name @value @label @type @options
        blocks
          block …                              (recursive)
```

Reading rules (`Parse`):

| model member | read from | rule |
|---|---|---|
| `EditDocument.Root/Schema/ObjectType/Code/Title` | the output's document element's attributes | missing attribute → `""`. The document element's *name* is not checked. |
| `Sections` | every child element named `section` of the document element, in order | |
| `EditSection.Key`, `Label` | `@key`, `@label` | |
| `EditSection.Blocks`, `EditBlock.Blocks` | the **first** child element named `blocks`; its child elements named `block` | no `blocks` child → empty list |
| `Path, Element, Kind, Label, Heading, Placeholder, AttrName, Value` | same-named attribute | missing → `""` |
| `Level` | `@level` parsed as int | unparsable/missing → 0 |
| `Editable` | `@editable` | `"text"` → `Text`, `"attr"` → `Attr`, anything else → `None` |
| `Options` (block and attr) | `@options` | empty → `[]`; else split on `,`, each entry trimmed, empty entries dropped |
| `CanDelete`, `CanMove` | `@canDelete`, `@canMove` | true only when the value is exactly `"1"` |
| `Runs` | the first child `runs`; its `run` children | |
| `EditRun.Text, Style, Element, RefKind, Target` | same-named attribute | missing → `""` |
| `EditRun.Atomic` | `@atomic` | exactly `"1"` |
| `EditRun.Src` | `@src` as int | unparsable/missing → 0 |
| `Attributes` | the first child `attrs`; its `attr` children | |
| `EditAttribute.Name, Value, Label` | attributes | missing → `""` |
| `EditAttribute.Type` | `@type` | empty/missing → `"text"` |

Only direct children with exactly those names are read; anything else in the output
is ignored. `InsertSiblings`/`InsertChildren` are never read from the stylesheet; they
are filled by `Decorate`.

`Transform(doc, profile)` runs the profile's compiled stylesheet over `doc` (passed
as an `XmlDocument`; no parameters) into an `XmlWriter` with
`ConformanceLevel.Auto` and the XML declaration omitted, and loads the result into a
new `XmlDocument` with `PreserveWhitespace = true`. If the stylesheet produces no
root element, loading throws `XmlException` ("Root element is missing."). `Parse`
throws `InvalidOperationException("The editing stylesheet produced no output.")` for a
document with no document element (unreachable via `Transform`). `Project` =
`Parse(Transform(doc, profile))`; it does **not** decorate. Null `doc` →
`ArgumentNullException`. A failing import surfaces at first use as whatever the
stylesheet compiler throws (typically an `XsltException` wrapping the
`FileNotFoundException` of §6.3).

Each example under `specs/examples/editing/projection/*/` has `projection.xml`, the
exact raw output of the default stylesheet for `input.xml`.

---

## 4. Paths

A block's `@path` addresses the element it came from. It **must equal what
`XmlUtils.XPathOf` produces for that element** (`specs/core/foundation.md`): for every
element from the document element down to it, a step `/` + the element's qualified
name as written in the document (prefix included) + `[n]`, where `n` is 1 + the number
of preceding sibling *elements* with the same qualified name. Example:
`/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]/proceduralStep[2]/warning[1]`.

Consequences:

* Every step is predicated, including `[1]` on the root.
* Text nodes, comments and whitespace never affect a position.
* For an element in a namespace, the step carries its prefix (`/dmodule[1]/rdf:Description[1]`).
  Such a path cannot be resolved by `EditCommands.Resolve` (no namespace manager): any
  command against it fails with "is not a usable path" (example
  `commands/76-error-prefixed-path`). The projection still shows such elements.
* An attribute-valued metadata field (§5.2) carries the path of the attribute's
  *owner element*, not an attribute path.

---

## 5. The default editing stylesheet (`edit.xsl` + `edit-common.xsl`)

Stated as rules. "Element name" means the qualified name as written. "Normalised"
means XPath `normalize-space()` (collapse runs of space/tab/CR/LF to one space, trim).
"Words of X" means the *element-heading* rule of §5.10.

Two templates kinds recur; call them **text block** and **container block**:

* **Text block** (`editable="text"`): `element`=element name, `kind` as given, `level`
  as given, `path`, optional `label` (only when non-empty), optional `placeholder` (only
  when non-empty), the **flags** (§5.7), a `runs` child always present (possibly empty;
  the element's inline content per §5.8), and the **attrs** (§5.9).
* **Container block** (`editable="none"`): `element`, `kind`, `level`, `path`, optional
  `label` and `heading` (each only when non-empty), the **flags**, the **attrs**, and a
  `blocks` child (always present, possibly empty) holding the projection of a selected
  set of child elements (by default *every* child element, in document order) at
  `level + 1`.

Attribute order in the raw output is not significant; the examples show the exact
order the original writes, which you need not reproduce.

### 5.1 The document header

The output root is `editDocument` with:

| attribute | value |
|---|---|
| `root` | name of the input's document element |
| `schema` | from the document element's attribute whose *local name* is `noNamespaceSchemaLocation` (any namespace): if its value contains `.xsd`, the part after the last `/` and before the first `.xsd` of that remainder (`http://…/proced.xsd` → `proced`); otherwise (absent, or no `.xsd`) the root element's name |
| `objectType` | the first that applies, tested anywhere in the document: a `procedure` element → `Procedure`; `description` → `Descriptive`; `illustratedPartsCatalog` → `Illustrated parts data`; `faultIsolation` → `Fault isolation`; `crew` → `Crew`; `maintPlanning` → `Maintenance planning`; `checkList` → `Checklist`; `process` → `Process`; `sb` → `Service bulletin`; `frontMatter` → `Front matter`; root element is `pm` → `Publication module`; otherwise the root element's name |
| `code` | if any `dmIdent/dmCode` exists anywhere: the *DM code string* (below) of each such `dmCode`, concatenated (in practice one). Else if any `pmIdent/pmCode` exists: for each, `PMC-{modelIdentCode}-{pmIssuer}-{pmNumber}-{pmVolume}`. Else `""` |
| `title` | if any `dmTitle` exists anywhere: normalised text of the first `dmTitle/techName` in document order; then, if any `dmTitle/infoName` exists anywhere, ` — ` (space, U+2014, space) + normalised first `dmTitle/infoName`. Else if any `pmTitle` exists: its normalised text (first). Else `""` |

**DM code string** (used by `code`, by `dmRef` runs and by reference blocks): from the
first `dmCode` that is the context element or a descendant of it:
`DMC-{modelIdentCode}-{systemDiffCode}-{systemCode}-{subSystemCode}{subSubSystemCode}-{assyCode}-{disassyCode}{disassyCodeVariant}-{infoCode}{infoCodeVariant}-{itemLocationCode}`.
Missing attributes contribute nothing (separators stay). No `dmCode` → `""`. Learn
codes, issue and language are never included.

Known bug (§16 B2): the title test is document-wide, so a publication module or DML
whose content holds a `dmRef` with a `dmTitle` takes its title from that referenced DM
(example `projection/17-publication-module`: title is the first referenced DM's, not
the `pmTitle`).

Then exactly two `section`s, in this order: `ident` (§5.2) and `content` (§5.3). Only
the document element is processed (comments/PIs outside it are ignored).

### 5.2 Section `ident` — "Identification and status"

`<section key="ident" label="Identification and status"><blocks>…</blocks></section>`.

Let *IDENT* be the document element's child elements named `identAndStatusSection`,
`imfIdentAndStatusSection` or `updateIdentAndStatusSection`. Rows are emitted in the
fixed order below; each row emits one block **per match, in document order** (so a
row may emit zero, one or several blocks — e.g. a data update file has two `issueInfo`
elements and gets two "Issue number" blocks; example `projection/23-data-update-file`).
"Anywhere in IDENT" means any descendant.

| # | label | matches | kind of block |
|---|---|---|---|
| 1 | `Technical name` | `dmTitle/techName` anywhere in IDENT, and `pmTitle` anywhere in IDENT (one combined list in document order) | text field |
| 2 | `Information name` | `dmTitle/infoName` anywhere in IDENT | text field |
| 3 | `Information name variant` | `dmTitle/infoNameVariant` anywhere in IDENT | text field |
| 4 | `Issue number` | `@issueNumber` of `issueInfo` anywhere in IDENT | attribute field |
| 5 | `In work` | `@inWork` of `issueInfo` anywhere in IDENT | attribute field |
| 6 | `Issue year` | `@year` of `issueDate` anywhere in IDENT | attribute field |
| 7 | `Issue month` | `@month` of `issueDate` | attribute field |
| 8 | `Issue day` | `@day` of `issueDate` | attribute field |
| 9 | `Issue type` | `@issueType` of a `dmStatus` or `pmStatus` that is a **direct child** of IDENT | attribute field, with options `new,changed,deleted,revised,rinstate-changed,rinstate-revised,rinstate-status,status` |
| 10 | `Security classification` | `@securityClassification` of `security` anywhere in IDENT | attribute field |
| 11 | `Responsible partner company` | `responsiblePartnerCompany/enterpriseName` anywhere in IDENT | text field |
| 12 | `Originator` | `originator/enterpriseName` anywhere in IDENT | text field |
| 13 | `Applicability` | `applic/displayText/simplePara` under a `dmStatus` or `pmStatus` that is a direct child of IDENT | text field |
| 14 | `Reason for update` | `reasonForUpdate/simplePara` anywhere in IDENT | text field |

An attribute row emits nothing when the attribute is absent.

*Text field*: `<block element="{name}" kind="metaField" level="0" editable="text"
label="{label}" path="{path of the element}">` + `runs` (§5.8). No placeholder, no
flags, no attrs, no child blocks.

*Attribute field*: `<block kind="metaField" level="0" editable="attr" label="{label}"
attrName="{attribute name}" value="{attribute value}" element="{owner element name}"
path="{path of the owner element}">`, plus `options` only for row 9. No runs, no flags.

Scoping matters: `dmRef`s in the content carry their own `dmTitle/techName`, which must
not appear here (only IDENT is searched).

### 5.3 Section `content` — "Content"

`<section key="content" label="Content"><blocks>…</blocks></section>` holding, at
level 0 and in document order, the projection (default mode, §5.4–5.6) of the union of:

* every child element of the document element's `content` child(ren), and
* every child element of the document element that is **not** `content`,
  `identAndStatusSection`, `imfIdentAndStatusSection` or `updateIdentAndStatusSection`.

So a DML's `dmlContent`, a comment's `commentContent`, an IMF's `icnInfo`, an
`rdf:Description` at the root, etc. are projected (as fall-through blocks unless a rule
names them).

### 5.4 Element rules (default mode)

Each element encountered in default mode is projected by the first matching rule.
Rules with a parent qualifier (`refs/dmRef`) take precedence over plain names; the
fall-through (§5.6) applies only when nothing else matches. "group" is a container
block with `kind="group"`.

**Structure and headings**

| element(s) | block | label / heading |
|---|---|---|
| `procedure`, `description` | group | no heading |
| `faultIsolation`, `faultDescr`, `faultIsolationProcedure`, `isolationProcedure`, `isolationMainProcedure`, `isolationStepQuestion`, `isolationStepAnswer`, `correctiveProcedure`, `checkList`, `checkListInfo`, `crew`, `crewRefCard`, `crewDrill`, `maintPlanning`, `process`, `sb`, `frontMatter` | group | heading = words of the element name (e.g. `Fault isolation procedure`, `Corrective procedure`) |
| `illustratedPartsCatalog` | group | heading `Illustrated parts catalogue` |
| `catalogSeqNumber` | group | heading `Item {systemCode}-{subSystemCode}{subSubSystemCode}-{assyCode}-{figureNumber}` from its attributes (missing → empty) |
| `referencedApplicGroup` | group | heading `Applicability definitions` |
| `refs` | group | heading `References` |
| `preliminaryRqmts` | group | heading `Job set-up information` |
| `closeRqmts` | group | heading `Requirements after job completion` |
| `commonInfo` | group | `General information` |
| `reqCondGroup` | group | `Required conditions` |
| `reqSupportEquips` | group | `Support equipment` |
| `reqSupplies` | group | `Consumables, materials and expendables` |
| `reqSpares` | group | `Spares` |
| `reqPersons`, `personnel` | group | `Personnel` |
| `reqSafety` | group | `Safety conditions` |
| `reqTechInfoGroup` | group | `Technical information` |
| `mainProcedure` | group | `Procedure` |
| `supportEquipDescrGroup`, `supplyDescrGroup`, `spareDescrGroup`, `safetyRqmts` | group | no heading |
| `identAndStatusSection`, `imfIdentAndStatusSection`, `updateIdentAndStatusSection` | nothing | (never reached from §5.3, but suppressed if met elsewhere) |
| `colspec` | nothing | |

**Prose**

| element(s) | block | details |
|---|---|---|
| `para`, `simplePara`, `notePara`, `warningAndCautionPara`, `attentionListItemPara`, `reqCond`, `listItemTerm`, `listItemDefinition`, `attentionSequentialListItemPara` | text block, `kind="para"` | placeholder `Paragraph text` |
| `title` | text block, `kind="title"` | placeholder `Title` |
| `levelledPara` | container, `kind="section"` | label = multi-level number (§5.5) |
| `warning`, `caution`, `note`, `attention` | container, `kind` = the element name | heading `WARNING`, `CAUTION`, `NOTE`, `ATTENTION` respectively |
| `proceduralStep`, `isolationStep`, `crewDrillStep` | container, `kind="step"` | label = step number (§5.5) |
| `randomList`, `sequentialList`, `definitionList` | container, `kind="list"` | no label |
| `listItem`, `definitionListItem` | container, `kind="listItem"` | label: parent `sequentialList` → `N.` (position among sibling `listItem`s); parent `randomList` → `•` (U+2022); otherwise none |
| `figure`, `foldout` | container, `kind="figure"` | label `Fig N` (§5.5) |
| `graphic`, `multimediaObject` | special `kind="graphic"` block (below) | |

**Tables**

| element(s) | block | details |
|---|---|---|
| `table` | container, `kind="table"` | label `Table N` (§5.5) |
| `thead` | container, `kind="tableHead"` | children: every child element except `colspec` |
| `tgroup`, `tbody`, `tfoot` | container, `kind="tableBody"` | children: every child element except `colspec` |
| `row` | container, `kind="row"` | |
| `entry` | if it has a child `para`, `simplePara`, `randomList`, `sequentialList`, `figure`, `warning`, `caution` or `note`: container `kind="cell"`; otherwise text block `kind="cell"`, placeholder `Cell` | |

**Requirements, parts and references**

| element(s) | block | details |
|---|---|---|
| `reqCondDm`, `reqCondPm`, `reqCondNoRef`, `reqCondExternalPub` | container, `kind="requirement"` | no heading |
| `supportEquipDescr`, `supplyDescr`, `spareDescr`, `person` | special: `editable="none"`, `kind="requirement"`, flags and attrs, `blocks` = projection at level+1 of, in document order, its children `name`, `shortName`, `reqQuantity`, `personCategory`, `personSkill`, `estimatedTime`, its `identNumber/partAndSerialNumber/partNumber` and its `identNumber/manufacturerCode` | (S1000D puts `manufacturerCode` before `partAndSerialNumber`, so it comes first) |
| `name`, `shortName`, `reqQuantity`, `partNumber`, `manufacturerCode`, `estimatedTime`, `techName`, `infoName`, `acronymTerm`, `acronymDefinition` | text block `kind="field"` | label = words of the element name (`Part number`, `Tech name`) |
| `descrForPart`, `quantityPerNextHigherAssy` | text block `kind="field"` | label = words of the element name |
| `itemSeqNumber` | special: `kind="partRow"`, `editable="none"`, label = `@itemSeqNumberValue`, flags (no attrs), `blocks` = projection at level+1 of, in document order, every **descendant** `partNumber`, `manufacturerCode`, `descrForPart`, `quantityPerNextHigherAssy`, and `name` that is a child of `partSegment/itemIdentData` | |
| `applic` (anywhere in content) | special: `kind="applic"`, `editable="none"`, heading = `@id`, flags (no attrs), `blocks` = its `displayText/simplePara` (as `para` text blocks) at level+1 | |
| `dmRef`, `pmRef` or `externalPubRef` whose parent is `refs`; `dmRef` whose parent is `reqCondDm` or `reqTechInfo`; `pmRef` whose parent is `reqCondPm` | special: `kind="reference"`, `editable="none"`, flags, **no** `blocks` child; `heading` = if `dmRefAddressItems/dmTitle` exists: normalised `techName` + (` — ` + normalised `infoName` when present), else the DM code string; `value` = the DM code string | for `pmRef`/`externalPubRef` both are normally `""` |

A `dmRef` anywhere else in default mode (e.g. directly in a `pmEntry` or `dmlEntry`)
is **not** a reference block: it falls through (§5.6) and opens out as `Dm ref` →
`Dm ref ident` → … (example `projection/17-publication-module`).

**The special graphic block** (`graphic`, `multimediaObject`): `element`, `kind="graphic"`,
`level`, `editable="none"`, `heading` = `@infoEntityIdent`, `path`, flags, and an
`attrs` child that always holds `attr name="infoEntityIdent" value="{@infoEntityIdent}"
label="ICN" type="text"` (value `""` if absent) followed, only when present, by
`attr name="reproductionWidth" value="…" label="Width" type="text"`. No runs, no child
blocks (an empty `blocks` list in the model).

### 5.5 Numbering

All numbers are XSLT `xsl:number` semantics (alphabetic `A`: A…Z, AA, AB…; `a`
likewise lower case).

* **Steps** (`proceduralStep`, `isolationStep`, `crewDrillStep`): *depth* = number of
  ancestor-or-self elements that are any of those three. *n* = 1 + number of preceding
  sibling elements that are any of the three (single-level count; the three names count
  together). Label by depth: 1 → `n.` (`1.`); 2 → letter + `.` (`A.`); 3 → `(n)`;
  4 → `(` lower-letter `)` (`(a)`); 5 and deeper → lower-letter + `)` (`a)`).
  Nothing else (titles, warnings) affects *n*. This matches the presentation
  stylesheets' ATA numbering.
* **levelledPara**: multi-level: for each `levelledPara` ancestor-or-self, outermost
  first, its position among sibling `levelledPara`s, joined with `.` (`1`, `1.1`,
  `2.3.1`; no trailing dot).
* **sequentialList items**: position among sibling `listItem`s + `.`.
* **Figures**: `Fig ` + (number of `figure`/`foldout` elements anywhere in the document
  that precede it in document order or are its ancestors, + 1) — i.e. document-wide
  `level="any"` counting over both names.
* **Tables**: `Table ` + document-wide `level="any"` count of `table` elements.

### 5.6 The fall-through

An element in default mode that matches no rule:

* if it has any child element → container block, `kind="unknown"`, heading = words of
  its name, children = every child element;
* else if its normalised string value is non-empty → text block, `kind="field"`,
  label = words of its name (runs per §5.8);
* else (empty, or whitespace only) → **nothing** (e.g. `noConds`, `assert`, an empty
  `houseThing`).

Text nodes met in default mode produce nothing (text inside a container that has text
*and* children — mixed content in an unknown element — is not shown). Comments and
processing instructions produce nothing.

### 5.7 Flags (`canDelete`, `canMove`)

Computed for text blocks, container blocks, and the special graphic, requirement,
partRow, applic and reference blocks (never for metaFields):

* *repeatable* = the element has at least one preceding or following sibling element
  with the same name;
* *in list* = its parent is one of `mainProcedure`, `proceduralStep`, `isolationStep`,
  `levelledPara`, `description`, `commonInfo`, `safetyRqmts`, `reqCondGroup`,
  `listItem`, `randomList`, `sequentialList`, `definitionList`,
  `supportEquipDescrGroup`, `supplyDescrGroup`, `spareDescrGroup`, `closeRqmts`,
  `correctiveProcedure` (note: not `crewDrillStep`).
* `canDelete="1"` when repeatable or in list; `canMove="1"` when repeatable. Otherwise
  the attribute is absent (model `false`).

The flags are advisory: the command engine never consults them.

### 5.8 Inline content: runs

For a text block (and a text metaField), *every child node* of the element, in order,
produces zero or one `run`:

**Text nodes.** If the normalised text is empty (whitespace-only node), no run. Else a
run whose `text` = (a single space if the raw text starts with space, LF or TAB) +
normalised text + (a single space if the raw text ends with space, LF or TAB). No
`src`, `style`, `element`. Consequences: whitespace-only text between two chips is
dropped (two chips separated by a space come back adjacent), and a comment in the
middle of a word splits it into two runs (`" lead"`, `"ing "` in
`projection/02-descript-inline-probe`). Comments and PIs produce no run.

**Styled elements** (author can type into them) — `src` = 1 + number of preceding
sibling *elements* (any name), i.e. the 1-based position among the parent's child
elements; `text` = normalised string value of the element (no space restoration;
nested markup flattened); `element` = element name:

| element | `style` |
|---|---|
| `emphasis` | `italic` if `@emphasisType="em02"`, `underline` if `em03`, otherwise `bold` (absent, `em01`, anything else) |
| `subScript` | `subscript` |
| `superScript` | `superscript` |
| `verbatimText` | `code` |

**Atomic elements** (chips) — `kind="element"` (ignored by Parse), `atomic="1"`,
`element` = element name, `refKind`, `src` as above, `text`, and `target` only when
non-empty:

| element | `refKind` | `text` | `target` |
|---|---|---|---|
| `dmRef` | `dmRef` | if `dmRefAddressItems/dmTitle`: normalised `techName` + (` — ` + normalised `infoName` if present); else the DM code string | the DM code string |
| `pmRef` | `pmRef` | normalised `pmRefAddressItems/pmTitle` if present, else `Publication` | — |
| `externalPubRef` | `externalPubRef` | normalised string value of whichever of `externalPubRefAddressItems/externalPubTitle` and `externalPubRefIdent/externalPubCode` comes **first in document order** (normally the code) | — |
| `internalRef` | `internalRef` | let T = elements anywhere in the document whose `@id` equals `@internalRefId`; if T has a `title` child: normalised first such title; else if the internalRef's own normalised text is non-empty: that; else `@internalRefId` | `@internalRefId` |
| `acronym` | `acronym` | normalised `acronymTerm` | normalised `acronymDefinition` |
| `quantity` | `quantity` | normalised first `quantityGroup/quantityValue`, then ` ` + the first `quantityGroup/quantityValue/@quantityUnitOfMeasure` in document order, when there is one — not necessarily the first value's (`12 mm`; `0.153 dega` when only a later value has the unit; Q-200) | — |
| `warningRef` | `warningRef` | `WARNING` | `@refId` |
| `cautionRef` | `cautionRef` | `CAUTION` | `@refId` |
| `footnote` | `footnote` | its normalised string value | — |
| any other element | the element name | its normalised string value, or the element name if that is empty (`indexFlag` → `indexFlag`) | — |

The last row means **block-level markup nested in a text block becomes a single chip**:
a `randomList` inside a `para`, a `para` inside a `listItemDefinition`, etc. are shown
as one atomic run and cannot be edited through the block (they survive a `setText`
untouched if the run is sent back).

### 5.9 Attrs (the attribute panel)

For text blocks, container blocks and requirement blocks: if the element has any of
`@id`, `@applicRefId`, `@changeType`, `@changeMark`, `@reasonForUpdateRefIds`, an
`attrs` child is emitted holding, in this order and each only when present:

| attribute | `label` | `type` | `options` |
|---|---|---|---|
| `id` | `Identifier` | `text` | |
| `applicRefId` | `Applicability` | `applic` | |
| `changeType` | `Change` | `choice` | `add,delete,modify` |
| `changeMark` | `Change mark` | `choice` | `0,1` |

(`reasonForUpdateRefIds` alone yields an empty `attrs`; model-wise identical to none.)
Every `attr` has `name` and `value` (the current value).

### 5.10 Words of an element name (element-heading)

Process the name character by character: an ASCII capital `A`–`Z` that is not the first
character is preceded by a space; every ASCII capital is lower-cased; other characters
are copied. Then the first character, if `a`–`z`, is upper-cased.
`reqSupportEquips` → `Req support equips`; `pmEntryTitle` → `Pm entry title`;
`rdf:Description` → `Rdf: description`; `dc:title` → `Dc:title`.

### 5.11 Levels

`level` is the nesting depth within the section: content-section top-level blocks are
0, their children 1, and so on (each container passes `level + 1`; special blocks
likewise). All ident blocks are 0.

### 5.12 The extension contract (house stylesheets)

Embedded files (resource paths under `Resources/`):

* `editing/edit.xsl` — the entry point: the document template (§5.1–5.3), the ident
  section, the per-schema rules of the "Structure and headings" table, parts,
  references, `applic`, and the DM-code/schema/title helpers. It **includes**
  `edit-common.xsl` (so their templates share import precedence).
* `editing/edit-common.xsl` — paths, runs, the text/container block shapes, flags,
  attrs, the prose/table/requirement/field rules, the fall-through, element-heading.

Both are importable by leaf name from any editing stylesheet (§6.3). A house stylesheet
`xsl:import`s `edit.xsl` and overrides by import precedence, or `xsl:include`s it and
adds rules for new names. The following named templates, modes and parameters are
part of the contract (house stylesheets in `doc/EDITOR.md`, the original's tests and
in the wild call them); each operates on the context element:

| named template | parameters (defaults) | emits |
|---|---|---|
| `text-block` | `kind`, `label` (`''`), `level` (`0`), `placeholder` (`''`) | a text block (§5) |
| `container-block` | `kind`, `label` (`''`), `level` (`0`), `children` (node-set, default every child element), `heading` (`''`) | a container block; `children` are processed in default mode with `level` = `$level + 1` |
| `path` | — | the path string of §4 (as text) |
| `path-attr` | — | a `path` attribute holding it |
| `runs` | — | the `runs` element of §5.8 |
| `atomic-run` | `kind`, `text`, `target` (`''`) | one atomic `run` for the context element |
| `block-flags` | — | the `canDelete`/`canMove` attributes of §5.7 |
| `attrs` | — | the `attrs` element of §5.9 |
| `element-heading` | — | words of the context element's name (§5.10) |
| `camel-to-words` | `text`, `first` (`true()`) | the lower-casing/spacing half of §5.10 (no capitalisation) |
| `dm-code` | — | the DM code string of §5.1 |
| `step-number` | — | the step label of §5.5 |
| `ident-section` | — | the whole `ident` section |
| `schema-name`, `object-type`, `object-title`, `object-code` | — | the header values of §5.1 |

Every default-mode template for an element accepts a `level` parameter (default 0),
and passes `level + 1` to children. Modes: `run` (inline content, §5.8), `meta` (text
metaField; parameter `label`), `meta-attr` (attribute metaField; applied to an
attribute node; parameters `label`, `options` (`''`)), `document` (the root element,
from the `/` template). The output method is XML, no indentation, no declaration.

House-stylesheet scenarios (from the original tests, all through the public API):
a stylesheet that imports `edit.xsl` and adds a template for `houseHazard` calling
`container-block` with kind `warning` and heading `HAZARD` projects that element so;
overriding `note` the same way (kind `caution`, heading `REMARK`) wins over the
built-in rule; everything not overridden (step numbering, paragraphs, ident fields)
is unchanged; a two-file stylesheet on disk (`house.xsl` importing `edit.xsl` and
`house-rules.xsl`) resolves `house-rules.xsl` beside it and `edit.xsl` from the
assembly. Captured: `specs/examples/editing/house/01-import-and-override/` (also shows
a house `text-block` with a label and placeholder).

---

## 6. Profiles and stylesheets

### 6.1 `EditProfile`

Immutable pair. `new EditProfile(stylesheet, templates)`: null stylesheet →
`EditStylesheet.Default`, null templates → `EditTemplateCatalogue.Default` (the same
instances, by reference). `Default` is a single static instance built with both
defaults. `Name` = `Stylesheet.Name`. `With(EditStylesheet)` / `With(EditTemplateCatalogue)`
return a new profile replacing one half. Implements `IS1kdEditProfile` (whose only
member is `Name`).

### 6.2 `EditStylesheet` sources

An `EditStylesheet` is a *description*: nothing is read or compiled at construction
(except `FromStream`, which reads its stream immediately). The transform is compiled
on first use and cached for the life of the instance; compilation is thread-safe (at
most one compile, concurrent first users wait). Errors (missing file, bad XSLT,
missing import) therefore surface at first projection, not at construction.

| factory | `Name` | source | base for relative hrefs | extra lookup dir |
|---|---|---|---|---|
| `Default` | `editing/edit.xsl` | `Embedded(DefaultResource)` | opaque (by name) | — |
| `Embedded(resourcePath, imports)` | `resourcePath` | embedded resource `resourcePath` (relative to `Resources/`, `/`-separated). Missing → `FileNotFoundException("Embedded editing stylesheet not found: {resourcePath}")` at first use | opaque | — |
| `FromFile(path, imports)` | the full path (`Path.GetFullPath`) | the file. Missing → `FileNotFoundException("Editing stylesheet not found: {fullPath}")` at first use | the file's own `file://` URI | — |
| `FromXml(xml, baseDirectory, name, imports)` | `name` (default `(inline)`) | the string | opaque | `baseDirectory` |
| `FromStream(stream, name, imports, baseDirectory)` | `name` (default `(stream)`) | the stream, **read to the end and disposed before the call returns** | opaque | `baseDirectory` |
| `FromTransform(compiled, name)` | `name` (default `(compiled)`) | the caller's compiled transform, used as is | n/a | n/a |

Argument checks: `Embedded`/`FromFile` with null/empty/whitespace → `ArgumentException`
(or `ArgumentNullException` for null); `FromXml(null)`, `FromStream(null)`,
`FromTransform(null)` → `ArgumentNullException`. `ToString()` = `Name`.

Stylesheet text is read with DTD processing ignored and no external resolution;
compiled with `XsltSettings.Default` (no `document()`, no script).

### 6.3 Import/include resolution

For every `xsl:import`/`xsl:include` href in an editing stylesheet (and recursively in
what it imports), the href is resolved against the including stylesheet's base URI,
and only the **leaf file name** of the result (last path segment) is used for the
lookups below, except for the file-system step:

1. the `imports` resolver, if one was given: `Open(leaf)`; non-null wins;
2. if the resolved URI is a `file:` URI and that file exists: the file (this is how a
   `FromFile` stylesheet finds siblings beside it);
3. if a `baseDirectory` was given (`FromXml`, `FromStream`): `baseDirectory/leaf` if it
   exists;
4. the embedded resource `editing/{leaf}` (so `edit.xsl` and `edit-common.xsl` are
   always available);
5. otherwise `FileNotFoundException` with message
   `Editing stylesheet '{leaf}' was not found by the import resolver, beside the stylesheet that references it, or among the ones this library embeds.`
   (it reaches the caller wrapped by the XSLT compiler; the message contains the leaf
   name).

Stylesheets loaded from the assembly, a string or a stream have an opaque base, so
their relative hrefs never reach the file system except through `baseDirectory`.

---

## 7. `EditInsertOptions`

`Decorate(document, profile)` mutates and returns the same `EditDocument`
(`profile ?? Default`, using its `Templates`):

1. *Repeated sibships.* For every block in `document.AllBlocks()` (both sections,
   depth-first, **including metaFields**), its *sibship* = its path with everything
   from the last `[` removed (`…/row[1]/entry[2]` → `…/row[1]/entry`); empty path →
   no sibship. A sibship is *repeated* when two or more blocks have it.
2. For every block except those with `Kind == "metaField"` (which keep empty lists):
   * *parent* = `ParentElement(block.Path)`.
   * `InsertSiblings` = `[]` if parent is empty; else `Templates.SiblingOptions(parent)`
     if that is non-empty; else, if the block's sibship is repeated,
     `[Templates.Another(block.Element, block.Kind)]`; else `[]`.
   * `InsertChildren` = `Templates.ChildOptions(block.Element)` when
     `block.Editable == EditMode.None`; else `[]`.

There is deliberately **no fall-through** for siblings: a container the catalogue does
not name offers nothing unless the projection shows its element already repeating
there. Do not offer `para` as a guess. (Note the asymmetry: `ChildOptions` *does* fall
back to `[Paragraph]`, §8.2 — so every non-editable block, even a `graphic`, `row` or
unknown container, offers a paragraph as a child; that is the original's behaviour and
is why the PM palette narrows to `para`, `palette/17-publication-module`.)

`ParentElement(path)`: split on `/` dropping empty segments; fewer than two steps →
`""`; else the second-to-last step with everything from its first `[` removed.
`LeafElement(path)`: the last step likewise; empty/null → `""`. Null/empty path → `""`.

Scenarios (`projection/04-unknown-containers`): `techName` in `dmTitle` (unknown
parent, single) → no siblings; `entry` in a `row` holding two entries → exactly
`[("entry","Entry","cell")]`; `row` in `tbody` → the catalogue's `[Table row]`;
`houseItem` ×2 in `houseList` → `[("houseItem","House item","field")]`; the single
`houseItem` in `houseBox` → none.

---

## 8. `EditTemplateCatalogue` (the vocabulary)

A plain class with a public parameterless constructor, meant to be subclassed;
`Default` is one shared instance. All members below are virtual unless marked.

### 8.1 The options

The named options (Element, Label, Kind):

| name | element | label | kind |
|---|---|---|---|
| Para | `para` | `Paragraph` | `para` |
| Step | `proceduralStep` | `Step` | `step` |
| Warning | `warning` | `Warning` | `warning` |
| Caution | `caution` | `Caution` | `caution` |
| Note | `note` | `Note` | `note` |
| Title | `title` | `Title` | `title` |
| Figure | `figure` | `Figure` | `figure` |
| Table | `table` | `Table` | `table` |
| RandomList | `randomList` | `Bulleted list` | `list` |
| SequentialList | `sequentialList` | `Numbered list` | `list` |
| ListItem | `listItem` | `List item` | `listItem` |
| LevelledPara | `levelledPara` | `Section` | `section` |
| Condition | `reqCondNoRef` | `Condition` | `requirement` |
| SupportEquip | `supportEquipDescr` | `Support equipment` | `requirement` |
| Supply | `supplyDescr` | `Consumable` | `requirement` |
| Spare | `spareDescr` | `Spare` | `requirement` |
| Row | `row` | `Table row` | `row` |

`SiblingOptions(parentElement)` — keyed on the **parent's** element name:

| parent | options, in order |
|---|---|
| `proceduralStep`, `isolationStep`, `crewDrillStep` | Para, Step, Warning, Caution, Note, Figure, Table, RandomList, SequentialList |
| `mainProcedure`, `correctiveProcedure`, `isolationMainProcedure` | Step |
| `commonInfo`, `description`, `levelledPara` | Para, LevelledPara, Warning, Caution, Note, Figure, Table, RandomList, SequentialList |
| `safetyRqmts` | Warning, Caution, Note |
| `reqCondGroup`, `closeRqmts` | Condition |
| `supportEquipDescrGroup` | SupportEquip |
| `supplyDescrGroup` | Supply |
| `spareDescrGroup` | Spare |
| `randomList`, `sequentialList` | ListItem |
| `listItem` | Para, RandomList, SequentialList, Note, Figure |
| `tbody`, `thead`, `tfoot` | Row |
| `entry` | Para |
| `figure` | Title |
| anything else | *empty* |

`ChildOptions(element)` — keyed on the block's **own** element name:

| element | options |
|---|---|
| `proceduralStep`, `isolationStep`, `crewDrillStep` | Para, Step, Warning, Caution, Note, Figure, Table, Title |
| `mainProcedure`, `correctiveProcedure` | Step |
| `randomList`, `sequentialList` | ListItem |
| `listItem` | Para |
| `description` | LevelledPara, Para |
| `levelledPara` | Para, LevelledPara |
| `reqCondGroup`, `closeRqmts` | Condition |
| `safetyRqmts` | Warning, Caution |
| anything else | Para |

`Another(element, kind)` → `InsertOption(element, WordsOf(element), kind == "" ? "unknown" : kind)`.

`WordsOf(element)` (protected static): null/empty → `Item`; otherwise each upper-case
character (Unicode `IsUpper`) after the first is replaced by a space and its lower-case
form; then the first character is upper-cased. `checkListItem` → `Check list item`,
`entry` → `Entry`, `catalogSeqNumber` → `Catalog seq number`.

### 8.2 `Create(doc, element, text = "")`

Builds a new, detached element owned by `doc`, complete enough to be projected and
typed into. Whitespace/null/empty `element` →
`EditCommandException("The insert command names no element.")`. An invalid XML name →
the `XmlException` from element creation (not wrapped). New elements have no namespace
and no attributes unless stated. "T(n)" = element `n` holding a text node `text` only
when `text` is non-empty (otherwise empty).

| element | result |
|---|---|
| `para`, `simplePara`, `notePara`, `warningAndCautionPara`, `title`, `reqCond`, `name`, `shortName`, `reqQuantity`, `descrForPart` | T(element) |
| `warning`, `caution` | element > T(`warningAndCautionPara`) |
| `note` | `note` > T(`notePara`) |
| `attention` | `attention` > T(`attentionListItemPara`) |
| `proceduralStep`, `isolationStep`, `crewDrillStep` | element > T(`para`) |
| `levelledPara` | `levelledPara` > T(`title`), empty `para` |
| `randomList`, `sequentialList` | element > `Create("listItem", text)` |
| `listItem` | `listItem` > T(`para`) |
| `definitionList` | `definitionList` > `Create("definitionListItem", text)` |
| `definitionListItem` | `definitionListItem` > T(`listItemTerm`), empty `listItemDefinition` |
| `figure` | `figure` > T(`title`), empty `graphic` (no `infoEntityIdent`) |
| `table` | `table` > T(`title`), `tgroup cols="2"` > (`colspec colname="col1"`, `colspec colname="col2"`, `thead` > row, `tbody` > row), where row = `row` > two empty `entry` |
| `row` | `row` > two empty `entry` (text ignored) |
| `reqCondNoRef` | `reqCondNoRef` > T(`reqCond`) |
| `supportEquipDescr`, `supplyDescr`, `spareDescr` | element > (T(`name`), `identNumber` > (empty `manufacturerCode`, `partAndSerialNumber` > empty `partNumber`), `reqQuantity` holding `1`) |
| anything else | T(element) |

`Text(doc, name, text)` = T(name); `Wrap(doc, name, children…)` = element `name` with
the given nodes appended in order. Exact serialisations: `specs/examples/editing/commands/20-…` to `53-…`.

### 8.3 Palette contexts and summaries

`PaletteContexts` (virtual property; order matters — an element offered by several
contexts is previewed in the first):

Each context is a parent element name and the ancestry the preview is built in. The
scaffold is placed under the document element after the identification section; SLOT
marks where the new element goes (in the original the scaffold is a string with the
composite-format placeholder `{0}` at SLOT, and a subclass overriding the property
supplies such strings — e.g. `doc/EDITOR.md`'s house catalogue).

| `Parent` | scaffold (outermost first; `>` = child; siblings in parentheses) |
|---|---|
| `proceduralStep` | content > procedure > mainProcedure > proceduralStep > (empty `para`, SLOT) |
| `mainProcedure` | content > procedure > mainProcedure > SLOT |
| `description` | content > description > SLOT |
| `safetyRqmts` | content > procedure > preliminaryRqmts > reqSafety > safetyRqmts > SLOT |
| `reqCondGroup` | content > procedure > preliminaryRqmts > reqCondGroup > SLOT |
| `supportEquipDescrGroup` | content > procedure > preliminaryRqmts > reqSupportEquips > supportEquipDescrGroup > SLOT |
| `supplyDescrGroup` | content > procedure > preliminaryRqmts > reqSupplies > supplyDescrGroup > SLOT |
| `spareDescrGroup` | content > procedure > preliminaryRqmts > reqSpares > spareDescrGroup > SLOT |
| `randomList` | content > description > randomList > SLOT |
| `figure` | content > description > figure > (SLOT, empty `graphic`) |
| `tbody` | content > description > table > tgroup (`cols="2"`) > tbody > SLOT |

(The preview paths in `palette/catalogue.json` reflect these ancestries.)

`Summary(element)` (empty string for anything not listed):

| element | summary |
|---|---|
| `para` | `A paragraph of prose.` |
| `proceduralStep` | `A numbered step. Steps nest, and the numbering follows.` |
| `warning` | `A hazard to a person. Boxed, and printed before the step it applies to.` |
| `caution` | `A hazard to the equipment. Boxed, like a warning.` |
| `note` | `Information that is neither an instruction nor a hazard.` |
| `attention` | `A notice the reader must attend to.` |
| `title` | `The heading of the step or section it is added to.` |
| `levelledPara` | `A numbered section with a title, which can hold further sections.` |
| `figure` | `An illustration with a title and an ICN.` |
| `table` | `A table with a title, a head row and a body row.` |
| `randomList` | `A bulleted list.` |
| `sequentialList` | `A numbered list.` |
| `listItem` | `One more item in the list.` |
| `reqCondNoRef` | `A condition that must hold before the task starts.` |
| `supportEquipDescr` | `A tool or a piece of ground equipment the task needs.` |
| `supplyDescr` | `A consumable, material or expendable the task needs.` |
| `spareDescr` | `A spare part the task needs.` |
| `row` | `One more row of the table.` |

---

## 9. `EditPalette`

**`Build(profile = null)`** — the whole catalogue, not cached (each call projects
every entry):

For each `(Parent, Scaffold)` in `Templates.PaletteContexts`, in order, and each option
in `Templates.SiblingOptions(Parent)`, in order: skip it if an option with the same
`Element` was already *considered* (first context wins; an element whose preview fails
is not retried in a later context). Otherwise build the preview:

1. Build a document: root `dmodule` holding an `identAndStatusSection` > `dmAddress` >
   `dmAddressItems` > `dmTitle` with `techName` = `Component` and `infoName` =
   `Preview`, followed by the context's scaffold with a placeholder element
   (`s1kdPaletteSlot`) at SLOT. (The scaffold string is substituted with composite
   formatting, so a scaffold containing other braces fails with `FormatException`.) A
   scaffold without the slot →
   `InvalidOperationException("The scaffold for '{element}' has no slot.")`.
2. Replace the slot with `Templates.Create(doc, option.Element, "")` (empty, exactly as an
   insert creates it).
3. Project and decorate the document with the profile; find the block whose path is
   `XPathOf(created element)`.
4. No such block (the stylesheet did not project it) → the option is dropped. Else add
   `PaletteEntry(option.Element, option.Label, option.Kind, Templates.Summary(option.Element), Parent, previewBlock)`.

The default catalogue yields 17 entries in this order: `para`, `proceduralStep`,
`warning`, `caution`, `note`, `figure`, `table`, `randomList`, `sequentialList` (all
previewed in `proceduralStep`), `levelledPara` (`description`), `reqCondNoRef`
(`reqCondGroup`), `supportEquipDescr`, `supplyDescr`, `spareDescr` (their groups),
`listItem` (`randomList`), `title` (`figure`), `row` (`tbody`). The `para` preview's
path ends `proceduralStep[1]/para[2]` (the scaffold's own `<para/>` is first); the step
preview is labelled `A.`. Full JSON: `specs/examples/editing/palette/catalogue.json`.
A house catalogue adding `houseHazard` to `SiblingOptions("proceduralStep")` gets a
card for it with its own label/summary and a preview drawn by the house stylesheet.

**`Build(document, profile = null)`** = `Offered(Build(profile), document)`; null
document → `ArgumentNullException`.

**`Offered(catalogue, document)`**: the set of element names appearing in any block's
`InsertSiblings` or `InsertChildren` (all blocks, both sections); returns the catalogue
entries whose `Element` is in that set, in catalogue order. Null arguments →
`ArgumentNullException`. Examples under `palette/*/offered.json`.

---

## 10. `EditCommands`

The command shape is the MIT `EditCommand` (`Op`, `Path`, `Runs`, `Name`, `Value`,
`Element`, `Position` (default `after`), `Text`, `Direction`). JSON uses
`EditJson.Options` (camelCase; missing members take their defaults).

### 10.1 `Resolve(doc, path)`

* null/empty/whitespace path → `EditCommandException("The command carries no path.")`
* the path is evaluated with `XmlNode.SelectSingleNode(path)` against the document (no
  namespace manager); **any** XPath is accepted (`//warning` addresses the first
  warning), not only projected ones;
* an XPath syntax error, or a prefix that is not bound (`rdf:…`) →
  `EditCommandException("'{path}' is not a usable path.")`;
* no node, or a node that is not an element (attribute, text) →
  `EditCommandException("Nothing is at '{path}'. The document has changed since it was projected.")`.

### 10.2 `Apply(doc, command, profile)` / `ApplyAll(doc, commands, profile)`

`Apply` dispatches on `Op` (ordinal, case-sensitive); anything else →
`EditCommandException("Unknown edit operation '{op}'.")`. `ApplyAll` applies in order,
in place, and stops at the first exception — it is **not** atomic by itself (callers
work on a copy; §11). The profile is used only for `insert` (its `Templates.Create`).

#### `setText`

Resolve the element. Take the list *originals* = its child **elements** (by position,
1-based, the same numbering as `EditRun.Src`) before any change, and an empty
*claimed* set. Then **remove all of the element's child nodes and all of its
attributes** (§16 B1), and append, for each run in `Runs` in order, the node it
builds (if any):

* *original* = originals[`Src`] when `1 ≤ Src ≤ count`, else none.
* **Atomic run**: no original → nothing appended (dropped). Otherwise the original node
  itself, *unchanged* (all its attributes and descendants), if `Src` was not yet claimed
  (claim it); if already claimed, a deep clone of it (so a duplicated chip duplicates
  the reference rather than losing it).
* Non-atomic: the *wanted element* by `Style`: `bold`, `italic`, `underline` →
  `emphasis`; `subscript` → `subScript`; `superscript` → `superScript`; `code` →
  `verbatimText`; anything else (empty, unknown) → plain text.
  * Plain text: a text node with `Text`, or nothing when `Text` is empty.
  * Styled: if there is an original **with the wanted element name** and `Src` is not
    yet claimed: claim it, remove all its children **and attributes** (§16 B1), append a
    text node `Text` if non-empty, apply the emphasis type, and append that same node.
    Otherwise create a new wanted element with a text node (if non-empty) and the
    emphasis type. The claimed set is shared between atomic and styled runs.
  * Emphasis type (only for `emphasis`): `italic` → `emphasisType="em02"`; `underline`
    → `em03`; `bold` (anything else) → attribute removed. So bold never writes
    `emphasisType`.
* Originals not referenced by any run are gone (deleting a chip = leaving it out).
  Comments, PIs and whitespace inside the element are gone. An empty run list leaves an
  empty element serialised as `<para></para>` (start and end tag, because it had
  content before).

`setText` may target any element, including a container: its children are replaced by
the runs (`commands/10-settext-on-container-replaces-children`).

#### `setAttr`

Resolve; `Name` null/empty → `EditCommandException("An attribute edit carries no attribute name.")`.
`Value` empty → remove the attribute (no error when absent). Otherwise set it (plain
`SetAttribute(name, value)`): an invalid name throws `ArgumentException` (not wrapped:
`commands/17-setattr-invalid-name`); `xml:lang` works; a prefixed name with an unbound
prefix (`xlink:href`) is written **without** the prefix (`href="x"`,
`commands/19-setattr-unbound-prefix`).

#### `insert`

Resolve the *anchor*; build `Templates.Create(doc, Element, Text)` (§8.2); then by
`Position` (ordinal): `before` → insert as the anchor's preceding sibling; `firstChild`
→ prepend as the anchor's first child (before any whitespace text); `lastChild` →
append as last child; **anything else, including `after` and unknown values** →
insert as following sibling. No whitespace or indentation is added. Inserting before
or after the **document element** fails with the DOM's
`InvalidOperationException("This document already has a 'DocumentElement' node.")`
(not wrapped; `commands/61-insert-beside-root`).

#### `delete`

Resolve; remove the element from its parent. Deleting the document element is allowed
and leaves a document with no element (serialises as just the XML declaration; its
model has empty strings and no sections; `commands/64-delete-root`).

#### `move`

Resolve; `Direction == "up"` → target = the nearest preceding sibling **element**
(skipping text/whitespace/comments); anything else → the nearest following sibling
element. None → `EditCommandException("There is nothing to move above.")` /
`("There is nothing to move below.")` (the word chosen by the same `up` test). Then
detach the element and re-insert it immediately before (up) or after (down) the target.
The target may have a different name (a step moves above a warning). Whitespace nodes
stay where they were, so the swap does not move indentation.

An element with no parent → `EditCommandException("The root element cannot be inserted beside, moved or removed.")`
(in practice unreachable for resolved elements, whose parent is at least the document).

---

## 11. `EditSession`

One open document; not thread-safe.

* `new EditSession(doc, profile)` — takes ownership of `doc`; `profile ?? Default`.
* `Open(path, profile)` — `XmlUtils.ReadDoc(path)`; `Parse(xml, profile)` —
  `XmlUtils.ReadMem(xml)` (whitespace preserved). Malformed input → the parser's
  `XmlException`, unwrapped.
* `Document` — the live document. `Profile`.
* `Model` — the projected **and decorated** model of the current document, computed
  on first access and cached until the document changes (apply, set, undo, redo).
* `Xml` — the current document serialised by `XmlUtils.SaveDoc` (§12) and decoded as
  UTF-8; recomputed on each access.
* `Apply(commands)`: empty list → returns `Model`, history untouched. Otherwise deep-
  clone the document, `ApplyAll` on the clone; any exception propagates and the session
  is unchanged (no history entry). On success, commit the clone with label
  `Label(commands)` and return the new `Model`. `Apply(command)` = `Apply([command])`.
  A batch that changes nothing still makes a history entry.
* `SetXml(xml, label = "Edit source")`: parse with `ReadMem`; an `XmlException`
  becomes `EditCommandException(e.Message)` (the parser's own message, with line and
  position, e.g. `The 'content' start tag on line 1 position 11 does not match the end tag of 'dmodule'. Line 1, position 21.`);
  the session is unchanged. Otherwise commit with `label` and return the new `Model`.
* Commit: push (current document, label) on the undo stack; if it then holds more than
  **100** entries drop the oldest; clear the redo stack; make the new document current;
  invalidate the model.
* `Undo()`: false if nothing to undo. Else pop (doc, label) from undo, push (current
  doc, *that same label*) on redo, make the popped doc current, invalidate; true.
  `Redo()` symmetric. Snapshots are whole documents.
* `UndoDepth`/`RedoDepth` = stack sizes; `UndoLabel`/`RedoLabel` = the label on top, or
  null when empty.
* `Label(commands)` (static): one command → `commands[0].Describe()` (MIT: `Edit text`,
  `Set {Name}`, `Remove {Name}` (empty value), `Insert {Element}`, `Delete block`,
  `Move up`, `Move down` (any direction but `up`), otherwise the op string); any other
  count (including 0) → `{count} edits`.

Transcript: `specs/examples/editing/session/01-history/` (`script.txt` →
`transcript.txt`).

---

## 12. Serialisation (`Xml`, `Normalize`, `Apply` results)

The editor always writes text through `XmlUtils.SaveDoc` (`specs/core/foundation.md`):
a .NET `XmlWriter` with UTF-8 (no BOM), no indentation, declaration not omitted, over
an `XmlDocument` loaded with `PreserveWhitespace = true`. Observable rules that matter
for the editor (all visible in every `normalized.xml` / `expected.xml`):

* The declaration is always written as `<?xml version="1.0" encoding="utf-8"?>`
  (lower-case `utf-8` regardless of the source's encoding name), keeping
  `standalone="…"` when the source had it. If the source had no declaration, it is
  added with **no** newline after it; if it had one, the whitespace that followed it is
  preserved.
* An element that was written as `<x/>` is written `<x />` (space before `/>`); one
  written `<x></x>` stays so. Newly created empty elements are written `<x />`.
* Attribute values are double-quoted; `&`, `<`, `"` escaped; newline and tab in
  attribute values written as `&#xA;` / `&#x9;`. In text, `<`, `&` and `>` are escaped
  (`>` as `&gt;`). Character references for other characters are decoded (`&#233;` → `é`).
* A DOCTYPE with an internal subset is written back verbatim; entity references in
  content are kept as references (`&foo;`).
* CRLF in the source is normalised to LF by the parser; a CR character in text is
  written as LF.
* Trailing whitespace after the root element is preserved; none is added.

So the first edit of a file not produced by these tools rewrites the declaration and
self-closing tags; `IS1kdEditing.Normalize` exists to do that rewrite up front.

---

## 13. `EditRevision`

`Of(xml)`: SHA-256 of the UTF-8 encoding of `xml` (null treated as `""`), first 8
bytes, lower-case hex: always 16 characters. `Of("")` = `e3b0c44298fc1c14`;
`Of("abc")` = `ba7816bf8f01cfea`. More in `examples/editing/revision/`. A revision
names exact text: a normalised document has a different revision from its source.

---

## 14. `TextMerge` and `EditRebase`

### 14.1 `TextMerge.Diff(a, b)` → sorted, non-overlapping hunks

`Hunk(Start, Length, Text)`: replace `Length` chars of `a` at `Start` with `Text`;
`End = Start + Length`. All offsets are UTF-16 code-unit offsets into `a`.

1. `a == b` (ordinal) → no hunks.
2. *p* = length of the common prefix; *s* = length of the common suffix, limited so
   `p + s ≤ min(len a, len b)`.
3. Back *p* off to a line start: while `p > 0` and `a[p-1] ≠ '\n'`, decrement. Back *s*
   off: while `s > 0`, `s < len a`, and the character of `a` just before the suffix
   (`a[len a − s − 1]`) is not `'\n'`, decrement. When the suffix is all of `a`
   (`s == len a`) it already starts at a line start and is kept (Q-201). (Only `'\n'` is a line terminator.)
4. *oldMid* = `a[p, len a − s)`, *newMid* = `b[p, len b − s)`. Split each into lines
   that keep their `'\n'` (a final unterminated piece is a line; empty text → no lines).
5. If either side has ≤ 1 line, or (lines of old × lines of new) > 4 000 000: one
   trimmed hunk of (oldMid → newMid) at offset *p* (step 7) and stop.
6. Otherwise compute the line LCS table L (exact string equality; L[i][j] = LCS length
   of old[i..] and new[j..]) and walk i, j from 0, tracking the current old offset
   (starting at *p*) and a pending run (old start, old length, new text):
   * old[i] == new[j] (both in range): flush the pending run; advance the old offset by
     the line length; i++, j++.
   * else if j < m and (i == n or L[i][j+1] ≥ L[i+1][j]): **insertion** — open the run
     at the current old offset if none is open; append new[j]; j++.
   * else: **deletion** — open the run if none; add old[i]'s length to the run's old
     length and to the old offset; i++.
   At the end flush. Flushing a run emits the trimmed hunk of
   (`a[start, start+oldLen)` → run text) at offset `start`.
7. *Trimmed hunk* of (old → new) at *offset*: strip the common prefix *q* and common
   suffix *r* (r ≤ min(len) − q); do not split a surrogate pair (if old[q−1] is a high
   surrogate, q−1; if old[len old − r] is a low surrogate, r−1). If both remainders are
   empty, no hunk; else `Hunk(offset + q, len old − q − r, new[q, len new − r))`.

Applying the hunks to `a` from last to first reproduces `b` (scenario: replace a word
and delete a whole line in one diff).

### 14.2 `TextMerge.TryMerge(base, ours, theirs, out merged)`

Nulls are treated as `""`.

1. `base == theirs` → `ours`; else `base == ours` → `theirs`; else `ours == theirs` →
   `ours` (all ordinal; true).
2. *other* = `Diff(base, theirs)`; *mine* = `Diff(base, ours)` minus every hunk that is
   value-equal (Start, Length, Text) to a hunk in *other* (a change both sides made is
   kept once — typical when both sides' first edit re-serialised the declaration).
3. Conflict check. *Before(x, y)* = `x.End < y.Start`, or `x.End == y.Start` with both
   lengths > 0. *Clash(x, y)*: two insertions (both length 0) never clash; an insertion
   clashes with a replacement only if it lies **strictly inside** it
   (`start < insertion < end`); two replacements clash if their ranges overlap
   (`x.Start < y.End && y.Start < x.End`). For each hunk h of *mine* (in order), skip
   *other* hunks that are Before h (a pointer that only advances), then test every
   following *other* hunk k while not Before(h, k); any Clash → return false,
   `merged = null`.
4. Build: take all hunks of *other* (rank 0) and *mine* (rank 1), sorted by Start then
   rank (theirs first at the same offset). Walk with a cursor `at = 0`: copy
   `base[at, hunk.Start)`, append `hunk.Text`, `at = hunk.End`; finally copy the rest of
   `base`. Return true.

Behaviours (examples under `examples/editing/merge/`): disjoint edits both kept; two
different replacements of one sentence conflict; edits to different words of one line
both kept (`Fit the new packing ring.`); two insertions at one point → theirs first
(`ab`/`aXb`/`aYb` → `aYXb`); edits on adjacent lines both land; touching replacements
both land; an insertion at the edge of the other side's replacement is kept.

Defects of the original (§16 B3, B4): *our* insertion exactly at the start of a range
*theirs* replaced crashes with `ArgumentOutOfRangeException` (merge example 11); a line
deletion next to a concurrent in-line edit can merge into garbled text without a
conflict (merge example 18: `l1\nl2\nl3\n` / `l1\nl3\n` / `l1\nL2\nl3\n` → `l1\nL3\n`).

### 14.3 `EditRebase`

* `Merge(baseXml, editedXml, currentXml)`: `TryMerge(base, edited, current)`; false →
  `EditConflictException("Somebody else changed this part of the document at the same time. Their version is shown; make the change again if it still applies.")`.
  Then the merged text is parsed (`ReadMem`); an `XmlException` →
  `EditConflictException("This change and one made at the same time by somebody else do not combine into a well-formed document. Their version is shown; make the change again if it still applies.")`.
  Returns the merged text (not re-serialised). Note this means non-XML texts always fail
  the second check; the `rebase-merge.*` files in the merge examples show both outcomes.
* `Apply(baseXml, commands, currentXml, profile)`: `EditSession.Parse(baseXml, profile)`,
  `Apply(commands)` (any `EditCommandException` propagates), then
  `Merge(baseXml, session.Xml, currentXml)` — note the *raw* base text is the merge base
  while *ours* is the re-serialised edit.

The motivating scenario (original test): Alice projects a three-step procedure and
edits step 3's paragraph by path; meanwhile Bob inserts a step before step 1, which
renumbers every path. Merging Alice's resulting text into Bob's yields four steps with
Alice's text on the right step.

---

## 15. Test scenarios

Projection (fixture `projection/01-procedure-fixture` unless stated):

1. Header: root `dmodule`, objectType `Procedure`, code `DMC-EX-A-27-81-00-00A-720A-A`,
   title `Power control unit — Installation`, sections keys `ident`, `content`.
2. Ident: exactly one `Technical name` block (text, `Power control unit`); no ident
   block carries the referenced DM's `Removal`; `Issue number` is an attr field,
   attrName `issueNumber`, value `002`.
3. Steps are labelled `1.`, `A.`, `B.`, `2.`, `A.`, `(1)`, `(a)`, `a)` in document order.
4. The warning in step 2 has path `/dmodule[1]/content[1]/procedure[1]/mainProcedure[1]/proceduralStep[2]/warning[1]`,
   and `XPathOf(Resolve(doc, path)) == path` for every block.
5. The paragraph `Lift the unit, see … and … .` has runs: plain `Lift the `, styled
   italic `unit` (src 1), plain `, see `, atomic internalRef `Prepare` (target `first`,
   src 2), plain ` and `, atomic dmRef `Power control unit — Removal` (target
   `DMC-EX-A-27-81-00-00A-520A-A`, src 3), plain `.`.
6. The two child steps of step 1 have canDelete and canMove; the single child step of
   step 2 has canDelete but not canMove.
7. The `Clean the flange.` paragraph offers `warning` and `proceduralStep` as siblings.
8. An element with no template (`houseSpecificThing` holding text) appears as a
   `field` block; one holding a paragraph appears as `unknown` with the paragraph inside.
9. Every `projection/*/model.json` equals the decorated model of its `input.xml`
   serialised with `EditJson.Options` (compare as JSON values; the files are indented).
   Every `projection.xml` equals the raw stylesheet output up to attribute order.

Commands (`commands/*`: `input.xml` + `commands.json` → `expected.xml` or
`expected.error` = `ExceptionType: message`; `label.txt` = `EditSession.Label`;
applied through `EditSession.Apply`, serialised by `Xml`):

10. Retyping a paragraph while sending back its chips puts the original `dmRef`
    (address items, title) back verbatim; leaving the emphasis run out removes it.
11. A retyped italic run keeps `emphasisType="em02"`; changing its style to
    `superscript` writes `<superScript>` and drops the emphasis; a bold run writes
    `<emphasis>` with no `emphasisType`.
12. setAttr adds, changes, removes; empty name is an EditCommandException.
13. Inserting `proceduralStep` with text after step 1 makes the top-level labels
    `1.`, `2.`, `3.` and the new step's only child an editable paragraph with that text.
14. Inserting `warning` before a paragraph writes
    `<warning><warningAndCautionPara>Mind the edge.</warningAndCautionPara></warning>`.
15. Moving step `B.` up makes `Fit the packing.` step `A.` despite whitespace between.
16. Moving the first step up → EditCommandException; the session is unchanged.
17. Deleting the warning removes `Keep clear.` and nothing else.
18. A stale path → EditCommandException, `Xml` unchanged, `UndoDepth` 0.
19. A batch whose second command fails leaves the document as it was.

Session (`session/01-history`):

20. After one setText, `UndoLabel` = `Edit text`; undo restores the exact text; redo
    re-applies; a new edit after undo clears redo; `SetXml` of an edited source
    re-projects (title changes) and undo restores; malformed `SetXml` →
    EditCommandException whose message mentions the line, model unchanged.

Merge/revision: every `merge/*` case; `Of(x) == Of(x)`, `Of(x) ≠ Of(x + " ")`,
`Of("").Length == 16`.

Profiles/palette: the house-stylesheet scenarios of §5.12; a missing `FromFile`
stylesheet throws `FileNotFoundException` mentioning `house.xsl` on first projection,
not on construction; a stream-loaded stylesheet's stream is closed when `FromStream`
returns; a missing import's error mentions its file name; an imports resolver is asked
before a same-named file beside the stylesheet; `new EditProfile(EditStylesheet.Default).Templates`
is `EditTemplateCatalogue.Default` (same instance) and vice versa; the palette for the
procedure fixture is larger than for the PM and smaller than the whole catalogue, every
offered entry's element is accepted by some block, and the PM's entries are all in the
whole catalogue.

---

## 16. Known bugs and deviations of the original

* **B1 — setText strips attributes.** The target element loses *all* its attributes
  (`id`, `applicRefId`, `changeMark`, …) on every setText, and a reused styled element
  loses all of its attributes except a re-applied `emphasisType`
  (`commands/08-settext-strips-attributes-bug`: `<para id="p1" applicRefId="a1" changeMark="1">`
  becomes `<para>`; `<emphasis id="e1" emphasisType="em02" changeMark="1">` becomes
  `<emphasis emphasisType="em02">`). This contradicts the documented intent ("an
  element the author did not retype is put back", "attributes this model does not carry
  survive"). Atomic chips are unaffected. Recommendation: keep the target's attributes
  and the reused element's attributes; if you do, the clean room's output will differ
  from `expected.xml` in exactly those two examples (08, and any setText on an element
  with attributes — 11 `settext-metafield-technical-name` has none). Decide and record.
* **B2 — document title from a referenced DM.** §5.1: in a PM/DML, `title` comes from
  the first `dmTitle` anywhere (a `dmRef`'s), ignoring `pmTitle`; and `infoName` is
  tested document-wide, so a DM title without infoName can borrow a referenced DM's.
* **B3 — merge crash.** §14.2 (`ArgumentOutOfRangeException` instead of a merge or a
  conflict). Editor.Server does not catch it (HTTP 500).
* **B4 — silent mis-merge** of a deleted line against an edit to it (§14.2).
* **B5 — exceptions not wrapped.** `setAttr` with an invalid name (`ArgumentException`),
  `insert` with an invalid element name (`XmlException`, which Editor.Server maps to
  400) and insert beside the root (`InvalidOperationException`) escape as non-
  `EditCommandException`s.
* **B6 — prefixed paths unusable.** Blocks for namespaced elements carry paths no
  command can resolve (§4).
* **D1 — `doc/EDITOR.md` shows `EditCommand.Insert(path, position, element)`**, a static
  helper that does not exist on the MIT `EditCommand`; ignore it.
* **D2 — ChildOptions falls back to `[Paragraph]`** for every non-editable block (§7);
  SiblingOptions does not. Reproduce both.
