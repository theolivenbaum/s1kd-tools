# Core foundation: XML, CSDB naming, line numbers, resources, ICNs, EXSLT

The shared library pieces every tool (and the editor) stands on. Signatures are the
ones consumers and tools use; all types are in namespace **`S1kdTools`** unless stated
(the EXSLT shim is in `S1kdTools.Xslt`). Assembly name: `S1kdTools.Core` (see
`public-api.md`). The CLI-level conventions built on these (option parsing, messages,
serialisation as observed) are in `specs/cli.md`.

Contents: §1 overview · §2 XmlUtils · §3 Csdb · §4 LineInfo · §5 EmbeddedResources and
the resource inventory · §6 resource resolvers · §7 Icn · §8 EXSLT shim · §9 known
deviations · §10 test scenarios.

---

## 1. Overview

Upstream keeps these in `tools/common/s1kd_tools.c`. The .NET original maps libxml2's
DOM onto `System.Xml.XmlDocument`, XPath onto `SelectNodes`/`SelectSingleNode` (XPath
1.0, no namespace manager unless stated: S1000D documents are un-namespaced) and XSLT
onto `XslCompiledTransform`.

---

## 2. `XmlUtils` (static class)

```
public static XmlDocument NewDocument()
public static XmlDocument ReadDoc(string path)
public static XmlDocument ReadMem(string xml)
public static XmlDocument ReadStream(Stream stream)
public static void   SaveDoc(XmlDocument doc, string path)
public static void   SaveDoc(XmlDocument doc, Stream stream)
public static string ToXmlString(XmlDocument doc)
public static XmlNode? XPathFirstNode(XmlDocument? doc, XmlNode? context, string xpath)
public static string?  XPathFirstValue(XmlDocument? doc, XmlNode? context, string xpath)
public static string   XPathOf(XmlNode node)
public static void     RemoveDeleteElements(XmlDocument doc)
```

### 2.1 Reading

- `NewDocument()` — an empty `XmlDocument` with **`PreserveWhitespace = true`**. Every
  document the library creates or loads is configured this way.
- `ReadDoc(path)` — loads a file (path relative to the current directory). `ReadMem` —
  parses a string. `ReadStream` — parses a stream (the caller owns it). All three use a
  fresh `NewDocument()` and the default `XmlDocument` loading behaviour of .NET, which
  gives exactly the reader behaviour described in `specs/cli.md` §9:
  - internal DTD subset parsed; internal entities expanded on read but kept as entity
    reference nodes (written back as `&name;`); internal-subset attribute defaults
    visible on read, not written;
  - **no external DTD or external entity is loaded** and there is no network access; a
    reference to an entity not declared in the internal subset is a load error;
  - no XInclude processing;
  - the declared encoding is honoured.
  There is no option to change any of this (`--dtdload`, `--noent`, `--xinclude`, ... are
  no-ops; see `cli.md` §7.5).
- Errors: malformed XML throws `XmlException` (message includes `Line n, position m.`);
  a missing file throws the .NET I/O exception (`FileNotFoundException`,
  `DirectoryNotFoundException`), whose message (`Could not find file '<absolute path>'.`)
  several tools print verbatim. Callers catch these and turn them into tool messages.
- A document read from a file has `BaseURI` = the file's `file://` URI; from a string or
  stream it is empty. (`BrexCheck.CheckDefault` writes `doc.BaseURI` into its report's
  `document/@path`, so a document read with `ReadMem` reports an empty path.)

### 2.2 Writing

- `SaveDoc(doc, stream)` — serialises through an `XmlWriter` with: no indentation,
  UTF-8 **without BOM**, XML declaration **not** omitted. The observable result is the
  serialisation in `specs/cli.md` §10 (declaration always present with lowercase
  `encoding="utf-8"`, standalone kept, all whitespace kept, attributes on one line,
  `<a />` for empty-tag elements, entity references kept, DOCTYPE re-spelled as
  `<!DOCTYPE n SYSTEM "s"[subset]>` / `<!DOCTYPE n [subset]>`). The stream is not closed.
- `SaveDoc(doc, path)` — creates/truncates the file and writes the same bytes.
- `ToXmlString(doc)` — the same bytes decoded as UTF-8 (no BOM in the string).

No newline is ever appended.

### 2.3 XPath helpers

- `XPathFirstNode(doc, context, xpath)` — evaluates `xpath` relative to `context`, or to
  the document when `context` is null; returns the first node in document order, or null.
  If both are null, returns null.
- `XPathFirstValue(doc, context, xpath)` — the first node's `Value` (attributes, text,
  comments, PIs), or, when that is null (elements), its `InnerText` (concatenated
  descendant text). Null when nothing matches.

### 2.4 `XPathOf` — the path algorithm (critical)

The editor writes block addresses with a stylesheet and resolves them back to elements;
both must agree with this function exactly (see `specs/core/editing.md`). It also appears
in tool output (`brexcheck`/`validate`/`appcheck` reports, `refs`, `repcheck`).

Given a node, build the path from the node up to (not including) the document node:

