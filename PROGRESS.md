# PROGRESS

Clean-room reimplementation of **S1kdTools.Core** (library) and **S1kdTools.Cli** (the `s1kd`
program), MIT, net10.0, written from `specs/` and by differential testing against the oracle.
Status: **all 35 tools and every library area are implemented**; this file is the final status.

## Numbers

| check | command | result |
|---|---|---|
| build | `dotnet build S1kdTools.slnx` | 0 errors, 0 code warnings (NuGet prints NU1902/NU1903 advisories for `SixLabors.ImageSharp` and `System.Security.Cryptography.Pkcs`, transitive through FOP.Sharp) |
| unit tests | `dotnet test S1kdTools.slnx` | 806 passed, 0 failed |
| examples | `tools/run-examples.py` | 671 passed, 0 failed, 2 deliberate deviations (`icncatalog/04`, `ref/12`, each marked with a `DEVIATION` file) |
| parity sweep | `tests/scripts/parity-sweep.py` | 19 887 runs over all 35 tools: 19 882 identical, 5 recorded deviations, 0 unexplained differences (the newupf entry was added after the full run and run on its own) |
| packages | `dotnet pack -c Release` | Interfaces, Core, Cli (a .NET tool, command `s1kd`), Editor.Server: all succeed, each with a README |
| Editor.Server | builds unchanged against this Core | yes |

## Status by tool and area

"Examples" counts `specs/examples/<tool>/*` (all pass; deviations are marked). "Differential
coverage" summarises what was compared with the oracle: the final sweep (below) plus the
targeted probes run while each tool was written.

