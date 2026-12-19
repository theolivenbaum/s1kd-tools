# s1kd-fmgen

## 1. Purpose

Generates the content of front-matter data modules (title page, table of contents,
list of effective data modules, highlights, lists of abbreviations / terms / symbols
/ specifications, list of illustrations, list of tables) from a publication module —
normally a PM **flattened** with `s1kd-flatten`, so that the referenced data modules
are inlined. The generated `content` either replaces the `content` of front-matter
DMs given on the command line, or is printed on its own.

Version: `s1kd-fmgen (s1kd-tools) 4.0.0`. Message prefix `s1kd-fmgen: `.

## 2. Synopsis and options

```
s1kd fmgen [-D <TYPE>] [-F <FMTYPES>] [-I <date>] [-P <PM>] [-p <name>=<val> ...] [-t <TYPE>] [-x <XSL>] [-,flqvh?] [<DM>...]
```

Exact help: `specs/examples/fmgen/01-help/expected.stdout`:

```
Usage: s1kd-fmgen [-D <TYPE>] [-F <FMTYPES>] [-I <date>] [-P <PM>] [-p <name>=<val> ...] [-t <TYPE>] [-x <XSL>] [-,flqvh?] [<DM>...]

Options:
  -,, --dump-fmtypes-xml      Dump the built-in .fmtypes file in XML format.
  -., --dump-fmtypes          Dump the built-in .fmtypes file in simple text format.
  -D, --dump-xsl <TYPE>       Dump the built-in XSLT for a type of front matter.
  -F, --fmtypes <FMTYPES>     Specify .fmtypes file.
  -f, --overwrite             Overwrite input data modules.
  -h, -?, --help              Show usage message.
  -I, --date <date>           Set the issue date of the generated front matter.
  -l, --list                  Treat input as list of data modules.
  -P, --pm <PM>               Generate front matter from the specified PM.
  -p, --param <name>=<value>  Pass parameters to the XSLT used to generate the front matter.
  -q, --quiet                 Quiet mode.
  -t, --type <TYPE>           Generate the specified type of front matter.
  -v, --verbose               Verbose output.
  -x, --xsl <XSL>             Override built-in or user-configured XSLT.
  --version                   Show version information.
  <DM>                        Generate front matter content based on the specified data modules.
```

Parsing: whole-argument matching (no bundling, no `--x=y`), left to right. `-h`,
`--version`, `-,`, `-.`, `-D` act immediately when reached. A value option without a
value: `s1kd-fmgen: ERROR: <opt> requires an argument`, exit **2**. Unknown option:
`s1kd-fmgen: ERROR: Unknown option: <arg>`, exit **2** (both suppressed by an earlier
`-q`). Verbosity: quiet < normal (default) < verbose < debug; `-q`/`-v` move one step,
clamped.

| option | effect |
|---|---|
| `-,` | print the built-in `.fmtypes` in XML form (serialised, `\n`), exit 0 |
| `-.` | print the built-in `.fmtypes` in text form, exit 0 |
| `-D TYPE` | print the built-in stylesheet for TYPE (**off limits to the clean room**); unknown type → `s1kd-fmgen: ERROR: Unknown front matter type: TYPE`, exit 3 |
| `-F file` | `.fmtypes` to use (first `-F` wins) |
| `-f` | overwrite each DM instead of printing it |
| `-I date` | set the issue date of each updated DM (§4.4) |
| `-l` | DM arguments (or stdin) are lists |
| `-P pm` | the (flattened) PM; default stdin |
| `-p n=v` | stylesheet parameter (string); `n` without `=` → empty value; the **first** `-p` for a name wins; `type` is always overridden (§4.2) |
| `-t TYPE` | force the front-matter type (otherwise from `.fmtypes` per DM) |
| `-x xsl` | use this stylesheet (or XProc pipeline) for every generation |

## 3. Inputs

* The PM is read first (`-P` or stdin). Unreadable/not XML:
  `s1kd-fmgen: ERROR: Error reading PM <path>` (`-` for stdin), exit **7**.
