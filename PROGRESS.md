# PROGRESS

Clean-room reimplementation of **S1kdTools.Core** (library) and **S1kdTools.Cli** (the `s1kd`
program), MIT, net11.0 (Interfaces and Schemas: net8.0), written from `specs/` and by differential testing against the oracle.
Status: **all 35 tools and every library area are implemented**; this file is the final status.

## Numbers

| check | command | result |
|---|---|---|
| build | `dotnet build S1kdTools.slnx` | 0 errors, 0 warnings (.NET 11 SDK) |
| unit tests | `dotnet test S1kdTools.slnx` | 1 509 passed, 0 failed, 0 skipped with the official material present (`specs/s1000d/spec`; measured before the move to X-Ray.Pdf, which added 17 tests); material absent (`S1KD_SPECS=<empty dir>`): 1 415 passed, 27 skipped (the official tests), 0 failed. Of these, 403 run on an `InMemoryFileSystem` (`InMemoryTests`: every simple example transcript and the host operations) and `IndependenceTests` scans Core for ambient state. The example replays skip a case with a `DEVIATION` file or listed in `tests/S1kdTools.Tests/deliberate-deviations.txt`; the editing example tests compare a listed case up to narrowed insert options and every other case exactly |
| examples | `tools/run-examples.py` | 534 passed, 0 failed, 12 deliberate deviations (`DEVIATION` files), 127 listed deviations (7 appcheck cases this wave: their sample objects fail the embedded schema) — cases that differ on purpose because of the S1000D-conformance fixes, to be marked `DEVIATION`, listed with reason and finding in `review/DEVIATIONS-TO-MARK.md` and `deliberate-deviations.txt` (a listed case that matched the oracle would be reported `STALE` and fail); plus 35 editing cases listed the same way (insert options narrowed, F14) |
| parity sweep | `tests/scripts/parity-sweep.py` | 19 887 runs over all 35 tools: 17 302 identical, 11 recorded deviations, 2 574 differences, every one classified as a deliberate deviation (see "Parity sweep"); unchanged by the options wave (validate's 1 185 now validate against the embedded schemas where the oracle reports them unavailable) |
| official sweep | `tests/scripts/official-sweep.py` | 16 168 runs: 13 960 identical, 2 208 different, every one a deliberate deviation (see "Official sweep") |
| editing insert validity | `tests/scripts/edit-insert-validity.py` (Bike 6/7 proced/descript/fault/crew modules) | with no environment configuration (embedded schemas): 116 modules, 10 888 options offered, 0 of 2 348 distinct inserts make a valid module invalid; fallback rules alone (an object whose schema is not available): 45 of 2 366 (22 combinations; see "Known gaps") |
| packages | `dotnet pack -c Release` | Interfaces (27 KB), Schemas (529 KB; licence file `NOTICE.md`), Core (695 KB, depends on Interfaces, Schemas, FOP.Sharp, X-Ray.Pdf), Cli (172 MB, a .NET tool, command `s1kd`; nearly all of it SkiaSharp's native libraries and their Windows .pdb files, which come with FOP.Sharp), Editor.Server (30 KB): all succeed, each with a README |
| Editor.Server | builds against this Core | yes, updated to the options API (`EditorOptions.Tools`) |

## Status by tool and area

"Examples" counts `specs/examples/<tool>/*`: cases equal to the oracle / all cases (the rest are deliberate
deviations, marked `DEVIATION` or listed in `deliberate-deviations.txt`; none fails). "Differential
coverage" summarises what was compared with the oracle: the final sweep (below) plus the
targeted probes run while each tool was written.

| tool / area | status | examples | differential coverage | deliberate deviations |
|---|---|---|---|---|
| CLI host (dispatch, help, `--version`, multi-call `s1kd-<tool>`) | done | cli 11/11 | help/version/unknown-tool probes | — |
| acronyms | done | 13/13 | sweep: list `-x`, markup `-m`, `-m -D`, `-P` over all samples; CDATA/entity-run probes; interactive probes | a term in entity text that starts a run is marked up (oracle crashes) |
| addicn | done | 6/6 | sweep over all samples; cluster/option probes | ICN name that is not an XML name: clean error (oracle crashes) |
| appcheck | done | 7/22 (15 deliberate deviations: 8 + 7 whose sample objects fail the embedded schema) | sweep `-x`, `-a -x`, `-t -x` over all samples; ~45 probes (ACT/CCT/PCT, `-~`, ranges, `valuePattern`, verbosity) | — |
| aspp | done | 17/17 | sweep `-g`, `-p`, `-t`; earlier 1 070 runs incl. `-c`, `-D`, `-F`, 3.0 probes | unreadable `-G`/`.disptext`: clean error |
| brexcheck | done | 7/13 (6 deliberate deviations) | sweep 3 sets over all samples (earlier 4 sets, 1 576 runs); Bike 4.2–7 with -B -c -n | XPath 2.0 only for/let/some/every |
| defaults | done | 27/30 (3 deliberate deviations) | sweep `-i`, `-i -t`, `-i -s`, `-J`; 45 earlier probes | `.dmtypes` 923 and Chap 8.4.1 names (F05/F06) |
| dmrl | done | 11/15 (4 deliberate deviations) | sweep `-s` on the sample DMLs; execution equals running each command with the oracle | no state carried between entries (Q-601) |
| flatten | done | 17/17 | sweep default, `-c`, `-x -u` on the sample PMs; `-d`/`-I`/`-r` probes | unreadable input in simple mode: error, skipped; learn codes and DME references resolved |
| fmgen | done | 25/26 (1 deliberate deviation) | sweep `-t TOC`, `-t HIGH`; every built-in type and every front-matter DM of the datasets (53 runs) | unreadable `-F`: clean error; `-D` prints this build's stylesheet; LOEP/TSR/change record: "not supported" error, exit 3 (F16/F25); TOC/TITLE schema-valid: renamed entry annotations, no empty entries, one `issueInfo`, an inlined pm as a plain `tocEntry` (nested TOC) |
| icncatalog | done | 8/9 (1 deliberate deviation) | sweep default and `-m pdf`; PUBLIC notations, back-references, invalid regex probes | undeclared notation / invalid entity name: error, object skipped, exit 3 (oracle crashes) |
| index | done | 9/9 | sweep default, `-i`, `-D` with a flags file; earlier 1 000 runs | — |
| instance | done | 52/53 (1 deliberate deviation) | sweep 3 sets; earlier ≈ 2 330 runs over all datasets + 37 issue-3.0 probes | `-C` after an XML declaration; malformed `-X` is exit 7; `-D` prints this build's stylesheet |
| ls | done | 1/1 | sweep `-r`, `-l -r`, `-o -r`, `-N -i -r`, `-0` | missing `-7` list: error exit 1 (oracle crashes); DME/PME are DMs/PMs |
| metadata | done | 11/11 | sweep 3 sets; `tests/scripts/metadata-compare.sh` (all 72 keys, edits) | — |
| mvref | done | 10/10 | sweep `-v -s … -t … -d .` over s1000d-spec; earlier per-module batch | — |
| neutralize | done | 9/9 | sweep default, `-n`, `-D` over all samples; probe documents × 4 option sets | — |
| newcom | done | 13/21 (8 deliberate deviations) | sweep 2 cases; earlier issue 2.0–4.0 probes | — |
| newddn | done | 11/17 (6 deliberate deviations) | sweep 1 case; earlier probes | — |
| newdm | done | 24/65 (41 deliberate deviations) | sweep 4 cases; ~110 earlier probes | learn code to ≤ 3.0: clean error (exit 134 kept); `-@ ""`: clean error; `.dmtypes` 923 and Chap 8.4.1 names (F05/F06); maintained SNS corrected (F09); learning/ACT/CCT templates (F11); down-issue values carried (F12); Issue 7 BREX S1000D-J (F5); responsible-partner warning (F18) |
| newdml | done | 12/22 (10 deliberate deviations) | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newimf | done | 11/18 (7 deliberate deviations) | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newpm | done | 15/24 (9 deliberate deviations) | sweep 2 cases; earlier probes | write failure: clean error (exit 134 kept) |
| newsmc | done | 13/17 (4 deliberate deviations) | sweep 1 case; earlier probes | write failure: clean error (exit 134 kept) |
| newupf | done | 14/15 (1 deliberate deviation) | sweep 3 runs on fossig modules; earlier probes (identical/swapped inputs, control indicators) | `'` in an identifying value works; write/read failures: clean error |
| pdfdiff | done | 42/42 | sweep: 4 comparisons of oracle-rendered demo PDFs (text, json, `-a`); earlier demo and editor-CSDB runs | non-PDF and password-protected input: clean error; PDFs that are not FO output, see below |
| pdfdump | done | 28/28 | sweep 3 runs (`-J`, `-p`); earlier 30 editor-CSDB renders | non-PDF and password-protected input: clean error; PDFs that are not FO output, see below |
| ref | done | 19/21 (2 deliberate deviations) | sweep 4 sets over all samples; 72 code-suffix probes, DME downgrades; earlier ~50 probes | SMC/SME and learn-code references to ≤ 3.0: clean error exit 2; `URN:` with options; `-r` from stdin read once |
| refs | done | 23/30 (7 deliberate deviations) | sweep default, `-x -a`, `-i -f`; earlier ≈ 3 300 runs, where-used probes | real line numbers; ICN entity files; `-R -s` ICNs once |
| render | done | 21/21 | sweep text/md/html with the three demo stylesheets; PDFs via pdfdiff (parity 100) | — |
| repcheck | done | 10/10 | sweep default, `-A`, `-L` over s1000d-spec; earlier 1 950 runs | `'` in a lookup value is "not found"; `-D` prints this build's stylesheet |
| sns | done | 8/8 | sweep `-p`; earlier `-n -d`, `-s`, `-m` | — |
| syncrefs | done | 7/7 | sweep default and `-d` over all samples | — |
| uom | done | 12/13 (1 deliberate deviation) | sweep `-s SI`, `-s US -d`, `-p SI`; dump probes | built-in formulas corrected (F07); presets convert the matching difference units |
| upissue | done | 8/12 (4 deliberate deviations) | sweep `-d -5`, `-d -5 -i` over all samples and a whole-CSDB `-f` run; earlier 11 sets | issue types per Chap 3.9.5.1; DDN/COM refused; old ICN issue width; UPF QA namespaces |
| validate | done | 3/11 (8 deliberate deviations) | sweep 3 sets over all samples; Bike 4.2/5.0/6/7 (436 objects) against mirrored official schemas: all valid but one 4.2 IMF with a mis-cased schema URL | `xml.xsd` answered locally (Q-100); the internal DTD subset is parsed (F13, B1); an unavailable schema is an error (B3); S1000D schema URLs answered by the embedded schemas |
| Core: XmlUtils, Csdb, LineInfo, resources, Icn, EXSLT | done | — | serialiser probes (DOCTYPE, entities, CDATA, latin-1) | — |
| Core: Applicability, Metadata, BrexCheck | done | — | through the tools above | — |
| Core: Instance, Aspp, FrontMatter, Neutralizer | done | instance-library 10/10 | through the tools above | — |
| Core: Creation (templates, defaults, down-issue) | done | — | through the creation tools | — |
| Core: FoRenderer, Pdf | done | — | through render/pdfdiff/pdfdump | — |
| Core: Editing (projection, commands, session, palette, merge, rebase) | done | editing 7/7 (+ 24 projection, 80 command, 19 merge cases in `EditingExampleTests`) | `s1kd-edit-oracle`: 1 592/1 592 projections over datasets, 1 096/1 096 others, 2 801 random commands, 275/275 rebases | B1, B3, B4, B5 and REVIEW-data F14 (insert options fit the schema) fixed (below) |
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

**After the S1000D-conformance wave** (the table above is the state before it): 19 887 runs, 17 310
identical, 11 recorded deviations, 2 566 batch differences. The six new recorded deviations are marked
`dev(...)` in the script: newdm/newpm/newdml/newsmc `-N` reference the Issue 7 default BREX S1000D-J
(REVIEW-rules F5), newupf refuses two inputs that are not CIRs (F17). The batch differences were each
re-run and classified (a script that normalises or re-runs each difference against the explanation):

| tool | different | cause (deliberate deviation) |
|---|---|---|
| brexcheck | 980 | the built-in default BREX is the patched issue (F 002-00 etc., REVIEW-data F02/F03): with the oracle given the same module (`-b`, or the module beside the objects for `-l`), the reports are identical, apart from 7 runs with S1000D notation rules (F9/F10) |
| validate | 1 185 | the sample sets cite schemas by S1000D URL: the oracle reports them unavailable; this build validates against the embedded official schemas (this wave; before: an unavailable schema is an error, REVIEW-samples B3) |
| refs | 401 | real source line numbers (B13); the declared ICN entity file (B14) |

No difference was left unexplained.

**Final** (after fix-data, fix-editing and the nested-TOC decision): 19 887 runs, 17 302 identical,
11 recorded deviations, 2 574 batch/compare differences — the three groups above unchanged (980, 1 185,
401) and 8 new ones, each read and classified: newdm (3), newpm (1): the responsible-partner warning on
stderr (F18) and, at 2.2/3.0, the values the down-issue now carries (F12; the 4.1 case only the warning);
newcom `-$ 3.0` (1): the carried values (F12); defaults `-i`, `-i -t`, `-i -s` (3): the `.dmtypes` they
write has the Chap 8.4.1 info names (F05/F06). No difference is left unexplained.

Differences found by the sweep and fixed in this pass: neutralize wrote `<dc:title></dc:title>` and
`<dc:subject></dc:subject>` for a PM without a title (the oracle: `<dc:title />`). The Q-502/Q-700
answers needed four code changes, each verified by the probes in the sweep: ref downgrades `DME-`
references at ≤ 3.0 instead of failing; ref's issue/in-work and language matching from a code (an
issue may contain `_`, an in-work part `-`; a failed language match warns for comments and SCORM
packages only); acronyms markup scans CDATA and the first node of each run of character data.

## Official S1000D material tests

A permanent test layer over the material the S1000D organisation ships with Issues 4.2, 5.0, 6 and 7
(Bike sample data sets, XML Schema Packages, default BREX, Example SNS, Unit of Measure, front-matter
samples, specification text). The material is copyright the S1000D organisation and is **never
committed**: tests and sweep read it at run time and skip when it is absent. Expectations are invariants,
counts and comparisons computed at run time — no copies or snapshots of the material or of outputs.

**Where the material is looked for** (first match wins; a candidate counts only if it holds
`text/S1000D_Issue_7.txt`, so an older zipped copy is skipped):

1. `$S1KD_SPECS` — when set, the only place looked at (point it at an empty directory to check the
   material-absent path);
2. `specs/s1000d/spec` under the repository root;
3. `specs/s1000d/spec-unpacked` under the repository root;
4. `/home/user/s1kd-specs` (a clone of the private specs repository, stored unpacked).

Within an issue, each part is found by content (the folder with "Bike" in its path holding the most data
modules, the `xml_schema_flat` folder holding `descript.xsd`, `DMC-S1000D-?-04-10-0301-00A-022A-D_*`,
`S1000DUnits.xml`, …); patches and data dictionaries are never used, except that the default BREX the
tools are compared with is the official copy of the built-in (latest patched) module, which for 4.2, 5.0
and 6 is in a patch package (`OfficialIssue.DefaultBrex`; the issue's own module is `BaseDefaultBrex`).

**How to run**

```
dotnet test S1kdTools.slnx                                   # includes tests/S1kdTools.Tests/Official
dotnet test S1kdTools.slnx --filter "FullyQualifiedName~Official"
S1KD_SPECS=/path/to/empty dotnet test S1kdTools.slnx         # material absent: every official test skips
tests/scripts/official-sweep.py [-j N] [--issues 7] [--only fmgen,instance]   # differential sweep
```

**What the tests assert** (`tests/S1kdTools.Tests/Official/`, 31 test methods, most a theory per issue; none skipped):

| area | assertion |
|---|---|
| locator | env var authoritative; `spec` before `spec-unpacked`; marker required; every part of each issue found |
| validate | every Bike object and front-matter sample, as shipped (DOCTYPE and internal subset included, which the tool now parses), gets the same verdict, the same multiset of XSD error messages, of warning messages and the same dangling IDREFs as the .NET validator run directly with the internal subset processed (its "unparsed entity" quirk dropped and the xlink-default event a warning, as the tool does); an object with a DOCTYPE validates; objects the set ships invalid are listed |
| brexcheck | the built-in default BREX F/G/H/J is byte-identical to the official copy of the same (patched) issue and is the one chosen for the issue's objects; `-B -c` and referenced-BREX (`-d .`) reports agree rule by rule (violations and xpathErrors) with a direct XPath 1.0 evaluation (flag-0 value lists per F11; rules with XPath 2.0 binding expressions, which the tool evaluates, are set apart) |
| refs | no reference reported unmatched (`-u -i`) names an object present in the set; every matched reference names an existing file; `-x` well-formed |
| ls | every object listed under its kind (`-D -P -L -X -G -M -U`; `DME-`/`PME-` under `-D`/`-P`), everything listed by something |
| metadata | every file read without error; `code` equals the code computed from the identification; file names checked against contents (reported) |
| instance | every data module × every PCT product: well-formed; no schema error other than a required group emptied because the data annotates its only child (reported) |
| appcheck | `-x`, `-a -x`, `-t -x` over the set: report well-formed, one entry per object, exit status matches |
| flatten | every Bike PM inlines exactly the data modules of the set its references name, learn-code references included (`-p` well-formed too) |
| fmgen | every type on every flattened Bike PM: well-formed, and TITLE/TOC/LOEDM/HIGH produce the structure the official front-matter samples of that type have; the set's front-matter modules regenerated from the EPWG1 PM are strictly schema-valid at 4.2–7 (no filter); the TOC of the LOAP PM with inlined pms has no nested TOC, lists each inlined publication as a titled entry with its data modules in order, and regenerates as a schema-valid module |
| sns | the system breakdown of each Example SNS document (PDF, read with pdfdump) printed by `sns -p` is exactly the document's list; the Generic maintained SNS's system titles appear in the Issue 7 text |
| uom | built-in conversions evaluated against the official dictionary (`S1000DUnits.xml`): at least 80% agree, the rest reported; the pairs fixed by F07 (cm4/in4, lbf/ft/lbf/in, per-degree and difference temperatures, mg/tonUS) equal the dictionary exactly; `-s SI`, `-s US -d`, `-p SI` over every data module well-formed |
| creation | for each issue, every newdm template (techrep refused where the issue has no techrep.xsd) and newpm/newcom/newddn/newdml/newimf/newsmc/newupf objects validate against that issue's official schema, apart from empty required containers of skeletons (reported); strictly, at 3.0–7, every template is valid except exactly the documented skeletons (container, prdcrossreftable, frontmatter, comrep, techrep, CCT at 3.0/4.0), and newpm/newdml/newsmc without objects are only placeholder-invalid; newupf is given two issues of a CIR made at run time (a comrep skeleton with a tool repository, the target adding a tool) |
| tool state | a second in-process run on a shared tool instance does not inherit the first run's options; every registered tool leaves its shared instance untouched (no official material needed) |

Two .NET validator quirks are set apart everywhere (`OfficialSupport.IsValidatorQuirk`): every
`xs:ENTITY` attribute naming a declared NDATA entity gives "Reference to an unparsed entity", and a
schema-defaulted `xlink:` attribute cannot be added to an object that does not declare the xlink prefix.

**Current results** (material present): 885 passed, 0 failed, 7 skipped in `dotnet test S1kdTools.slnx`
(79 official cases passed; the skips are the known defects below). Material absent
(`S1KD_SPECS=<empty dir>`): 808 passed, 27 skipped, 0 failed. After the conformance wave: 987 passed,
0 failed, 4 skipped (known defects 3, 4, 6, 7); material absent: 904 passed, 26 skipped. **Final** (after
fix-data, fix-editing and the nested-TOC decision): 1 104 passed, 0 failed, 0 skipped; material absent:
993 passed, 27 skipped, 0 failed.

Observed in the data (reported, not failures): the shipped objects are schema-valid except the 6/7
`DMC-S1000DBIKE-…-320A` IMF/UPF objects (xlink quirk only) and two 5.0 front-matter samples
(`DMC-X4-…-008A`, `…-00TA`: `description` where `frontMatter` is required); two front-matter samples cite
`…/pm.xsd ` (trailing space) and `xml_schema_flat\descript.xsd`; default BREX violations: 5.0 one object
(2), 7 ten objects (18, plus 3 xpathErrors), 4.2 and 6 none.
After the conformance wave (validate as shipped, patched default BREX, XPath 2.0 rules evaluated): validate
calls 2 objects of 5.0 and 2 of 6 invalid, every other object valid (the xlink-default event is a warning);
default BREX `-B -c` violations: 4.2 29 objects (29, the patched module's issue-type rule), 5.0 one
object (3), 6 two objects (2), 7 ten objects (18), and no xpathErrors in any issue.

**Known defects found** (each was a skipped test whose reason started "known defect:"; all are now fixed
or narrowed to a documented exception, and no official test is skipped):

1. *Fixed.* Tool instances kept parsed options across `Run` calls (flatten, fmgen, instance, refs, aspp, uom,
   appcheck, …) and `ToolRegistry.Find` shares one instance per tool, so a second in-process run inherited
   the first's options. Now `Tool.Run` executes every run on a fresh instance (`Tool.Execute` is the
   tools' entry point), whoever holds the instance (`ToolInstanceStateTests`, over every tool).
2. *Fixed* (fix-codes, REVIEW-rules F2). flatten did not resolve data module references carrying a learn
   code (5 per Bike EPWG1 PM). Oracle identical.
3. *Fixed* (fix-data, deliberate). fmgen: built-in TITLE wrote a second `issueInfo` (from a copyright
   reference) in `frontMatterTitlePage` (invalid in 4.2/5.0); built-in TOC for the 4.2 PM wrote empty
   `tocEntry`s and dangling `applicRefId`s. Oracle identical. `Fmgen_RegeneratedFrontMatter_IsStrictlyValid`
   runs at 4.2–7.
4. *Fixed* (deliberate). fmgen `-t TOC` on a flattened PM with an inlined `pm` copied the `pm` element into
   the `tocEntry`. fix-data restored the oracle's shape (a nested TOC inside the entry), which the
   frontmatter schema does not allow either; by the coordinator's decision the inlined publication is now
   a plain `tocEntry` with its title and entries (deliberate deviation "fmgen, nested TOC").
   `Fmgen_Toc_OfAFlattenedPmWithAnInlinedPm_IsSchemaValid` runs at 4.2–7.
5. *Fixed* (fix-codes, REVIEW-samples B12). ls listed `DME-` (extended-code) data modules as non-S1000D
   files. Oracle identical.
6. *Fixed* (fix-data, F07, deliberate). Built-in `.uom` data: cm4↔in4 off by a factor of 10, lbf/ft↔lbf/in
   inverted, inverse (`1/degC`…) and difference (`ddegC`…) temperatures converted with offsets. Oracle
   identical. `Uom_BuiltInConversion_EqualsTheOfficialDictionary` runs.
7. *Narrowed* (fix-data, F11). newdm templates appliccrossreftable, condcrossreftable (4.1–7) and learning
   now hold the schema minimum and validate; the rest stay a documented exception (see "Known gaps"),
   asserted exactly by `Newdm_EveryTemplate_IsStrictlyValid` (3.0–7) and
   `ObjectsWithoutEntries_AreTheDocumentedInvalidSkeletons`. (newupf is given a real change; without
   changes it refuses, REVIEW-rules F17.)

Also noted: `metadata -n code` of an IMF is its BREX's DM code (the `code` key has no IMF case, as
specified; oracle identical).

**Official sweep** (`tests/scripts/official-sweep.py`, all four issues, ≈ 35 min at `-j 12`): it copies
each Bike set to `/tmp/cleanroom/official-sweep/<issue>/` (plus a copy with the issue's flat schemas
beside the objects, a DOCTYPE-less copy, PMs flattened by the oracle, and BREX modules built from the
Example SNS PDFs), then runs read-only tools through `batch-compare.py` and writing tools through
`tools/compare.py`. It reads the material from the same locations and exits 0 with a message when there is
none. Result: **16 168 runs, 16 164 identical, 4 different** — all four the fmgen `-t TOC` difference on
the flattened `LOAP0`/`LOAP1` PM (known defect 4 above, one per issue).

After the S1000D-conformance wave (`-j 6`, ≈ 45 min on 4 cores): **16 168 runs, 14 037 identical, 2 131
different**. Every difference was re-run and classified; 2 127 are deliberate deviations, the other 4 are
still the fmgen TOC runs of known defect 4 (since fixed, see **Final** below):

| tool | different | cause |
|---|---|---|
| refs | 881 | real source line numbers (B13); the declared ICN entity file is matched (B14) — in 3 runs (7, `…-040A-A_011`) the declared `…0406-001-01.PNG` is not in the set, so the reference is unmatched where the oracle matched the `.SVG` |
| validate | 838 | the internal DTD subset is parsed, objects with a DOCTYPE validate (F13, B1): 812; the xlink-default event is a warning (B2): 22; an unavailable schema (IMF schema not in the package) is an error (B3): 4 |
| brexcheck | 327 | 4.2/5.0/6: the patched built-in default BREX (F02/F03; identical once the oracle is given the same module); S1000D notation rules (F9/F10); 7: a module already in the layered chain is not applied twice (F13), XPath 2.0 binding rules evaluated (F14), notation rules |
| newdm, newpm, newcom, newddn, newdml, newsmc | 26 | Issue 7 objects reference S1000D-J (F5) |
| repcheck | 22 | the new CIR reference types (functional/physical area, …; F15, C1) |
| ls | 12 | `DME-` files are data modules (B12) |
| flatten | 12 | learn-code references resolved (F2) |
| appcheck | 8 | a property the product/combination does not assign makes its assert true (B10; the 930A module asserts `type`, which no PCT product assigns) |
| fmgen | 4 | known defect 4 (at that point not a deviation; since fixed) |
| upissue | 1 | a DDN is refused (F20) |

**Final** (after fix-data, fix-editing and the nested-TOC decision; `-j 6`): **16 168 runs, 13 960
identical, 2 208 different**, every one a deliberate deviation. The groups above are unchanged in number
(brexcheck 327, validate 838, refs 881, repcheck 22, ls 12, flatten 12, appcheck 8, upissue 1); the
creation and fmgen groups changed, each run re-run and classified (`newdm`/`newpm`/… pairs re-run with both
programs and every differing line attributed; fmgen outputs diffed after formatting):

| tool | different | cause (deliberate deviation) |
|---|---|---|
| newdm | 84 | the responsible-partner warning on stderr (F18): 21 templates × 4 issues (the 22nd, `techrep`, is refused by both at 4.2–7); at 7 also S1000D-J (F5); appliccrossreftable, condcrossreftable and learning hold the schema minimum (F11): 3 × 4 |
| newpm, newsmc | 8 | F18 warning; at 7 also S1000D-J (F5) |
| newcom, newddn, newdml | 3 | Issue 7 only: S1000D-J (F5) |
| fmgen | 12 | TITLE: one `issueInfo` on the title page (7 runs: the three EPWG1 PMs of 4.2 and 5.0, 4.2 LOAP1); TOC of the 4.2 Bike EPWG1: renamed entry annotations, no empty entries (1); TOC of the LOAP PM with inlined pms: one TOC, inlined publications as plain entries (nested TOC; 4, one per issue) |

| tool | runs | identical | | tool | runs | identical |
|---|---|---|---|---|---|---|
| acronyms | 804 | 804 | | metadata | 1 320 | 1 320 |
| appcheck | 1 206 | 1 206 | | neutralize | 880 | 880 |
| aspp | 804 | 804 | | newdm (every template × issue) | 88 | 88 |
| brexcheck | 1 760 | 1 760 | | newpm/newcom/newddn/newdml/newimf/newsmc | 24 | 24 |
| flatten | 64 | 64 | | pdfdump (Example SNS PDFs) | 144 | 144 |
| fmgen | 160 | 156 | | refs | 1 760 | 1 760 |
| icncatalog | 440 | 440 | | repcheck | 804 | 804 |
| index | 402 | 402 | | sns | 72 | 72 |
| instance (every product + `-A -6`) | 1 608 | 1 608 | | syncrefs | 402 | 402 |
| ls | 20 | 20 | | uom | 1 206 | 1 206 |
| upissue | 440 | 440 | | validate (raw + DOCTYPE-less) | 1 760 | 1 760 |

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
- Front matter S1000D defines but fmgen cannot generate (review data F16, rules F25, samples C2):
  a DM with info code 00R (LOEP: needs page numbers), 008 (TSR) or 00T (change record) and no
  `.fmtypes` entry, or `-t LOEP|TSR|CR` without `-x`, gives `s1kd-fmgen: ERROR: [<dm>: ]Front matter
  type LOEP (list of effective pages, info code 00R) is not supported: <reason>.` (also at `-v`;
  silent with `-q`), the run continues with the other DMs and exits 3. The oracle wrote nothing and
  exited 0 for such a DM, and said "Unknown front matter type" for `-t LOEP`. Chap 3.9.5.2.16 §1 /
  Chap 6.2.3.1 §1 (the Front matter Schema covers TITLE, TOC, LOEP, LOEDM, HIGH; the rest of the
  front matter is descriptive), Chap 8.4.1 (008, 00R, 00T).
- TOC of a flattened PM with an inlined `pm` (deliberate, nested TOC; coordinator decision): the oracle
  writes a whole TOC (`content` with its annotations, issue, `frontMatter` and entries) inside the
  `tocEntry`, which the frontmatter schema of 4.2–7 does not allow (`tocEntry` holds `title?` then
  `dmRef`/`pmRef`/`externalPubRef`/`tocEntry`; Issue 7 Chap 3.9.5.2.16 Para 2.3.2.3.2: the hierarchy is
  built "by only using the elements <title> and <tocEntry>"). Now the inlined publication is one
  plain `tocEntry` titled with its `pmTitle`, holding its entries in their order; its `pmStatus/applic`
  becomes that entry's annotation and its `referencedApplicGroup` annotations join the TOC's (an
  inlined publication with nothing to list gives no entry). The Bike LOAP0/LOAP1 TOCs regenerate as
  schema-valid modules at 4.2, 5.0, 6 and 7 (`Fmgen_Toc_OfAFlattenedPmWithAnInlinedPm_IsSchemaValid`;
  unit test `FmgenTocOfInlinedPublication`). No captured example has an inlined pm.
- TOC (deliberate, schema validity at 4.2–7): a `tocEntry`'s `applicRefId` is renamed to the id the
  referencedApplicGroup entry gets (the oracle copies the old, now dangling id; example
  `fmgen/07-type-TOC` differs); an entry left with nothing to list after deleted DMs are dropped
  gives no `tocEntry` (the oracle writes an empty, invalid one — 4.2 Bike EPWG1).
- TITLE (deliberate): the title page takes `pmTitle`, `shortPmTitle`, `pmCode`, `issueInfo`,
  `issueDate`, `security`, `derivativeClassification`, `dataRestrictions` and
  `responsiblePartnerCompany` from their own places in the PM's ident/status section, not from
  any descendant; the oracle also copied the `issueInfo` of a copyright `dmRef` inside
  `dataRestrictions`, giving two `issueInfo` (invalid; 4.2 and 5.0 Bike EPWG1).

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
- Built-in `.dmtypes` (S1000D conformance wave, review data F05/F06): info code `923` (proced,
  "Change = Disconnect and connect an item", Chap 8.4.1 Table 12 of Issues 4.2–7) added — it was
  "No schema defined for information type 923A-A"; 15 info names now spelt as Chap 8.4.1 of Issues 6/7
  (112 "Modes of operation", 212 "Fill with oil", 236 "… inert gas/…", 259 "… protect surfaces",
  279 "quickly", 290 "liquid/gas", 301 "tests", 344/C36 "Compatibility", 352 "with", 500
  "disassemble", 669/680/687 "damage", 980 "Environmental"). Kept on purpose: 169 "Mass and Balance"
  and 688 "Battle damage repair kit" (the Issue 6/7 short table has a broken "b alance" and a truncated
  "damage repair kit"; the long table and the BREX agree with the built-in names). Examples
  `newdm/26`, `newdm/27` and the `defaults` init cases that write `.dmtypes` differ on these lines.
- Templates (review data F11 / samples B15): `learning` now holds a `learningContent` with an empty
  `title`, and newdm picks the branch from the learn event code (Chap 4.3.10: A plan, B overview,
  C content, D summary, E assessment; a 4.0 plan gets its required `lcTechnical`); `appliccrossreftable`
  holds one `productAttribute id="prodattr-0001"` and `condcrossreftable` one `condType`/`cond` pair
  (`condtype-0001`, `cond-0001`), each with empty `name`/`descr` — the schema's minimum, at 3.0 in
  its own vocabulary (`productattributes`/`prodattr`, `conditiontypelist`/…, `description`). These
  now validate at 4.0–7 (ACT also at 3.0; CCT at 4.1–7, its 4.0/3.0 `condType` needs an
  `enumeration` with a value list). Still invalid at every issue, because the schema needs a
  reference, a code or a value that cannot be left empty: `container` (`refs` needs a dmRef/pmRef/
  externalPubRef), `prdcrossreftable` (`assign` needs property ident/type/value), `frontmatter`
  (title page needs a pmCode; lists and TOC need entries), `comrep`/`techrep` (each repository needs
  identified entries), and `newpm`/`newdml`/`newsmc` without objects (`pmEntry`, `dmlEntry`,
  `scoEntryItem` need a reference). Examples `newdm/28-dump-templates` and `newdm/60-issue-*`
  (appliccrossreftable, condcrossreftable, learning) differ.
- Down-issue to 3.0 and older, and 4.0 part references (review data F12, new-common.md §10.7):
  values of attributes turned into elements or renamed attributes are carried — `avee` codes,
  `issno`/`inwork`/`type`, `language`/`country`, `security/@class`, `skill`, RPC/originator code
  text, `manufacturerCode`/`partNumber` (`mfc`/`pnr`), … (the oracle empties them). Every 2.3/3.0
  data module, comment and DDN made by the new* tools now validates (except the skeletons above);
  pm and dml contents at ≤ 3.0/4.0 still have structural down-issue gaps (pm `refdm`/`avee`, dml
  `infoEntityRef`), not addressed here. Examples `newdm/60-issue-2.0…3.0-all-templates` and
  `newpm`, `newcom`, `newddn`, `newdml` `30-issue-matrix` differ (2.x/3.0 files).
- Responsible partner company (review data F18; Chap 3.9.5.1 Para 2.2.8, default BREX rule
  BREX-S1-00035): when newdm, newpm, newsmc or newimf (and dmrl through newdm) write an object whose
  status section has a `responsiblePartnerCompany` (3.0: `rpc`) with neither a code nor a name, they
  print `<tool>: WARNING: <path>: no responsible partner company given (-R/-r or .defaults); S1000D
  requires its name or CAGE code.` (not with `-q`); the object is written as before and the exit
  status is unchanged — no company is invented. The transcripts cannot have this line:
  `tools/run-examples.py` and the replay tests remove exactly this warning before comparing stderr
  (`DELIBERATE_STDERR`, `TestUtil.WithoutDeliberateWarnings`), so ~45 cases keep their coverage.
- Built-in maintained SNS (review data F09, checked at sub-system level against Chap 8.2.1–8.2.8 of
  Issue 7, which Issue 6 matches for these entries): Air vehicle gains systems 68 "Integrated flight
  and propulsion controls" and 87 "Propulsion battery" with their sub-systems, 25-90, 31-80, 56-50 and
  the 45 CMS sub-systems (45-45 as sub-sub-system); "Propellor" → "Propeller" (20-60, 60, 61, 61-10),
  94 "Weapons system", 31 "Indicating/recording systems". General communications: the D2 sub-systems
  20–90 had been split off into a bogus second system "B2 Batteries" and a second "D2"; they are back
  in D2 (so D2-40 -P 2 is "Mobile electrical systems (hull/frame), General - External electrical
  systems"); D0 "Electical" → "Electrical"; S3-40/S3-50 are GPTE/STTE (were swapped). Generic gains
  04-30 "Certification maintenance requirements". System/sub-system counts are now Generic 14/76,
  General communications 69/303, Air vehicle 75/456 (newdm.md §7.3 lists the old ones). Example
  `newdm/61-maintained-sns-brex-skeletons` differs. Left as they are: different-but-equivalent
  wording (", General" vs " - General"), the alternative system tables (only the first variant of 42,
  46, 72 … is built in), and Support and training equipment (category tables, not checked).

**pdfdiff, pdfdump**
- Non-PDF input: `s1kd-<tool>: ERROR: not a PDF file, or too damaged to read (…)`, exit 2 (oracle:
  unhandled exception). A file that needs a password: exit 2 with X-Ray.Pdf's message. A truncated file is
  read as far as its objects are intact.
- **PDF is read with X-Ray.Pdf** (`specs/core/pdf.md` §1); the oracle uses another library. All 69 pdfdiff and
  pdfdump examples are the same byte for byte, and in 39 PDFs, nearly all rendered from FO (examples, samples, editor
  datasets; 1 955 lines) every line, word, mark, style and colour is the same, positions within 0.001 pt.
  Files FO does not produce differ where the oracle's reading is wrong or a guess:
  - a crop box that does not start at 0,0: the oracle subtracts its corner twice; here once;
  - `/Rotate`: here text and marks are in the frame of the page as displayed. The oracle places turned
    pages outside that frame and reads their text letter by letter;
  - text turned on the page: whole words and lines along its own baseline, listed after the horizontal lines
    (oracle: single letters);
  - letter-spaced text: a gap over 0.15 em ends a word. The oracle's limit moves with the text around it;
  - fonts that are not embedded: glyph boxes come from the substitute font X-Ray.Pdf carries (its Liberation
    fonts). Tops of letters move by up to 0.12 em for Courier and 0.06 em for Helvetica and Times,
    of punctuation by up to 0.17 em; for fonts that are not standard the oracle takes the box of the whole
    font for every letter;
  - a path used only for clipping is no mark (oracle: a black stroke); boxes of turned images and paths are
    upright (oracle: can have negative height);
  - pattern colours are read (oracle: the file fails with exit 2).

**render**
- PDFs are written by FOP.Sharp 26.12.9845, which draws with X-Ray.Pdf. Compared with 26.12.9693 over 98 pages
  of the sample data: same pages, lines, positions of lines and marks; line widths within 0.7 pt. A stylesheet
  with an internal link to a later page works (it failed with exit 1), and links go to the page of their target.
- Font names in the PDF are now PostScript names (`LiberationSerif`, not `Liberation Serif`), so pdfdiff of
  a new rendering against one made by an earlier version, or by the oracle, reports the font names as different.

**ref**
- `-$` 3.0 or older of an SMC/SME reference: `ref: ERROR: <element> cannot be converted to issue
  <iss>.`, exit 2 (oracle crashes; example 12 marked `DEVIATION`).
- `-$` 3.0 or older of a `DMC-`/`DME-` reference with a learn code: `ref: ERROR: dmRef with a learn code
  cannot be converted to issue <iss>.`, exit 2 (oracle crashes; Q-701, answered: specs/tools/ref.md §4.6 now records the crash).
- `URN:S1000D:…` with options is a code with no file (the oracle crashes).
- `-r` reading the source from stdin reads it once and reuses it for every operand.

**repcheck**
- A lookup value containing `'` is "not found" (oracle crashes, spec §8.3).
- `-D` prints this build's own CIR-reference stylesheet; `-X` accepts it.

**Default BREX (brexcheck `-B`/built-ins, newdm, newpm, newcom, newddn, newdml, newimf, newsmc)** — S1000D-conformance wave
- Issue 7 objects reference the Issue 7 default BREX `S1000D-J-04-10-0301-00A-022A-D` (oracle: the Issue 6
  `S1000D-H-…`). Issue 7 Chap 4.10.3 (the text says code "I"; the module published with Issue 7 is J).
  At issue 7 the template's `brexDmRef` is replaced only when it names an S1000D default BREX
  (`DownIssue.RefreshDefaultBrex`), so a custom template's project BREX and `-b` are kept. REVIEW-rules F5,
  REVIEW-data F01.
- The built-in default BREX are the latest patched issues: E 013-00 (4.1.E), F 002-00 (4.2.B), G 002-00
  (5.0.C), H 002-00 (6.0.A) instead of E 012, F/G/H 001 (e.g. the `inWork` issue-type rule now fires; Issue 6
  `termType` allows `tt51`–`tt99`, not `tt05`). REVIEW-data F02, F03.
- `brexcheck -B` on an `S1000D_4-0`/`4-0-1` object uses the A module (as newdm references; the D module is the
  4.0.2 patch's, schema `S1000D_4-0-2`, which still maps to D). REVIEW-data observation "4.0 mapping".

**brexcheck** — S1000D-conformance wave
- Notation rules (Chap 4.10.2.2 Para 2.2): a module with no applicable `notationRuleList` restricts nothing
  (oracle: every notation invalid); `allowedNotationFlag="0"` excludes only that notation; inclusions ("1" or
  no flag — oracle: no flag rejects) form a closed set; a list under `contextRules rulesContext=<schema>`
  restricts the base set for that schema (an inclusion list there redefines it); names match case-insensitively,
  or by the notation's public/system identifier; the `objectUse` is the deciding rule's. REVIEW-rules F9, F10;
  REVIEW-samples B4, B5.
- `allowedObjectFlag="0"` with `objectValue`s restricts the values (Chap 4.10.2 example BREX): with `-c` only
  objects whose value matches no `objectValue` violate it, without `-c` presence is no violation (oracle: an
  error even when every value is allowed). REVIEW-rules F11.
- `valueForm="pattern"` is an XML Schema regular expression (Chap 4.10.2.2 Para 2.1.3), translated by
  `XsdRegex`: `\i \I \c \C`, XSD `\s \w \d .`, class subtraction; `^`/`$` literal; whole-value match (`\A…\z`,
  no match before a final newline). A pattern that is not XSD (lazy quantifiers, `(?…)`, `\b`, `{,n}` …)
  skips the rule's value check and adds `<patternError xpath= pattern=>reason</patternError>` to the report
  (oracle: .NET regex dialect, invalid → value fails). REVIEW-rules F12.
  - One extension beyond XSD (user decision): `\ ` (backslash-space) is accepted as a literal space. Strictly
    it is no XSD escape, but the S1000D-issued default BREX modules use it in three patterns (`(\ )+` in the
    `ic`, `pc` and `csc` code lists of the E, F, G and H modules), and S1000D's own data must keep being checked against
    S1000D's own rules. Test: `BrexConformanceTests.PatternsAreXsdRegularExpressions`.
- `-l`: a module already in the chain (same data module code) is not added again — the default BREX's
  self-reference no longer applies it twice. REVIEW-rules F13, REVIEW-samples B6.
- Object paths may use XPath 2.0 binding expressions `for`/`let`/`some`/`every` (top level or trailing
  predicates; other parts XPath 1.0), so the Issue 7 default BREX rule BREX-S1-00285 is applied (oracle:
  `xpathError`); other XPath 2.0 (e.g. `matches()`) stays an `xpathError`. REVIEW-rules F14, REVIEW-data F04.
- Without `-x`/`-q` the findings are printed on stderr (upstream manual: "All errors are displayed with the
  objectUse message, the line number, and a representation of the invalid XML tree"): `brexcheck: ERROR:
  <path>: BREX <brex>` then the rule id, objectUse, object path and `line N: <xpath>` + element per object; SNS
  and notation errors likewise; non-failing severities and unevaluable rules/patterns as `WARNING`. `-s`
  (oracle: no-op) gives one line per finding. `-x` output is unchanged. REVIEW-samples B7.

**uom** (S1000D conformance wave)
- Built-in `.uom`: 27 formulas corrected (review data F07). Temperature differences (`ddegC/F/K/R`)
  and per-degree units (`1/degC/F/R/K`) used the absolute-temperature formulas with offsets
  (10 ddegC → 50 ddegF); they are now pure factors (9/5, 5/9 or 1; 10 ddegC → 18 ddegF,
  1 1/degC → 0.5556 1/degF). `cm4↔in4` was out by ×10 (now 1 in4 = 2.54⁴ = 41.62314256 cm4);
  `lbf/ft↔lbf/in` was inverted (12 lbf/ft → 1 lbf/in); `mg→tonUS` divided by 9.027e8 instead of
  9.0718474e8 (1 US ton = 907.18474 kg). Reference: the S1000D unit-of-measure dictionary of Issues 6/7
  (Unit of Measure package): "change in degrees …" and "per degree …" units convert without offset.
  Example `uom/01-dump-uom` differs on these lines.
- Presets: SI also converts `ddegF→ddegC` and `1/degF→1/degC`; US and imperial `ddegC→ddegF` and
  `1/degC→1/degF` (a preset that converts degF/degC left the matching difference units unconverted).

**validate**
- The object's internal DTD subset is parsed (never fetched): objects with a DOCTYPE validate (oracle: "DTD is
  prohibited" for every such object, validate §4.5/§8.2), and ENTITY attributes naming declared unparsed
  entities are valid (.NET's spurious "Reference to an unparsed entity" error is dropped; undeclared entities stay
  errors). REVIEW-data F13, REVIEW-samples B1.
- Validation warnings, and the "Default attribute … could not be applied as the attribute namespace is not mapped"
  event (an xlink default on `dmRef` without `xmlns:xlink`), are `validate: WARNING: (<line>): …` and
  `<warning>` report entries: they do not invalidate (oracle: ERROR, invalid). REVIEW-data F13, REVIEW-samples B2.
- An unavailable schema is an error: `validate: ERROR: <path>: schema unavailable (…)`, an `error` report entry
  (so `-T` counts the object failed), invalid, exit 1 (oracle: warning, valid). New `--allow-unavailable-schema`
  keeps the old warning; appcheck passes it for its temporary copies (whose schema URL rarely resolves), so
  appcheck is unchanged. REVIEW-samples B3, REVIEW-rules "other observations".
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
**S1000D conformance fixes (identification codes and issue rules)**

These follow S1000D where it and the oracle disagree (review findings in brackets). The shared code
forms live in Core `IdentCodes` (learn segment `-LLLE`, `DME-`/`PME-` prefixes, extended file names);
the creation tools' part rules in Core `Creation/CodeRules`.

- ref: a learn code in the standard one-segment spelling (`…-A-H18A`, also from a file's own code) gives
  `learnCode`/`learnEventCode`; the oracle drops it, so the reference names another module (Chap 4.3.9,
  Chap 4.3.10) [rules F1]. The two-segment `-H18-A` is still read.
- flatten: references are resolved with their learn code and their `identExtension` (`DMC-…-T-T36D_…`,
  `DME-<producer>-<code>-…`), and `DME-`/`PME-` files are searched; the oracle cannot find learn-code
  modules and uses the plain DMC for an extended reference (Chap 4.3.9, Chap 7.5.1 Para 2.3.3)
  [rules F2, F4; samples B11].
- newdm: `-#` accepts the standard learn spelling `-H18A` (and `-H18-A`); so dmrl's generated commands
  for learn-code modules now work (dmrl passes `-LLLE`) [rules F3]. A code part is never truncated: an
  over-long MIC/SDC/system/assembly/disassembly-variant is written whole with a warning; a code whose
  characters cannot all be placed (field 4 not 2 characters, field 7 not 4, item location not 1, learn
  parts not 3 + 1, more than 10 fields) is `Bad data module code`, exit 3 [rules F22, data F17].
- newdm, newpm, newsmc, newcom, newddn, newdml: each part of the object's own code is checked against
  the S1000D rules (Chap 4.3, 4.9.2, 4.6.1, 4.5, 4.8; patterns of the 4.0 – 7 schemas; 3.0 and older
  allow lower case in DM codes; item location A/B/C/D/T from 4.1) and a non-conforming part prints
  `<prefix>: WARNING: <attribute> "<value>" does not conform to S1000D: <rule>.` (exit status unchanged).
  newsmc no longer truncates (MIC 14, issuer/number 5, volume 2) and, like newpm, needs exactly four
  parts; newddn and newdml need exactly five (the oracle ignores extra parts) [rules F22, data F17].
- metadata: the edited `dmCode` value also accepts the two-segment learn spelling; the `sourceDmCode`
  /`source` text of an extended source is `DME-…`/`PME-…`.
- ls: `DME-` and `PME-` files are data/publication modules (`-D`, `-P`, default listing), not "other"
  (Chap 7.5.1 Para 2.3.3) [samples B12].
- refs: real source line numbers for `-n`, `%line%` and `-x` `line=` (the line on which the reference's
  start tag ends; 0 for `-s` source lines) [samples B13]; an ICN attribute whose entity the document
  declares is the entity's file (`ICN-…-001-01.CGM`), so the declared file is matched and printed, not
  another of the same code; `-m` accepts an exact file name [samples B14].
- refs `-R -s`: each non-XML ICN is printed once; the oracle prints it a second time as a source line
  when it "recurses" into it [samples A2].
- upissue: without `-z`, an official `deleted` issue becomes `rinstate-status` (Chap 3.9.5.1 Table 2:
  after deleted only a reinstatement) [rules F18]; issue numbers 000 and 001, inwork versions included,
  keep `new` and from 002 `new` becomes `status` (Table 3; the default BREX rule BREX-S1-00030 reads
  otherwise, the table and text are explicit) [rules F19]. 3.0 `issno` without `type` counts as `new`
  (its schema default).
- upissue: a `DDN-` or `COM-` object (no issue numbering, Chap 4.8, Chap 4.6.1) is refused with
  `Filename does not contain issue info and -N not specified.`, exit 3; only `ICN-` names are taken
  for ICNs (the oracle upissued a DDN's year) [rules F20]. A pre-4.0 ICN's two-digit issue field keeps
  its width (`…-A-02-1.CGM` → `…-A-03-1.CGM`; Chap 4.4) [rules F21].
- instance `-O`: a DDN is named after its code (`DDN-<MIC>-<sender>-<receiver>-<year>-<seq>.XML`,
  Chap 7.5.1); the oracle names it `DDN-----.XML` [rules F23].
- upissue of a UPF leaving an official issue: the new `qualityAssurance` has no namespace declarations;
  the oracle adds `xmlns:rdf`/`xmlns:xlink` (redundant, both valid) [rules F24].

**Editing library** (editing.md §16)
- B1 fixed: `setText` keeps the target's attributes (parity still testable through
  `EditCommands.Apply(…, reproduceB1: true)`).
- B3 fixed: a merge where our insertion meets the start of their replacement no longer crashes
  (`merge/11` → `abXZZef`).
- B4 fixed: a deleted line against an edit to it is a conflict, not a silent mis-merge (`merge/18`).
- B5 fixed: invalid attribute/element names and inserts beside the document element throw
  `EditCommandException` with the oracle's message (Editor.Server answers 400, not 500).
- REVIEW-data F14 fixed — the insert options no longer break a schema-valid object. Old: the
  catalogue offered by parent element name only (warnings after a step's para, a para after a
  sub-step or a levelled paragraph, lists beside a para, `[Paragraph]` inside any container, a
  `figure` whose `graphic` lacks the required `infoEntityIdent`, "Another X" with typed text in
  element-only content); on 22 Bike Issue 6/7 modules 263 of 980 distinct offered inserts made a
  valid module invalid (xmllint). New: `EditSession.Model` and the palette decorate through
  `EditInsertOptions.Decorate(model, sourceDocument, profile)`, which keeps an option only where it
  fits — a sibling right after the block, a child as last child. *Fits* is decided by the object's
  own schema (xsi:noNamespaceSchemaLocation resolved through the profile's options by
  `SchemaCompiler`: a file, or an S1000D URL answered by the embedded official schemas; compiled once — this
  wave; it was `EditSchemas` with `S1KD_SCHEMAS`) through a
  partial `XmlSchemaValidator` over the parent's children with the created element (empty and with
  text) in place; where no schema is found or the parent is already invalid, by the catalogue's new
  `Fits` order rules (step: title?, warning*, caution*, content, sub-steps; levelledPara: title?,
  hazards, content, levelledPara*; commonInfo; safetyRqmts: warning*, caution*, note*; figure:
  title, graphic+; no condition beside `noConds` or directly in `closeRqmts`; a para child only in
  containers that hold paras). Measured with `tests/scripts/edit-insert-validity.py` (apply every
  distinct offered insert, validate with xmllint, count new errors): 22 modules — before 263
  problem combinations (708 of 980 inserts invalid), after 0 of 348 with the schema, 10 (21 of 359)
  on the fallback alone; all 120 Bike 6/7 proced/descript/fault/crew modules — before 357 (3 942 of
  5 784), after 0 of 2 290 with the schema, 22 (90 of 2 366) on the fallback, all of those but one
  "Another X" of an element whose required content only a schema knows. No insert the old catalogue
  offered validly was dropped (checked per option on the 120). Over the 409 objects of
  `samples/`, every model equals the oracle's except for narrowed insert lists. Catalogue: lists are not sibling options any more (Issue 4.0–7: a
  list is content of `para`; the palette has 15 cards, not 17); `Create("figure")` gives the graphic
  the placeholder ICN `ICN-00000-00000-001-01` (CAGE-code form, Chap 4.4 Para 2.1) and the insert
  declares it as an unparsed entity (`<!NOTATION cgm …>`, `<!ENTITY … NDATA cgm>`), since
  `infoEntityIdent` is a required xs:ENTITY (Chap 3.9.5.2.1.7 example); the default case of
  `Create` leaves out text the schema gives no place to. Commands still apply whatever they are
  given. Examples that differ on purpose (35, listed as `editing/<folder>/<case>` in
  `deliberate-deviations.txt`): 22 of the 24 `projection/*/model.json`, the `model-after.json` of
  `commands/37`, `44`, `47`, `58`, `66`, `house/01`, the five `palette/*` cases and `palette/catalogue.json`
  (insert lists narrowed, list cards gone, the figure card's ICN), and `commands/43-insert-figure-with-text`
  (graphic ICN + DOCTYPE). The tests compare a listed case as "equal except narrowed insert options"
  and every other case exactly.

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
≤ 3.0; language only after the second `_`; file vs code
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

**fmgen** — the outermost annotated ancestor decides applicability; HIGH drops RFU text. **flatten** — `-u` dedupes inside inlined DMs; language upper-cased.

**Creation tools** — (down-issue value loss, new-common §10.7, is no longer reproduced: see the
deliberate deviations); `-b` overridden for older issues in newpm/newsmc; silent exits for bad
dates/ACT/BREX where documented; newcom scanf dates; newupf's control-indicator synthetic ident; empty
option values per field (Q-602); `-# ""` in newdm gives a random code.

**icncatalog** — pattern entities named after the URI base name; content outside the root dropped;
`s1kd-IcnCatalogTool` in the undefined-reference message; encoding echoed from the source.

**refs** — `-T` lists nothing; CSN items never matched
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

- **Q-701** (answered): ref's ≤ 3.0 conversion crash for learn-code references is now in specs/tools/ref.md §4.6; the clean error (exit 2) stands as a deliberate deviation.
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
- **Editing: objects whose schema is not available** (no S1000D URL, an unknown issue, a provider
  without it): the insert options are then decided by the catalogue's fallback order rules, which still
  offer a few inserts that break a valid module (120 Bike 6/7 proced/descript/fault/crew modules,
  `tests/scripts/edit-insert-validity.py`: 0 of 2 290 distinct inserts invalid with the schemas, 45 of
  2 366 — 22 combinations — on the fallback alone, all but one an "Another X" of an element whose required
  content or attribute only the schema knows: `applic`, `dmRef`, `if`, `choice`, `warningRef`, …).
- **Editing: list inserts are no longer offered.** A `randomList`/`sequentialList` is content of a
  `para` (Issue 4.0–7), not a block sibling, so the catalogue and the palette (15 cards, was 17) do not
  offer one; lists in a module are still projected and editable, and an insert command for a list is
  still applied as given.
- Skeletons that stay schema-invalid on purpose (documented exception, asserted exactly by
  `Newdm_EveryTemplate_IsStrictlyValid` at 3.0–7 and `ObjectsWithoutEntries_AreTheDocumentedInvalidSkeletons`):
  newdm `-T container` (`refs` needs a reference), `prdcrossreftable` (needs a `product`), `frontmatter`
  (needs a title page, TOC or list), `comrep`/`techrep` (need repository entries), `condcrossreftable` at
  3.0/4.0 (`condType` needs an enumeration); newpm, newdml and newsmc without objects (`pmEntry`,
  `dmlContent`, `scoEntryItem` need a reference). The schema needs a reference, code or value there that
  cannot be left empty; no placeholder is invented.
- pm and dml contents at ≤ 3.0/4.0 still have structural down-issue gaps (pm `refdm`/`avee`, dml
  `infoEntityRef`; fix-data).
- The responsible-partner warning (F18) is printed for every object written without a company; the
  example transcripts cannot have it, so `tools/run-examples.py` and the replay tests drop exactly that
  line before comparing stderr.

## Integration pass (this wave)

- Removed the pending-tool machinery (`PendingTool`, exit 70, `ToolRegistry.IsImplemented`); the registry
  is a list of tool constructors, and `CliHostTests.EveryListedToolIsImplemented` checks the 35 names.
- Consolidated duplicates the parallel waves introduced: one embedded `.fmtypes` (text and XML; `fmgen`
  and `defaults`/`newdm` both read `Resources/new/fmtypes.*`), one whitespace-insensitive annotation
  comparison (`Applicability.Normalized`), one C-locale `isspace` (`ConfigText.IsSpace`).
- Guarded instance's read-only `chmod` against Windows (CA1416).
- Package metadata and READMEs for Core and Cli.
- Folded in the Q-502 and Q-700 answers (see "Parity sweep").

**Integration of the S1000D-conformance wave** (fix-cir, official-tests, fix-brex, fix-codes):

- One mechanism for deliberately deviating examples: `TestUtil.IsDeliberateDeviation` — the case
  directory has a `DEVIATION` file, or (until the dirty room marks it) the case is listed in
  `tests/S1kdTools.Tests/deliberate-deviations.txt` (`tool/case  # reason (finding id)`). All replay
  tests enumerate every case and skip these in the body.
- `Tool.Run` executes each run on a fresh instance (`protected abstract Execute`), fixing the shared-
  instance option leak (known defect 1).
- `XsdRegex` accepts `\ ` as a literal space (see brexcheck, F12).
- The official tests follow the merged fixes: newupf gets a real CIR change; validate runs on the files
  as shipped; brexcheck is compared with the official copy of the patched module; the learn-code
  flatten and `DME-` ls tests run.
- `review/DEVIATIONS-TO-MARK.md`: the 101 examples to mark `DEVIATION`.

**Final merge** (fix-data, fix-editing, the nested-TOC decision):

- fix-data and fix-editing merged onto the single deviation mechanism: the replay tests enumerate every
  case and skip a deliberate one in the body (fix-data's own `IsDeviation` list and its enumerator
  filters are gone; its three cases are in `deliberate-deviations.txt`); fix-data's narrowly scoped
  removal of the one responsible-partner WARNING line before comparing stderr is kept in both the
  replay tests (`TestUtil.WithoutDeliberateWarnings`) and `tools/run-examples.py` (`DELIBERATE_STDERR`).
  Neither branch added a `Run` override; main's `Tool.Execute` structure is unchanged.
- `tools/run-examples.py` also runs the listed cases: one that differs counts as a listed deviation, one
  that matches the oracle is reported `STALE` and fails the run, so the list stays exact.
- Editing example tests compare every captured model and palette exactly unless the case is listed
  (`editing/<folder>/<case>` in the txt, or a `DEVIATION` file): only then may insert options be
  narrowed. The 35 listed cases are exactly those that fail the exact comparison (with and without
  `S1KD_SCHEMAS`).
- fmgen TOC of an inlined pm made schema-valid (deliberate, nested TOC; see fmgen above).
- Official known-defect skips: uom, both fmgen and the template skip removed (the strict template test
  now runs at 3.0–7 with the exact list of documented invalid skeletons); the stale "newupf (no
  changes)" reason is gone with it. No official test is skipped.
- `review/DEVIATIONS-TO-MARK.md` regenerated as the complete list: 120 tool cases and 35 editing cases.

## Options, file system and embedded schemas (this wave)

The library is independent of its surroundings: nothing in `src/S1kdTools.Core` reads an
environment variable, the current directory, the system clock, the console or the disk directly
(`IndependenceTests` scans the sources; only `IO/PhysicalFileSystem.cs` uses `System.IO.File` and
`Directory`).

- **`S1kdToolsOptions`** (Interfaces, record, every member optional): `FileSystem`
  (`IS1kdFileSystem`), `Schemas` (`IS1kdSchemaProvider`), `Resources`, `Language`, `Country`,
  `TempDirectory`, `Clock` (`TimeProvider`). Core's defaults (`S1kdToolsOptionsExtensions`): the
  disk with the process's current directory, the embedded official schemas, no resources, `und`/`ZZ`,
  the file system's current directory, the system clock. The CLI builds its options from `LANG`, the
  system temporary directory and the disk (`Program.OptionsFromEnvironment`) — the only reader of the
  environment.
- **File systems** (`S1kdTools.IO`): `IS1kdFileSystem` (Interfaces); `PhysicalFileSystem.Default` /
  `.At(dir)` / `.Rooted(root)`, `InMemoryFileSystem`, `FileSystems.WithCurrentDirectory`,
  `FileSystemExtensions` (`ReadAllText`, `WriteAllBytes`, `CopyFile`, `LoadXml`, `UriOf`, `PathOf`, …),
  `FileSystemXmlResolver` (stylesheet imports and `document()` back into the file system, never the
  network). Every Core API that took a path takes a file system (or options) now; `XmlUtils.ReadDoc`
  reads exactly as `XmlDocument.Load(path)` did (same base URI, internal subset parsed, no external
  DTD or entity read).
- **The tools live in Core** (`S1kdTools.Tools`, moved from the CLI assembly unchanged in name): every
  file a tool reads or writes goes through `ToolIO.Options`; `Tool.Run(args, options, stdin)` runs one
  in-process and returns a `ToolResult`. `defaults -d` views the file system from the directory instead
  of changing the process's current directory; `appcheck` writes its temporary copies to
  `TempDirectory`; `instance -L`/`upissue -r` use `SetReadOnly`; `metadata` takes "modified" from the
  file system in the clock's time zone; the shell commands of `-e` run in the file system's directory on
  disk (an in-memory file system cannot serve them).
- **`S1kdTools.Schemas`** (new package, MIT code; the schema files © ASD/S1000D, notices in its
  `NOTICE.md` and `README.md`): the flat schemas of 2.3, 3.0, 4.0, 4.0.1, 4.1, 4.2, 5.0, 6 and 7 as
  plain files in `src/S1kdTools.Schemas/schemas/`, packed per issue into one Brotli stream at build time
  (55 MB → 0.6 MB, assembly 604 KB) and unpacked lazily. `S1000DSchemas` answers the
  `http(s)://(www.)s1000d.org/S1000D_<issue>/xml_schema_flat/<name>.xsd` locations (case-insensitive),
  their relative imports and `http://www.w3.org/2001/xml.xsd`. Core: `SchemaProviders` (`Compose`,
  `FromFileSystem` — mirror or flat layout, `FromResolver`, `FromDelegate`, `None`, `Official`),
  `SchemaCompiler` (find + compile + cache; `EditSchemas` and its `S1KD_SCHEMAS` are gone) and
  `SchemaValidation` (validation as a call). Core references the package, so it comes with Core.
- **Host operations without the disk** (`InMemoryTests`): creating objects (`newdm`/`newpm`, project
  `.defaults` as a file of the in-memory file system), schema validation (embedded schemas; also
  `SchemaValidation.Validate`), BREX checking with a project BREX found by `brexDmRef` in the CSDB and
  layered on the default (`brexcheck -l`), reference listing (`refs`), `upissue`, `instance`, `flatten`
  and `fmgen`, editing with the options, and rendering a PDF with an illustration resolved from the
  in-memory CSDB (`ResourceResolvers.Directory(fs, …)`). The process's current directory holds decoy
  project files during the test; none is used and nothing is written there. Every one of the 400 simple
  example transcripts replays identically on an `InMemoryFileSystem` (four that run external programs
  excluded).
- **Editor.Server**: `EditorOptions.Tools` (the options; their file system holds the directory
  settings); `CsdbLibrary` reads and saves through the profile's file system.

Behaviour that changed on purpose (deliberate deviations):

- **validate** resolves an S1000D schema URL to the embedded schema first; before, it needed a file of
  the URL's name in the current directory and otherwise failed with "schema is not locally resolvable".
  A file of that name in the current directory is still used for other URLs and for issues not
  embedded. No example changed (the validate examples that cite S1000D URLs were already deviations).
- **appcheck** validates every instance against the embedded schema its object cites (it runs validate),
  so objects that are not schema-valid now fail in every combination. Seven example cases whose sample
  objects are not valid against the Issue 5.0 schema (`qualityAssurance` misplaced in `dmStatus`) are
  listed in `deliberate-deviations.txt`: 03, 04, 05, 06, 07, 15, 20. The unit tests of appcheck's
  applicability logic run with `Schemas = SchemaProviders.None`.
- **The editor checks inserts against the object's schema out of the box** (it needed `S1KD_SCHEMAS`):
  `tests/scripts/edit-insert-validity.py` with no environment configuration: 116 Bike 6/7
  proced/descript/fault/crew modules, 10 888 options offered, 2 348 distinct inserts tried, **0 invalid**.
  Creating an element for an insert also asks the profile's schema whether it holds text.
- **Library defaults**: `LANG` is no longer read by the library — a library host's new objects get
  `und`/`ZZ` unless its options say otherwise (the CLI is unchanged: it passes `LANG`). `ToolIO`
  without an `openStdin` reads an empty input, not the console.
- Rendering on a file system that is not the disk resolves external graphics through that file system
  rather than letting FOP read the disk.

## Layout notes

- Embedded resources: everything under `src/S1kdTools.Core/Resources/` as `S1kdTools.Resources/<path>`;
  the eight default BREX DMs as `brexcheck/<file>`, the latest official issue of each: AE-A 003, A 005,
  D 006 and J 001 straight from `specs/s1000d/default-brex/`, and the patched E 013 (4.1.E), F 002 (4.2.B),
  G 002 (5.0.C) and H 002 (6.0.A) copied unchanged from the S1000D patch packages into
  `Resources/brexcheck/` (the one permitted copy of S1000D material).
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