1. For each node on the way up, produce one **step**:
   - **Element**: name = the element's qualified name as written (`prefix:local` if it has
     a prefix, else the local name). Position *n* = 1 + the number of **preceding
     siblings that are elements with the same qualified name**. Step: `name[n]`.
   - **Text** node: name `text()`; *n* = 1 + number of preceding siblings whose node type
     is *Text*. Step `text()[n]`.
   - **Comment**: `comment()[n]`, counting preceding comment siblings.
   - **Processing instruction**: `processing-instruction()[n]`, counting preceding PI
     siblings (of any target).
   - **Attribute**: step `@name` (qualified name, e.g. `@xlink:href`), **no position**;
     continue from the attribute's owner element.
   - Any other node type (see "quirks"): the node's .NET `Name` (`#whitespace`,
     `#significant-whitespace`, `#cdata-section`, or an entity reference's entity name),
     positioned by counting preceding siblings of the same node type.
   - A node with no parent (detached) gets position 1 and ends the walk.
2. Join the steps from the top down with `/` and prefix `/`:
   `/dmodule[1]/content[1]/description[1]/levelledPara[2]/para[1]`.
   Attributes: `/dmodule[1]/identAndStatusSection[1]/dmAddress[1]/dmIdent[1]/dmCode[1]/@infoCode`.
   The document node itself yields `/`.

Every element step carries an explicit `[n]`, including `[1]`. Positions count only
same-named element siblings, so interleaved text, comments and other elements do not
change an element's position — this is ordinary XPath semantics for `name[n]`, and the
path evaluates back to the same element with `SelectSingleNode`.

**Quirks (reproduce for parity; they matter only for non-element nodes):**

- Because documents are loaded with whitespace preserved, a whitespace-only text node is a
  *Whitespace* node in .NET, not *Text*. Its step is `#whitespace[n]` (not a valid XPath).
  And when counting a real text node's position, preceding whitespace-only siblings and
  CDATA sections are **not** counted — whereas XPath's `text()[n]` counts them. So a
  `text()[n]` path can address a different node than the one it was generated for when
  whitespace or CDATA siblings precede it. Element paths are unaffected.
- A text node inside an entity reference has the entity reference as its parent, so the
  path contains a step named after the entity (`.../para[1]/myent[1]/text()[1]`).
- Upstream (libxml2) behaves the same for elements and attributes; its text-node counting
  differs in the whitespace case. Parity target is the .NET behaviour above.

### 2.5 `RemoveDeleteElements` (upstream `rem_delete_elems`)

Walks the tree from the root element, depth first, in document order. For each element: if
its `change` attribute is non-empty use it, otherwise its `changeType` attribute; if that
value is exactly `delete`, remove the element (with its subtree) and do not descend into
it. Otherwise recurse into its children. Attributes are never removed by this. The root
itself may be removed (leaving an empty document). Used by tools with a "remove deleted"
option (`-^`).

---

## 3. `Csdb` (static class) — CSDB naming and value helpers

### 3.1 Configuration file names

```
public const string DefaultsFileName         = ".defaults";
public const string DmTypesFileName          = ".dmtypes";
public const string FmTypesFileName          = ".fmtypes";
public const string IcnCatalogFileName       = ".icncatalog";
public const string AcronymsFileName         = ".acronyms";
public const string IndexFlagsFileName       = ".indexflags";
public const string BrexMapFileName          = ".brexmap";
public const string BrSeverityLevelsFileName = ".brseveritylevels";
public const string UomFileName              = ".uom";
public const string UomDisplayFileName       = ".uomdisplay";
public const string ExternalPubsFileName     = ".externalpubs";
public const string DispTextFileName         = ".disptext";
```

Which tool consults which file is in the tool specs.

### 3.2 Object type by file name

```
public static bool IsDataModule(string name)          // "DMC-"           + ".XML"
public static bool IsPublicationModule(string name)   // "PMC-"           + ".XML"
public static bool IsComment(string name)             // "COM-"           + ".XML"
public static bool IsIcnMetadataFile(string name)     // "IMF-"           + ".XML"
public static bool IsDataDispatchNote(string name)    // "DDN-"           + ".XML"
public static bool IsDataManagementList(string name)  // "DML-"           + ".XML"
public static bool IsIcn(string name)                 // "ICN-"  (any extension, or none)
public static bool IsScormContentPackage(string name) // "SMC-" or "SME-" + ".XML"
public static bool IsDataUpdateFile(string name)      // "UPF-" or "UPE-" + ".XML"
```

`name` is a **base name** (callers pass the file name, not a path: a directory component
would defeat the prefix test). The prefix test is **case-sensitive** (`dmc-…` is not a data
module); the `.XML` suffix test is **case-insensitive** (`.xml`, `.Xml` qualify). Nothing
else about the name is checked (`DMC-.XML` is a data module).

Not in this class: parsing or formatting a data module code, PM code or ICN from a string,
and recognising an object by its root element. Upstream has no shared code for those
either; the tools that need them (`ref`, `ls`, `newdm`, `metadata`, …) do it themselves,
and their specs describe the rules. The code *formats* produced from XML are in
`specs/core/metadata.md` §4.

### 3.3 `StrMatch` — prefix wildcard match

```
public static bool StrMatch(string pattern, string value)
```

True when, for every position *i* of `pattern`, either `pattern[i]` is `?` or
`value[i]` exists and equals `pattern[i]` case-insensitively (invariant lower-casing).
Characters of `value` beyond the pattern's length are ignored, so the pattern is a
**prefix** match: `StrMatch("DMC-", "DMC-EX-A.XML")` is true, `StrMatch("DM?-", …)` true,
`StrMatch("PMC-", …)` false, `StrMatch("", anything)` true, and a pattern longer than the
value is false unless the excess is all `?` (deviation from upstream, which compares the
`?` against the terminator and so also accepts; matters only for such patterns).