| tool / area | status | examples | differential coverage | deliberate deviations |
|---|---|---|---|---|
| CLI host (dispatch, help, `--version`, multi-call `s1kd-<tool>`) | done | cli 11/11 | help/version/unknown-tool probes | — |
| acronyms | done | 13/13 | sweep: list `-x`, markup `-m`, `-m -D`, `-P` over all samples; CDATA/entity-run probes; interactive probes | a term in entity text that starts a run is marked up (oracle crashes) |
| addicn | done | 6/6 | sweep over all samples; cluster/option probes | ICN name that is not an XML name: clean error (oracle crashes) |
| appcheck | done | 22/22 | sweep `-x`, `-a -x`, `-t -x` over all samples; ~45 probes (ACT/CCT/PCT, `-~`, ranges, `valuePattern`, verbosity) | — |
| aspp | done | 17/17 | sweep `-g`, `-p`, `-t`; earlier 1 070 runs incl. `-c`, `-D`, `-F`, 3.0 probes | unreadable `-G`/`.disptext`: clean error |
| brexcheck | done | 13/13 | sweep 3 sets over all samples (earlier 4 sets, 1 576 runs) | — |
| defaults | done | 30/30 | sweep `-i`, `-i -t`, `-i -s`, `-J`; 45 earlier probes | — |
| dmrl | done | 15/15 | sweep `-s` on the sample DMLs; execution equals running each command with the oracle | no state carried between entries (Q-601) |
| flatten | done | 17/17 | sweep default, `-c`, `-x -u` on the sample PMs; `-d`/`-I`/`-r` probes | unreadable input in simple mode: error, skipped |
| fmgen | done | 26/26 | sweep `-t TOC`, `-t HIGH`; every built-in type and every front-matter DM of the datasets (53 runs) | unreadable `-F`: clean error; `-D` prints this build's stylesheet |
| icncatalog | done | 9/9 (04 deviation) | sweep default and `-m pdf`; PUBLIC notations, back-references, invalid regex probes | undeclared notation / invalid entity name: error, object skipped, exit 3 (oracle crashes) |
| index | done | 9/9 | sweep default, `-i`, `-D` with a flags file; earlier 1 000 runs | — |
| instance | done | 53/53 | sweep 3 sets; earlier ≈ 2 330 runs over all datasets + 37 issue-3.0 probes | `-C` after an XML declaration; malformed `-X` is exit 7; `-D` prints this build's stylesheet |
| ls | done | 1/1 | sweep `-r`, `-l -r`, `-o -r`, `-N -i -r`, `-0` | missing `-7` list: error exit 1 (oracle crashes) |
| metadata | done | 11/11 | sweep 3 sets; `tests/scripts/metadata-compare.sh` (all 72 keys, edits) | — |
| mvref | done | 10/10 | sweep `-v -s … -t … -d .` over s1000d-spec; earlier per-module batch | — |
| neutralize | done | 9/9 | sweep default, `-n`, `-D` over all samples; probe documents × 4 option sets | — |
| newcom | done | 21/21 | sweep 2 cases; earlier issue 2.0–4.0 probes | — |
| newddn | done | 17/17 | sweep 1 case; earlier probes | — |
| newdm | done | 65/65 | sweep 4 cases; ~110 earlier probes | learn code to ≤ 3.0: clean error (exit 134 kept); `-@ ""`: clean error |
| newdml | done | 22/22 | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newimf | done | 18/18 | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newpm | done | 24/24 | sweep 2 cases; earlier probes | write failure: clean error (exit 134 kept) |
| newsmc | done | 17/17 | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newupf | done | 15/15 | sweep 3 runs on fossig modules; earlier probes (identical/swapped inputs, control indicators) | `'` in an identifying value works; write/read failures: clean error |
| pdfdiff | done | 42/42 | sweep: 4 comparisons of oracle-rendered demo PDFs (text, json, `-a`); earlier demo and editor-CSDB runs | non-PDF input: clean error |
| pdfdump | done | 28/28 | sweep 3 runs (`-J`, `-p`); earlier 30 editor-CSDB renders | non-PDF input: clean error |
| ref | done | 21/21 (12 deviation) | sweep 4 sets over all samples; 72 code-suffix probes, DME downgrades; earlier ~50 probes | SMC/SME and learn-code references to ≤ 3.0: clean error exit 2; `URN:` with options; `-r` from stdin read once |
| refs | done | 30/30 | sweep default, `-x -a`, `-i -f`; earlier ≈ 3 300 runs, where-used probes | — |
| render | done | 21/21 | sweep text/md/html with the three demo stylesheets; PDFs via pdfdiff (parity 100) | — |
| repcheck | done | 10/10 | sweep default, `-A`, `-L` over s1000d-spec; earlier 1 950 runs | `'` in a lookup value is "not found"; `-D` prints this build's stylesheet |
| sns | done | 8/8 | sweep `-p`; earlier `-n -d`, `-s`, `-m` | — |
| syncrefs | done | 7/7 | sweep default and `-d` over all samples | — |
| uom | done | 13/13 | sweep `-s SI`, `-s US -d`, `-p SI`; dump probes | — |
| upissue | done | 12/12 | sweep `-d -5`, `-d -5 -i` over all samples and a whole-CSDB `-f` run; earlier 11 sets | — |
| validate | done | 11/11 | sweep 3 sets over all samples; DOCTYPE-stripped modules against 4.2/5.0 schemas | `xml.xsd` answered locally (Q-100) |
| Core: XmlUtils, Csdb, LineInfo, resources, Icn, EXSLT | done | — | serialiser probes (DOCTYPE, entities, CDATA, latin-1) | — |
| Core: Applicability, Metadata, BrexCheck | done | — | through the tools above | — |
| Core: Instance, Aspp, FrontMatter, Neutralizer | done | instance-library 10/10 | through the tools above | — |
| Core: Creation (templates, defaults, down-issue) | done | — | through the creation tools | — |
| Core: FoRenderer, Pdf | done | — | through render/pdfdiff/pdfdump | — |
| Core: Editing (projection, commands, session, palette, merge, rebase) | done | editing 7/7 (+ 24 projection, 80 command, 19 merge cases in `EditingExampleTests`) | `s1kd-edit-oracle`: 1 592/1 592 projections over datasets, 1 096/1 096 others, 2 801 random commands, 275/275 rebases | B1, B3, B4, B5 fixed (below) |
| Glue (`S1kdToolsGlue`) | done | — | `GlueTests` | — |

