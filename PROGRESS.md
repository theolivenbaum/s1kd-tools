# PROGRESS

Clean-room reimplementation of S1kdTools.Core and S1kdTools.Cli (MIT). Wave 1 = the
foundation. Build: `dotnet build S1kdTools.slnx` (0 errors, 0 code warnings; NuGet
prints NU1902/NU1903 advisories for `SixLabors.ImageSharp` and
`System.Security.Cryptography.Pkcs`, which come in transitively through FOP.Sharp).
Test: `dotnet test S1kdTools.slnx` — 125 tests, all passing (wave-2 render branch: 193, all passing).
Test: `dotnet test S1kdTools.slnx` — 170 tests, all passing.
Test: `dotnet test S1kdTools.slnx` — all passing (355 on the editing branch).
Test: `dotnet test S1kdTools.slnx` — 125 tests, all passing (wave-2 render branch: 193, all passing;
wave-3 instance branch: 240, all passing).
Test: `dotnet test S1kdTools.slnx` — 125 tests, all passing (wave-2 render branch: 193, all passing; wave-3 reference branch: 249, all passing).
Test: `dotnet test S1kdTools.slnx` — 279 tests, all passing (wave-3 parsertools branch).

## Projects

| project | status |
|---|---|
| `src/S1kdTools.Core` (assembly `S1kdTools.Core`, MIT, net10.0) | foundation done; later-wave areas stubbed (below) |
| `src/S1kdTools.Cli` (assembly `s1kd`, exe, MIT) | host done; `metadata` tool done; 34 tools pending |
| `tests/S1kdTools.Tests` (xUnit) | references Core, Cli, Editor.Server |
| `src/S1kdTools.Editor.Server` | **builds unchanged** against the new Core |
| `S1kdTools.slnx` | Interfaces, Core, Cli, Editor.Server, Tests |

Packages: `FOP.Sharp` 26.8.4329, `PdfPig` 0.1.15 (referenced, not used yet).
Embedded resources: everything under `src/S1kdTools.Core/Resources/` as
`S1kdTools.Resources/<relative path>`; the eight default BREX DMs are embedded straight
from `specs/s1000d/default-brex/` (byte-for-byte, not copied) as `brexcheck/<file>`.

## Areas

