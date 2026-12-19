# s1kd-neutralize — add or remove IETP-neutral metadata

Version string: `s1kd-neutralize (s1kd-tools) 1.11.0`

## 1. Purpose

`neutralize` adds "neutral" metadata to data modules and publication modules so
that a generic IETP viewer can use them: XLink attributes on linking elements
(S1000D URNs), an RDF/Dublin Core `rdf:Description` block, and optionally the
S1000D `dm:`/`pm:` namespaces on every element (`-n`). `-D` removes such metadata.

## 2. Synopsis and options

```
s1kd neutralize [-o <file>] [-Dflnqvh?] [<object>...]
```

| option | arg | effect |
|---|---|---|
| `-D`, `--delete` | | Remove neutral metadata instead of adding it. |
| `-f`, `--overwrite` | | Write results back to the input files (not stdin). |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-l`, `--list` | | Operands (or stdin) are lists of objects (see §4.4 — output quirk). |
| `-n`, `--namespace` | | Also put elements (and attributes) into the dm/pm namespaces. |
| `-o`, `--out` | `<file>` | Write to `<file>` (each object overwrites it). |
| `-q`, `--quiet` | | Quiet (sets; suppresses error messages). |
| `-v`, `--verbose` | | Verbose (sets). |
| `--version` | | Print version. |

Parsing: exact options first; an argument of 3+ characters starting with `-` (not
`--`) is tried as a cluster of the letters `D f l n q v h ?` (applied left to right;
`h`/`?` print help and exit 0 immediately). If a cluster contains another letter,
the letters before it have already taken effect (e.g. `q` in `-qx`) and the
argument is then an unknown option: stderr `s1kd-neutralize: ERROR: Unknown option:
<arg>` unless quiet at that point, exit 2. `-o` without value:
`s1kd-neutralize: ERROR: -o requires an argument` (unless quiet), exit 2. `o` cannot
appear in a cluster.

### Help, exact

```
Usage: s1kd-neutralize [-o <file>] [-Dflnqvh?] [<object>...]

Options:
  -D, --delete      Remove neutral metadata.
  -f, --overwrite   Overwrite CSDB objects automatically.
  -h, -?, --help    Show usage message.
  -l, --list        Treat input as list of CSDB objects.
  -n, --namespace   Include IETP namespaces on elements.
  -o, --out <file>  Output to <file> instead of stdout.
  -q, --quiet       Quiet mode.
  -v, --verbose     Verbose output.
  --version         Show version information.
```

## 3. Inputs

Operands are objects; none → stdin (then `-f` has no effect). Verbose (before
reading, also with `-D`): `s1kd-neutralize: INFO: Adding neutral metadata to
<path>...`. Unreadable: `s1kd-neutralize: ERROR: Could not read <path>: <.NET
message>` (e.g. `Could not find file '<absolute path>'.`), unless quiet; skipped,
exit status unaffected. Lists (`-l`): per line the text before the first
TAB/CR/LF, blank lines skipped; unopenable: `s1kd-neutralize: ERROR: Could not read
list: <path>`.

## 4. Behaviour

Neutralizing applies three transformations in order: XLink, RDF, then (with `-n`)
namespaces. `-D` applies only the delete transformation. Each is an identity copy
of the document except for the rules below. The **result of a transformation is a
new document**: the DOCTYPE and anything outside the root are dropped, and all
whitespace inside the root is kept.

### 4.1 XLink rules

For each matched element, XLink attributes (namespace
`http://www.w3.org/1999/xlink`, prefix `xlink`) are added **before** the element's
own attributes, in the order listed; the element's existing attributes (including
any existing `xlink:*`, which then win) and children are copied after.