### 3.4 `IsInRange` / `IsInSet` — S1000D value sets

```
public static bool IsInRange(string value, string range)
public static bool IsInSet(string value, string set)
```

`IsInRange`:
- If `range` contains no `~`: exact, case-sensitive string equality.
- Otherwise split at the **first** `~` into *first* and *last* (so `a~b~c` has last
  `b~c`). If *first*, *last* and *value* all parse as floating-point numbers (invariant
  culture; leading sign, decimal point, exponent allowed; surrounding whitespace
  tolerated), the test is numeric and inclusive: `first ≤ value ≤ last`. Otherwise it is
  ordinal (code-unit) string comparison, inclusive at both ends.
- So `30` is in `20~100` (numeric), `b` is in `a~c`, `d` is not, `100` is in `20~100`, `101`
  is not, `A` is in `A~C`, `a` is not in `A~C` (ordinal: lowercase sorts after).

`IsInSet`: if `set` contains no `|`, `IsInRange(value, set)`; otherwise split on `|` and
return true if `value` is in range of **any** member (`25` ∈ `1|20~30|99`). Empty members
from `||` are kept and compare equal only to an empty value (upstream skips them).

Note the argument order: *value* is the single defined value, *set* is the asserted
`applicPropertyValues`.

### 3.5 Issue lists

```
public static List<string> ExtractLatestObjects(IReadOnlyList<string> files)
public static List<string> RemoveLatestObjects(IReadOnlyList<string> files)
public static int  CompareBaseName(string a, string b)
public static bool IsOfficialIssue(string fileName)
```

- `CompareBaseName` — compare the base names of two paths, ordinal ignore-case (the sort
  order the tools use before calling the two functions below).
- `ExtractLatestObjects` — input must be sorted so that issues of one object are adjacent
  and ascending. Walk the list; the *code* of a file is its base name up to (not
  including) the first `_` (the whole base name if there is none). A file whose code equals
  the previous file's code (compared on the same number of leading characters) **replaces**
  the last kept entry; otherwise it is appended. Result: one path per code — the last one
  seen (the latest issue). Paths are returned as given.
- `RemoveLatestObjects` — the complement: returns the files that are *not* the latest of
  their code. A file is skipped unless its base name contains at least two `_`; it is
  returned when the **next** file in the list starts with the same code (first-`_` prefix).
  The last file of the list is never returned.
- `IsOfficialIssue` — from a file name of the form `CODE_NNN-NN_…`: let *u* be the index of
  the first `_`; if there is no `_`, or the name is too short (fewer than *u*+7
  characters), or the character at *u*+4 is not `-`, return **true** (cannot tell); else
  return whether the two characters at *u*+5 are `00` (in-work 00 = official).

### 3.6 `FindConfig` — configuration discovery

```
public static bool FindConfig(string name, out string path, string? startDir = null)
```

Starting at `startDir` (default: the current directory), made absolute: if
`<dir>/<name>` exists **as a file**, set `path` to that absolute path and return true;
otherwise move to the parent directory and repeat, up to and including the filesystem
root. If none is found, set `path = name` (unchanged, relative) and return false. A
directory with that name does not count. Typical use: a tool looks for `.defaults` in
the current directory or any ancestor; if `FindConfig` fails it usually falls back to the
built-in default. Upstream does the same walk with `chdir`, returning the real path.

---

## 4. `LineInfo` (sealed class) — source line numbers

```
public static LineInfo Build(XmlDocument doc, string source)
public static LineInfo BuildFromFile(XmlDocument doc, string path)
public int LineOf(XmlElement? element)
public int LineOfNode(XmlNode? node)
```

`XmlDocument` nodes carry no line numbers, but `validate` (IDREF errors) and `repcheck`
(CIR references) report them as libxml2 does: **the line on which the element's start tag
ends** — the line of the `>` (or `/>`) closing the start tag, 1-based.

- `Build(doc, source)`: scan `source` (the exact text `doc` was parsed from) for every
  element start tag in document order; for each, find the line of the first `>` after the
  element name that is not inside a single- or double-quoted attribute value; then pair the
  *i*-th element of `doc` in document order with the *i*-th line. DTD content is skipped;
  if the source turns out malformed part-way, elements beyond that point have no line.
- `BuildFromFile(doc, path)`: reads the file and calls `Build`; if the file cannot be read
  (missing, stdin, permission) returns an empty map.
- `LineOf(element)`: the mapped line, or **0** when unknown (null element, element not in
  the map, e.g. created after loading).
- `LineOfNode(node)`: for an attribute, the line of its owner element; for an element, its
  line; anything else 0.

The map must be built from the document *before* it is structurally modified (a tool that
removes nodes first builds the map on the pristine document, which is also what upstream
reports). Nodes produced by an XSLT transform have no source line: 0.

---

## 5. `EmbeddedResources` (static class) and the resource inventory

```
public static Stream?  Open(string relativePath)
public static bool     Exists(string relativePath)
public static string   ReadText(string relativePath)     // UTF-8; FileNotFoundException if missing
public static byte[]   ReadBytes(string relativePath)    // FileNotFoundException if missing
public static XmlDocument LoadXml(string relativePath)   // via XmlUtils.ReadStream
public static IEnumerable<string> List(string prefix)
```