| area | spec | status | tests | notes |
|---|---|---|---|---|
| CLI host (dispatch, help, version, unknown tool, multi-call, `s1kd-` prefix) | cli.md §2–6 | done | CliTests | multi-call uses the main module's file name (a renamed/copied apphost; a symlink resolves to its target on Linux) |
| Tool infrastructure (`Tool`, `ToolIO`, `ToolRegistry`, message prefixes, list files, XML load/stdin, shell exec) | cli.md §4, §7, §8, §11 | done | CliTests, OptionParserTests | `OptionSpec` (`Tools/OptionParsers.cs`): one option table, three parsers — `ParseLiteral`, `ParseGetopt` (appcheck/defaults/newdml/newpm/upissue), `ParseFlagCluster` (ref/neutralize/addicn); each yields `ParsedArg` (option key + value, operand, unknown spelling, missing argument with key and spelling) in order, so a tool stops where it likes |
| XmlUtils (read, write/serialiser, XPath helpers, **XPathOf**, RemoveDeleteElements) | foundation §2, cli.md §9–10 | done | XmlUtilsTests | serialiser byte-identical to the oracle on DOCTYPE/subset/entities/CDATA/attrs/standalone/latin-1/no-declaration probes (compare.py) |
| Csdb (names, StrMatch, IsInRange/IsInSet, issue lists, FindConfig) | foundation §3 | done | CsdbTests | |
| LineInfo | foundation §4 | done | LineInfoTests | |
| EmbeddedResources | foundation §5 | done (infrastructure) | ResourceTests | only the default BREX resources so far; tools' data/templates come with their tools |
| ResourceResolvers, ResourceXmlResolver | foundation §6 | done | ResourceTests | |
| Icn (subset parse/rebuild, AddNotation, AddIcn, SerializeWithDtd, BaseName) | foundation §7 | done | IcnTests | encoding echo bug of §7.3 reproduced |
| EXSLT shim (`S1kdTools.Xslt.Exslt`) | foundation §8 | done | ExsltTests | |
| Applicability (eval, SameAnnotation, AddCctDepends) | applicability.md | done | ApplicabilityTests | |
| Metadata library (72 keys, get/set/create, codes, dates, ICN names, condition content) | metadata.md | done | MetadataTests | `Keys` is in the oracle's `-H` order (not the spec's table order). Spec §6 condition bug reproduced. Internal `Metadata.SetDetailed` tells "invalid value" from "cannot edit" for the CLI |
| Glue (`S1kdToolsGlue`, provider attribute) | public-api.md §2 | done | GlueTests, EditingApiTests | Editing members work (wave 2); BREX/Rendering members delegate to the stubs below |
| BrexCheck | brexcheck.md | partial | GlueTests | `DefaultBrexDmc`, `LoadDefaultBrex`, `BrexSeverityLevels`, `BrexModule` done; every `Check` overload and so `CheckDefault` throw `NotImplementedException` |
| FoRenderer / RenderFormat | rendering.md | done (wave 2, render) | FoRendererTests | `Render` (stream and string), all four formats, `fontDirs` (missing dirs ignored), `native`, `resources` forwarded to FOP.Sharp's `ResourceResolvers.FromDelegate` (no temp files), `MergeFo` (§3), `SerializeFo` now a plain `XmlWriter` (UTF-8, no BOM) as §4.1 says |
| BrexCheck | brexcheck.md | done | BrexCheckTests, GlueTests | all `Check` overloads and `CheckDefault` (`BrexCheckRules.cs`): structure rules (4.x and 3.0 names, `rulesContext`), values (range/pattern/single), SNS (normal/strict/unstrict), notations, severity levels, report format. `Check(doc, brex, opts, out r)` records path `-` for both, per spec (the wave-1 stub used `BaseURI`) |
| FoRenderer / RenderFormat | rendering.md | stub | GlueTests (enum) | `RenderFormat` values and `SerializeFo` done; `Render` (both) and `MergeFo` throw `NotImplementedException` |
| Editing | editing.md | stub | GlueTests | done: `EditProfile`, `EditStylesheet` factories (names, argument checks; compilation throws), `EditTemplateCatalogue` shape (members throw), `EditSession` history/undo/redo/labels/`Xml`, `EditRevision.Of`, `EditInsertOptions.ParentElement/LeafElement`. Throw `NotImplementedException`: stylesheet compilation (so projection and `EditSession.Model`), `EditProjection.Parse`, `EditInsertOptions.Decorate`, `EditCommands.Apply/Resolve`, `EditPalette.*`, `EditRebase.*`, `TextMerge.*`. No `Resources/editing/*.xsl` yet |
| Pdf (`S1kdTools.Pdf`) | pdf.md | done (wave 2, render) | PdfLibraryTests | model + `Rect`, `PdfExtractor` (PdfPig 0.1.15), `StyleAnalyser` facts, `InkRaster`, `InkDiff` (+ PNGs), `StructureDiff`, `StyleDelta`, `PdfComparer`, `MarkdownReport`, `JsonReport`, `PngWriter`; public surface as pdf.md §14. All thresholds, weights, dpi and rounding as specified; every documented quirk reproduced (see the render/PDF notes below) |
| Editing | editing.md | **done** (wave 2) | EditingExampleTests, EditingApiTests, GlueTests | see "Editing (wave 2)" below: own `edit.xsl`/`edit-common.xsl`, projection, insert options, catalogue, palette, commands, session, revision, text merge, rebase; B1/B3/B4/B5 fixed |
| Pdf (`S1kdTools.Pdf`) | pdf.md | not started | | |
| Instance | instance.md | not started | | |
| Instance (`S1kdTools.Instance`, `FilterMode`) | instance.md | done (wave 3, instance) | InstanceLibraryTests, InstanceGroupToolTests | every member of §2 with its signature; libs1kd parity examples 01–10 are xUnit tests (all pass). 16 CIR stylesheets and 5 structural ones (flatten alts, acronyms pre/post, add required, empty PM entries) written from the prose rules as XSLT under `Resources/instance/`; also tool-level setters (`SetExtension`, `SetCode`, `SetTitles`, `SetLanguage`, `SetIssue`, `SetIssueDate`, `SetIssueType`, `SetSecurity`, `SetRemarks`) |
| Aspp (`S1kdTools.Aspp`, `DispTextConfig`) | aspp.md | done (wave 3, instance) | InstanceGroupToolTests | display-text engine, presentation applicability, tags, delete; built-in `.disptext` embedded byte-exact |
| FrontMatter (`S1kdTools.FrontMatter`) | fmgen.md | done (wave 3, instance) | InstanceGroupToolTests | `.fmtypes` (text/XML), the 10 front-matter stylesheets (`Resources/fmgen/`, shared `common.xsl`/`acronyms.xsl` via an embedded-resource resolver), XProc `p:pipeline`/`p:xslt`, title-page merge, issue date |

## Editing (wave 2)

Spec: `specs/core/editing.md`. Everything in `src/S1kdTools.Core/Editing/` is real now:

| file | contents |
|---|---|
| `Resources/editing/edit.xsl` | entry point: the `/` template writes `editDocument` and its header (root, schema, objectType, code, title) and applies mode `document` to the document element, which writes the `ident` and `content` sections; per-schema structure/heading rules, parts (`itemSeqNumber`), `applic`, references, `dm-code`/`schema-name`/`object-type`/`object-code`/`object-title` |
| `Resources/editing/edit-common.xsl` | included by `edit.xsl`: `path`/`path-attr`, `text-block`/`container-block`, `block-flags`, `attrs`, `runs` and mode `run` (text, styled, atomic chips), `atomic-run`, `element-heading`/`camel-to-words`, `step-number`, prose/table/requirement/field rules, the fall-through |
| `EditProfile.cs` | `EditProfile`, `EditStylesheet` (lazy, thread-safe compile; import resolver: caller's resolver → file beside → base directory → embedded `editing/<leaf>`), `EditTemplateCatalogue` (options, `Create`, palette contexts, summaries) |
| `EditProjection.cs` | `EditProjection` (Transform/Parse/Project), `EditInsertOptions` (Decorate, path helpers) |
| `EditCommands.cs` | `setText`, `setAttr`, `insert`, `delete`, `move`, `Resolve` |
| `EditPalette.cs` | whole catalogue, narrowed palette, `Offered` |
| `EditSession.cs` | session (history of 100), `EditRevision` |
| `TextMerge.cs` | `TextMerge.Diff`/`TryMerge`, `EditRebase.Apply`/`Merge` |

The stylesheets were written from the spec's prose. Two contract details were found only by
the oracle and are reproduced: the header attributes belong to the `/` template while mode
`document` emits just the sections (a house override of mode `document` is nested inside the
built-in `editDocument`); `step-number` is `xsl:number` over the three step names (so on a
non-step context it numbers the nearest enclosing step, and outside any step it prints `)`).

### Bug decisions (editing.md §16)

| bug | decision | effect |
|---|---|---|
| B1 setText strips attributes | **fixed**: the target keeps its attributes, and so does a reused styled element (`emphasisType` is still set/removed by style) | `commands/08` differs from `expected.xml` in exactly those attributes (test holds the fixed text); parity is still testable through the internal `EditCommands.Apply(…, reproduceB1: true)` overload, which `EditingApiTests` and `edit-run applyb1` use |
| B2 document title from a referenced DM | **reproduced** (parity: the projection is a stylesheet contract compared byte-for-byte; a house stylesheet can override `object-title`) | `projection/17`, `18` match |
| B3 merge crash (our insertion at the start of their replacement) | **fixed**: at one offset insertions are placed before replacements, then theirs before ours; a cursor that would run backwards refuses the merge instead of throwing | `merge/11` → `abXZZef` (rebase: not well-formed, `EditConflictException`) |
| B4 silent mis-merge of a deleted line against an edit to it | **fixed**: the conflict test is repeated with each pure insertion/deletion slid (without changing its effect) onto whole-line boundaries; a clash there is a conflict. The merge is still built from the hunks as diffed, so non-conflicting results equal the oracle's | `merge/18` → conflict. Random merges: 396/400 identical, 2 B3, 2 stricter (both a duplicated line next to an edit of the original — genuinely ambiguous); realistic rebase pairs from real commands: 174/174 identical |
| B5 unwrapped exceptions | **fixed**: invalid attribute name, invalid element name and insert beside the document element throw `EditCommandException` with the same message (Editor.Server answers 400, not 500). The invalid attribute name is now detected up front (the DOM accepts it; the failure used to come later from the writer) | `commands/17`, `60`, `61`: same message, type `EditCommandException` |
| B6 prefixed paths unusable | **reproduced** (a fix needs a namespace policy for `Resolve`; out of scope) | `commands/76` matches |
| D1 `EditCommand.Insert` in EDITOR.md | ignored (doc only) | |
| D2 `ChildOptions` falls back to `[Para]`, `SiblingOptions` does not | **reproduced** | palettes match |

### Verification

- `EditingExampleTests`: every captured case — 24 projection cases × (raw output up to
  attribute order, decorated model JSON, normalised text, every path resolves back to itself),
  80 command cases (label, XML or error, model-after; 4 deliberate deviations listed above),
  catalogue + 5 palettes, house stylesheet (projection, default projection, model), revision
  strings, session transcript, 19 merge cases (both hunk lists exact, textmerge, rebase merge;
  2 deliberate deviations). All match.
- `EditingApiTests`: the §15 scenarios through the public API, stylesheet sources and import
  order, house catalogue palette card, history limit, glue editing members, and
  `Editor.Server`'s `EditorOperations` over a copy of `samples/editor/csdb` (list, read, apply,
  rebased apply against an old revision, undo/redo, palettes, save, revert, errors).
- Differential against `s1kd-edit-oracle` (scripts below): raw/project/normalize/palette over
  `samples/editor/csdb` (10 files), `samples/datasets` (398), the captured example inputs and 25
  hand-written edge probes (35 files) — all identical (1592/1592 runs over datasets,
  1096/1096 over the rest); the house stylesheet and a second house stylesheet calling every
  named template and mode out of its usual context — 214/214 identical; random command
  batches (setText with B1 reproduced) — 919/919 over csdb+probes and 1882/1882 over
  datasets; random text merges — 993/1000 identical, 4 B3, 3 stricter (all three a pure
  insertion/deletion landing in a line the other side edited or deleted); realistic rebase
  pairs — 275/275 identical.

## Tools

Unimplemented tools are **listed** (top-level help, and `--version` prints the exact
version line) but every other invocation prints
`<prefix>: ERROR: s1kd-<tool> is not implemented in this build yet.` and exits **70**
(`PendingTool.NotImplementedExit`), a code no real tool uses. Implemented tools are
registered in `ToolRegistry.Implemented`.