| element | attributes added (in order) |
|---|---|
| `dmRef` | `actuate="onRequest"`, `href=` *DMURN* (+ `#<referredFragment>` if present), `show=` behavior mapping (default `replace`), `title=` *DMTITLE* of `dmRefAddressItems/dmTitle` (only if present), `type="simple"` |
| `refdm` (3.0) | `actuate="onRequest"`, `href=` `DME-`/`DMC-` + (if `dmcextension`: its text content concatenated, e.g. `PC`, + `-`) + *AVEE* — **no `URN:S1000D:` prefix** — , `show="replace"`, `title=` of `dmtitle` (techname[ - infoname]) if present, `type="simple"` |
| `pmRef` | `actuate`, `href=` *PMURN*, `show` (behavior mapping / `replace`), `title=` text of `pmRefAddressItems/pmTitle` if present, `type` |
| `refpm` (3.0) | `actuate`, `href="URN:S1000D:PMC-"` + *PMC3*, `show="replace"`, `title=` text of `pmtitle` if present, `type` — and **nothing else: the element's own attributes and children are dropped** (§7) |
| `graphic` | `actuate="onRequest"`, `href="URN:S1000D:"` + `@infoEntityIdent` (or `@boardno`), `title=` text of the parent `figure`'s `title` (if the parent is a `figure` with a title), `type="simple"`, `show="new"` |
| `symbol` | `actuate="onLoad"`, `href="URN:S1000D:"` + ident, `type="simple"`, `show="embed"` |
| `internalRef` | `type="simple"`, `href="#"` + `@internalRefId`, `title=` `@targetTitle` if that attribute is present, else the element's text — in either case only if the chosen value is non-empty; an **empty `targetTitle` gives no `title` at all, even when the element has text** (it does not fall back to the text), `show="replace"` |
| `catalogSeqNumberRef` | `actuate="onRequest"`, `href=` *CSNURN*, `show="replace"`, `type="simple"` |

Definitions (text content means all descendant text concatenated):

- *DMURN*: `URN:S1000D:` + (`DME-` + producer + `-` + code + `-` if `dmRefIdent/identExtension`, else `DMC-`)
  + `MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFINFV-ILC` from `dmRefIdent/dmCode`
  attributes + (`-` + learnCode + learnEventCode if both exist). No issue or
  language. A `dmRef` without ident gives `href=""`; a `dmRefIdent` **without a
  `dmCode`** gives `href="URN:S1000D:DMC-"` (prefix, nothing after it).
- *PMURN*: `URN:S1000D:` + (`PME-` + producer `-` code `-` | `PMC-`) +
  `MIC-ISSUER-NUMBER-VOLUME` from `pmRefIdent/pmCode`; a `pmRefIdent` without a
  `pmCode` gives `href="URN:S1000D:PMC-"`.

  (`<dmRef><dmRefIdent/></dmRef>`, `<pmRef><pmRefIdent/></pmRef>` and
  `<internalRef internalRefId="x" targetTitle="">text</internalRef>` in any DM, run
  through `s1kd-oracle neutralize`, show these three cases.)
- *AVEE*: `modelic-sdc-chapnum-sectionsubsect-subject-discodediscodev-incodeincodev-itemloc`.
- *PMC3*: `modelic-pmissuer-pmnumber-pmvolume` of `pmc`.
- *DMTITLE*: techName text + (` - ` + infoName) + (`, ` + infoNameVariant).
- behavior mapping (from a `behavior` child's `linkShow`): `newPane` → `new`,
  `embedInContext` → `embed`, `replaceAndReturnToSource` / `replaceAndNoReturn` →
  `replace`, anything else → `none`.
- *CSNURN*: let D = the `dmCode` of the enclosing data module's `dmIdent`.
  CSN = if `@responsiblePartnerCompanyCode`: `Z` + that code + `-` + characters
  len−3..len−2 of `@initialProvisioningProjectNumber` + `-` + its last two
  characters (1-based positions; e.g. `AB1234` → `12`, `34`); else
  `SYS-SUBSUBSUB-ASSY` using the reference's attributes, falling back to D's
  (note: a missing `subSubSystemCode` falls back to D's **subSystemCode** — bug
  kept); then `-` + `figureNumber` + (`figureNumberVariant` or `0`).
  *CSNURN* = `URN:S1000D:DMC-` + (MIC or D's) + `-` + (SDC or D's) + `-` + CSN +
  `-941A-` + (`itemLocationCode` or `D`) + `#csn-` + CSN + `-` + `item` +
  (`itemVariant` or `A`). E.g. `<catalogSeqNumberRef figureNumber="01"
  item="004"/>` in DM EX-A-00-00-00-… → `URN:S1000D:DMC-EX-A-00-00-00-010-941A-D#csn-00-00-00-010-004A`.

Each element carrying xlink attributes gets its own `xmlns:xlink` declaration
(written after its attributes), unless an ancestor in the output declares it.

### 4.2 RDF rules

For every `dmodule` element (normally the root) and every `pm` element, the
element's attributes are copied, then a new `rdf:Description` element (namespace
`http://www.w3.org/1999/02/22-rdf-syntax-ns#`) is inserted as its **first child**,
then its other children except existing `rdf:Description` children (which are thus
replaced). Children of `rdf:Description` (namespace
`http://www.purl.org/dc/elements/1.1/`, prefix `dc`); names are lower-case, or
**Capitalised** (`dc:Title`, `dc:Creator`, …) when the root's
`xsi:noNamespaceSchemaLocation` contains `S1000D_2-0`, `S1000D_2-1` or
`S1000D_2-2`:

| element | DM value | PM value |
|---|---|---|
| title | first `dmTitle`/`dmtitle` anywhere: techName[ - infoName][, infoNameVariant] (3.0: techname[ - infoname]) | first `pmTitle`/`pmtitle`: its text |
| creator | first `originator`/`orig` (O) | first `responsiblePartnerCompany`/`rpc` (R) |
| subject | as title | as title |
| publisher | first `responsiblePartnerCompany`/`rpc` | first `@pmIssuer` attribute or `pmissuer` element anywhere |
| contributor | O | O |
| date | first `issueDate`/`issdate`: `year-month-day` | same |
| type | `text` | `text` |
| format | `text/xml` | `text/xml` |
| identifier | first `dmIdent`/`dmaddres`: [ext `producer-code` + `_`] + code (`MIC-SDC-…-ILC[-learn]` / AVEE) + `_` + issue `number-inwork` (inwork default `00`). The `_` is written **even when there is no issue element** (then only the issue part is missing): a `dmIdent` with only a `dmCode` gives `P-Q-EX-00-00-00A-040A-D-H10A_` | first `pmIdent`/`pmaddres`: [ext + `_`] + `MIC-ISSUER-NUMBER-VOLUME` + `_` + issue (same trailing-`_` rule) |
| language | first `language`: `lang-country` as written (`en-CA`) | same |
| source | one `dc:source` per `derivativeSource` element anywhere, containing an identity **copy** of its children | same |
| rights | value of the first `securityClassification` or `class` attribute anywhere | same |

Enterprise values: `originator`/`responsiblePartnerCompany` → the text of its
`enterpriseName` child, else its `enterpriseCode`; 3.0 `orig`/`rpc` → its
`origname`/`rpcname` attribute, else its text. When a source is missing the element is
empty and written `<dc:title />` — except `dc:rights`/`dc:Rights`, which always
receives a (possibly empty) text node and is therefore written
`<dc:rights></dc:rights>` when empty (`echo '<dmodule><content/></dmodule>' |
s1kd neutralize` shows all of these). With `-n` the namespace pass copies the
description again and the empty text node does not survive: there an empty rights
element is written `<dc:rights />` like the others (`… | s1kd-oracle neutralize -n`). The `rdf:Description` element carries `xmlns:rdf`, `xmlns:dc` and, if
not already in scope, `xmlns:xsi` declarations.

### 4.3 Namespace rules (`-n`)

