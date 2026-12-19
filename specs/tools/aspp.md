# s1kd-aspp

## 1. Purpose

Applicability statement preprocessor. Three independent functions on S1000D objects:

* **generate display text** (`-g`, also implied by `-F`, `-G`, `-x`): for every
  `applic` that has a computer-processing part, write a human-readable
  `displayText` derived from its `assert`/`evaluate` logic, with property names and
  value labels taken from ACTs/CCTs when available;
* **presentation applicability** (`-p`): make applicability explicit so that a
  stylesheet can render it simply — each element of a known set gets an
  `applicRefId` only where the applicability changes in document order, and the
  whole-object applicability is added to the annotation group under a fixed id;
* **tags** (`-t`) and **delete** (`-D`): insert "Applicable to:" comments/PIs before
  annotated elements, or remove display text.

Version: `aspp (s1kd-tools) 5.1.0` (note: printed with the bare name `aspp`).
Message prefix: `aspp: `.

## 2. Synopsis and options

```
s1kd aspp [options] [<object> ...]
```

Exact help (`-h`, `-?`, `--help`) is `specs/examples/aspp/01-help/expected.stdout`:

```
Usage:
  s1kd-aspp [options] [<object> ...]

Options:
  -., --dump-disptext   Dump the built-in .disptext file.
  -,, --dump-xsl        Dump the built-in XSLT for generating display text.
  -A, --act <ACT>       Use <ACT> when generating display text.
  -a, --id <ID>         Use <ID> for DM-level applic.
  -C, --cct <CCT>       Use <CCT> when generating display text.
  -c, --search          Search for ACT/CCT data modules.
  -D, --delete          Remove all display text.
  -d, --dir <dir>       Directory to start search for ACT/CCT in.
  -F, --format <fmt>    Use a custom format string for generating display text.
  -f, --overwrite       Overwrite input file(s).
  -G, --disptext <file> Specify .disptext file.
  -g, --generate        Generate display text for applicability annotations.
  -k, --keep            Do not overwrite existing display text.
  -l, --list            Treat input as list of modules.
  -N, --omit-issue      Assume issue/inwork number are omitted.
  -p, --presentation    Convert semantic applicability to presentation applicability.
  -q, --quiet           Quiet mode.
  -r, --recursive       Search for ACT/CCT recursively.
  -t, --tags <mode>     Add display text tags before elements with applicability.
  -v, --verbose         Verbose output.
  -x, --xsl <XSL>       Use custom XSLT script to generate display text.
  -h, -?, --help        Show help/usage message.
      --version         Show version information.
  <object> ...          CSDB objects to process.
```

Parsing: each argument is matched whole (no bundling, no `--x=y`). A value option
takes the next argument; missing → `aspp: ERROR: <opt> requires an argument`, exit
**2**. Unknown option (starts with `-`, longer than 1) →
`aspp: ERROR: Unknown option: <arg>`, exit **2**. `-h`, `--version`, `-.`, `-,` act
immediately when reached and exit 0.

| option | effect |
|---|---|
| `-.` | print the built-in `.disptext` (§7) to stdout byte-exact, exit 0 |
| `-,` | prints `aspp: ERROR: --dump-xsl is not supported in this port.` to stderr, exit **0** |
| `-A f` / `-C f` | add an ACT / CCT for name and label lookup (repeatable); each also **cancels a preceding `-c`** |
| `-a ID` | id of the whole-object annotation for `-p` (default `app-0000`) |
| `-c` | also look up the ACT (and CCT via the ACT) referenced by each object |
| `-D` | delete display text (takes precedence over generation) |
| `-d dir` | search directory for `-c` (default `.`) |
| `-F fmt` | generation with a format string (implies `-g`) |
| `-f` | write each object back to its file instead of stdout |
| `-G f` | use this `.disptext` (implies `-g`) |
| `-g` | generate display text |
| `-k` | keep existing display text |
| `-l` | inputs are list files |
| `-N` | built references omit issue/in-work (§4.5) |
| `-p` | presentation processing |
| `-q` / `-v` | verbosity −1 / +1 (default 1) |
| `-r` | search recursively |
| `-t mode` | `pi`, `comment` or `remove` (§4.4) |
| `-x f` | custom display-text XSLT (implies `-g`) |

