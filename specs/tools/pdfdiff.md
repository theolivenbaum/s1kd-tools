# s1kd-pdfdiff

## 1. Purpose

Compares a PDF you rendered (the *actual*, first argument) against a reference PDF made by
another toolchain (second argument) and reports the differences in the terms a
presentation stylesheet is written in: a parity score out of 100 and its five
components, document metrics, per-page metrics, style-property findings, and a detailed
teardown of the first divergent page. It has no upstream C counterpart. All of the
analysis is the library described in [`specs/core/pdf.md`](../core/pdf.md); this file
covers the command line.

Sub-command name `pdfdiff` (multi-call name `s1kd-pdfdiff`). Tool description (for the
host's tool list): `Compare two PDFs and report the differences (for stylesheet work).`
Version string `1.0.0`.

## 2. Synopsis and options

```
s1kd pdfdiff [options] <rendered.pdf> <reference.pdf>
```

`-h` output (exact, `specs/examples/pdfdiff/01-help/expected.stdout`):

```
Usage: s1kd-pdfdiff [options] <rendered.pdf> <reference.pdf>

Compare a PDF you produced against a reference PDF from another toolchain, and
report the differences as stylesheet properties: page count, words per page, ink
per page, where on the page the ink differs, and what changed line by line.

Metrics always cover the whole document. Detailed findings stop at the FIRST
divergent page, because differences cascade and later pages usually restate the
same cause. Use -a to detail every divergent page.

Options:
  -o, --out <file>        Write the report here instead of to stdout.
  -f, --format <fmt>      md (default), json, or summary (the progress line).
  -j, --json <file>       Also write the JSON report here.
  -I, --images <dir>      Write per-page PNGs: rendered, reference, and the
                          reference with differing regions boxed in red.
  -a, --all-pages         Detail every divergent page, not just the first.
  -p, --detail-pages <n>  Detail the first <n> divergent pages. Default 1.
  -l, --max-lines <n>     Line-level entries per detailed page. Default 80.
  -d, --dpi <n>           Ink raster resolution. Default 144 (2 cells per point).
  -t, --threshold <n>     Ink levels (0-255) closer than this are equal. Default 20.
  -D, --dilate <pt>       Join differing pixels this far apart. Default 1.5pt.
  -m, --min-region <f>    Ignore regions smaller than this share of the page.
                          Default 0.0004.
  -T, --tolerance <pt>    Displacement below this is not a move. Default 0.75pt.
  -F, --fail-under <n>    Exit 1 when the parity score is below <n>, rather than
                          on any difference at all. Use this as a build gate.
  -q, --quiet             Print only the one-line progress summary.
  -h, -?, --help          Show usage message.
      --version           Show version information.

Exit status: 0 when the renderings agree (or the score clears --fail-under),
1 when they differ, 2 on a usage or input error.
```

`--version` prints `s1kd-pdfdiff (s1kd-tools) 1.0.0`.

| option | argument | effect | maps to |
|---|---|---|---|
| `-o`, `--out` | file | write the report to this file instead of stdout | |
| `-f`, `--format` | `md`/`markdown`, `json`, `summary`/`line` (case-insensitive) | report format; default Markdown | |
| `-j`, `--json` | file | also write the JSON report (ignored when the format is already json) | |
| `-I`, `--images` | dir | write PNGs for each detailed page | `ImageDirectory` |
| `-a`, `--all-pages` | — | detail every divergent page (overrides `-p`) | `DetailPages = 0` |
| `-p`, `--detail-pages` | int | detail the first *n* divergent pages; default 1; `0` or negative also means all | `DetailPages` |
| `-l`, `--max-lines` | int | line-table rows per detailed page in Markdown; default 80 | `MaxLineEntries` |
| `-d`, `--dpi` | number | raster dpi; default 144 | `Ink.Dpi` |
| `-t`, `--threshold` | int | ink difference threshold; default 20 | `Ink.Threshold` |
| `-D`, `--dilate` | number (pt) | dilation; default 1.5 | `Ink.DilatePt` |
| `-m`, `--min-region` | number | minimum region fraction; default 0.0004 | `Ink.MinRegionFraction` |
| `-T`, `--tolerance` | number (pt) | movement tolerance; default 0.75 | `MovementTolerancePt` |
| `-F`, `--fail-under` | number | exit-code gate on the parity score | |
| `-q`, `--quiet` | — | see 5 | |
| `-h`, `-?`, `--help` | — | print help to stdout, exit 0 | |
| `--version` | — | print version, exit 0 | |

`MaxRegions` (25) has no option.

### Parsing rules

* Arguments are processed left to right; options and files may be interleaved.
* Each option must be a whole argument, matched exactly: **no bundling** (`-qa` →
  `Unknown option: -qa`), no `--opt=value`, no `--` end-of-options marker (`--` is an
  unknown option). The value of a valued option is always the next argument, whatever it
  looks like.
* `-h`/`--version` act immediately when reached: anything before them has already been
  validated (an earlier error wins), anything after is ignored.
* A later occurrence of an option overrides an earlier one.
* An argument that starts with `-` and is longer than one character, and is not an
  option, is an error. A lone `-` is a **file name** (there is no stdin support; it fails
  as `No such file: -`). Anything else is a file.
* Integers (`-p -l -t`) parse with .NET integer rules, invariant culture (leading/trailing
  white space and a leading sign allowed; `2.5` rejected). Numbers (`-d -D -m -T -F`)
  parse as .NET floating-point, invariant culture (sign, decimal point, exponent allowed;
  no thousands separators).
* The format value is checked when the option is read.

After parsing: exactly two files are required; then each file is checked for existence
in order (the first missing one is reported). Then both are loaded and compared.

## 3. Inputs

Two PDF files, by path. No configuration files, no stdin. The paths appear in the reports
exactly as given on the command line.

## 4. Behaviour

1. Build `PdfCompareOptions` from the options (core 10.1) and run
   `PdfComparer.Compare(rendered, reference, options)` (core 10.2). With `-I`, PNGs for the
   detailed pages are written during the comparison (core 7.4).
2. Render the report in the chosen format: Markdown (core 11), JSON (core 12) or the
   progress line (core 10.2).
3. Output as in 5, then exit as in 6.

## 5. Outputs

In order:

1. **Report**: with `-o FILE`, the report text is written to FILE (parent directories
   created; UTF-8 without BOM; written exactly, no newline added — a Markdown report
   therefore ends in `\n\n`, a JSON report ends with `}`, a summary has no newline).
   Otherwise, unless `-q`, the report is written to stdout **followed by a newline**.
2. **`-j FILE`**: if given and the format is not json, the JSON report is written to FILE
   (same rules as `-o`: directories created, no trailing newline). With `-f json` the `-j`
   option is silently ignored.
3. **Quiet line**: if `-q` and the format is not summary, the progress line is written to
   stdout followed by a newline.

Consequences (all captured):

| invocation | stdout | files |
|---|---|---|
| default | Markdown + `\n` | — |
| `-f json` | JSON + `\n` | — |
| `-f summary` | progress line + `\n` | — |
| `-o r.md -j r.json` | nothing | both |
| `-q` | progress line | — |
| `-q -j r.json` | progress line | r.json |
| `-q -f json -j x.json` | progress line | **none** (the JSON report goes nowhere) |
| `-q -f summary` | **nothing at all** | — |
| `-q -o r.md` | progress line | r.md |

Images (`-I DIR`): for each detailed page present in both documents,
`DIR/page-NNN-actual.png`, `DIR/page-NNN-reference.png`, `DIR/page-NNN-diff.png`
(NNN = page number, 3 digits, zero padded; `DIR` created, including parents). Nothing is
written when no page differs. The Markdown report then carries an extra bullet naming
`DIR/page-NNN-diff.png` in the detailed section.

Error messages go to stderr, one line each, prefixed `s1kd-pdfdiff: ERROR: `:

| situation | message (after the prefix) |
|---|---|
| unknown option | `Unknown option: {arg}` |
| valued option at the end | `{option} requires an argument.` (the option as typed, e.g. `-o` or `--out`) |
| bad integer | `{option} expects a whole number, got: {text}` |
| bad number | `{option} expects a number, got: {text}` |
| bad format | `Unknown format: {value as typed}` |
| not exactly two files | `Expected exactly two PDFs: <rendered.pdf> <reference.pdf>.` followed by a second line (no prefix) `Run 's1kd-pdfdiff --help' for usage.` |
| missing file | `No such file: {path}` |
| comparison throws an I/O, invalid-operation or not-supported exception | `{exception message}` |

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | match | `-h`, `--version`; without `-F`: the comparison is `Identical` (no divergent page and no style finding); with `-F n`: `ParityScore ≥ n` |
| 1 | differs | without `-F`: not identical; with `-F n`: `ParityScore < n` (the rounded 2-decimal score is compared) |
| 2 | error | any usage or input error in 5 |

**Known bug**: a file that exists but is not a PDF makes PdfPig throw
`UglyToad.PdfPig.Core.PdfDocumentFormatException` ("Could not find the version header
comment at the start of the document."), which is not among the caught exception types:
the process dies with an unhandled-exception stack trace on stderr and exit code 134
(SIGABRT). The clean room may instead report `s1kd-pdfdiff: ERROR: {message}` and exit 2;
note the choice if you do. (The reimplementation reads with `X-Ray.Pdf`, `specs/core/pdf.md` §1:
do the latter, for that package's exceptions.)

## 7. Built-in data

None.

## 8. Known deviations / quirks

* `-q -f summary` prints nothing; `-q -f json` discards the JSON (5).
* Blank-vs-blank pages are "identical" but report a 40pt vertical shift in JSON (core 7.2).
* Non-PDF input crashes (6).
* `-p` with a value ≤ 0 is the same as `-a`.

## 9. Test scenarios

All under `specs/examples/pdfdiff/` (see its README for the full index).

1. Identical PDFs, Markdown → exit 0, contains `agree on every page`, parity 100.0
   (`03-identical-md`); JSON variant `04-identical-json`.
2. Differing PDFs with `-o report.md -j report.json` → exit 1, `report.md` contains
   `# PDF comparison report`, `report.json` contains `s1kd-pdfdiff/1`, stdout empty
   (`07-demo-improved-out-and-json`).
3. `-f summary` → exit 1, a single line starting `parity=` (`08-demo-summary`).
4. `-q a b` exits 1 for differing PDFs; `-q -F 50` exits 0; `-q -F 99.9` exits 1
   (`09`, `10`: improved scores 81.5, `-F 80` → 0, `-F 90` → 1).
5. `-I DIR` → `page-001-actual.png`, `page-001-reference.png`, `page-001-diff.png` exist,
   each starting with the PNG signature `89 50 4E 47 0D 0A 1A 0A`; A4 at 144 dpi is
   1191×1684, greyscale for the first two and RGB for the diff (`20-images`, `41-images-md`).
6. Usage errors, each exit 2: one input (`30`), three inputs (`31`), a missing file
   (`32`), `--nonsense` (`33`), `-d twelve` (`34`), `-t 2.5` (`35`), trailing `-o` (`36`),
   `-f html` (`37`), `-qa` (`38`), `-` (`39`). `--help` → 0 (`01`).
7. Demo parity figures: baseline `parity=47.1 pages=2/3 words=601/644 text=0.932 pagetext=0.182 ink=0.217 place=0.062 firstdiff=1`;
   improved `parity=81.5 pages=3/3 words=638/644 text=0.991 pagetext=0.992 ink=0.872 place=0.438 firstdiff=1`.
8. `-a` on two differing pages details pages 1 and 2 (`18-all-pages`); default details
   only page 1 and prints the "further page(s) differ" note (`19`).
9. `-l 3` lists 3 line-table rows and the `raise `--max-lines`` note (`21-max-lines`).
10. Different paper sizes → page verdict `PAGE GEOMETRY DIFFERS — 612x792pt against 595x842pt. …`,
    `page.size` finding, images drawn on the union canvas (`28`, `29`).
11. Tuning options are accepted and change the numbers (`22-tuning-options-json`).