## Parity sweep

`tests/scripts/parity-sweep.py` copies `samples/datasets` (394 XML files: fossig, s1000d-spec,
s1kd-tools-doc, s1kd2db, xsl-stylesheets, pdfdiff-demo) to `/tmp/cleanroom/parity-sweep`, adds the
configuration files some tools look for (`.acronyms`, `.indexflags`, `.icncatalog` from the
examples), probe fixtures for the Q-502/Q-700 answers, and three PDFs the oracle renders from the
pdfdiff demo. Read-only tools go through `tests/scripts/batch-compare.py` (each option set × every
file: exit code, stdout, stderr); tools that write files go through `tools/compare.py` (also every
created or changed file). Commands whose difference is a recorded deviation are counted apart.

| tool | how | runs | identical | different | recorded deviations |
|---|---|---|---|---|---|
| acronyms | batch + compare | 2043 | 2041 | 0 | 2 |
| addicn | batch + compare | 413 | 412 | 0 | 1 |
| appcheck | batch | 1221 | 1221 | 0 | 0 |
| aspp | batch | 1221 | 1221 | 0 | 0 |
| brexcheck | batch | 1221 | 1221 | 0 | 0 |
| defaults | compare | 4 | 4 | 0 | 0 |
| dmrl | batch | 3 | 3 | 0 | 0 |
| flatten | batch | 9 | 9 | 0 | 0 |
| fmgen | batch | 6 | 6 | 0 | 0 |
| icncatalog | batch | 814 | 814 | 0 | 0 |
| index | batch | 1221 | 1221 | 0 | 0 |
| instance | batch | 1221 | 1221 | 0 | 0 |
| ls | compare | 5 | 5 | 0 | 0 |
| metadata | batch | 1221 | 1221 | 0 | 0 |
| mvref | compare | 1 | 1 | 0 | 0 |
| neutralize | batch + compare | 1241 | 1241 | 0 | 0 |
| newcom | compare | 2 | 2 | 0 | 0 |
| newddn | compare | 1 | 1 | 0 | 0 |
| newdm | compare | 4 | 4 | 0 | 0 |
| newdml | compare | 1 | 1 | 0 | 0 |
| newimf | compare | 1 | 1 | 0 | 0 |
| newpm | compare | 2 | 2 | 0 | 0 |
| newsmc | compare | 1 | 1 | 0 | 0 |
| newupf | compare | 3 | 3 | 0 | 0 |
| pdfdiff | compare | 4 | 4 | 0 | 0 |
| pdfdump | compare | 3 | 3 | 0 | 0 |
| ref | batch + compare | 1708 | 1706 | 0 | 2 |
| refs | batch | 1221 | 1221 | 0 | 0 |
| render | compare | 3 | 3 | 0 | 0 |
| repcheck | batch | 996 | 996 | 0 | 0 |
| sns | compare | 1 | 1 | 0 | 0 |
| syncrefs | batch | 814 | 814 | 0 | 0 |
| uom | batch | 1221 | 1221 | 0 | 0 |
| upissue | batch + compare | 815 | 815 | 0 | 0 |
| validate | batch | 1221 | 1221 | 0 | 0 |
| **total** | | **19887** | **19882** | **0** | **5** |

The five recorded deviations are the ref SCORM and learn-code downgrades, the two acronyms
entity-text probes and the addicn `-` ICN: each an oracle crash (exit 134) where this build gives a
clean error or the marked-up text, as listed below. (Runs include error paths: an option set that
does not apply to a file is still compared, message and exit code.)

Differences found by the sweep and fixed in this pass: neutralize wrote `<dc:title></dc:title>` and
`<dc:subject></dc:subject>` for a PM without a title (the oracle: `<dc:title />`). The Q-502/Q-700
answers needed four code changes, each verified by the probes in the sweep: ref downgrades `DME-`
references at ≤ 3.0 instead of failing; ref's issue/in-work and language matching from a code (an
issue may contain `_`, an in-work part `-`; a failed language match warns for comments and SCORM
packages only); acronyms markup scans CDATA and the first node of each run of character data.