## 3. Inputs

* Objects: positional files; none → stdin. With `-l` each positional file is a list
  (stdin when none): lines trimmed of space/tab/CR/LF, empty lines skipped; an
  unreadable list → `aspp: ERROR: Could not read list: <file>` (verbosity ≥ 1) and
  the list is skipped.
* An object that cannot be read or parsed: `aspp: ERROR: Could not read <input>:
  <reason>` (verbosity ≥ 1), skipped. `<reason>` is the platform exception message
  (.NET), e.g. `Could not find file '<absolute path>'.` or `Root element is
  missing.` — the exit status stays 0.
* `.disptext`: the `-G` file; else the first file named `.disptext` found by walking
  from the current directory up to the root (`Csdb.FindConfig`, `specs/core/foundation.md` §3.6); else the built-in one. A `-G` file that
  cannot be read makes the oracle **crash** (unhandled exception, abort). Not
  consulted when `-x` is given.
* `-A`/`-C` files that cannot be read: `aspp: WARNING: Could not read referenced
  object: <file>` (once per object processed) and ignored.

## 4. Behaviour

For each object (in order): with `-v`, `aspp: INFO: Processing <input>...`; read;
collect ACT/CCT list (§4.5); then in this order: `-p` (§4.2), `-D` **or** generation
(§4.1, §4.3), `-t` (§4.4); then output: stdout (serialised document followed by
`\n`) or, with `-f`, the input file rewritten (for list entries, the listed path;
stdin is always written to stdout).

### 4.1 Display-text generation (built-in rules)

Targets: every element named `applic` (anywhere, document order) that has an
`assert`, `evaluate` or `expression` child. For each:

1. Names: if the `applic`'s parent is `status` or `inlineapplics` (issue 3.0) the
   display text is `displaytext`/`p`, otherwise `displayText`/`simplePara`.
2. If it already has a `displayText`/`displaytext` child: with `-k` leave the
   `applic` untouched; otherwise remove that child (white space around it stays).
3. Build the text (below) and insert `<displayText><simplePara>TEXT</simplePara></displayText>`
   (no white space) immediately before the first `assert`/`evaluate`/`expression`
   child.

An `applic` without logic (display text only) is never touched.

**Text of an `applic`**: the concatenation, without separators, of the text of each
child in order: `assert` and `evaluate` children as below, `expression` children as
their string value. (So two top-level statements give e.g. `v: 1v: 2w: 3`, example
07.)

**Text of an `evaluate`** with operator `op` (`andOr`, else issue 3.0 `operator`;
empty if neither): its `assert`/`evaluate` children in order; a child `evaluate`
whose operator differs from `op` is wrapped in *openGroup* … *closeGroup*; between
consecutive children the *and* string if `op` is `and`, the *or* string if `op` is
`or`, nothing otherwise. A nested `evaluate` with the same operator is not
parenthesised (`a or (b or c)` prints `a or b or c`); a one-child nested evaluate
with the same operator as its parent likewise adds nothing.

**Text of an `assert`**: ident = `applicPropertyIdent` (3.0 `actidref`), type =
`applicPropertyType` (`actreftype`), values = `applicPropertyValues` (`actvalues`).
The *rule* for the assert (§4.1.1) is a sequence of parts, emitted in order:

* *name* → the property's display name: find the property — for type `prodattr`,
  the first `productAttribute` or `prodattr` with that `id` in the ACTs (in list
  order); for type `condition`, the first `cond` or `condition` with that `id` in the
  CCTs. If found and it has a non-empty `displayName`/`displayname` child, that text;
  else a non-empty `name` child's text; otherwise the ident itself (empty if no
  ident).