* DMs: positional arguments, processed in order; with `-l` each is a list file
  (stdin when there are no arguments): each line is cut at its first TAB/CR/LF;
  empty results are skipped. An unreadable list:
  `s1kd-fmgen: ERROR: Could not read list: <file>` (normal verbosity), skipped (exit
  status unaffected). A DM that cannot be read or parsed is **silently skipped**.
* `.fmtypes`: the `-F` file; else the first file named `.fmtypes` found from the
  current directory upwards to the root (`Csdb.FindConfig`, `specs/core/foundation.md` §3.6); else the built-in one. Format (§7.1) is
  detected by trying to parse it as XML; if that fails it is read as text.
* With no DM arguments: if `-t` is given, the generated content is printed to stdout;
  else if `-l`, the list is read from stdin; else
  `s1kd-fmgen: ERROR: No FM type specified.`, exit **2**.

## 4. Behaviour

### 4.1 Per DM

1. Read the DM (skip silently on error).
2. Type: `-t` if given (stylesheet = none, *ignore deleted* = the type default).
   Otherwise take the DM's first `infoCode` attribute value (issue 3.0: `incode`
   element) and first `infoCodeVariant` (`incodev`), concatenate them, and find the
   first `fm` entry of the `.fmtypes` (document order) whose `infoCode` is a
   non-empty **prefix** of that string (so `00A` matches `00AA`, and `0` matches
   everything starting with 0). Its `type`, `xsl` (if non-empty) and `ignoreDel`
   (`yes` → true, any other value → false; absent → type default) apply. No entry:
   with debug verbosity
   `s1kd-fmgen: INFO: Skipping <dm> as no FM type is associated with info code: <code><variant>`,
   and the DM is skipped. An empty type → skipped silently.
3. Verbose: `s1kd-fmgen: INFO: Generating FM content for <dm> (<TYPE>)...`
4. Generate (§4.2). On failure:
   `s1kd-fmgen: ERROR: Failed to update <dm>: Transformation using <xsl> failed.`
   (`<xsl>` = the `-x` path, else the `.fmtypes` xsl path, else empty), and the tool
   **stops** with the generation's exit code (3, 5 or 6).
5. For type `TITLE`, merge authored title-page elements (§4.3).
6. Merge: let R be the root element of the generated document (none →
   `s1kd-fmgen: ERROR: Failed to update <dm>: no front matter contents generated.`,
   exit 4). The first element in the DM with the same qualified name as R (normally
   `content`) is replaced by R (no white space added). None →
   `s1kd-fmgen: ERROR: Failed to update <dm>: no <NAME> element to merge on.`, exit
   **4** (stop).
7. `-I` (§4.4); bad date → `s1kd-fmgen: ERROR: Bad date: <date>`, exit **1** (stop).
8. Output: with `-f` the DM file is rewritten; else the whole DM is printed
   (serialised, followed by `\n`).

### 4.2 Generation

* Source: if *ignore deleted* is true, a copy of the PM from which (a) every
  `dmodule` whose `identAndStatusSection/dmStatus/@issueType` is `deleted` (or issue
  3.0 `status/issno/@isstype` = `deleted`) is removed, and (b) every element with
  `changeType="delete"` or `change="delete"` is removed; otherwise the PM as read.
  Type defaults: *ignore deleted* is true for `LOA`, `LOASD`, `LOEDM`, `LOI`, `LOS`,
  `LOT`, `LOTBL`, `TOC`, `TITLE`; false for `HIGH` and any other type.
* Parameters: every `-p` (first per name) plus `type` = the front-matter type
  (overrides a user `-p type=…`). All are strings.
* Stylesheet: `-x` file, else the `.fmtypes` `xsl`, else the built-in for the type
  (§7.2); none → `s1kd-fmgen: ERROR: Unknown front matter type: <TYPE>`, exit **3**.
  A stylesheet file that does not exist → `s1kd-fmgen: ERROR: Failed to parse
  stylesheet <path>`, exit **5**. A file that is not XML or does not compile, or a
  transformation error → exit **6** (no message of its own; in the per-DM case the
  "Failed to update" message follows).
