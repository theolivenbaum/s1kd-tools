# PROGRESS

Clean-room reimplementation of S1kdTools.Core and S1kdTools.Cli (MIT). Wave 1 = the
foundation. Build: `dotnet build S1kdTools.slnx` (0 errors, 0 code warnings; NuGet
prints NU1902/NU1903 advisories for `SixLabors.ImageSharp` and
`System.Security.Cryptography.Pkcs`, which come in transitively through FOP.Sharp).
Test: `dotnet test S1kdTools.slnx` — 125 tests, all passing (wave-2 render branch: 193, all passing).
Test: `dotnet test S1kdTools.slnx` — 170 tests, all passing.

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
| Glue (`S1kdToolsGlue`, provider attribute) | public-api.md §2 | done | GlueTests | Editing/BREX/Rendering members delegate to the stubs below |
| BrexCheck | brexcheck.md | partial | GlueTests | `DefaultBrexDmc`, `LoadDefaultBrex`, `BrexSeverityLevels`, `BrexModule` done; every `Check` overload and so `CheckDefault` throw `NotImplementedException` |
| FoRenderer / RenderFormat | rendering.md | done (wave 2, render) | FoRendererTests | `Render` (stream and string), all four formats, `fontDirs` (missing dirs ignored), `native`, `resources` forwarded to FOP.Sharp's `ResourceResolvers.FromDelegate` (no temp files), `MergeFo` (§3), `SerializeFo` now a plain `XmlWriter` (UTF-8, no BOM) as §4.1 says |
| BrexCheck | brexcheck.md | done | BrexCheckTests, GlueTests | all `Check` overloads and `CheckDefault` (`BrexCheckRules.cs`): structure rules (4.x and 3.0 names, `rulesContext`), values (range/pattern/single), SNS (normal/strict/unstrict), notations, severity levels, report format. `Check(doc, brex, opts, out r)` records path `-` for both, per spec (the wave-1 stub used `BaseURI`) |
| FoRenderer / RenderFormat | rendering.md | stub | GlueTests (enum) | `RenderFormat` values and `SerializeFo` done; `Render` (both) and `MergeFo` throw `NotImplementedException` |
| Editing | editing.md | stub | GlueTests | done: `EditProfile`, `EditStylesheet` factories (names, argument checks; compilation throws), `EditTemplateCatalogue` shape (members throw), `EditSession` history/undo/redo/labels/`Xml`, `EditRevision.Of`, `EditInsertOptions.ParentElement/LeafElement`. Throw `NotImplementedException`: stylesheet compilation (so projection and `EditSession.Model`), `EditProjection.Parse`, `EditInsertOptions.Decorate`, `EditCommands.Apply/Resolve`, `EditPalette.*`, `EditRebase.*`, `TextMerge.*`. No `Resources/editing/*.xsl` yet |
| Pdf (`S1kdTools.Pdf`) | pdf.md | done (wave 2, render) | PdfLibraryTests | model + `Rect`, `PdfExtractor` (PdfPig 0.1.15), `StyleAnalyser` facts, `InkRaster`, `InkDiff` (+ PNGs), `StructureDiff`, `StyleDelta`, `PdfComparer`, `MarkdownReport`, `JsonReport`, `PngWriter`; public surface as pdf.md §14. All thresholds, weights, dpi and rounding as specified; every documented quirk reproduced (see the render/PDF notes below) |
| Instance | instance.md | not started | | |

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

## Examples (`tools/run-examples.py cli metadata ls brexcheck validate repcheck upissue`)

69 passed, 0 failed (the harness runs `cmd` with bash, Q-001). The harness now runs each case
at `<scratch>/examples/<tool>/<case>` beside a `<scratch>/s1000d` link to `specs/s1000d`, so
the schema paths captured relative to `specs/examples/<tool>/<case>` (validate 03, 09, 10, 11)
resolve. `CheckToolsTests.ReplaysExample` also replays in-process every ls, brexcheck,
validate, repcheck and upissue case whose `cmd` is one plain `s1kd <tool> ...` command.

Wave 2 render/PDF (`tools/run-examples.py render pdfdiff pdfdump`): 89 passed, 1 failed —
`render/12-fo-html-stdin-to-stdout`, whose `cmd` lacks the `< a.fo` its transcript was captured
with (Q-300; identical to the oracle through `compare.py --stdin a.fo`).

## Differential-testing helpers

- `tests/scripts/batch-compare.py DIR TOOL ARGS [;; ARGS ...]` — runs read-only commands
  over every file under DIR against the oracle and the build, reports differences.
- `tests/scripts/metadata-compare.sh` — the metadata runs above.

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

## Open questions

- `specs/questions/Q-300-render-12-stdin-redirect-missing.md` — render example 12's `cmd` has no `< a.fo`.
- `specs/questions/Q-001-examples-need-bash.md` — examples using bash-only syntax vs the
  dash-based harness.
- `specs/questions/Q-100-validate-xml-xsd-download.md` — the oracle fetches `xml.xsd` over the
  network when compiling an S1000D schema; we answer that one URL with our own small schema.
- `specs/questions/Q-101-upissue-modify-and-quiet.md` — upissue `-m`/`-q` and validate
  read-error behaviour the spec does not state (we follow the oracle).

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