## Deliberate deviations from the oracle

Every case is either an oracle crash (unhandled exception, exit 134) turned into a clean error, a
documented bug the spec allows us to fix, or a stylesheet the clean room had to write itself.

**acronyms**
- A match inside entity-reference text that starts an element's content (read-only text): the
  oracle crashes; this build replaces the entity reference by its content (the output expands
  entities anyway) and marks the term up. The rest of the run is still not scanned, as in the oracle.

**addicn**
- An ICN name that is not a valid entity name (`-`, `.png`): `s1kd-addicn: ERROR: Could not add ICN
  <arg>: <message>`, exit 2 (oracle: unhandled exception).

**aspp**
- Unreadable `-G` file or `.disptext`: `aspp: ERROR: Could not read <file>: <reason>`, exit 2 (oracle crashes).

**dmrl**
- Entries run in-process without state carried between them; the oracle's in-process newdm leaks the
  info name, schema and RPC from one entry to the next (Q-601: an oracle bug, not reproduced).

**flatten**
- Simple mode with an unreadable input: `flatten: ERROR: Could not read <file>: <reason>`, the file is
  skipped, exit 0 (oracle crashes).

**fmgen**
- Unreadable `-F` file: `s1kd-fmgen: ERROR: Could not read <file>: <reason>`, exit 2 (oracle: unhandled
  `FileNotFoundException`).
- `-D <TYPE>` prints this build's own stylesheet (written from the prose; no byte parity possible).

**icncatalog**
- A notation the catalog does not declare, or declares without ids: `Could not resolve ICN references in
  <path>: notation '<n>' has no public or system identifier in the ICN catalog.`, object skipped, run
  continues, exit 3 (oracle crashes; example 04 marked `DEVIATION`).
- An entity name built from a URI that is not an XML name: the same treatment (`… is not a valid entity name.`).

**instance**
- `-C` with the default `-X /` on a document with an XML declaration: the comment goes right after the
  declaration (oracle crashes).
- `-X` with a malformed or non-node-set expression: `instance: ERROR: Invalid XPath expression:
  <xpath>`, exit 7, before any object is processed (oracle crashes).
- `-D <type>` prints this build's own stylesheets.

**ls**
- A missing `-7` list file: `ls: ERROR: Could not read list file '<f>'.`, exit 1 (oracle crashes; the
  spec accepts any error).

**newdm, newpm, newdml, newimf, newsmc, newupf**
- newdm: a learn code down-issued to ≤ 3.0 prints `newdm: ERROR: Cannot convert a data module with a
  learn code to issue <issue>.` and writes nothing; exit 134 kept. `-@ ""`: clean message, exit 9.