| tool | status | examples | compare |
|---|---|---|---|
| metadata | done (no tool spec exists; behaviour from examples + oracle probing) | 11/11 under bash (07, 10 fail under dash only: Q-001) | `tests/scripts/metadata-compare.sh`: every run identical over samples/datasets (show-all in 4 modes, all 72 keys with `-t`, `-F`, `-d`, conditions, ~25 edit combinations to stdout) |
| render | done | 20/21 (12 needs a stdin redirect its `cmd` lacks: Q-300; passes through compare.py with `--stdin a.fo`) | identical to the oracle on text/md/html for the editor sample CSDB through four presentation stylesheets, merges, every error path probed; PDFs (not byte-comparable) compared with `pdfdiff` against the oracle's: 30 renders (two stylesheets, native renderer, 10 DMs), the demo's three stylesheets, an FO with an image, bookmarks and two masters — all parity 100 / identical |
| pdfdiff | done | 41/41 (PNGs compared decoded) | identical to the oracle on the pdfdiff-demo dataset re-rendered by this build (`-a`, `-f json`, tuning options, `-l 0 -p 2`, `-I` with decoded-pixel PNG equality), on the editor CSDB renders, and on option edge cases; demo scores reproduce exactly: baseline `parity=47.1 … place=0.062 firstdiff=1`, improved `parity=81.5 … place=0.438 firstdiff=1` |
| pdfdump | done | 28/28 | identical to the oracle (readable and `-J`) on all 30 editor-CSDB renders, the demo PDFs, an image/fill/rule FO, and page-spec edge cases |
| all other 31 | pending (exit 70) | — | — |
| ls | done | 1/1 (and cli 9, 10) | `-C samples/datasets` with 10 option sets (`-r`, `-l`/`-o`/`-i`/`-I` with `-r`, `-n -r`, `-G -l -r`, `-N -i -r`, `-0`): all identical |
| brexcheck | done | 13/13 | batch-compare over all sample XML files × 4 option sets (`-B -x -c`; `-x -c -S -n` with referenced BREX; `-l -x -v`; `-B -x -S -t -n`): 1576 identical, 0 different; regex-anchoring probes identical |
| validate | done | 11/11 | batch-compare over samples × 5 sets (incl. `-s` with the 4.2 and 5.0 schemas, `-x -8 -^`, `-T -f`): 1970 identical; DOCTYPE-stripped copies of 92 s1000d-spec/fossig modules against the 4.2/5.0 schemas: 184 identical (84 valid). `xml.xsd` answered locally (Q-100) |
| repcheck | done | 10/10 | batch-compare on the fossig, s1000d-spec, s1kd-tools-doc csdbs × 5 sets (`-R '*'`, `-A`, `-L`, `-r -T -f -^`, `-a`): 1950 identical; whole-directory `-R '*' -A -x -a -T -v -v`: identical; read-error/list/verbosity probes identical. Extraction is our own stylesheet (`Resources/repcheck/cirrefs.xsl` + `cirrefs-indirect.xsl` for `-A`), which `-D` prints and `-X` accepts |
| upissue | done | 12/12 | 79 sample modules at once × 11 option sets (official/inwork, RFUs, `-u`, `-4 -^ -0`, `-R -r -Q -1 -2`, `-z -w -i`, `-e`, `-m` variants, `-N`, `-l -d`): all identical (files, stdout, stderr, exit); probes for `-m`, stdin, XML without issue info identical (Q-101) |
| all other 29 | pending (exit 70) | — | — |
| instance | done | 53/53 | identical to the oracle: s1kd-tools-doc (322 runs: filtering modes, -6/-#, -F/-M/-Z/-j/-4, -H, -w/-0, -R '*'/-Q/-y), fossig + s1kd-tools-doc (348 runs: every metadata setter, -O/-N/-5/-7 auto-naming incl. DML, -G/-Y, -C/-X, -U/-K/-^), s1000d-spec (1660 runs: -A -6 -#, -F -M -Z -j, -H all, -O naming, -R '*' -Q), and 37 hand-written issue 3.0 probes (inlineapplics/refapplic, avee/dmaddres naming, setters, -@, -8, -L, errors); the only differences are the two deliberate fixes below |
| aspp | done | 17/17 | identical: fossig + s1kd-tools-doc (406 runs: -g, -g -c, -p, -t, -D, -F), s1000d-spec (664 runs), 12 issue 3.0 probes (differences: the -G fix; -x error text names the scratch path) |
| flatten | done | 17/17 | identical on the PMs of all three datasets (21 runs: default, -c, -x -u, -R -u -v, -m -D, -N -i, -p -x) and with -d/-I/-r from a parent directory, debug verbosity |
| fmgen | done | 26/26 | identical on the flattened PMs of fossig, s1kd-tools-doc and s1000d-spec: every built-in type with -t, and every front-matter DM of the datasets through auto type selection (53 runs) |
| all other 27 | pending (exit 70) | — | — |
| refs | done (wave 3) | 30/30 | `tests/scripts/batch-compare.py` over samples/datasets/s1000d-spec (332 modules): identical for the default run and `-x -a`, `-i -f`, `-w`, `-U -I`, `-X`, `-o -c`, `-M -N -n`, `-t … -s`, `-R -f` (≈ 3 300 runs); fossig, s1kd-tools-doc, s1kd2db with `-x -a -r -H`, `-X -r`, `-R -B -K`; ~40 hand probes (hotspots with `-a`/`-X`/`-U`, `-K -X`, `-e` with `-a`, where-used matching rules, `-w` with stdin) |
| mvref | done (wave 3) | 10/10 | identical on s1000d-spec: `-v -f -d .` over the whole CSDB (DM and PM sources), batch `-v -s … -t …` over every module, probes for unreadable sources/objects, `-d` with `-s`/`-t` |
| syncrefs | done (wave 3) | 7/7 | identical on s1000d-spec (default and `-d`), fossig, s1kd-tools-doc |
| sns | done (wave 3) | 8/8 | identical on the s1kd-tools-doc BREX/CSDB: default, `-n -d`, `-s`, `-m`, `-p`, two operands |
| index | done (wave 3) | 9/9 | identical on s1000d-spec and fossig with a five-definition flags file (`-I`, `-i -I`, `-D`; 1 000 runs) |
| icncatalog | done (wave 3) | 8/9 (04 is the crash this build fixes, below) | identical on s1000d-spec and fossig with a catalog of patterns, a media and a single entry (default and `-m`); probes of PUBLIC notations, `\0`, undefined back-references, invalid regexes, SYSTEM DOCTYPE + ISO-8859-1 + standalone |
| acronyms | done (wave 3) | 13/13 | list mode (all formats, `-p`, `-^`, `-T`) identical on fossig and s1kd-tools-doc; markup `-M` (19-acronym list), `-!`, `-D`, `-P` identical over s1000d-spec, fossig, s1kd-tools-doc (1 560 runs); interactive `-I` probes with answers on stdin; probes for namespaces, entities, CDATA, empty elements |
| uom | done (wave 3) | 13/13 | identical on the only dataset module with quantities (xsl-stylesheets tests) for `-s SI`, `-s US -d`, `-p SI`, `-p euro -s US -d`, `-p imperial -u in -t mm -F`; s1000d-spec batch `-s SI -p SI`; preformat probes (wrapInto, tolerances, groups, nested quantities, leading zeros, exponents) |
| all other 23 | pending (exit 70) | — | — |
| appcheck | done (wave 3) | 22/22 | batch-compare over all 394 sample XML files × 6 option sets (standalone, `-a`, `-t`, `-c -s -n -R -D`, `-c -u -~ -^ -T`, all with `-x`): 2364 identical; ~45 hand-written probes (ACT/CCT/PCT lookup and reporting, `-A/-C/-P` unreadable, `-~` dependencies, `-^`, ranges, `valuePattern`, 3.0 names, `-e`/`-b`, verbosity, option errors) identical |
| ref | done (wave 3) | 20/21 (12 = the SMC ≤ 3.0 crash, fixed deliberately) | batch-compare over 394 sample files × 12 option sets (`-i -l -t -d -u`, `-S`, `-R -u`, `-g`, `-$ 4.0/3.0/2.2` with file data, `-T all` plain/`-g`/`-c -g -i -l`/`-x`): 4728 identical (24 runs that hit a concurrent rebuild re-run identical); ~50 probes (`-T` per type and with `-x`/`-o`/`-f`/`-$`/`-u`, `-r` with `-S/-R/-f/-o/-$`, `.externalpubs`, code-suffix parsing, invalid codes, option errors) identical |
| neutralize | done (wave 3) | 9/9 | batch-compare over 394 sample files × 3 sets (default, `-n`, `-D`): 1182 identical; a probe document exercising every XLink/RDF rule's edge cases (3.0 refs, empty idents/titles, behaviours, CSN fallbacks, nested `pm`, prolog/DOCTYPE, latin-1) identical for default, `-n`, `-D` and `-n | -D` |
| addicn | done (wave 3) | 6/6 | batch-compare over 394 sample files × 3 sets: 1182 identical; option/cluster/long-option probes identical; only difference: an ICN that is not an XML name (`-`, `.png`) is a clean error (the oracle crashes) |
| all other 25 | pending (exit 70) | — | — |

## Examples (`tools/run-examples.py cli metadata ls brexcheck validate repcheck upissue`)

69 passed, 0 failed (the harness runs `cmd` with bash, Q-001). The harness now runs each case
at `<scratch>/examples/<tool>/<case>` beside a `<scratch>/s1000d` link to `specs/s1000d`, so
the schema paths captured relative to `specs/examples/<tool>/<case>` (validate 03, 09, 10, 11)
resolve. `CheckToolsTests.ReplaysExample` also replays in-process every ls, brexcheck,
validate, repcheck and upissue case whose `cmd` is one plain `s1kd <tool> ...` command.

Wave 3 instance group (`tools/run-examples.py instance aspp flatten fmgen`): 113 passed, 0 failed.

Wave 2 render/PDF (`tools/run-examples.py render pdfdiff pdfdump`): 89 passed, 1 failed —
`render/12-fo-html-stdin-to-stdout`, whose `cmd` lacks the `< a.fo` its transcript was captured
with (Q-300; identical to the oracle through `compare.py --stdin a.fo`).

## Wave 3 parser-class tools (appcheck, ref, neutralize, addicn)

`tools/run-examples.py appcheck ref neutralize addicn`: 57 passed, 1 failed (`ref/12-smc-downgrade-crash`,
whose transcript is the oracle's crash; see below). `ParserToolsTests` replays in-process every case
whose `cmd` is one plain command and adds targeted tests. The harness gained two things the
transcripts need: `<cwd>` in an expected file stands for the run directory (like `<DIR>`), and a case
file named `stdin` is the command's standard input (`ref/16`).

Implementation notes:
- **neutralize** runs four stylesheets of our own (`Resources/neutralize/{xlink,rdf,namespace,delete}.xsl`)
  through `XslCompiledTransform` (`S1kdTools.Neutralizer` in Core), so namespace-declaration placement
  matches the oracle naturally.
- **ref**'s text-node lists are data (`Resources/ref/elems/*.txt`, one element name per line). The
  code-from-ident rules (ref.md 4.2) and the issue conversion (4.6) are C# in `RefTool`, written from
  the spec and from oracle probing (the newdm down-issue stylesheets are not used).
- **appcheck** filters in-process (no `instance` tool), writes each filtered copy to
  `/tmp/s1kd-appcheck-<32 hex>.XML` and runs `validate` (and `brexcheck` / `-e` tools) in-process
  through `ToolRegistry`.

Bug decisions:
- Reproduced for parity (the examples assert them): neutralize `-n`/`-D` empty attribute values, `refpm`
  losing its content, `refdm` href without `URN:S1000D:`, CSN `subSubSystemCode` fallback, list mode
  without `-f`/`-o` writing nothing, DOCTYPE dropped; ref's 4.x PM with a non-standard file name
  (`PMC-_…` invalid), code values lost at ≤ 3.0, learn code only from two fields, language only after the
  second `_`, case of file vs code language, `-R -r` replacing `sourceDmIdent`, silent exit 2 for a missing
  option value; appcheck's assume-false filtering, line numbers 0, no-op options; addicn's two
  serialisations, exit 0 on read errors, the encoding echo.
- **Fixed** (crashes become clean errors): ref `URN:S1000D:` with options is a code with no file (the
  oracle crashes); ref `-$` ≤ 3.0 of an SMC/SME reference or a `DME-` reference prints
  `ref: ERROR: <element> cannot be converted to issue <iss>.` and exits 2 (oracle: exit 134); addicn with an
  ICN name that is not a valid entity name prints `s1kd-addicn: ERROR: Could not add ICN <arg>: <message>`
  and exits 2 (oracle: unhandled exception). ref `-r` reading the source from stdin reads it once and reuses
  it for every operand.
- Spec/oracle differences found while probing: `specs/questions/Q-700-parser-tools-spec-corrections.md`.

## Differential-testing helpers

- `tests/scripts/batch-compare.py DIR TOOL ARGS [;; ARGS ...]` — runs read-only commands
  over every file under DIR against the oracle and the build, reports differences.
- `tests/scripts/metadata-compare.sh` — the metadata runs above.
- `tests/scripts/edit-run/` — the editing library behind `s1kd-edit-oracle`'s command line
  (not in the solution; built by the scripts below), plus `applyb1` (apply with B1 reproduced).
- `tests/scripts/edit-compare.py [--modes …] [--house X.xsl] PATH…` — projection, model,
  normalised text and palette against the oracle.
- `tests/scripts/edit-commands-compare.py [--per-file N] [--seed S] PATH…` — random command
  batches derived from each file's blocks.
- `tests/scripts/edit-merge-compare.py [--cases N] FILE…` — random three-way text merges (diff
  hunks must be identical; merges classified same/B3/stricter/DIFF).
- `tests/scripts/edit-rebase-compare.py [--pairs N] PATH…` — two real single-command edits of
  one document merged with `EditRebase.Merge`.

## Render and PDF: decisions

- **Non-PDF input to pdfdiff/pdfdump: fixed, not reproduced.** The oracle dies with an unhandled
  `PdfDocumentFormatException` (stack trace, exit 134). This build reports
  `s1kd-<tool>: ERROR: Could not find the version header comment at the start of the document.`
  and exits 2, like the other input errors (`PdfToolSupport.IsLoadError`). That is the only
  deliberate deviation; `compare.py` shows it as the one difference.
- Reproduced quirks: blank-vs-blank pages report `verticalShiftPt` 40 and shift-compensated
  regions (pdf.md 7.2); the structural shift includes fuzzy pairs (8.3); `-q -f summary` prints
  nothing and `-q -f json -j` writes nothing (pdfdiff §5); `-p ≤ 0` = `-a`; `-x` beats `-s`;
  `-o -` is a file in render; a failed render leaves its (empty) output file; flags of a bundled
  render argument stay set before an unknown letter; the stylesheet is compiled trusted.
- `VerticalShiftPt` is `-(alignment / scale)`, which keeps the oracle's `-0` in JSON for an
  unshifted page (`"verticalShiftPt": -0`).
- `ToolIO` gained `OpenStdout()` (raw bytes; the host passes the process stdout, tests get a
  UTF-8 decoding adapter over the text writer) for `render`'s stdout output. Not disposed for stdout.
- Harness (`tools/run-examples.py`): `<DIR>` in a transcript is replaced by the run directory
  (render.md §9 defines it), `cmd` runs with an empty stdin, and PNGs under `expected-files` are
  compared decoded (size, colour type, pixels), as `specs/examples/pdfdiff/README.md` asks.

## Instance group (wave 3): decisions

- **Bugs reproduced for parity**: `-9` without `-a`/`-A` does nothing (§8.1); `-@` does not restore
  the instance's own metadata (§8.2); `-Q` leaves an object that is itself a container alone (§8.3);
  `-~` is unknown, `-2` only feeds `-H` (§8.4); `-4` empties `internalRefTargetType` on refs not
  targeting alts (§8.6); `-M` loses dangling `acronymTerm`s and merges id-less acronyms (§8.7);
  `-U`/`-K` substring containment (§8.13); `refapplic` never cleaned (§8.14); inconsistent message
  prefixes (§8.10). aspp: `conditionType` rules never match (cond looked up in the object), labels only
  for whole-value enumerations, unreadable inputs/tables leave exit 0, `-,` prints an error and exits 0.
  fmgen: outermost annotated ancestor decides applicability, TOC `tocEntry` keeps the original
  `applicRefId`, HIGH drops RFU text. flatten: `-u` dedupes inside inlined DMs; language upper-cased.
- **Crashes fixed with clean errors (deliberate deviations)**:
  - instance `-C` with the default `-X /` on a document with an XML declaration (oracle: unhandled
    exception, exit 134): the comment is inserted right after the declaration.
  - instance `-X` with a malformed or non-node-set expression (oracle: unhandled `XPathException`, exit
    134): `instance: ERROR: Invalid XPath expression: <xpath>`, exit 7, before any object is processed.
  - aspp unreadable `-G` / `.disptext` (oracle: crash): `aspp: ERROR: Could not read <file>: <reason>`, exit 2.
  - flatten simple mode with an unreadable input (oracle: crash): `flatten: ERROR: Could not read <file>: <reason>`,
    the file is skipped, exit 0.
  - fmgen unreadable `-F` file (oracle: unhandled `FileNotFoundException`): `s1kd-fmgen: ERROR: Could not read <file>: <reason>`, exit 2.
- **Searches** (`instance` §3.1/§4.7): candidates are sorted by name and the last (latest issue) is taken;
  `-R '*'` lists CIRs in name order. Equal to the oracle whenever its directory listing is in name order.
  `aspp -c` enumerates with the platform's file-name pattern (unsorted, like the oracle).
- `instance -D <type>` and `fmgen -D <TYPE>` print this build's own stylesheets (written from the prose;
  the oracle's are off limits and were never looked at).
- CIR resolution, alts flattening, acronym passes, `-Z` and empty-PM-entry removal run as XSLT identity
  transforms, as in the oracle: this is what makes `<a></a>` come out `<a />` and attributes precede
  namespace declarations on the rebuilt root (example 28).
- fmgen's `generate-id()` values (`ID0EA`, `ID0EBFBA`, …) come from running the built-in stylesheets with
  `XslCompiledTransform` over the (delete-filtered) `XmlDocument`; they match the oracle everywhere tested.

## Open questions

- `specs/questions/Q-400-instance-unknown-short-options.md` — cli.md §7.3 says instance ignores unknown short options; it rejects them (exit 7).
- `specs/questions/Q-401-instance-set-orig-default.md` — `-g` is not `-G -`; field splitting of `-G`.
- `specs/questions/Q-402-fmgen-copied-elements.md` — which fmgen output elements are source copies (namespace declarations).
## Wave 3 reference group (`tools/run-examples.py refs mvref syncrefs sns index icncatalog acronyms uom`)

98 passed, 1 failed (`icncatalog/04-undeclared-notation-crash`, deliberately: see below). xUnit:
`ReferenceToolsTests` replays the 42 cases whose `cmd` is a single command in-process, plus
targeted tests per tool. Code: `src/S1kdTools.Cli/Tools/{Refs,Mvref,Syncrefs,Sns,Index,IcnCatalog,Acronyms,Uom}Tool.cs`;
`src/S1kdTools.Core/XPathVariables.cs` (an `XsltContext` binding `$id` and `-J` prefixes for `refs -j`);
built-in data `src/S1kdTools.Core/Resources/uom/{uom,uomdisplay}.xml` (from `uom -,` / `uom -.`, byte-identical
dumps). The uom presets are tables in `UomTool` (uom.md §7). No stylesheet text is embedded: the acronyms
"stylesheets" are DOM code, and the one thing their XSLT pass does to a whole document (entities expanded,
CDATA as text, `<a></a>` → `<a />`, namespace declarations after attributes, redundant ones dropped) is
reproduced by running the root through an identity `XslCompiledTransform` written here.

Harness changes (shared `tools/run-examples.py`): a case's `stdin` file is fed as stdin (Q-500), and `<cwd>`
in a transcript is the run directory when `cmd` does not sed it in itself (Q-501).

### Decisions on documented bugs of the original

| tool | bug | decision |
|---|---|---|
| icncatalog | a notation the catalog does not declare (or declares with no ids) makes the DTD rebuild throw: unhandled exception, exit 134 (§4.4) | **fixed**: `s1kd-icncatalog: ERROR: Could not resolve ICN references in <path>: notation '<n>' has no public or system identifier in the ICN catalog.` (unless `-q`), the object is skipped, the run continues, exit **3** |
| icncatalog | (found by probing, not in the spec) an entity name built from a URI that is not an XML name (`\1` → `2-…`, `\0` → `3ICN…`) crashes the same way | **fixed** the same way (`… '<name>' is not a valid entity name.`, exit 3) |
| icncatalog | pattern entities named after the URI base name; content outside the root dropped; `s1kd-IcnCatalogTool` in the undefined-reference message; encoding echoed from the source | reproduced |
| refs | line numbers always 0; `-T` lists nothing; ICN entities not resolved; CSN items never matched to IPD items, `Item ` for CSN values | reproduced |
| mvref | `-l` with `-s` reads no list and updates nothing; without `-t` matching refs are stripped; `-d` registers every object of the directory | reproduced; also (observed) a target of the other kind (DM target for a PM ref) counts as no target, and every *readable* object is registered (`Registering …` printed) even without an address |
| syncrefs | 3.0 `reftp` copied twice; grouped mode drops `dmRef`/`pmRef`/`externalPubRef`; only the last element child of `content` is searched | reproduced |
| sns | untitled entries run together when printing; "hard link" copies | reproduced |
| index | end-of-text boundary quirk; unknown options ignored | reproduced |
| acronyms | Issue 3.0 renames lose attribute values (`acrotype=""`, `xrefid=""`); `-!` then `-D`/`-P` loses repeats; unknown options ignored | reproduced |
| uom | `s1kd-uom_DUPLICATE` wrappers left in the output; list lines not cut at TAB; unit attributes rewritten when a value cannot be converted | reproduced |

### Observed behaviour the specs do not state (worth a spec note)

- refs `-X` tags only element references (`dmRef`, `pmRef`, …), CSN items (owner) and hotspots; an ICN
  attribute reference is counted unmatched but not tagged. Matched hotspots are printed even with `-U`.
- refs where-used: `?` is a wildcard only in the *target* code (a reference's own `_???-??` does not match a
  real issue); `-w -` takes `-` as a literal code and does not read stdin.
- acronyms list mode: the normalised acronym carries its in-scope namespace declarations (it is an XSLT
  copy); a 4.x term/definition keeps its attributes (e.g. `id`), a 3.0 `acroterm`/`acrodef` keeps none; `-d`/`-t`
  use the text values. Markup targets only true text nodes (not CDATA, not text inside entity references).
- uom `-,` with requests keeps the newline after the root (`…</uom>\n` + the stdout newline).
- icncatalog's empty catalog template ends with a newline (`<icnCatalog />\n`).

## Open questions

- `specs/questions/Q-500-examples-stdin-file.md` — five cases carry a `stdin` file their `cmd` does not redirect.
- `specs/questions/Q-501-cwd-placeholder.md` — `<cwd>` in `icncatalog/08` (and neutralize, addicn) with no sed in `cmd`.

- `specs/questions/Q-700-parser-tools-spec-corrections.md` — appcheck/ref/neutralize/addicn behaviours where the oracle differs from the specs (we follow the oracle).
- `specs/questions/Q-300-render-12-stdin-redirect-missing.md` — render example 12's `cmd` has no `< a.fo`.
- `specs/questions/Q-001-examples-need-bash.md` — examples using bash-only syntax vs the
  dash-based harness.
- `specs/questions/Q-100-validate-xml-xsd-download.md` — the oracle fetches `xml.xsd` over the
  network when compiling an S1000D schema; we answer that one URL with our own small schema.
- `specs/questions/Q-101-upissue-modify-and-quiet.md` — upissue `-m`/`-q` and validate
  read-error behaviour the spec does not state (we follow the oracle).
- `specs/questions/Q-200-editing-quantity-unit.md` — the quantity chip's unit comes from the
  first value that has one (oracle), not the first value's (spec). Implemented as the oracle.
- `specs/questions/Q-201-editing-diff-whole-suffix.md` — `Diff`'s suffix back-off when the
  suffix is all of `a` (spec reads out of range). Implemented as the oracle.

## Known gaps / notes for the next wave

- ls: a missing `-7` list file gives `ls: ERROR: Could not read list file '<f>'.`, exit 1 (the
  oracle crashes with exit 134; the spec accepts any error).
- upissue: a failed write (a target inside a directory that does not exist, spec §4.9 bug)
  prints `Unhandled exception. <exception>` and returns 134 like the oracle's crash, without
  aborting the process.
- repcheck: a lookup value containing `'` is "not found" (the oracle crashes, spec §8.3);
  `-D` prints our own stylesheet (no byte parity expected, spec §7).
- validate/repcheck tool instances are shared through `ToolRegistry`; their caches are cleared
  at the start of each `Run`.
- `metadata -e CMD -F FMT` together: reproduced as observed (the command's output, then a
  newline; the format itself is not printed).
- `metadata -e` captures the child's stdout/stderr and copies them after it exits (so
  in-process tests see them); interleaving of a child's stdout and stderr is not preserved.