- The root `dmodule` (or `pm`) becomes `dm:dmodule` (`pm:pm`) with namespaces
  `http://www.s1000d.org/dm` / `http://www.s1000d.org/pm`. Its own attributes follow
  the same rule as every other element's (next item): an attribute in no namespace
  becomes `dm:<name>` (`pm:<name>`) **with an empty value** (`<dmodule id="root">` →
  `<dm:dmodule dm:id="">`); a namespaced one (e.g. `xsi:noNamespaceSchemaLocation`) is
  copied unchanged, in its original position among them. After its attributes the
  root declares, in this order, `xmlns:dm` (or `xmlns:pm`), `xmlns:rdf`, `xmlns:dc`,
  `xmlns:xlink` — and `xmlns:xsi` **only** when the root carries an `xsi:` attribute
  that needs it (then last). Descendants no longer repeat the declarations the root
  makes. When the root has no `xsi:` attribute, the `xmlns:xsi` declaration stays
  where §4.2 put it, on `rdf:Description`
  (`<dm:dmodule dm:id="" xmlns:dm=… xmlns:rdf=… xmlns:dc=… xmlns:xlink=…><rdf:Description xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">`;
  with `xsi:noNamespaceSchemaLocation` on the source root:
  `<dm:dmodule dm:id="" xsi:noNamespaceSchemaLocation="x.xsd" xmlns:dm=… xmlns:rdf=… xmlns:dc=… xmlns:xlink=… xmlns:xsi=…><rdf:Description>`;
  `s1kd-oracle neutralize -n` on each).
- Every element in no namespace below a `dmodule` (`pm`) becomes `dm:<name>`
  (`pm:<name>`); every attribute in no namespace on such elements becomes
  `dm:<name>` (`pm:<name>`) — **with an empty value in the oracle** (§7).
  Namespaced nodes (`rdf:`, `dc:`, `xlink:`, `xsi:`) are copied unchanged.

### 4.4 Delete rules (`-D`)

- `rdf:Description` elements (rdf namespace) are removed (with content).
- Attributes in the XLink namespace are removed.
- Elements in the dm or pm namespace become un-namespaced elements of the same
  local name; attributes in those namespaces become un-namespaced attributes —
  **with empty values** (§7).

### 4.5 Output

For each object: with `-f` and a file → that file; else with `-o` → that file;
else stdout + `\n`. **In list mode without `-f`/`-o` the results are discarded**
(nothing is written anywhere; `examples/neutralize/07`). Serialisation:
`<?xml version="1.0" encoding="utf-8"?>` immediately followed by the root element
(no newline; DOCTYPE gone), empty elements `<x />`; files UTF-8, no BOM, no extra
newline.

## 5. Exit codes

| code | when |
|---|---|
| 0 | always, except option errors |
| 2 | unknown option, `-o` without value |

## 6. Built-in stylesheets (described)

`xlink` (§4.1), `rdf` (§4.2), `namespace` (§4.3), `delete` (§4.4).

## 7. Known deviations / bugs

- `-n` and `-D` turn namespaced attributes' values into empty strings (attribute
  copies are built from the attribute's children, of which there are none), so
  `-n` destroys every un-namespaced attribute value, the root's included, and `-D` cannot restore them.
- `refpm` loses its attributes and content.
- `refdm` gets an `href` without `URN:S1000D:`, and the `dmcextension` part has no
  separator between producer and code.
- CSN fallback for `subSubSystemCode` uses the DM's `subSystemCode`.
- List mode without `-f`/`-o` produces no output.
- DOCTYPE and prolog content are dropped.

## 8. Test scenarios (`specs/examples/neutralize/`)

1. `01-neutralize-dm` — RDF block (originator by code, publisher by name, rights,
   identifier without language), dmRef with fragment/title/behavior, pmRef with
   extension, internalRef with and without title, graphic with figure title,
   symbol, three CSN refs (inherited, explicit, RPC-based); DOCTYPE dropped.
2. `02-neutralize-pm-issue22` — capitalised DC names, PM creator/publisher, learn
   code in dmRef URN.
3. `03-neutralize-issue30` — 3.0 identifiers, `orig`/`rpc`, `class`,
   `derivativeSource` copy, `refdm`/`refpm`/`boardno`, `xmlns:xsi` on
   `rdf:Description`.
4. `04-namespaces` — `-n` on a neutralized DM and on a PM (empty attribute values).
5. `05-delete` — `-D` restores structure (but `-D` after `-n` leaves empty values).
6. `06-out-overwrite-cluster` — `-o`, cluster `-fn`, `-f` with stdin.
7. `07-list-mode-writes-nothing`.
8. `08-help-and-errors`.