Resources are addressed by a forward-slash path relative to a `Resources/` folder of the
library, e.g. `newdm/templates/descript.xml`, `editing/edit.xsl`. How they are stored
(manifest names) is an implementation detail; the only *public* dependency on the names is
`EditStylesheet.DefaultResource = "editing/edit.xsl"` and `ResourceResolvers.Embedded(prefix)`
(see `editing.md`). `List(prefix)` yields the relative names starting with `prefix`
(original quirk: names come back dot-separated, e.g. `newdm.templates.descript.xml`).

The upstream C build embeds each tool's data with `xxd -i`. The resources the original
ships, by tool, with their nature. **Data** files must be reproduced byte-for-byte where
an oracle option dumps them (the option is given); their content is not code and may be
obtained from the oracle. **XSLT** files are code: their behaviour is specified in prose
in the owning tool's spec, never copied. **S1000D-issued** files are in `specs/s1000d/`.

| tool / area | resource | kind | how to obtain / where specified |
|---|---|---|---|
| acronyms | `30.xsl`, `acronyms.xsl`, `delete.xsl`, `id.xsl`, `list.xsl`, `prefmt.xsl`, `sort.xsl`, `table.xsl`, `term.xsl`, `types.xsl`, `unique.xsl` | XSLT | `tools/acronyms.md` |
| aspp | `disptext.xml` (the built-in `.disptext`) | data | `s1kd-oracle aspp -.` |
| aspp | `elements.list` (the set of element names that may carry applicability, as an XPath union) | data | `tools/aspp.md` |
| brexcheck | eight default BREX DMs (`DMC-S1000D-{A,D,E,F,G,H,J}-04-10-0301-00A-022A-D_*` and `DMC-AE-A-04-10-0301-00A-022A-D_003-00`) | S1000D-issued data | `specs/s1000d/default-brex/` |
| brexcheck, newdm | `brexmap.xml` (default `.brexmap`; the two copies are identical) | data | `s1kd-oracle defaults -J` |
| editing | `edit.xsl`, `edit-common.xsl` | XSLT | `core/editing.md` |
| fmgen | `fmtypes.xml`, `fmtypes.txt` (built-in `.fmtypes`) | data | `s1kd-oracle fmgen -,` / `fmgen -.` |
| fmgen | `high.xsl`, `loa.xsl`, `loasd.xsl`, `loedm.xsl`, `loi.xsl`, `los.xsl`, `lot.xsl`, `lotbl.xsl`, `toc.xsl`, `tp.xsl` | XSLT | `tools/fmgen.md` (do not use `fmgen -D`) |
| icncatalog | `icncatalog.xml` (an empty `<icnCatalog/>` with an XML declaration) | data | `tools/icncatalog.md` |
| index | `delete.xsl`, `iss30.xsl` | XSLT | `tools/index.md` |
| instance | 21 stylesheets: one per CIR type (`accessPointRepository`, `applicRepository`, `cautionRepository`, `circuitBreakerRepository`, `controlIndicatorRepository`, `enterpriseRepository`, `functionalItemRepository`, `hazardRepository`, `partRepository`, `supplyRepository`, `terminologyRepository`, `toolRepository`, `warningRepository`, `zoneRepository`, `illustratedPartsCatalog`), plus `acronyms-pre`, `acronyms-post`, `autocomplete`, `einlist`, `remove-empty-pmentries`, `sort-props` | XSLT | `tools/instance.md` (do not use `instance -D`) |
| neutralize | `delete.xsl`, `namespace.xsl`, `rdf.xsl`, `xlink.xsl` | XSLT | `tools/neutralize.md` |
| newcom | `comment.xml` | data (template) | `s1kd-oracle newcom -~ <dir>` |
| newddn | `ddn.xml` | data (template) | `newddn -~ <dir>` |
| newdm | `templates/*.xml` — 22 DM templates (appliccrossreftable, brdoc, brex, checklist, comrep, condcrossreftable, container, crew, descript, fault, frontmatter, ipd, learning, prdcrossreftable, proced, process, sb, schedul, scocontent, techrep, wrngdata, wrngflds) | data (templates) | `newdm -~ <dir>` |
| newdm | `dmtypes.xml`, `dmtypes.txt` (built-in `.dmtypes`) | data | `newdm -,` / `newdm -.` |
| newdm | `sns/DMC-S1000D-A-08-02-0{1..8}00-00A-022A-D_EN-CA.XML` — eight built-in SNS data modules | data | `tools/newdm.md` |
| newdm | `common/to20.xsl … to6.xsl` (down-issue stylesheets: 2.0, 2.1, 2.2, 2.3, 3.0, 4.0, 4.1, 4.2, 5.0, 6) | XSLT | `tools/newdm.md` |
| newdml | `dml.xml` | data (template) | `newdml -~ <dir>` |
| newdml | `sns2dmrl.xsl`, `sort.xsl` | XSLT | `tools/newdml.md` |
| newimf | `icnmetadata.xml` | data (template) | `newimf -~ <dir>` |
| newpm | `pm.xml` | data (template) | `newpm -~ <dir>` |
| newsmc | `scormcontentpackage.xml` | data (template) | `newsmc -~ <dir>` |
| newupf | `update.xml` | data (template) | `newupf -~ <dir>` |
| newupf | `to41.xsl`, `to42.xsl`, `to50.xsl`, `to6.xsl` | XSLT | `tools/newupf.md` |
| ref | `ref.xsl` | XSLT | `tools/ref.md` |
| ref | `elems/{csn,dmc,dml,epr,icn,pmc,smc}.txt` — for each reference kind, the list of element contexts in whose text references may be recognised (XPath union fragments) | data | `tools/ref.md` |
| repcheck | `cirrefs.xsl`, `cirrefsall.xsl`, `stats.xsl` | XSLT | `tools/repcheck.md` |
| uom | `uom.xml` (built-in `.uom`), `uomdisplay.xml` (built-in `.uomdisplay`) | data | `uom -,` / `uom -.` |
| uom | `presets/SI.xml`, `presets/US.xml`, `presets/imperial.xml` | data | `tools/uom.md` |
| defaults | built-in `.defaults` (held in the tool itself, not as a resource file) | data | `s1kd-oracle defaults` run with no arguments in a directory without `.defaults` (see `tools/defaults.md`) |