- newpm, newdml, newimf, newsmc, newupf: a failed write (and newupf's unreadable inputs) gives
  `<prefix>: ERROR: Could not write <path>: <message>` (or `Could not read …`); exit 134 kept.
- newupf: an identifying value containing `'` is quoted with `"…"`/`concat()` instead of crashing.
- A custom template lacking an element: the metadata step skips it (the oracle crashes).

**pdfdiff, pdfdump**
- Non-PDF input: `s1kd-<tool>: ERROR: Could not find the version header comment at the start of the
  document.`, exit 2 (oracle: unhandled `PdfDocumentFormatException`).

**ref**
- `-$` 3.0 or older of an SMC/SME reference: `ref: ERROR: <element> cannot be converted to issue
  <iss>.`, exit 2 (oracle crashes; example 12 marked `DEVIATION`).
- `-$` 3.0 or older of a `DMC-`/`DME-` reference with a learn code: `ref: ERROR: dmRef with a learn code
  cannot be converted to issue <iss>.`, exit 2 (oracle crashes; Q-701 asks for the spec to say so).
- `URN:S1000D:…` with options is a code with no file (the oracle crashes).
- `-r` reading the source from stdin reads it once and reuses it for every operand.

**repcheck**
- A lookup value containing `'` is "not found" (oracle crashes, spec §8.3).
- `-D` prints this build's own CIR-reference stylesheet; `-X` accepts it.

**validate**
- The XML namespace schema (`xml.xsd`) the S1000D schemas import is answered locally instead of
  downloaded (Q-100).

**S1000D conformance — applicability and CIRs** (fix wave; review findings in brackets)
- appcheck `-s`: a product attribute / condition type with no `enumeration` and no `valuePattern`
  accepts any value of its `valueDataType` (oracle: every value "not a defined value"); a value inside
  an enumerated range (`7` in `1~999`) is defined; a pattern and the enumerations each restrict
  (both must hold); integer/real/boolean values are type-checked. Chap 4.14.1 §2.1.2.1,
  Chap 3.9.5.3.1 BRDP-S1-00320. [rules F6, samples B9]
- appcheck `-s`: an `externalProductAttribute` id is declared (oracle: "is not defined"); its values
  cannot be checked because the ACT catalog (Chap 4.14.4) is not supported, which is said in a
  WARNING. An `externalCond` is checked against the `condType` it names. [rules F7]
- Values compared by declared data type (`valueDataType` of the ACT `productAttribute` / CCT
  `condType`): integer and real numerically (`007` = `7`, `1.0` = `1`), string and boolean exactly; an
  asserted value not of the type makes the assert true. Used by instance (from `-1`/`-2` or the
  referenced ACT/CCT), appcheck (tables the mode has loaded) and aspp's enumeration labels. Chap 7.8
  §2.2.1.2. [rules F8]
- appcheck `-a`/`-t`: a property the combination or product does not assign makes its assert true
  (oracle: false, so content asserting an open-text attribute fails every product). Chap 7.8
  §2.2.1.2 rule 4. Example `appcheck/19-all-no-cct` differs. [samples B10]
- appcheck `-~`: a CCT dependency whose test asserts its own condition (Issue 6/7 Bike CCT `SB-S001`)
  is expanded once instead of recursing until the stack overflows (oracle crashes too). [samples B8]
- appcheck: messages and the XML report give the source line of the assert/element/annotation
  (oracle: always 0; 0 remains for standard input and for asserts added by `-~`). Examples
  `appcheck/08`–`14` differ only in the numbers. [samples B13]
- appcheck `-s` with `-a`/`-t` and no ACT found: only the mode's "no ACT" error, as the oracle (this
  build used to add the `-s` errors too). [samples A1; parity fix, not a deviation]
- repcheck: also extracts `supplyRqmtRef` (type `sreq`, "Supply requirement N", matched with
  `materialCategory` when given), `functionalPhysicalAreaRef` (`fpa`, all seven code attributes),
  `hazardRef` (`haz`) and `terminologyRef` (`term`). comrep.xsd repositories; Chap 8.4.1 info codes
  00M, 0A1, 0A6, 0A7. [rules/data F15, samples C1]
- instance `-R`: new built-in `supplyRqmtRepository` (a `supplyDescr` with a `supplyRqmtRef` and no
  `supplyRef` gets the first alternative's `name`/`shortName`); a CIR with no built-in stylesheet
  (e.g. `functionalPhysicalAreaRepository`, whose references occur only inside other CIRs) or no
  repository at all gives a WARNING instead of silence. Example `instance/34-cir-errors` has one more
  warning line. [rules F16]
- newupf: zone, supply-requirement, functional/physical-area, hazard and terminology repositories are
  handled (`update.xsd` lists their idents/specs); hazard/terminology need issue 6+ (error otherwise).
  Inputs that are not a known repository, or that give no difference, are refused with an error,
  exit 3, no file (oracle: an empty, schema-invalid `<update />`). Example `newupf/12-identical`
  differs. `reinstateObjectGroup` is still never written (nothing in two issues marks a reinstated
  object). [rules F17]

**Editing library** (editing.md §16)
- B1 fixed: `setText` keeps the target's attributes (parity still testable through
  `EditCommands.Apply(…, reproduceB1: true)`).
