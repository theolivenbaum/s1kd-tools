# s1kd-pdfdump

## 1. Purpose

Describes one PDF: every text line with its position, font, size, weight and colour,
every rule, fill and image, and the layout facts a stylesheet would have had to set to
produce them (paper, margins, body style, leading, indent stops, running heads). It is
the companion to [`s1kd-pdfdiff`](pdfdiff.md), the first step when reverse-engineering a
stylesheet. No upstream C counterpart. The model and the analysis are in
[`specs/core/pdf.md`](../core/pdf.md) (sections 3–5); this file covers the command line
and the output formats specific to this tool.

Sub-command name `pdfdump` (multi-call `s1kd-pdfdump`). Tool description:
`Dump a PDF's page structure and layout measurements.` Version `1.0.0`.

## 2. Synopsis and options

```
s1kd pdfdump [options] <file.pdf>
```

`-h` output (exact, `specs/examples/pdfdump/01-help/expected.stdout`):

```
Usage: s1kd-pdfdump [options] <file.pdf>

Describe what is on a PDF's pages: every text line with its position, font,
size, weight and colour, every rule, fill and image, and the layout the
stylesheet behind it must have set — paper, margins, body font, leading,
indent stops and running heads.

Positions are in points from the top-left of the page; for text lines, `y`
is the baseline.

Options:
  -s, --style             Layout measurements only; no per-page marks.
  -x, --text              Plain text of each page and nothing else.
  -p, --pages <spec>      Pages to dump: "3", "2-5", "1,4-6".
  -J, --json              Emit JSON instead of the readable dump.
  -o, --out <file>        Write here instead of to stdout.
  -h, -?, --help          Show usage message.
      --version           Show version information.
```

`--version` prints `s1kd-pdfdump (s1kd-tools) 1.0.0`.

| option | argument | effect |
|---|---|---|
| `-s`, `--style` | — | document-level facts only, no per-page sections / outlines |
| `-x`, `--text` | — | page text only; **takes precedence over `-s`** in both formats |
| `-p`, `--pages` | spec | restrict the per-page part (sections, outlines, text) to these pages |
| `-J`, `--json` | — | JSON instead of the readable dump |
| `-o`, `--out` | file | write to the file instead of stdout |
| `-h`, `-?`, `--help` | — | help to stdout, exit 0 |
| `--version` | — | version, exit 0 |

Parsing rules are the same as `pdfdiff` (whole-argument exact matches, no bundling, no
`--`, a lone `-` is a file name, later options override earlier, help/version act when
reached; the value of `-p`/`-o` is the next argument whatever it is).

### Page spec

Split on `,`, dropping empty parts. Each part is split at the **first** `-` into at most
two pieces; each piece must parse as a .NET integer (invariant; surrounding white space
and a leading sign allowed). A single number selects that page; `a-b` selects every page
from min(a,b) to max(a,b) (so `3-2` works). A part that fails → error
`Bad page spec: {part}` (e.g. `two`, `1-2-3` because `2-3` is not an integer, `-3`
because the first piece is empty). Pages that do not exist are ignored; a spec with no
parts (`,` or the empty string) selects **no** pages. The spec is parsed **after** the PDF
has been loaded. Document-level facts always cover the whole document regardless of `-p`.

## 3. Inputs

Exactly one PDF path; no stdin, no configuration. The path appears in the output as given.

## 4. Behaviour

1. Parse options; require exactly one file; check it exists.
2. Load it (`PdfExtractor.Load`), parse `-p`, compute `StyleAnalyser.Analyse(document)`,
   select pages (in document order) matching the spec (all pages when no `-p`).
3. Produce the text or JSON output (5), write it (5.3), exit 0.

## 5. Outputs

### 5.1 Readable dump