The upstream C tree under `reference/` also has these files; the clean room does not see
it. Anything listed "data" that has no dump option is described structurally in its tool
spec.

---

## 6. Resource resolvers

The contract is in the MIT interfaces assembly (visible to the clean room):
`S1kdTools.IResourceResolver` with `Stream? Open(string name)` and a default-implemented
`string? LocalPath(string name) => null`. Core supplies implementations and an XSLT
resolver over them.

### 6.1 `ResourceResolvers` (static class)

```
public static IResourceResolver None { get; }
public static IResourceResolver Directory(IEnumerable<string> directories, IEnumerable<string>? extensions = null)
public static IResourceResolver Directory(params string[] directories)
public static IResourceResolver Embedded(string prefix = "")
public static IResourceResolver Compose(params IResourceResolver?[] resolvers)
public static IResourceResolver FromDelegate(Func<string, Stream?> open)
```

(There is no `InMemory` factory in the original; an in-memory set is built with
`FromDelegate`.)

- **`None`** — a singleton; `Open` and `LocalPath` always return null.
- **`Directory(directories, extensions)`** — files in one or more directories, searched in
  the given order.
  - Construction: null `directories` throws `ArgumentNullException`; null/blank entries are
    dropped; the rest are made absolute against the current directory *at construction*.
    `extensions` (e.g. `[".png", ".jpg"]`) defaults to none.
  - `LocalPath(name)`: null for a null/blank `name`. Only the **leaf** of `name` is used
    (everything up to the last `/` or `\` is discarded), so a name cannot escape its
    directory (`../../etc/passwd` looks for `passwd`); a name whose leaf is empty
    (`dir/`) gives null. For each directory in order: if `<dir>/<leaf>` exists as a file,
    return it; else for each extension in order try `<dir>/<leaf><EXT upper-cased>`, then
    `<dir>/<leaf><ext lower-cased>`, returning the first that exists. Then the next
    directory. Null if nothing matched. So an ICN referenced as
    `ICN-AE100-A-…-001-01` is found as `ICN-…-001-01.PNG` or `.png`, and an extension
    earlier in the list beats a later one *within* a directory, while an earlier directory
    beats a later one overall.
  - `Open(name)`: opens `LocalPath(name)` for reading, or null.
  - The `params string[]` overload is the same with no extensions.
- **`Embedded(prefix)`** — the library's own resources (§5): `Open(name)` opens
  `<prefix>/<name>` (trailing `/` on prefix trimmed; empty prefix → `name`), null if absent.
  `LocalPath` is always null.
- **`Compose(r1, r2, …)`** — null entries are skipped. `Open(name)`: the first resolver whose
  `Open` returns non-null wins. `LocalPath(name)`: for each resolver in order — if it
  returns a path, return it; otherwise, if it *has* the name (its `Open` returns a stream,
  which is disposed immediately), return **null** and stop, so a later resolver's path to a
  *different* file is never returned. Null if none has it.
- **`FromDelegate(open)`** — `Open` calls the delegate; `LocalPath` null. Null delegate →
  `ArgumentNullException`.

### 6.2 `ResourceXmlResolver` (sealed class : `System.Xml.XmlResolver`)

```
public ResourceXmlResolver(IResourceResolver resources, bool allowFileSystem = true)
public const string OpaqueBaseUri = "s1kd-resource:///";
public override Uri ResolveUri(Uri? baseUri, string? relativeUri)
public override object GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn)
```

For `xsl:import`, `xsl:include` and `document()` hrefs of stylesheets loaded through an
`IResourceResolver`.

- `ResolveUri`: `new Uri(baseUri ?? new Uri(OpaqueBaseUri), relativeUri ?? "")`. A stylesheet
  that has no address of its own is given a base URI of `OpaqueBaseUri` + the
  URI-escaped name, so its relative hrefs resolve to `s1kd-resource:///<href>`.
- `GetEntity`: null URI → `ArgumentNullException`. Take the **leaf** of the URI's local
  path; if `resources.Open(leaf)` returns a stream, return it. Otherwise, if
  `allowFileSystem` and the URI is a `file:` URI of an existing file, open that file.
  Otherwise throw `FileNotFoundException` with message
  `'<leaf>' was not found by the resource resolver.` (and `FileName = leaf`).
- Consequence: the resolver is consulted **before** the file beside the stylesheet; a
  stylesheet loaded from a stream can only reach what the resolver has.

---

## 7. `Icn` (static class) — ICN entity and notation declarations