- B3 fixed: a merge where our insertion meets the start of their replacement no longer crashes
  (`merge/11` → `abXZZef`).
- B4 fixed: a deleted line against an edit to it is a conflict, not a silent mis-merge (`merge/18`).
- B5 fixed: invalid attribute/element names and inserts beside the document element throw
  `EditCommandException` with the oracle's message (Editor.Server answers 400, not 500).

## Known bugs of the original, reproduced for parity

**metadata** — the condition bug of metadata.md §6; `-e CMD -F FMT` prints the command's output and a
newline (the format is not printed).

**Core / Icn, addicn** — the encoding echo of foundation §7.3; addicn's two serialisations; exit 0 on
read errors.

**neutralize** — `-n`/`-D` give every un-namespaced attribute an empty value (the root's included);
`refpm` loses its attributes and content; `refdm` gets an href without `URN:S1000D:` and no separator in
the `dmcextension` part; CSN `subSubSystemCode` fallback; list mode without `-f`/`-o` writes nothing;
DOCTYPE dropped.

**ref** — a 4.x PM with a non-standard file name gives `PMC-_…`; all code values become empty at
≤ 3.0; a learn code only from two separate fields; language only after the second `_`; file vs code
language case; `-R -r` replacing `sourceDmIdent`; silent exit 2 for a missing option value; `-T`
references never converted by `-$` and nested `externalPubRef`s with `-x '//text()'`.

**appcheck** — assume-false filtering; line numbers 0; no-op options; verbosity not clamped (`-q -q`
louder than `-q`); an empty `-e` runs nothing.

**instance** — `-9` without `-a`/`-A` does nothing; `-@` does not restore the instance's own metadata;
`-Q` leaves a container object alone; `-~` unknown, `-2` only feeds `-H`; `-4` empties
`internalRefTargetType` on refs not targeting alts; `-M` loses dangling `acronymTerm`s and merges id-less
acronyms; `-U`/`-K` substring containment; `refapplic` never cleaned; inconsistent message prefixes.

**aspp** — `conditionType` rules never match; labels only for whole-value enumerations; unreadable
inputs/tables leave exit 0; `-,` prints an error and exits 0.

**fmgen** — the outermost annotated ancestor decides applicability; TOC `tocEntry` keeps the original
`applicRefId`; HIGH drops RFU text. **flatten** — `-u` dedupes inside inlined DMs; language upper-cased.

**Creation tools** — down-issue value loss (new-common §10.7: `<modelic />`, `issno=""`, `class=""`);
`-b` overridden for older issues in newpm/newsmc; learn codes as `-H10-A` in newdm; silent exits for bad
dates/ACT/BREX where documented; newcom scanf dates; newupf's control-indicator synthetic ident; empty
option values per field (Q-602); `-# ""` in newdm gives a random code.

**icncatalog** — pattern entities named after the URI base name; content outside the root dropped;
`s1kd-IcnCatalogTool` in the undefined-reference message; encoding echoed from the source.

**refs** — line numbers always 0; `-T` lists nothing; ICN entities not resolved; CSN items never matched
to IPD items, `Item ` for CSN values. **mvref** — `-l` with `-s` reads no list; without `-t` matching refs
are stripped; `-d` registers every readable object. **syncrefs** — 3.0 `reftp` copied twice; grouped mode
drops `dmRef`/`pmRef`/`externalPubRef`; only the last element child of `content` searched. **sns** —
untitled entries run together; "hard link" copies. **index** — end-of-text boundary quirk; unknown options
ignored. **acronyms** — 3.0 renames lose attribute values (`acrotype=""`, `xrefid=""`); `-!` then `-D`/`-P`
loses repeats; unknown options ignored; only the first physical node of a character-data run is scanned.
**uom** — `s1kd-uom_DUPLICATE` wrappers left in the output; list lines not cut at TAB; unit attributes
rewritten when a value cannot be converted.

**upissue** — a failed write prints `Unhandled exception. <exception>` and returns 134, like the oracle's
crash, without aborting the process.

**render, pdfdiff, pdfdump** — blank-vs-blank pages report `verticalShiftPt` 40; structural shift
includes fuzzy pairs; `-q -f summary` prints nothing and `-q -f json -j` writes nothing; `-p ≤ 0` = `-a`;
`-x` beats `-s`; `-o -` is a file in render; a failed render leaves its empty output file; flags of a
bundled render argument stay set before an unknown letter; `verticalShiftPt` `-0` in JSON.

**Editing library** — B2 (document title from a referenced DM), B6 (prefixed paths unusable) and D2
(`ChildOptions` falls back to `[Para]`, `SiblingOptions` does not) reproduced.

## Known gaps

- **Open question Q-701**: the spec says only SCORM references crash ref's ≤ 3.0 conversion; learn codes
  do too. This build treats both as clean errors.
- Searches that depend on directory-listing order (`instance` CIR lookup, `-R '*'`) sort by name; equal
  to the oracle whenever its listing is in name order. `aspp -c` enumerates unsorted, like the oracle.
- `metadata -e` captures the child's stdout/stderr and copies them after it exits, so their
  interleaving is not preserved.
- The editing merge is stricter than the oracle in a few genuinely ambiguous cases (a duplicated line
  next to an edit of the original): 2/400 random merges, 3/1 000 text merges.
- Tools that print stylesheets (`instance -D`, `fmgen -D`, `repcheck -D`) print this build's own,
  which differ textually from the oracle's (those are off limits to the clean room).
- validate/repcheck tool instances are shared through `ToolRegistry`; their caches are cleared at the
  start of each `Run`.

## Integration pass (this wave)

- Removed the pending-tool machinery (`PendingTool`, exit 70, `ToolRegistry.IsImplemented`); the registry
  is a list of tool constructors, and `CliHostTests.EveryListedToolIsImplemented` checks the 35 names.
- Consolidated duplicates the parallel waves introduced: one embedded `.fmtypes` (text and XML; `fmgen`
  and `defaults`/`newdm` both read `Resources/new/fmtypes.*`), one whitespace-insensitive annotation
  comparison (`Applicability.Normalized`), one C-locale `isspace` (`ConfigText.IsSpace`).
- Guarded instance's read-only `chmod` against Windows (CA1416).
- Package metadata and READMEs for Core and Cli.
- Folded in the Q-502 and Q-700 answers (see "Parity sweep").

## Layout notes

- Embedded resources: everything under `src/S1kdTools.Core/Resources/` as `S1kdTools.Resources/<path>`;
  the eight default BREX DMs straight from `specs/s1000d/default-brex/` as `brexcheck/<file>`.
- Option parsing: `Tools/OptionParsers.cs`, one option table (`OptionSpec`) and three parsers —
  `ParseLiteral` (brexcheck, dmrl, ls, repcheck, validate, newcom, newddn, newdm, newdml, newimf, newsmc,
  newupf), `ParseGetopt` (appcheck, defaults, newpm, upissue) and `ParseFlagCluster` (cli.md §7.2's
  flag-cluster class; exercised by `OptionParserTests`). ref and neutralize (flag-cluster) and addicn
  (getopt-style clusters that report an unknown letter with the whole argument) walk their arguments
  themselves (ref over `OptionSpec` lookups); the other tools parse by hand as their specs describe.
- All XSLT the tools run (neutralize, instance CIR and structural passes, fmgen front matter, repcheck
  extraction, editing projection, down-issue) was written here from the specs' prose.
- Differential helpers: `tests/scripts/parity-sweep.py` (the sweep), `batch-compare.py` (one tool over
  many files), `metadata-compare.sh`, and `edit-*.py` with `edit-run/` (the editing library against
  `s1kd-edit-oracle`).
