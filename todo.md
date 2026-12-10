# todo.md — s1kd-tools C# port progress

Tracks the port of each component from C (`reference/`) to C# (`src/`).
Tools are ordered roughly by ascending complexity (C LOC in parentheses) so the
shared foundation and easy wins come first.

Legend: `[ ]` not started · `[~]` in progress · `[x]` done · `[!]` blocked/needs decision

## Status (all 32 tools ported)

All 32 `s1kd-*` tools are ported, registered (reflection-based), and exercised by
the test suite (**849 xUnit tests passing**, clean build, 0 warnings). The CLI dispatches
them as `s1kd <tool>` with multi-call (`s1kd-<tool>`) support. Two tools expose
libs1kd-style library APIs (`Instance`, `BrexCheck`); `Metadata` is a library
too. The library API also has a parity test suite ported from the C
`libs1kd/tests/tests.c`.

The port is effectively complete. Two parallelized depth waves have landed:
brexcheck severity-level config (brsl); instance containers/alts/auto-naming/
update-instances **plus** set-applic/list-properties/comments/acronym+entity
cleanup/add-required/read-only/list-input/originator/skill/whole-objects/
print-non-applic and -S/-3 ident control; ls -e/-N; refs hotspot/exec and
non-chapterized IPD SNS (-b); validate -T stats and source line numbers;
repcheck -X and line numbers; uom -p/-P preformatting; upissue bundled short
flags + libxml2 long-opts; metadata option/exit-code completion; appcheck
in-process -e/-b validators; defaults -i init (drives newdm/fmgen); acronyms
interactive -i/-I; the shared `add_cct_depends` CCT helper (appcheck -~); aspp
-x custom XSLT; the shared ICN entity/notation helpers (`Icn.AddIcn`/`AddNotation`);
NuGet packaging (`dotnet pack`) + single-file CLI publish.

Genuinely remaining (platform limits / niche, each noted inline): brexcheck
EXSLT/XPath-2 objectPaths (System.Xml is XPath 1.0); instance CCT dependency-test
injection in the filter loop (-2/-~); repcheck -X custom-stylesheet line numbers;
newdm interactive -p prompt + byte-exact output. See per-tool notes and
"Known risks / decisions".

## 0. Project setup
- [x] Move C source into `reference/`
- [x] Add Visual Studio `.gitignore`
- [x] Write `CLAUDE.md`
- [x] Write `todo.md`
- [x] Scaffold solution: `S1kdTools.Core`, `S1kdTools.Cli`, `S1kdTools.Tests`

## 1. Foundation — `S1kdTools.Core` (port of `tools/common/s1kd_tools.c`)
- [x] `XmlUtils`: ReadDoc/SaveDoc, XPathFirstNode/Value, XPathOf
- [x] `Csdb`: object-type detection (is_dm/pm/com/imf/ddn/dml/icn/smc/upf)
- [x] `Csdb`: `IsInRange` / `IsInSet`, wildcard `StrMatch`
- [x] `Csdb`: latest-issue extraction, basename compare, config discovery
- [x] `Applicability`: is_applic / eval_assert / eval_evaluate / eval_applic
- [x] `Applicability`: same_annotation (C14N), rem_delete_elems
- [x] CCT dependency injection (`add_cct_depends`) — used by appcheck/instance
      (`Applicability.AddCctDepends`; wired into appcheck `-~`)
- [x] ICN entity / notation helpers (`add_icn`, `add_notation`) — used by addicn
      (`S1kdTools.Icn.AddIcn`/`AddNotation`/`SerializeWithDtd`; AddIcnTool delegates
      to it. DTD internal subset is round-tripped as text — XmlDocument has no DOM
      API for NOTATION/ENTITY decls.)
- [x] XSLT extension shim for EXSLT — `S1kdTools.Xslt.Exslt` (str/math/date/set/
      common extension objects + Transform helper); native exsl:node-set used.

## 2. libs1kd public API (port of `tools/libs1kd/include/s1kd/*.h`)
- [x] `Metadata` — full key table (72 keys) + composite get/set + create-on-set
      + ICN-file metadata (icn_metadata[])
- [x] `Instance` — `Filter(doc, applicability, mode)` with FilterMode enum
- [x] `BrexCheck` — `Check` / `CheckDefault` + BrexCheckOptions flags