Used by `addicn` (and anything that needs to declare an ICN as an unparsed entity).
`XmlDocument` cannot add ENTITY/NOTATION declarations through its DOM, so the internal DTD
subset is parsed from and rebuilt as text.

```
public sealed record NotationDecl(string Name, string? PublicId, string? SystemId);
public sealed record EntityDecl(string Name, string SystemId, string? Notation);
public sealed class DtdDecls {
    public List<NotationDecl> Notations { get; }
    public List<EntityDecl> Entities { get; }
    public string Preamble { get; set; }
    public bool HasNotation(string name);
}
public static void   AddNotation(XmlDocument doc, string? name, string? pubId, string? sysId)
public static void   AddIcn(XmlDocument doc, string path, bool fullpath)
public static string SerializeWithDtd(XmlDocument doc)
public static string BaseName(string path)
public static DtdDecls ParseInternalSubset(XmlDocument doc, out string dtdName)
public static void   ApplyInternalSubset(XmlDocument doc, string dtdName, DtdDecls decls)
```

### 7.1 Parsing and rebuilding the subset

- `ParseInternalSubset`: `dtdName` = the existing DOCTYPE name, else the root element's
  name, else `doc`. The subset text is scanned for `<!` … `>` declarations (the first `>`
  ends a declaration — quoted `>` is not special). A declaration whose body starts with
  `NOTATION` is parsed as `NOTATION name SYSTEM "s"` or `NOTATION name PUBLIC "p" ["s"]`
  (a bare `NOTATION name` gives both ids null). A declaration starting with `ENTITY` is
  parsed only when it is `ENTITY name SYSTEM "s" [NDATA notation]` (general, external);
  parameter entities (`ENTITY % …`), internal entities (`ENTITY name "value"`) and PUBLIC
  entities are not parsed. **Everything not parsed** — other declarations, comments,
  whitespace — is kept verbatim, in order, as the `Preamble`. Quotes may be `"` or `'`.
- `ApplyInternalSubset`: rebuilds the subset as
  - `\n`;
  - the preamble with leading/trailing newlines trimmed, then `\n` (omitted if the preamble
    is only whitespace);
  - each notation: `<!NOTATION name PUBLIC "p" "s">` / `<!NOTATION name PUBLIC "p">` /
    `<!NOTATION name SYSTEM "s">`, each followed by `\n` (a notation with null public id is
    always written `SYSTEM "<sysId or empty>"`);
  - each entity: `<!ENTITY name SYSTEM "s" NDATA n>` (or without ` NDATA n`), each + `\n`.
  It then replaces the DOCTYPE (keeping its public/system ids) or, if the document had none,
  inserts `<!DOCTYPE dtdName [...]>` before the root element. Consequence: parsed
  declarations move after all preamble content (an internal entity declared after a
  notation ends up before it).

### 7.2 `AddNotation` and `AddIcn`

- `AddNotation(doc, name, pubId, sysId)`: null `name` → no-op. If a notation of that name
  already exists, nothing changes (first declaration wins). Else append it and rebuild.
- `AddIcn(doc, path, fullpath)`: let *base* = `BaseName(path)`. Split *base* at its **first**
  `.`: *ident* = before it; *notation* = everything after it (`ICN-X-001-01.tar.gz` →
  notation `tar.gz`), or null if there is no dot or nothing follows it.
  If *notation* is non-null and not yet declared, add `<!NOTATION notation SYSTEM "notation">`.
  **Replace** any existing entity named *ident* (remove, then append at the end) with
  `<!ENTITY ident SYSTEM "<path if fullpath else base>" NDATA notation>` (no NDATA part if
  *notation* is null). Rebuild.
- `BaseName(path)`: POSIX basename on `/` only: trailing `/` removed; empty → returned as is;
  all-slashes → `/`; else the part after the last `/`. Backslashes are not separators.

### 7.3 `SerializeWithDtd`

Needed because a DOCTYPE created after load does not round-trip through the writer.
- If the document has no DOCTYPE: exactly `XmlUtils.ToXmlString(doc)`.
- Otherwise, a string made of:
  1. `<?xml version="V" encoding="E"?>\n` — V from the source declaration (default `1.0`),
     E from the source declaration **as written** (e.g. `UTF-8`), default `utf-8`;
     `standalone` is dropped;
  2. `<!DOCTYPE name` + (` PUBLIC "p" "s"` if a public id; else ` SYSTEM "s"` if a system id)
     + (` [` + subset + `]` if the subset is non-empty) + `>\n` — note the **space before `[`**
     here, unlike the general serialiser;
  3. the root element's outer XML (the .NET `OuterXml`: same escaping and `<a />` form as the
     general serialiser, attributes on one line).
  Comments, PIs and whitespace outside the root element are **dropped**, and there is no
  trailing newline.

  **Bug (reproduce or fix deliberately):** the declared encoding is echoed from the source
  while the caller writes the string as UTF-8. A source declaring `encoding="ISO-8859-1"`
  comes out declaring `ISO-8859-1` but encoded in UTF-8 (observe with
  `s1kd-oracle addicn -s <latin-1 file> ICN-X-001-01.PNG`). Note also that a source DOCTYPE
  with no subset (`<!DOCTYPE dmodule>`) gains one (`[\n<!NOTATION …>\n…]`).

---

## 8. EXSLT shim (`S1kdTools.Xslt`)