* *text* → the literal text.
* *values* → no values attribute: empty. Else, in order of precedence: (a) a custom
  label of the rule whose `match` equals the **whole** values string; (b) the
  `enumerationLabel` of the first `enumeration` child whose `applicPropertyValues`
  equals the whole values string, on the value-carrying element: for `prodattr` the
  ACT property; for `condition` the `condType` referenced by the `cond`'s
  `condTypeRefId` (3.0: the `condition` element whose `id` equals the condition's
  `condtyperef`) — non-empty labels only; (c) the values string with every `|`
  replaced by the *set* string and every `~` by the *range* string.

With the built-in `.disptext` the rule is *name*, `": "`, *values*, and the operators
are ` and `, ` or `, `(`, `)`, `, `, `-`. Examples (example 07):
`version: A, B and (climate: hot or x: 1-5 or y: 2) and z: q`;
with an ACT/CCT (example 05): `Version: Version A or Version: Version B`,
`colour: red and Version: Z and Climate: hot, warm`. An assert without values gives
`noValues: `.

#### 4.1.1 The `.disptext` configuration and rule selection

Root element `disptext`; all children optional:

* `operators`: children `and`, `or`, `openGroup`, `closeGroup`, `set`, `range`; each
  present child's text (white space significant) replaces that operator.
* `property ident="I" type="T"`: rule for asserts with exactly that ident and type.
* `conditionType ident="CT"`: rule meant for conditions whose `cond` has
  `condTypeRefId="CT"`. **Bug:** the `cond` is looked up in the *object being
  processed*, not in the CCT, so this rule normally never matches (example 09:
  `climate` falls through to `conditions`).
* `productAttributes`: rule for any `prodattr` assert.
* `conditions`: rule for any `condition` assert.
* `default`: rule for everything else; when absent, the built-in *name* `": "`
  *values*.

Rule selection order: all `property` rules (document order), then all
`conditionType` rules, then `productAttributes`, then `conditions`, then `default`.
A rule's parts are its child elements in order: `<name/>` → *name*; `<text>X</text>`
→ literal X; `<values>` → *values*, optionally with `<value match="M">LABEL</value>`
children giving custom labels (last one wins for a duplicate `match`). Other
children are ignored.

#### 4.1.2 `-F` format string

`-F` replaces **all** rules (property, type and default) by a single rule parsed from
the string: `%name%` → *name*; `%values%` → *values*; any other `%key%` → nothing;
`%%` → a literal `%`; `\n` → newline, `\t` → tab, a backslash before anything else
is kept literally (and the next character processed normally); a `%` with no closing
`%` ends the format (the rest is dropped). Other characters are literal. Operators
still come from the `.disptext`. Example 06: `-F '[%name%=%values%]\t%%'` →
`[Version=Version A]<TAB>% or [Version=Version B]<TAB>%`.

### 4.2 Presentation applicability (`-p`)

For every `dmodule` element in the document (normally just the root):

1. The *elements* are all descendants of the `dmodule` whose name is in the list in
   §7.2, in document order.
2. For each element without `applicRefId`/`refapplic`: give it the attribute of its
   nearest ancestor that has `applicRefId` (else `refapplic`), or the whole-object id
   (`-a`, default `app-0000`) if none. The attribute name written is `refapplic` if the
   document contains an `idstatus` element (issue 3.0), else `applicRefId`.
3. Walk the elements again in document order keeping a *current* id, initially the
   whole-object id: an element whose `applicRefId` (else `refapplic`) equals the
   current id loses that attribute; otherwise the current id becomes its value.
4. If the `dmodule` has a `referencedApplicGroup` or `inlineapplics` (first) and a
   `dmStatus/applic` or `status/applic` (first), a copy of that applic with
   `id="<whole-object id>"` is appended as the group's last child (no white space).

Result (example 11): annotations remain only where applicability changes — e.g. a
para after an annotated `levelledPara` gets `applicRefId="app-0000"`.

### 4.3 Custom display-text XSLT (`-x`)