## 3. Tools (port of `tools/s1kd-*`)
Generation / `new*` family (share template + .defaults plumbing):
- [x] s1kd-defaults (777) — text<->XML for .defaults/.dmtypes/.fmtypes, default
      generation, sort, BREX-driven generation (DOM, no XSLT); -i init drives
      newdm/fmgen in-process via the registry (.dmtypes/.fmtypes).
- [x] s1kd-newdm (2110) — flagship; templates+SNS+dmtypes embedded, downgrade
      via to*.xsl. TODO: interactive -p prompt (no-op), byte-exact output.
- [x] s1kd-newpm (1002) — incl. dmRef generation and to*.xsl downgrade.
- [x] s1kd-newcom (906) — incl. pre-Issue-6 downgrade (to*.xsl).
- [x] s1kd-newddn (797) — incl. pre-Issue-6 downgrade; -p no-op.
- [x] s1kd-newdml (1171) — incl. sort.xsl/sns2dmrl.xsl + pre-6 downgrade.
- [x] s1kd-newimf (663) — incl. 4.2/5.0 structural downgrade.
- [x] s1kd-newsmc (965) — incl. 4.1/4.2/5.0 downgrade.
- [x] s1kd-newupf (852) — diff two issues → delete/insert/replace groups.
- [x] s1kd-dmrl (274) — drives new* in-process via the registry.

Authoring:
- [x] s1kd-addicn (111) — ICN entity/notation declarations. NOTE: XmlDocument
      can't add NOTATION/ENTITY via DOM; serialized DTD manually.
- [x] s1kd-ls (1050) — type selection, official/inwork, latest/old, recursive,
      list input, writable/read-only, null output, -e/--exec (runs the command
      via /bin/sh -c, expanding {} to the path) and -N file inwork lookup.
- [x] s1kd-metadata (3240) — list/edit metadata (big key table)
- [x] s1kd-mvref (768) — recode dmRef/pmRef from a source object to a target.
- [x] s1kd-ref (2040) — build/insert references from codes; -T transform;
      .externalpubs; downgrade via to*.xsl.
- [x] s1kd-sns (468) — directory-tree generation from an SNS. NOTE: hard-link
      mode falls back to copy (no portable BCL hard-link API).
- [x] s1kd-upissue (1016) — inwork/official workflow, RFU/change marks, QA
      reset, file renaming, issue 3.0 vs 4.x switching; bundled short flags
      (-ife) and libxml2 parser long-opts now handled (getopt-style parser).

Validation:
- [x] s1kd-validate (633) — well-formedness + faithful IDREF/IDREFS checks +
      XML report; XSD validation when schema is locally resolvable (graceful
      offline); -T stats.xsl summary (XSLT 1.0); source line numbers via a
      parallel XmlReader pass (`LineInfo`, matches libxml2 xmlGetLineNo).
- [x] s1kd-brexcheck (9147) — library API + tool; structure-object & value
      rules; SNS rules (with layered-BREX merge) + notation rules (via DOM
      DocumentType.Notations); severity-level config (brsl, -w/.brseveritylevels)
      now implemented. Remaining: EXSLT/XPath-2 objectPaths → xpathError.
- [x] s1kd-refs (2794) — reference listing + CSDB matching (all ref types) +
      update/overwrite/tag-unmatched, externalpubs, hotspot matching (-H/-j/-J,
      $id var + registered NS via a custom XsltContext), exec (-e), and
      non-chapterized IPD SNS (-b, sscanf-style grammar + inherited components).