* A stylesheet file whose root is an XProc `p:pipeline`
  (`http://www.w3.org/ns/xproc`) with `p:xslt` children is run as a pipeline: the
  document flows through each `p:xslt` step in order. A step's stylesheet is its
  `p:input[@port='stylesheet']`'s first child: `p:document href` (relative to the
  pipeline file; empty → the pipeline itself) or the first element inside
  `p:inline`; neither → the step passes the document through unchanged. Each step
  gets the base parameters plus its own `p:with-param name select` (a parameter
  already set by `-p`/`type` is **not** overridden); `select` is evaluated as an
  XPath expression with no context (string, number or boolean results; anything else
  or an error → the literal select text). Parameters do not carry over between steps.
* The transform is XSLT 1.0 on the source document; the result is parsed as a new
  document.

### 4.3 Title page merge (TITLE)

After generation, in the generated `frontMatterTitlePage` (if any), copies of
elements taken from the **DM being updated** (first occurrence anywhere in it) are
inserted:

| DM element | inserted |
|---|---|
| `productIntroName` | before `pmTitle` |
| `externalPubCode` | after `issueDate` |
| `productAndModel` | after the last of `issueDate`, `externalPubCode` |
| `productIllustration` | after the last of `security`, `derivativeClassification`, `dataRestrictions` |
| `enterpriseSpec` | after the last of those three and `productIllustration` |
| `enterpriseLogo` | after the last of those and `enterpriseSpec` |
| `barCode` | after the last of `responsiblePartnerCompany`, `publisherLogo` |
| `frontMatterInfo` | after the last of `responsiblePartnerCompany`, `publisherLogo`, `barCode` |

(each step uses the result of the previous ones; an absent source or anchor → skip).
So authored, non-generated title-page parts survive regeneration (example 16).

### 4.4 Issue date (`-I`)

Applied to the first `issueDate` (3.0 `issdate`) of the DM (none → nothing):
`pm` (any case) → the PM's first `issueDate`/`issdate` year/month/day (none →
nothing); `-` → today (local, `YYYY`, `MM`, `DD`); otherwise the value split at `-`
must give exactly three non-empty parts, used **as typed** (`2030-1-2` →
`month="1" day="2"`); else bad date (exit 1).

## 5. Outputs

Stdout: updated DMs, or (no DMs, `-t`) the generated document; each serialised with
the shared serialiser (`<?xml version="1.0" encoding="utf-8"?>`, empty elements
`<x />`) followed by `\n`. Generated content has no indentation; copied subtrees keep
their white space. With `-f` files are rewritten (no extra newline).

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | success | |
| 1 | bad date | `-I` value invalid |
| 2 | no type | no `-t` and no DMs/list; bad/unknown option; missing value |
| 3 | bad type | unknown front-matter type (`-t`, `.fmtypes`, `-D`) |
| 4 | merge | nothing generated / no element to merge on |
| 5 | bad stylesheet | stylesheet file not found |
| 6 | generate error | stylesheet unparsable / uncompilable / failed |
| 7 | bad PM | PM unreadable |

Processing stops at the first DM that fails.

## 7. Built-in data and stylesheets

### 7.1 `.fmtypes`

Text form (`-.`, byte-exact in `specs/examples/fmgen/03-dump-fmtypes/expected.stdout`):
one entry per line, `INFOCODE<TAB>TYPE`. Built-in entries: `001 TITLE`, `005 LOA`,
`006 LOT`, `007 LOS`, `009 TOC`, `00A LOI`, `00S LOEDM`, `00U HIGH`, `00V LOASD`,
`00Z LOTBL`. When reading a text `.fmtypes`: lines (trailing CR/LF removed, empty
skipped) are split on white space into at most 3 fields `infoCode type [xsl]` (the
third field is the rest of the line); lines with fewer than 2 fields are ignored.

XML form (`-,`, `04-dump-fmtypes-xml`): `<fmtypes>` with
`<fm infoCode="…" type="…" [xsl="…"] [ignoreDel="yes|no"]/>` children. In either
form a relative `xsl` is resolved against the directory of the `.fmtypes` file
(absolute path in messages).

