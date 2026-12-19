# PROGRESS

Clean-room reimplementation of S1kdTools.Core and S1kdTools.Cli (MIT). Wave 1 = the
foundation. Build: `dotnet build S1kdTools.slnx` (0 errors, 0 code warnings; NuGet
prints NU1902/NU1903 advisories for `SixLabors.ImageSharp` and
`System.Security.Cryptography.Pkcs`, which come in transitively through FOP.Sharp).
Test: `dotnet test S1kdTools.slnx` — 125 tests, all passing.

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
| Tool infrastructure (`Tool`, `ToolIO`, `ToolRegistry`, message prefixes, list files, XML load/stdin, shell exec) | cli.md §4, §7, §8, §11 | done | CliTests | getopt-style cluster parser not written yet (first needed by appcheck/defaults/newdml/newpm/ref/upissue) |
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
| FoRenderer / RenderFormat | rendering.md | stub | GlueTests (enum) | `RenderFormat` values and `SerializeFo` done; `Render` (both) and `MergeFo` throw `NotImplementedException` |
| Editing | editing.md | stub | GlueTests | done: `EditProfile`, `EditStylesheet` factories (names, argument checks; compilation throws), `EditTemplateCatalogue` shape (members throw), `EditSession` history/undo/redo/labels/`Xml`, `EditRevision.Of`, `EditInsertOptions.ParentElement/LeafElement`. Throw `NotImplementedException`: stylesheet compilation (so projection and `EditSession.Model`), `EditProjection.Parse`, `EditInsertOptions.Decorate`, `EditCommands.Apply/Resolve`, `EditPalette.*`, `EditRebase.*`, `TextMerge.*`. No `Resources/editing/*.xsl` yet |
| Pdf (`S1kdTools.Pdf`) | pdf.md | not started | | |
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
| all other 34 | pending (exit 70) | — | — |

## Examples (`tools/run-examples.py cli metadata`)

18 passed, 4 failed:
- `cli/9-no-bundling`, `cli/10-no-attached-argument` — need the `ls` tool (pending).
- `metadata/07-set-from-file`, `metadata/10-errors` — pass when run with bash; the harness
  runs `cmd` with dash, which rejects `${PIPESTATUS[0]}` (Q-001).

## Differential-testing helpers

- `tests/scripts/batch-compare.py DIR TOOL ARGS [;; ARGS ...]` — runs read-only commands
  over every file under DIR against the oracle and the build, reports differences.
- `tests/scripts/metadata-compare.sh` — the metadata runs above.

## Open questions

- `specs/questions/Q-001-examples-need-bash.md` — examples using bash-only syntax vs the
  dash-based harness.

## Known gaps / notes for the next wave

- `ls` (needed by two cli examples) has no tool spec, only `specs/examples/ls`.
- No getopt-style option parser yet.
- `metadata -e CMD -F FMT` together: reproduced as observed (the command's output, then a
  newline; the format itself is not printed).
- `metadata -e` captures the child's stdout/stderr and copies them after it exits (so
  in-process tests see them); interleaving of a child's stdout and stderr is not preserved.