The file is read at start (unreadable → `aspp: ERROR: Could not read XSLT: <file>:
<reason>`, exit 2). For each object a document
`<mux>OBJECT-ROOT<acts>ACT-ROOTS…</acts><ccts>CCT-ROOTS…</ccts></mux>` is built (white
space preserved; unreadable tables are warned about and omitted) and transformed with
one parameter `overwrite-display-text` = boolean true, or false with `-k`. Document
function and scripts are disabled. The object's root element is replaced by the first
element child of the result's `mux`. A stylesheet that does not compile:
`aspp: ERROR: Invalid XSLT: <reason>` (e.g. `XSLT compile error.`), the object is
output unchanged.

### 4.4 Tags (`-t`) and delete (`-D`)

`-t mode`: first every processing instruction named `s1kd-aspp` anywhere is removed.
Then for `pi` or `comment` (any other value: nothing more): walking the document in
order, before every element that has an `applicRefId` attribute (not `refapplic`) is
inserted a PI `<?s1kd-aspp Applicable to: TEXT?>` or a comment
`<!--Applicable to: TEXT-->`, where TEXT is the string value of the
`displayText/simplePara` (else `displaytext/p`) of the first `applic` in the document
with that `id` (empty if none). Comments inserted by an earlier run are **not**
removed by `remove`.

`-D`: every `displayText`/`displaytext` element whose parent has more than one child
element is removed (a display-text-only annotation keeps it). When `-D` is given,
generation does not happen even with `-g`.

### 4.5 ACT/CCT search (`-c`)

For each object: the first `applicCrossRefTableRef/dmRef/dmRefIdent` (3.0
`actref/refdm`). A file name prefix is built from its `dmCode` (attributes, or 3.0
child elements): `DMC-MIC-SDC-SC-SSSSS-AC-DCDCV-ICICV-ILC`, plus `-LCLEC` if a
`learnCode` is present; then, unless `-N`: if the ref has `issueInfo`/`issno`,
`_<issue>-<inwork>` (in-work `00` if missing), else if it has `language`, `_???-??`;
then if it has `language`, `_<lang>-<country>` (as written). The first file in the
search directory (absolute; recursive with `-r`) whose name starts with that prefix
(`?` is a wildcard per the platform's file-name pattern matching, case-sensitive on
Linux) and that starts with `DMC-` and ends with `.XML` (any case) is used. Not
found: `aspp: WARNING: Could not read referenced object: <prefix>`. The ACT is
appended to the ACT list; then its `condCrossRefTableRef/dmRef/dmRefIdent`
(`cctref/refdm`) is located the same way and appended to the CCT list. `-A`/`-C` given
after `-c` disable the search.

## 5. Outputs

Stdout: each processed object, serialised (shared serialiser: `<?xml version="1.0"
encoding="utf-8"?>`, no added indentation, `<x />` empty elements) followed by `\n`.
With `-f` files are written in place (no extra newline). Stderr: the messages quoted
above.

## 6. Exit codes

| code | when |
|---|---|
| 0 | always, including unreadable objects/lists/tables and `-,` |
| 2 | bad option, missing option value, unreadable `-x` file |
| (abort) | unreadable `-G` file (unhandled exception) |

## 7. Built-in data

### 7.1 `.disptext`

Dumped by `-.` (allowed): see `specs/examples/aspp/03-dump-disptext/expected.stdout`
(byte-exact). Structure: `operators` (` and `, ` or `, `(`, `)`, `, `, `-`) and a
`default` rule `<name/><text>: </text><values/>`.

### 7.2 Presentation element list