### 7.2 Built-in generation stylesheets

All operate on the (possibly delete-filtered) PM. Notation: *copy of X* = X with all
its attributes and descendants (identity copy, subject to the per-element rules
listed for that type). *ISSUE-TEXT* = the PM's `pmIdent/issueInfo/@issueNumber`,
followed by `-` and `@inWork` only if `inWork` is not `00` (e.g. `003-01`, or `003`).
*DATE-TEXT* = `year-month-day` of `pmAddressItems/issueDate` as written.
Generated elements have no white space between them.

**Copies versus new elements** (Q-402). Where a rule below says an element is a copy
of a source element, it is a true copy: it keeps the namespace declarations in scope on
the source, so on CSDBs whose objects declare namespaces on their root (`xmlns:xsi`,
`xmlns:dc`, …) those declarations reappear on the copy. Elements the rules *build* carry
none. Specifically:

* copies (attributes as the rule selects, in-scope namespaces kept): the TOC `dmRef`
  (from the PM's `dmRef`); the TOC `dmTitle` (from the data module's `dmTitle`, its
  attributes dropped); the HIGH `reasonForUpdate` (from the source RFU); the LOEDM
  `dmRef` for a reference that does not resolve;
* built: `tocEntry`, `title`, every built `dmRef`/`dmRefIdent`/`dmRefAddressItems`,
  the `frontMatter*` elements, and the `applic` of the applicability block;
* the first `applic` of the applicability block contains copies of the **element**
  children of `pmStatus/applic` only (its white-space text nodes are not copied); the
  PM's annotations are copied whole.

**Applicability block** (TOC, HIGH, LOEDM). A `referencedApplicGroup` containing
first `<applic id="G(pm)">` with copies of the children of
`pmStatus/applic`, then copies of every `content/referencedApplicGroup/applic` of the
PM with their `id` replaced by `G(that applic)`. **G(n)** is the XSLT `generate-id()`
of node n in the source document as computed by .NET's `XslCompiledTransform` over an
`XmlDocument` (values look like `ID0EA`, `ID0EBFBA`; they depend only on the node's
position in the source tree — a reimplementation running its own XSLT with
`generate-id()` on the same nodes of the same (filtered) tree under
`XslCompiledTransform` reproduces them; see examples 07–09).

**Reference applicability** (TOC, HIGH, LOEDM): for a `dmRef`/`dmodule` element E,
`applicRefId` = G(the element whose `id` equals the `applicRefId` of the
**outermost** ancestor-or-self of E that has an `applicRefId`) — the ancestor-or-self
axis is reverse, and the last position is the farthest ancestor; if E has no such
ancestor, G(the outermost `pm` ancestor — the first `pm` ancestor in document order). (If that id matches nothing, G of an empty set is
the empty string.)

**Built DM reference** (TOC, HIGH, LOEDM, LOTBL) for an inlined `dmodule` D:
`<dmRef [applicRefId]><dmRefIdent>` copies of D's `dmIdent/dmCode`, `dmIdent/issueInfo`,
`dmIdent/language` `</dmRefIdent><dmRefAddressItems>` copies of
`dmAddressItems/dmTitle` and `dmAddressItems/issueDate` `</dmRefAddressItems></dmRef>`.

#### TITLE (title page)

Output: `<content><frontMatter><frontMatterTitlePage>` then copies of, from the PM's
`identAndStatusSection` (all occurrences at any depth, in this order): `pmTitle`,
`shortPmTitle`, `pmCode`, `issueInfo`, `issueDate`, `security`,
`derivativeClassification`, `dataRestrictions`, `responsiblePartnerCompany`
`</frontMatterTitlePage></frontMatter></content>`. Then §4.3 merge when updating a DM.
Example 06/16.

#### TOC (table of contents)

`<content>` + applicability block + `<frontMatter><frontMatterTableOfContent>` with:
copy of the PM's `pmIdent/issueInfo`; copy of `pmAddressItems/issueDate`;
`<reducedPara>The listed documents are included in issue ISSUE-TEXT, dated DATE-TEXT, of this publication.</reducedPara>`;
then for the PM's `content`: `<tocList>` with each top-level `pmEntry` converted:

* `pmEntry` → `tocEntry` with the entry's attributes copied **as is** (an
  `applicRefId` keeps its original, now unmatched, value) and its children converted
  (white-space text kept);
* `pmEntryTitle` → `title` (attributes and content kept);
* `dmRef` → `dmRef` with **only** the computed `applicRefId` attribute (other
  attributes dropped) and its children converted;
* inlined `dmodule` → a built DM reference with the computed `applicRefId`;
* `dmTitle` (wherever converted) → `dmTitle` containing the converted `techName`
  and then the `infoName` if present or an empty `<infoName/>` otherwise
  (`infoNameVariant` dropped; the dmTitle's attributes and white space dropped);
* `pmTitle` → `title`; nested `pmEntry` → `tocEntry`; everything else copied.

Note an inlined sub-`pm` inside an entry would be converted by the top-level rule
(producing a nested `content`); not normally exercised.

#### HIGH (highlights)

Not delete-filtered by default. `<content>` + applicability block +
`<frontMatter><frontMatterList frontMatterType="fm03">`: copies of issueInfo and
issueDate; `<reducedPara>The listed changes are introduced in issue ISSUE-TEXT, dated DATE-TEXT, of this publication.</reducedPara>`;
`<frontMatterSubList>` containing:

1. for each `pmStatus/reasonForUpdate` of the PM whose `updateHighlight` equals 1
   (numerically): `<frontMatterPmEntry [issueType]>` (the PM's
   `pmStatus/@issueType`), then `<pmRef applicRefId="G(pm)"><pmRefIdent>` copies of
   `pmIdent/pmCode`, `issueInfo`, `language` `</pmRefIdent><pmRefAddressItems>` copies
   of `pmAddressItems/pmTitle`, `issueDate` `</pmRefAddressItems></pmRef>`, then
   `<reasonForUpdate [updateReasonType]>` containing copies of the RFU's **child
   elements** only (its text children, `id` and `updateHighlight` are dropped);
2. then for every inlined `dmodule` that is a child of a `pmEntry` anywhere in the
   document (document order), for each `reasonForUpdate` anywhere inside it with
   `updateHighlight` = 1: `<frontMatterDmEntry [issueType]>` (the DM's
   `dmStatus/@issueType`) + a built DM reference (with the DM's applicability; the
   `dmTitle` is copied unchanged here, white space and `infoNameVariant` included)
   + the RFU rendered as in 1. `dmRef`s that were not inlined produce nothing.

Example 08 shows a deleted DM listed (no delete filtering) and the RFU text node
"Plain text" dropped.

#### LOEDM (list of effective data modules)

`<content>` + applicability block + `<frontMatter><frontMatterList frontMatterType="fm02">`:
copies of issueInfo and issueDate;
`<reducedPara>The listed documents are included in issue ISSUE-TEXT, dated DATE-TEXT, of this publication.</reducedPara>`,
`<reducedPara>C = Changed data module</reducedPara>`,
`<reducedPara>N = New data module</reducedPara>`, then
`<frontMatterSubList>` with, for every `dmRef` or inlined `dmodule` that is a child
of a `pmEntry` anywhere in the document, in document order, a `frontMatterDmEntry`:

* inlined `dmodule`: `<frontMatterDmEntry [issueType]>` + built DM reference (dmTitle
  copied unchanged);
* unresolved `dmRef`: `<frontMatterDmEntry>` (no issueType) + `dmRef` with only the
  computed `applicRefId` and its children copied (here `dmTitle` is copied unchanged).

#### LOA, LOT, LOS, LOASD (lists of abbreviations / terms / symbols / specifications)

Selection of `acronym` elements anywhere in the document:

| type | acronyms considered | unique by (first occurrence wins) |
|---|---|---|
| LOA | no `acronymType`, or `acronymType="at01"` | string value of `acronymDefinition` |
| LOT | `acronymType="at02"` | string value of `acronymTerm` |
| LOS | `acronymType="at03"` | string value of `acronymTerm` |
| LOASD | `acronymType="at04"` | string value of `acronymTerm` |

Output: `<content><description><para>` then, if any were selected,
`<definitionList>` with one
`<definitionListItem><listItemTerm>TERM</listItemTerm><listItemDefinition><para>DEF</para></listItemDefinition></definitionListItem>`
per acronym, sorted by the string value of `acronymTerm` (XSLT 1.0 `xsl:sort`, text,
ascending, as implemented by .NET `XslCompiledTransform` — observed order puts
upper-case before lower-case: `BCD`, `ECU`, `abc`), TERM/DEF being the string values
(markup flattened); otherwise the text `None`; then `</para></description></content>`.
With LOA two acronyms with the same definition but different terms keep only the
first (example 10: `ECU2` dropped). Delete filtering removes acronyms inside
`changeType="delete"` elements and deleted DMs.

#### LOI (list of illustrations)

Unique `graphic` elements whose parent is a `figure`, by `infoEntityIdent` (first
occurrence wins), in document order. Output:
`<content><description><table pgwide="1"><tgroup cols="2"><colspec colname="c1"/><colspec colname="c2"/><thead><row><entry><para>ICN</para></entry><entry><para>Title</para></entry></row></thead><tbody>`
then per graphic `<row><entry><para>ICN</para></entry><entry><para>TITLE</para></entry></row>`
(ICN = `infoEntityIdent`, TITLE = string value of the parent figure's `title`), or if
none `<row><entry namest="c1" nameend="c2"><para>None</para></entry></row>`; then
`</tbody></tgroup></table></description></content>`.

#### LOTBL (list of tables)

Every `table` that has a `title` child, in document order. Same table frame as LOI
but header texts `Data module` and `Title`; per table
`<row><entry><para>REF</para></entry><entry><para>TITLE</para></entry></row>` where
REF is a built DM reference **without** `applicRefId` for the nearest `dmodule`
ancestor of the table (the `dmTitle` copied unchanged; a table outside any dmodule
gives an empty `<dmRef><dmRefIdent/><dmRefAddressItems/></dmRef>`), and TITLE the
string value of the table's `title`. None → the `None` row.

## 8. Known deviations / quirks

1. The outermost (not nearest) annotated ancestor decides a reference's applicability.
2. TOC `tocEntry` keeps the original `applicRefId` (not remapped to G(…)).
3. HIGH drops text directly inside `reasonForUpdate`.
4. `generate-id()` values are .NET-specific.
5. The C fmgen's XProc support is reduced to `p:pipeline`/`p:xslt` steps.
6. A DM that cannot be read is skipped without a message.

## 9. Test scenarios

`specs/examples/fmgen/`: PM `00003` issue 003-01 (whole-PM applic "All versions",
annotation `app-A` on the second entry, an RFU with highlight 1) flattened into
`FLAT.XML` (example 05 regenerates it with flatten); DMs `040` (changed; acronyms of
all types, two figures sharing an ICN, titled and untitled tables, RFUs highlight 1
and 0, infoNameVariant), `520` (new; acronym with a duplicate definition, a deleted
para with an acronym, RFU with direct text), `720` (deleted), an unresolved `999` ref,
and one placeholder front-matter DM per built-in info code (`001` has authored
title-page parts).

| # | command | expected |
|---|---|---|
| 01–04 | help, version, `-.`, `-,` | exact |
| 05 | flatten the PM | identical to FLAT.XML |
| 06–15 | `-t TYPE` for each built-in type | generated content alone |
| 16 | TITLE into DM 001 | authored parts merged |
| 17 | auto type, `-I pm`, debug skip message | |
| 18 | `-I 2030-1-2`, bad date | |
| 19 | `-x`, `-p` first wins, `type` overridden | |
| 20 | text `.fmtypes` with xsl, prefix `0` matching 009A | |
| 21 | XML `.fmtypes` with `ignoreDel` | HIGH without deleted, LOEDM with |
| 22 | `.fmtypes` found in a parent directory | |
| 23 | XProc pipeline | |
| 24 | `-l -f -v` | |
| 25 | errors and exit codes | |
| 26 | PM on stdin | |