`XslCompiledTransform` (XSLT 1.0) lacks most EXSLT; the original provides extension
objects for five namespaces. **No tool or editor code path in the original uses this shim**
(the tools that upstream used EXSLT for reimplement those steps in the DOM); it exists as
library API and is covered only by its own tests. The clean room need not provide it unless
it wants it; if it does, here is the observable behaviour.

```
public static class Exslt {
  public const string StringsNamespace = "http://exslt.org/strings";
  public const string MathNamespace    = "http://exslt.org/math";
  public const string DatesNamespace   = "http://exslt.org/dates-and-times";
  public const string SetsNamespace    = "http://exslt.org/sets";
  public const string CommonNamespace  = "http://exslt.org/common";
  public static XsltArgumentList CreateArgumentList();
  public static void Register(XsltArgumentList args);
  public static XslCompiledTransform Load(Stream stylesheet);
  public static XslCompiledTransform Load(XmlReader stylesheet);
  public static XmlDocument Transform(XslCompiledTransform xslt, IXPathNavigable input,
                                      params (string name, object value)[] params_);
}
```

- `Register` adds one extension object per namespace; `CreateArgumentList` = new list +
  `Register`. Null list → `ArgumentNullException`.
- `Load(Stream)`: reads the stylesheet ignoring any DTD, with no resolver; `Load(XmlReader)`
  compiles with **document() disabled, script enabled**, and no stylesheet resolver (so
  `xsl:import`/`xsl:include` cannot be resolved).
- `Transform`: runs with all modules registered plus each `(name, value)` as a parameter in
  the null namespace; output is parsed back (DTD ignored, whitespace preserved) into a new
  `XmlDocument`. The output must be a well-formed document (one root).