**Text-only (`-x`)**: for each selected page, the line `=== page {n} ===` followed by the
page text (its lines' texts joined with `\n`; a page with no lines gives an empty line)
and a newline.

**Otherwise** (exact layout; labels are padded to 15 columns; `—` is U+2014):

```
# {path}

pages          {page count}
words          {word count}
paper          {PaperName} ({Width:F1}x{Height:F1}pt)
margins        left {L}  right {L}  top {L}  bottom {L}
body style     {Body.Key or "(no text)"}
leading        {Leading:F1}pt[  ({LineHeightRatio:F2}x the body size)]
graphics       {RuleCount} rule(s), {FillCount} fill(s), {ImageCount} image(s)
running head   {RunningHeader joined with " | "}
running foot   {RunningFooter joined with " | "}

## Text styles (most glyphs first)

  {Glyphs,7} glyphs  {Lines,4} lines  {Key}
                             e.g. "{Sample}"
...

## Indent stops (line-start x, and how many lines use it)

  x={X,7:F1}pt ({mm,6:F1}mm)  {Lines} line(s)
...

```

* `{L}` = `{pt,6:F1}pt ({mm:F1}mm)` (value right-aligned in 6 columns), e.g.
  `left   70.9pt (25.0mm)`. All margins here are the **document** margins (core 5.5).
* The leading suffix appears only when the ratio > 0 (two spaces before the parenthesis).
* `running head` / `running foot` lines appear only when non-empty (note: joined with an
  ASCII ` | `, unlike pdfdiff's ` ⏐ `).
* Text styles: the first **15** document font usages, two lines each; the second line is
  29 spaces then `e.g. "…"`. The section always appears (with a blank line), even when
  empty.
* The indent-stop section appears only when there are document indent stops (core 5.5:
  ≥ 2 lines, top 8, by X).
* With `-s` the output stops here.

Then, for each selected page:

```
## Page {n} — {Width:F1}x{Height:F1}pt, {line count} line(s), {graphic count} graphic mark(s), {word count} words

   content box  {ContentBounds as "(x,y) wxhpt", or "(blank page)"}
   margins      left {L}  right {L}  top {L}  bottom {L}

   {mark}
   ...

```

where the margins are that page's (core 5.2) and the marks are all lines and graphics
merged, ordered by y then x (stable, lines before graphics on ties), each indented 3
spaces:

* line: `y={Baseline,7:F1} x={Left,6:F1} w={Width,6:F1}  {FontSize,5:F1}pt {FontName}[ bold][ italic][ {Color} unless #000000]  "{Text}"` — the text is **not** truncated or escaped here;
* graphic: `y={Top,7:F1} x={Left,6:F1} w={Width,6:F1}  {kind lower-case} h={Height:F1}pt {Color}`
  (`{Color}` is `(image)` for images).

Example lines from the demo reference:

```
   y=   41.5 x=  70.9 w= 143.9    8.0pt Liberation Serif  "AIRCRAFT MAINTENANCE MANUAL"
   y=   46.6 x=  70.9 w= 473.4  rule h=0.7pt #000000
   y=   90.6 x=  70.9 w= 186.8   18.0pt Liberation Serif,Bold bold  "Hydraulic power system"
```

### 5.2 JSON (`-J`)

System.Text.Json, indented, default encoder (non-ASCII and `"`, `+`, `&`, `'`, `<`, `>`
escaped as `\uXXXX`), no trailing newline — the same serialisation rules as the pdfdiff
JSON report (core 12). Rounding here is plain `Math.Round` (always finite). Keys in order:

| key | value |
|---|---|
| `schema` | `"s1kd-pdfdump/1"` |
| `path` | path as given |
| `pages`, `words` | counts |
| `paper` | `PaperName` |
| `pageWidthPt`, `pageHeightPt` | first page size, 2 decimals |
| `marginsPt` | `{left, right, top, bottom}`, 2 decimals (document margins) |
| `bodyStyle` | `Body.Key` or null |
| `leadingPt` | 2 decimals |
| `lineHeightRatio` | 3 decimals |
| `fonts` | first **20** font usages: `font, sizePt, bold, italic, color, glyphs, lines, sample` |
| `indentStopsPt` | `[{x, lines}]` document indent stops |
| `runningHeader`, `runningFooter` | string arrays |
| `rules`, `fills`, `images` | counts |
| `text` | only with `-x`: `[{page, text}]` for the selected pages |
| `outlines` | only without `-x` and without `-s`: for each selected page the OUTLINE object of core 12 (`widthPt, heightPt, lines, graphics`) with `page` appended as its **last** key |

### 5.3 Destination

With `-o FILE` the output is written to FILE (parent directories created, UTF-8 without
BOM, no newline added). Otherwise it is written to stdout **followed by a newline** (so a
readable dump, which itself ends with a blank line, ends in `\n\n` on stdout plus one more,
and JSON ends `}\n`).

### 5.4 Errors

stderr, prefix `s1kd-pdfdump: ERROR: `:

| situation | message |
|---|---|
| unknown option | `Unknown option: {arg}` |
| `-o`/`-p` without a value | `{option} requires an argument.` |
| not exactly one file | `Expected exactly one PDF.` then `Run 's1kd-pdfdump --help' for usage.` |
| missing file | `No such file: {path}` |
| bad page spec | `Bad page spec: {part}` |
| load throws I/O, invalid-operation or not-supported | `{exception message}` |

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | success | output produced; `-h`; `--version` |
| 2 | error | any error in 5.4 |

**Known bug**: a non-PDF file crashes with an unhandled PdfPig
`PdfDocumentFormatException` and stack trace (exit 134), as in pdfdiff.

## 7. Built-in data

None.

## 8. Known deviations / quirks

* `-x -s` behaves as `-x`.
* `-p 9` on a 1-page document prints the document header only (no page sections).
* A one-page document's running head may be ordinary first-page text (core 5.6), e.g.
  `running head   Heading (page #)`; on a 1-page table, `LeftCell | RightCell`.

## 9. Test scenarios

Under `specs/examples/pdfdump/`:

1. Default dump of the 3-page demo reference: exit 0; contains `pages          3`,
   `## Page 1`, `## Page 2`, `MAINTENANCE MANUAL`; the help mentions "baseline"
   (`03-default-reference`, `01-help`). Facts: paper A4, left margin 70.9pt (25.0mm), body
   `Liberation Serif 10.0pt`, leading 12.5pt (1.25x), header
   `AIRCRAFT MAINTENANCE MANUAL | DMC-S#KDPDF-A-#-#-#-#A-#AD`, footer
   `Issue # — #-#-# | Page #`, 61 rules, 5 fills.
2. `-s`: contains `body style` and `leading`, no `## Page 1` (`04-style-only`).
3. `-x`: contains `=== page 1 ===` and the text, no `body style` (`05-text-only`).
4. `-p 2`: contains `## Page 2`, no `## Page 1 —` (`09-page-2`); `-p 1,3` (`10`),
   reversed range `-p 3-2` (`11`), non-existent page (`12`), empty spec `-p ,` prints just
   a newline (`37`).
5. `-J`: schema `s1kd-pdfdump/1`, paper `A4`, left margin > 60, non-empty `outlines`
   (`06-json`); `-J -s` has no outlines (`07`); `-J -x` has `text` instead (`08`).
6. `-o out/dump.txt`: file written in a new directory, stdout empty (`13-out-file`).
7. Two-column table: two lines on baseline 66.1 at x 56.7 and 255.1 (`14-columns`).
8. Blank page: margins 0.0, `(no text)`, `(blank page)` (`19-blank-page`).
9. Rule and fill marks in JSON outlines (`16-rule-and-fill`), shading in text (`17-shade`).
10. US Letter page: `paper` `US Letter` (`20-paper-letter-json`).
11. Errors, exit 2: no file (`30`), two files (`31`), missing file (`32`), `-p two` (`33`),
    `-p 1-2-3` (`34`), `-p 1-9 --nonsense` (`35`), trailing `-p` (`36`).