- [x] s1kd-repcheck (965) — CIR reference validation, all 12 ref types + indirect
      (DOM reimpl of the extraction XSLTs); -X custom XSLT (via XslCompiledTransform,
      strips repcheck attrs); source line numbers (`LineInfo`). TODO: line numbers
      for the -X custom-stylesheet path (result-tree nodes aren't in the source map).
- [x] s1kd-appcheck (2840) — applicability validation (undefined props, nested,
      redundant, duplicate; standalone/full/products via in-process filter +
      broken-internalRef detection; CCT deps -~ via Applicability.AddCctDepends;
      in-process -e/-b validators driving ValidateTool/BrexCheckTool). PARTIAL:
      parallel threads (-#), -o/-K/-k external-filter options, progress bar.

Publication:
- [x] s1kd-acronyms (1020) — markup from .acronyms + list/table generation
      (DOM markup + original XSLTs); interactive -i/-I prompting (reads from an
      injectable TextReader / Console.In, mirrors the C chooseAcronym prompt).
- [x] s1kd-aspp (929) — applicability preprocessing; display-text reimplemented
      in DOM (C path needs EXSLT str:replace). -x custom XSLT done (mux + XSLT
      transform). NOTE: aspp does not use add_cct_depends in the C.
- [x] s1kd-flatten (765) — resolve dmRef/pmRef to files and inline; -u dedup
      reimplemented in DOM (C uses EXSLT). 
- [x] s1kd-fmgen (1021) — front matter via 10 embedded XSLTs (all XSLT 1.0, no
      EXSLT). XProc (.xpl) pipelines supported for -x/.fmtypes stylesheets
      (p:pipeline of p:xslt steps, p:document/p:inline inputs, p:with-param).
- [x] s1kd-icncatalog (577) — resolve ICN refs via catalog; media groups; regex
      pattern rules (DOM). NOTE: DTD serialized manually like addicn.
- [x] s1kd-index (400) — keyword flagging from .indexflags; issue-3.0 rename
      (DOM; XSLTs reimplemented).
- [x] s1kd-instance (5126) — applicability filtering core (Default/Reduce/
      Simplify/Prune) + Instance library API; CIR resolution, PCT product
      filtering, containers (-Q), alts flattening (-F/-4), auto-naming
      (-O/-5/-N), update-instances (-@/-8/-7), set-applic (-W/-Y/-y),
      list-properties (-H), comments (-C/-X), acronym fixing (-M), entity
      cleanup (-j), add-required (-Z), read-only (-%), list input (-L),
      originator (-g/-G), skill (-k), whole-objects (-w), print-non-applic (-0),
      and -S/-3 ident control. Remaining: CCT dependency-test injection in the
      filter loop (-2/-~).
- [x] s1kd-neutralize (292) — IETP neutral metadata via embedded XSLT
      (xlink/rdf/namespace/delete; no EXSLT).
- [x] s1kd-syncrefs (504) — rebuild the References table (refs) from references
      in a data module (DOM, no XSLT).
- [x] s1kd-uom (599) — UOM conversion via .uom rules + presets (DOM, formula
      evaluator); -p/-P display preformatting (uomdisplay.xsl reimplemented in
      DOM: quantity/group/value/tolerance templates + picture format-number).

## 3b. .NET-only additions (no C counterpart)
- [x] s1kd-render — render CSDB objects to a presentation format via FOP.Sharp
      (the C# port of Apache FOP, NuGet `FOP.Sharp`). The upstream C tools leave
      rendering to an external XSL-FO processor; this brings it in-process. A
      presentation stylesheet (`-s`) transforms the object to XSL-FO, then it is
      rendered to one of FOP's output targets: PDF (default, plus `-n` native
      PdfSharp-free renderer), plain text, Markdown or HTML. Also: `-F` XSL-FO
      input (skip transform), `-t` format / extension inference, `-o` output,
      `-p name=value` stylesheet params, `-d` font directories. Multiple inputs
      with an explicit `-o` are merged into ONE rendered document (`MergeFo`:
      unioned layout-master-set + concatenated page-sequences) — e.g. a set of
      data modules → a single PDF; without `-o` each input renders to its own
      auto-named file (stdin→stdout). Stream-based API: `FoRenderer.Render(Stream
      foInput, Stream output, format, fontDirs, native)` over FOP.Sharp's
      `Convert(Stream, Stream)`, plus a `Render(string) -> byte[]` wrapper.
      Package `FOP.Sharp` 26.6.2312. Tests in `RenderToolTests.cs`.
- [x] s1kd-pdfdiff — compare a rendered PDF against a reference PDF from another
      toolchain, for reverse-engineering a presentation stylesheet. Reports
      document-wide metrics (page count, words per page, ink per page, ink
      placement IoU) as a single parity score out of 100 plus the five
      agreements it is made of, then takes the FIRST divergent page apart:
      clustered regions of differing ink with a classification (missing/extra
      ink, rule, fill, displaced) and the text each region covers; a
      line-by-line diff (missing/extra/moved/restyled/retexted) with Δx/Δy and
      the residual after removing the page-wide shift; a structure dump of both
      sides; and document-wide style differences (paper, margins, body font,
      leading, size roles, running heads, indent stops) stated as the XSL-FO
      properties that set them. Markdown / JSON (`s1kd-pdfdiff/1`) / one-line
      summary; `-I` writes per-page PNGs. Exit 0 match, 1 differ, 2 error;
      `-F/--fail-under` gates on the score instead. Options `-a/--all-pages`,
      `-p/--detail-pages`, `-l/--max-lines`, `-d/--dpi`, `-t/--threshold`,
      `-D/--dilate`, `-m/--min-region`, `-T/--tolerance`.
- [x] s1kd-pdfdump — describe one PDF: every text line with position, font,
      size, weight and colour, every rule/fill/image, and the derived layout
      (paper, margins, body style, leading, indent stops, running heads).
      `-s` style only, `-x` text only, `-p` page spec, `-J` JSON
      (`s1kd-pdfdump/1`). The first move when reverse-engineering: describe the
      target before comparing anything to it.

      Both are pure C#: PDF parsing is `PdfPig` 0.1.15 (managed, Apache-2.0);
      the model, synthetic ink raster, diffing, clustering, scoring, reports and
      PNG writer are in `S1kdTools.Core/Pdf/`. No native rasteriser and no
      external process. Design notes in `CLAUDE.md`, user-facing docs in
      `doc/PDFDIFF.md`, worked example in `samples/datasets/pdfdiff-demo/`
      (driven by `samples/harnesses/Samples.PdfDiff`, which fails if the
      "improved" stylesheet does not outscore the placeholder one). Tests in
      `PdfDiffToolTests.cs` and `PdfDumpToolTests.cs`.

      Known limits, each deliberate: glyph *shape* is not compared (the raster
      is drawn from measured ink boxes, not a font rasteriser, so two
      toolchains' different font programs do not differ on every glyph edge — a
      wrong typeface at the same metrics shows up as a `font-family` change in
      the structural diff instead); images are treated as mid-grey blocks;
      only vertical shift is compensated when locating regions; white marks are
      ignored; pages are aligned positionally.

- [x] The WYSIWYG editor — a CSDB object edited in a browser, drawn as the page it
      will be published as. No C counterpart; the design is in `doc/EDITOR.md`.

      **The projection.** `Resources/editing/edit.xsl` is a sibling of the
      presentation stylesheets: it reads the same objects and emits an *addressed*
      tree instead of XSL-FO — every paragraph, step, table cell and metadata field
      paired with the XPath of the element it came from, plus the number the page
      will print beside it (the ATA `1.`/`A.`/`(1)`/`(a)` scheme), and inline
      content split into runs. A run is editable text with at most one emphasis, or
      an *atomic* element (dmRef, internalRef, acronym, quantity) the author sees as
      a chip. An element with no template still appears, through a fall-through, so
      an unfamiliar schema opens rather than failing.

      **The engine.** `S1kdTools.Core/Editing/`: `EditModel` (the model a front-end
      draws), `EditProjection` (run the stylesheet, read it), `EditCommands`
      (`setText`/`setAttr`/`insert`/`delete`/`move`), `EditTemplates` (what a new
      element is made of and what may go where), `EditPalette` (the component
      catalogue, each entry projected), `EditSession` (one open document, with
      undo/redo). The XML stays the document of record: a command mutates it and the
      model is re-projected from the result, so nothing is mirrored and the editor
      cannot show what the file does not say. Each run carries the position of the
      element it came from, so an untouched `dmRef` survives an edit to the sentence
      around it as the same node — with its address items and every attribute this
      port has never heard of.

      **Extensible without a fork.** An `EditProfile` carries the stylesheet and the
      vocabulary. `EditStylesheet` loads a projection from the assembly, a file, a
      string or a compiled transform, and resolves `xsl:import` from the
      stylesheet's own directory first and this assembly second — so a house
      stylesheet is a few templates over `edit.xsl` rather than a copy of it.
      `EditTemplateCatalogue` is an overridable class, so a project adds an element
      and the gutter menu, the drop rules and the palette all pick it up.
      `EditProfileTests` does it through the public API only.

      **The back-end.** `src/S1kdTools.Editor.Server` — the CSDB and its sessions,
      the check, the page layout and the endpoints, as `AddS1kdEditor` /
      `MapS1kdEditor`. Presentation stylesheets are optional and the package ships
      none: how a page looks is a publishing decision.

      **The browser half.** `src/S1kdTools.Editor` — a Tesserae component library
      (Transpose C#→JS): the editing surface, a component palette whose cards are
      real projections and drag into the document, and a page preview
      (Tesserae.Pdf). It holds no S1000D knowledge at all.

      **The sample.** `samples/editor/` — a host that is configuration only, a demo
      front-end with the document as WYSIWYG / Monaco source / rendered page over
      one session, ten synthetic data modules and a house set of XSL-FO
      presentation stylesheets. Tested by 36 xUnit tests (`EditingTests.cs`,
      `EditProfileTests.cs`) and 28 Playwright tests (`tests/editor-e2e`) that drive
      the real server, stylesheet and layout engine.

      Generalisation, measured over the 397 CSDB objects in `samples/datasets`
      (Issues 4.0/4.2/5.0, a dozen schemas nobody wrote templates for): every one
      projects, and 99.9% of the authorable text lands in an editable block. What
      the fall-through cannot supply is the presentation intelligence — numbering,
      boxed warnings, headings better than the element name — which is what a house
      stylesheet is for.

      Known limits, each deliberate: markup nested inside markup is flattened (bold
      holding italic comes back as one bold run); validity is reported by the check
      (well-formedness, BREX, and whether it can be laid out) rather than enforced,
      because a module being written is invalid most of the time; and the demo
      server keeps one shared session per data module rather than one per
      connection, which is the shape a real check-out has.

## 4. Cross-cutting
- [x] Common option handling: `--version`, `-h/--help` done per tool; libxml2
      parse opts (`--huge`, `--net`, `--noent`, `--xinclude`, `--xml-catalog`)
      accepted-but-ignored (no System.Xml equivalent — this is the correct .NET
      behaviour, not a gap)
- [x] Embedded resources: `Resources/**` glob + `EmbeddedResources` loader
- [x] Multi-call dispatch (`s1kd-<tool>` argv[0] routing) in CLI
- [x] Packaging: `dotnet pack` for the library (S1kdTools.Core, GPL-3.0-or-later,
      v0.1.0) + single-file self-contained CLI publish (resources resolve from the
      assembly manifest in single-file mode). See README "Packaging".
- [x] Port/port-equivalent of `libs1kd` tests — `Libs1kdParityTests.cs` ports all
      six C test functions from `reference/.../libs1kd/tests/tests.c`.
- [x] Real-world testing dataset under `samples/` — five curated CSDBs sourced
      from upstream open-source S1000D projects (FOSSIG, the S1000D spec-as-CSDB,
      s1kd-tools-doc, S1000D-XSL-Stylesheets, s1kd2db), spanning schema Issues
      4.0/4.2/5.0, each with a README (provenance + license). One tiny CLI
      project per dataset (`samples/harnesses/Samples.*`, in `S1kdTools.slnx`)
      consumes `S1kdTools.Core` and builds the sample files (ls/validate/
      metadata/flatten/brexcheck/refs/syncrefs). The s1000d-spec corpus doubles
      as a negative-test fixture (dangling internalRefs → validate exit 1;
      missing reasonForUpdate → brexcheck exit 1), matching the C tools.

## 5. Upstream sync — s1kd-tools fb42a9f (from 01ab538)
`reference/tools`, `doc/` and the top-level docs match upstream fb42a9f.
- [x] b90a553 Add support for Issue 7: issue 7 is the default of every new*
      tool, newdm/defaults/metadata/brexcheck; issue 6 is a down-issue target
      (`common/to6.xsl`, copied to `Resources/newdm/common` and `Resources/newupf`)
      with `S1000D-H-04-10-0301-00A-022A-D` as its default BREX; the Issue 7 BREX
      (`DMC-S1000D-J-…_001-00`) is embedded and is brexcheck's default for
      `S1000D_7` and schema-less objects. Templates, SNS modules and `to*.xsl`
      under `Resources/` refreshed. Upstream's templates still reference the
      issue 6 (H) BREX in `brexDmRef`; kept as upstream has it.
- [x] faa99f5 Fix logo ICN in ICN catalog: `doc/.icncatalog` only (the README
      half does not apply to this repository's README).
- [x] d2ed8f8 refs -U: titles come from `dmAddressItems/dmTitle` /
      `pmAddressItems/pmTitle`, not the first `techName`/`infoName`/`pmTitle`.
- [x] 0ee0ed4 + fb42a9f instance -G `ORIGCODE[/ORIGNAME[|RPCCODE[/RPCNAME]]]`,
      `-` = default code/name. **Deviation:** the C splits with `strtok`, which
      skips leading delimiters, so its own manpage examples `-G "/Company Name"`
      (sets the code to "Company Name") and `-G "/|12345/Company Name"` do not do
      what the manpage says. The port splits field by field and treats an empty
      field as unset, which agrees with the C for every spec that has no empty
      field and does what the manpage documents for the rest.
- Tool versions follow upstream (brexcheck 6.0.0, defaults 4.0.0, instance
  14.0.0, metadata 4.8.0, newdm 6.0.0, other new* 4.0.0, refs 5.2.3). The usage
  text of `-G` is unchanged upstream and here.

## 6. Package split — Interfaces / Core / Cli

- [x] `S1kdTools.Interfaces` (MIT): `IS1kdTools` (`Editing`, `Brex`, `Rendering`),
      `IResourceResolver`, `EditCommandException` / `EditConflictException`,
      `S1kdToolsProviderAttribute` + `S1kdToolsRuntime` (reflection discovery), and
      the editing model and commands (`Editing/EditModel.cs`: `EditDocument`,
      `EditSection`, `EditBlock`, `EditRun`, `EditAttribute`, `InsertOption`,
      `PaletteEntry`; `Editing/EditCommand.cs`; `Editing/EditJson.cs`), moved from
      Core under the same namespace. `EditTemplateCatalogue.InsertOption` became the
      top-level `InsertOption`.
- [x] Core implements it in `Glue/S1kdToolsGlue.cs`; `EditProfile` implements
      `IS1kdEditProfile`.
- [x] The CLI tool classes (`Tools/*`, `ITool`, `ToolRegistry`) moved from Core to
      `S1kdTools.Cli`. Rendering's library half is `S1kdTools.Core/FoRenderer.cs`
      (`RenderFormat`, `Render`, `MergeFo`, `SerializeFo`); `RenderTool` is the CLI.
      Breaking for a consumer of Core that called a tool class: reference
      S1kdTools.Cli, or use the library API the tool is built on.
- [x] `S1kdTools.Editor` (browser components) and `S1kdTools.Editor.Server` relicensed MIT.
- [x] Tests: `S1kdToolsRuntimeTests` (discovery, every glue method against the
      library's own API).

## Known risks / decisions
- EXSLT coverage in `XslCompiledTransform` (str:/exsl:/dyn:) — shim per stylesheet.
- libxml2 IDREF/IDREFS handling: validate tool reimplements it; replicate the
  hardcoded attribute list from `s1kd-validate.c`.
- Output serialization must byte-match the C tools where tests compare files;
  otherwise compare via canonical XML (C14N).
- libxml2 XML-catalog support has no direct BCL equivalent; implement a minimal
  `XmlResolver` if/when `--xml-catalog` is exercised.

## Accepted platform limitations (won't-fix without a new dependency)
- **fmgen XProc (.xpl) pipelines**: XProc is a full XML pipeline language; .NET
  has no XProc engine. The 10 plain-XSLT front-matter generators are ported; the
  handful of `.xpl` pipeline front-matter types are not.
- **brexcheck EXSLT / XPath-2 objectPaths → xpathError**: `System.Xml` evaluates
  XPath 1.0 only, so BREX `objectPath`s using XPath 2.0 or EXSLT cannot be
  evaluated; such rules are skipped rather than mis-evaluated.
- **Source line numbers for transform-derived nodes** (repcheck `-X`): nodes that
  come out of an `XslCompiledTransform` result tree have no position in the
  original source, so they report line 0. The built-in extraction path has real
  line numbers via `LineInfo`.
- **newdm interactive `-p` prompt + byte-exact output**: the interactive prompt is
  a no-op in-process; output is canonical-XML equivalent, not guaranteed byte-for-
  byte identical to libxml2's serializer.