Functions (bound by exact local name; hyphenated EXSLT names are not available — notably
`date:date-time` is exposed as `date:datetime`; `exsl:node-set` and `exsl:object-type` are
the engine's native ones):

| function | behaviour |
|---|---|
| `str:replace(s, search, repl)` | every ordinal occurrence of `search` replaced; empty `search` → `s` unchanged. (Strings only, not EXSLT's node-set form.) |
| `str:split(s [, sep=" "])` | node-set of `<token>` elements; empty `s` → empty set; empty `sep` → one token per character; otherwise split on the literal separator **keeping empty pieces** (`str:split('a||b','|')` → `a`, ``, `b`). |
| `str:tokenize(s [, delims=" \t\n\r"])` | `<token>`s split on any delimiter character, empty tokens dropped (`'one, two,,three'` with `' ,'` → `one two three`); empty `delims` → one per character. |
| `str:padding(n [, pad=" "])` | `pad` repeated and truncated to `n` characters (n truncated toward zero); n ≤ 0 → empty; empty pad → spaces. |
| `str:concat(nodes)` | concatenation of the nodes' string values. |
| `str:align(s, padding [, "left"\|"right"\|"center"])` | result width = length of `padding`; if `s` is at least that long, `s` truncated to it; left: `s` + rest of padding after `len(s)`; right: first `width-len(s)` chars of padding + `s`; center: floor half of the slack before, the rest after (taken from the corresponding positions of padding). Unknown alignment = left. |
| `math:max(nodes)`, `math:min(nodes)` | numeric max/min of the nodes' values; NaN if the set is empty or any value is not a number. |
| `math:abs`, `math:sqrt`, `math:power(b, e)` | as in .NET `Math`. |
| `math:constant(name, precision)` | `PI E SQRT2 SQRT1_2 LN2 LN10 LOG2E LOG10E` rounded to `precision` decimals (clamped 0–15, half away from zero); unknown name → NaN. |
| `date:datetime()` | now, `yyyy-MM-ddTHH:mm:sszzz` (local offset, e.g. `+01:00`). |
| `date:date([dt])`, `date:time([dt])` | `yyyy-MM-dd` / `HH:mm:ss` of `dt` (or now). |
| `date:year/month/day([dt])`, `date:hour/minute/second(dt)` | the component as a number. |
| (date argument parsing) | invariant-culture date parsing, local time assumed; an empty or **unparseable** argument silently means "now" (EXSLT would return NaN/empty). |
| `set:distinct(nodes)` | first occurrence of each distinct string value, in order. |
| `set:difference(a, b)` | the members of `a` whose string value is not the string value of any member of `b`. |
| `set:intersection(a, b)` | the members of `a` whose string value occurs in `b`. |
| `exsl:nodeSet(x)`, `exsl:objectType(x)` | identifier-friendly aliases (native `node-set`/`object-type` preferred). `objectType` returns `node-set`, `boolean`, `number`, `string` or `RTF`. |

**Deviation:** the `set:` functions compare by *string value*, not node identity, and return
**new `<token>` elements carrying those strings**, not the original nodes — so
`set:distinct(//para)/@id` yields nothing. `str:split`/`str:tokenize` return `<token>`
elements as EXSLT specifies.

---

## 9. Known deviations from upstream (summary)

| area | original .NET behaviour | upstream |
|---|---|---|
| libxml2 parse options | always: no external DTD, no network, no XInclude, entities kept as references | configurable per run |
| `IsInRange` with several `~` | split at the first `~` | `strtok` (second field only) |
| `IsInSet` empty members | kept | skipped |
| `StrMatch` pattern longer than value | false unless excess is `?` | similar, via terminator compare |
| `XPathOf` text positions | count only true Text siblings | libxml2 counts its text nodes |
| Line numbers | reconstructed by scanning the source | libxml2 native |
| EXSLT | shim, unused, string-copy set functions | libxslt native |

---

## 10. Test scenarios

1. `IsDataModule`: `DMC-EX-A-00-00-00-00A-040A-D_001-00_EN-CA.XML` true; same with `.xml`
   true; `PMC-…XML` false; `DMC-EX.txt` false; `dmc-x.XML` false.
2. `IsPublicationModule("PMC-EX-12345-00001-00_001-00_EN-CA.XML")` true, DM name false.
3. `IsIcn("ICN-EX-A-000000-A-00001-A-001-01.PNG")` true; `IsIcn("SMC-EX-A-00.XML")` false;
   `IsScormContentPackage("SME-X.XML")` true; `IsDataUpdateFile("UPE-X.xml")` true.
4. `IsInRange`: (`5`,`1~10`) T; (`30`,`20~100`) T; (`100`,`20~100`) T; (`101`,`20~100`) F;
   (`b`,`a~c`) T; (`d`,`a~c`) F; (`7`,`7`) T; (`8`,`7`) F.
5. `IsInSet`: (`2`,`1|2|3`) T; (`5`,`1|2|3`) F; (`25`,`1|20~30|99`) T; (`50`,`1|20~30|99`) F.
6. `StrMatch`: (`DMC-`,`DMC-EX-A.XML`) T; (`DM?-`,…) T; (`PMC-`,…) F; (`dmc-`,`DMC-X`) T.
7. `ExtractLatestObjects` over sorted
   `[DMC-A_001-00_EN.XML, DMC-A_002-00_EN.XML, DMC-B_001-00_EN.XML]` →
   `[DMC-A_002-00_EN.XML, DMC-B_001-00_EN.XML]`; `RemoveLatestObjects` on the same →
   `[DMC-A_001-00_EN.XML]`.
8. `IsOfficialIssue`: `DMC-X_001-00_EN-CA.XML` true, `DMC-X_001-01_EN-CA.XML` false,
   `DMC-X.XML` true.
9. `FindConfig(".defaults")` from `a/b/c` with the file in `a` → true, absolute path of
   `a/.defaults`; with none anywhere → false and `path == ".defaults"`.
10. `XPathOf` on the third `para` of the second `levelledPara` →
    `/dmodule[1]/content[1]/description[1]/levelledPara[2]/para[3]`; on the `infoCode`
    attribute of `dmCode` → `…/dmCode[1]/@infoCode`; evaluating each path with
    `SelectSingleNode` returns the original node. On an element `x:foo` →
    `…/x:foo[1]`. On a text node preceded by a whitespace node and a comment inside the same
    parent → `text()[1]` even though XPath would call it `text()[2]`.
11. `RemoveDeleteElements` on `<a><b change="delete"/><c changeType="delete"><d/></c><e change="add"/></a>` → `<a><e change="add"/></a>` (whitespace nodes between them kept).
12. `LineInfo.Build` for the source (lines numbered from 1)
    `<a>` / `<b x="1"` / ` y=">"` / `/>` / `</a>` (five lines): `LineOf(b)` = **4** (the `>`
    inside the quoted value on line 3 does not end the tag; `/>` on line 4 does);
    `LineOf(a)` = 1; an element created after loading → 0.
13. `ResourceResolvers.Directory([dir], [".png"])`: file `dir/ICN-1.PNG`; `Open("ICN-1")`
    opens it; `LocalPath("../../ICN-1")` is still `dir/ICN-1.PNG`; `Open("../secret")` null.
14. `Compose(r1, r2)` where only r2 has `x` → r2's stream; where r1 has `x` only as bytes
    (`FromDelegate`) and r2 has a file `x` → `LocalPath("x")` is null and `Open` gives r1's.
15. A stylesheet read from a stream with base `OpaqueBaseUri + name` whose `xsl:import href="common.xsl"`
    is satisfied by a resolver that has `common.xsl`; when it does not, compilation fails with
    `'common.xsl' was not found by the resource resolver.`
16. `Icn.AddIcn(doc, "graphics/ICN-X-001-01.PNG", false)` on a document without DOCTYPE, root
    `dmodule` → `SerializeWithDtd` gives
    `<?xml version="1.0" encoding="utf-8"?>\n<!DOCTYPE dmodule [\n<!NOTATION PNG SYSTEM "PNG">\n<!ENTITY ICN-X-001-01 SYSTEM "ICN-X-001-01.PNG" NDATA PNG>\n]>\n<dmodule>…</dmodule>`
    (declaration line depends on the source's; see §7.3). With `fullpath` true the system id is
    `graphics/ICN-X-001-01.PNG`. Adding the same ICN twice leaves one entity and one notation.
17. EXSLT: `str:replace('a-b-c','-','/')` → `a/b/c`; `count(str:split('a|b|c','|'))` → 3;
    `str:tokenize('one, two,,three',' ,')` → one/two/three; `concat('[',str:padding(4,'*'),']')`
    → `[****]`; `math:max` of 3,17,9 → 17; `math:min` → 3; `set:distinct` of a,b,a,c,b → a,b,c;
    `set:difference` of (x,y,z),(y) → x,z; `count(exsl:node-set($frag)/a)` → 2;
    `date:year('2017-08-16')` → 2017; a parameter passed to `Transform` is visible as `$sep`.