The elements processed by `-p` (both 4.x and 3.0 names): accessory, accessPointRef,
accpnlalt, action, afi-proc, attentionListItemPara, attentionRandomList,
attentionRandomListItem, attentionSequentialList, attentionSequentialListItem, bfe,
button, capbody, capentry, capgrp, caprow, caption, captionBody, captionEntry,
captionGroup, captionRow, case, caution, cbalt, cbdata, cblst, cbsublst, cfault,
challeng, challenge, circuitBreakerDescr, circuitBreakerDescrGroup,
circuitBreakerDescrSubGroup, commonInfoDescrPara, conduit, conitemalt, connector,
copyrightPara, correlatedFault, crew, crewDrill, crewDrillStep, crewmem, crewMember,
crewMemberGroup, crewProcedureName, datarest, dataRestrictions, def, definitionList,
definitionListItem, deflist, deftask, detectedFault, dfault, dialog, dm-node, dmRef,
drill, einalt, elecequip, elseIf, elseif, embeddedSpareDescr, embeddedSupplyDescr,
embeddedSupportEquipDescr, endMatter, endmattr, entry, externalPubRef,
faultIsolationProcedure, figure, fillin, footnote, footnoteRemarks, ftnote,
functionalItemRef, graphic, harness, hotspot, ics, ident-sleeve, if, ifault,
internalRef, isoend, isolatedFault, isolationProcedureEnd, isolationStep, isostep,
item, levelledPara, listItem, listItemDefinition, listItemTerm, lru,
materialSetRef, menu, menuchoice, message, multimedia, multimediaObject,
multimediaobject, note, notePara, observedFault, ofault, otherPossibleCause, para,
para0, pmd, pmRef, procd, proceduralStep, productionMaintData, qa,
qualityAssurance, randlist, randomList, reasonForAmendment, reasonForUpdate, refdm,
reftp, remarks, reqcblst, reqCond, reqcond, reqCondCircuitBreaker, reqCondDm,
reqCondExternalPub, reqcondm, reqCondNoRef, reqCondPm, reqcontp, reqpers,
reqPersons, response, rfa, rfu, row, rplby, seqlist, sequentialList, shrink-sleeve,
solder-sleeve, spare, spareDescr, sru, step, step1, step2, step3, step4, step5,
step6, step7, step8, stocknbr, subCrewDrill, subdrill, subpara1, subpara2, subpara3,
subpara4, subpara5, subpara6, subpara7, supequi, supply, supplyDescr,
supportEquipDescr, symbol, table, taskitem, term, tgroup, timelim, toolalt, vpart,
warning, warningAndCautionPara, warningMalfunction, wire, wire-mat,
wiringPossibleCause, wmlfdesc, workAreaLocationGroup, workLocation, xref, zonealt,
zoneRef.

(Note `qualityAssurance`, `remarks` and `reasonForUpdate` in the status section are
included, since the whole `dmodule` is scanned.)

### 7.3 Display-text stylesheet

The original's display-text generation is not a stylesheet in this port (`-,` is
unsupported); §4.1 is the complete specification of its output.

## 8. Known deviations / bugs

1. `-,` does not dump anything (prints an error, exit 0).
2. `conditionType` rules never match (cond looked up in the object, §4.1.1).
3. Unreadable `-G` crashes; unreadable inputs do not change the exit status.
4. Enumeration labels are matched against the whole values string, so a multi-value
   assert (`A|B`) gets a label only if an enumeration has exactly `A|B`; for 3.0 the
   label lookup only checks `enumeration`/`applicPropertyValues` (not `enum`/`actvalues`).
5. Error reasons are .NET exception messages.

## 9. Test scenarios

Transcripts under `specs/examples/aspp/` (no `.disptext` may exist in any parent
directory of the example when run, except where the example creates one).

| # | command | checks |
|---|---|---|
| 01–03 | `-h`, `--version`, `-.` | exact text |
| 04 | `-g` without tables | idents as names, raw values |
| 05 | `-g -c` | names/labels from found ACT/CCT; old display text replaced in place |
| 06 | `-g -A -C -F …` | format string, `%%`, `\t` |
| 07 | nesting/grouping, xor, multiple top-level statements, no values | |
| 08 | `-k` | existing display text kept |
| 09 | custom `.disptext` via `-G` | property rule + custom value label, conditions rule, operators |
| 10 | `.disptext` found in a parent directory | |
| 11 | `-p`, `-p -a whole` | |
| 12 | `-D` | display-text-only annotation kept |
| 13 | `-t comment`, `-t pi`, `-t remove` | |
| 14 | `-x` custom XSLT, parameter true/false, `mux` structure | |
| 15 | error handling | |
| 16 | `-f -v -l` | file rewritten, INFO message |
| 17 | `-c` with no ACT in the directory | warning with the built prefix |
