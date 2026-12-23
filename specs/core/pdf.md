# Core: PDF comparison library (`S1kdTools.Pdf`)

Status: complete for the behaviour of the original as of this writing. Tools that use
it: [`s1kd-pdfdiff`](../tools/pdfdiff.md) and [`s1kd-pdfdump`](../tools/pdfdump.md).
User-facing background: `doc/PDFDIFF.md` (visible to the clean room). Worked example:
`samples/datasets/pdfdiff-demo/`. Transcripts: `specs/examples/pdfdiff/`,
`specs/examples/pdfdump/`.

## 1. Purpose

The library reads a *rendered* PDF back into a simple page model (text lines with
font/size/weight/colour and position, plus non-text marks), derives layout facts from
it (paper, margins, body font, leading, indent stops, running heads), and compares two
such documents: a synthetic ink raster per page, a pixel diff clustered into regions, a
line-by-line structural diff, a style-property diff, a parity score out of 100, and
Markdown/JSON reports. There is no C counterpart; it is .NET-only.

Everything is pure managed code. The original parses PDF with PdfPig 0.1.15, and this
document describes its results in PdfPig's terms.

**Decision (December 2026): the reimplementation reads PDF with `X-Ray.Pdf`** (NuGet,
MIT, pure managed, net11.0, namespace `XRay.Pdf`; 26.12.9842 or later), not with PdfPig.
The names of PdfPig's API below therefore say *what quantity is meant*, not what to call:

* a **letter** is one shown glyph with its Unicode text, font name, bold / italic /
  weight, point size (the size as drawn on the page, text matrix included), fill colour,
  and start of baseline;
* a **word** is a run of letters separated by a space or a visible gap, with the union of
  its letters' boxes as its box. A letter's box is horizontally its advance and
  vertically its glyph outline; where the package gives another vertical extent, prefer
  the outline, because region and ink results depend on it;
* a **path** is one painted path with its fill or stroke colour and the bounds of its
  geometry without line width; an **image** is one drawn image with the box it covers.

Exact equality with the oracle is no longer required for the numbers that come out of the
reading library. Required: same lines with the same text, font, size, weight, colour and
order; positions and boxes within 0.5 pt; same marks and kinds; and in the examples of
`pdfdiff` and `pdfdump` the same exit code, findings, and pages reported as different,
with scores within 0.5. Record any example that differs, with the reason, in
`PROGRESS.md`.

## 2. Conventions that hold everywhere

* **Units are PDF points** (1/72 in). Millimetres, where shown, are `pt × 25.4 / 72`.
* **Coordinates are top-left**: origin at the top-left corner of the page's crop box,
  `X` to the right, `Y` **downwards**. The PDF bottom-left convention is converted once,
  during extraction, and nothing else ever sees it.
* **Rounding.** All rounding to N decimals is .NET `Math.Round(value, N)`, which rounds
  half **to even** (banker's rounding). This matters for font sizes (rounded to 0.1)
  and indent-stop grouping (rounded to whole points).
* **Number formatting** is .NET formatting under the **invariant culture** (the host is
  built with invariant globalization). Where this spec writes `F1`, `F3`, `P0`, `P1` or
  a custom pattern such as `+0.0;-0.0;0.0`, it means exactly that .NET format string,
  invariant culture. Consequences worth knowing: `P0`/`P1` print a space before the
  percent sign (`48 %`, `66.7 %`); `F` formats of a negative value that rounds to zero
  print `-0.0`; a three-section custom pattern prints a value that rounds to zero with the
  third section (so `+0.0;-0.0;0.0` gives `0.0` for 0.04 and for -0.04); a two-section
  pattern `+0.0;-0.0` gives `+0.0` for 0 and for a negative value that rounds to zero.
* **Medians**: sort ascending; odd count → middle element; even count → mean of the two
  middle elements; empty → 0.
* **"Most frequent" / "dominant"** choices are made by grouping in first-occurrence
  order and taking the group with the highest count; ties go to the group that occurred
  **first**. Every sort described below is **stable** (ties keep their prior order)
  unless stated.
* **Colours** are lowercase `#rrggbb`. Each channel is `round(clamp(v,0,1) × 255)`
  (round half to even), from PdfPig's `IColor.ToRGBValues()`. A missing colour is
  `#000000`.
* **Darkness** of a colour: `clamp(1 − (0.299 r + 0.587 g + 0.114 b), 0, 1)` with
  channels in 0..1; a missing colour has darkness 1.0. For a `#rrggbb` string the same
  formula is applied to the parsed channels (`/255`); a string that is not exactly 7
  characters starting with `#` (e.g. `(image)`) has darkness 1.0.

## 3. The page model

### 3.1 `Rect`

An immutable value type `(X, Y, Width, Height)` in top-left points. Derived:
`Left = X`, `Top = Y`, `Right = X + Width`, `Bottom = Y + Height`,
`CentreX`, `CentreY`, `Area = Width × Height`, `IsEmpty = Width ≤ 0 || Height ≤ 0`.

* `FromEdges(left, top, right, bottom)`.
* `Union(other)`: smallest rect containing both.
* `Intersects(other)`: strict overlap on both axes (`Left < other.Right && Right > other.Left && …`).
* `IntersectionArea(other)`: overlap width × height, 0 if either is ≤ 0.
* `ToString()`: `({X:F1},{Y:F1}) {Width:F1}x{Height:F1}pt`, e.g. `(70.9,36.2) 473.4x751.4pt`.
  (Used verbatim in the `pdfdump` "content box" line.)

### 3.2 `MarkKind`

`Text, Rule, Fill, Stroke, Image` (in this order; lower-cased names appear in outputs:
`rule`, `fill`, `stroke`, `image`). `Text` is never used for a `GraphicMark`.

### 3.3 Types

| type | members |
|---|---|
| `WordBox` | `Text` (string), `Bounds` (Rect). |
| `TextLine` | `Text`; `Bounds`; `Baseline` (distance from page top, pt); `FontName` (dominant font, subset tag stripped); `FontSize` (dominant size, already rounded to 0.1); `Bold`; `Italic`; `Color` (`#rrggbb`); `Words` (list of `WordBox`, left to right); `GlyphCount` (letters on the line); `StyleKey`. |
| `GraphicMark` | `Kind`, `Bounds`, `Color` (`#rrggbb`, or the literal `(image)` for images), `Darkness` (0..1). |
| `PdfPageModel` | `Number` (1-based), `Width`, `Height` (crop box, pt), `Rotation` (degrees, from PdfPig; stored, not used by any output), `Lines`, `Graphics`, `ContentBounds` (Rect?, null when the page has no marks), `Words` (every word text of every line, line order then word order), `WordCount`, `Text` (line texts joined with `\n`). |
| `PdfDocumentModel` | `Path` (exactly the path string the caller passed), `Pages`, `PageCount`, `WordCount` (sum over pages), `Words` (all pages' words concatenated). |

`TextLine.StyleKey` = `"{FontName} {FontSize:F1}pt"` + `" bold"` if bold + `" italic"`
if italic + `" "` + `Color`. Example: `Liberation Serif,Bold 14.0pt bold #000000`.
(Note: the colour is **always** present in `StyleKey`, unlike `FontUsage.Key` below.)

## 4. Extraction (`PdfExtractor`)

### 4.1 Opening

`Load(path)` opens the file with PdfPig `PdfDocument.Open(path, new ParsingOptions { UseLenientParsing = true })`
and reads pages 1..`NumberOfPages` via `GetPage(i)`. A null path is an argument error.
Exceptions from PdfPig are **not** caught here (see the tools for what happens).

### 4.2 Page frame

The frame is the **page as displayed**: the crop box, turned by the page's `/Rotate`, with its
top left corner at 0,0 and y growing downwards. `Width` and `Height` are those of the displayed
page (exchanged for a rotation of 90 or 270). The offset of a crop box that does not start at 0,0
is subtracted once. `Number` is the 1-based page number and `Rotation` the page's rotation in degrees.

(The original subtracted the crop box offset twice and moved the marks of a turned page out of the
page; the reimplementation deliberately does not. See Q-800.)

### 4.3 Words → lines

1. Take PdfPig's `page.GetWords()` (the parameterless overload, i.e. PdfPig's default
   word extractor). Skip a word whose `Text` is null/empty/whitespace or which has no
   letters.
2. For each kept word: **baseline** = `originTop − median(letter.StartBaseLine.Y over its letters)`;
   **bounds** = mapped `word.BoundingBox`.
   The bottom of a word's box is its baseline (descenders are not included; only a word made of
   underscores alone lies below it), its top the highest glyph outline, and its right edge the larger
   of the last letter's advance and its outline's right edge.
3. Sort the words by baseline ascending, then by bounds-left ascending.
4. Walk them in that order, accumulating a "current" group. Before adding a word to a
   non-empty group, compute the group's dominant size *S* (see 4.5, over all letters of
   the words in the group) and `tolerance = max(0.8, 0.35 × S)`. If
   `word.baseline − baseline of the last word added to the group > tolerance`, close the
   group (turn it into lines, step 5) and start a new one. Note the comparison is with the
   **last** word added, not the first, and only a downward jump closes a group.
5. Turn a closed group into one or more lines (**column split**): order its words by
   left edge; *S* = dominant size of all its letters; `columnGap = max(10.0, 2.5 × S)`.
   Walk left to right; whenever `word.Left − previousWord.Right > columnGap` (previous =
   the last word of the current run), end the run as a line and start a new one. So two
   table cells on one baseline become two lines (scenario: a 2-column table with
   `LeftCell` / `RightCell` gives two lines, the second about 200pt further right).
6. Lines are emitted in the order produced (group order, then left to right within a group).

### 4.4 Building a line

For the words of one run, ordered by left edge, with all their letters:

| field | rule |
|---|---|
| `Text` | word texts joined by a single space |
| `Bounds` | union of the word bounds |
| `Baseline` | median of the words' baselines |
| `FontName` | dominant normalised font name over letters (4.5); `(unknown)` if none |
| `FontSize` | `Math.Round(dominant size, 1)` |
| `Color` | dominant letter colour (`#rrggbb`), `#000000` if none |
| `Bold` | font name contains `bold` or `black` (case-insensitive), **or** any letter's PdfPig `FontDetails.IsBold`, **or** any letter's `FontDetails.Weight ≥ 600` |
| `Italic` | font name contains `italic` or `oblique` (case-insensitive), **or** any letter's `FontDetails.IsItalic` |
| `Words` | one `WordBox` per word (text, bounds), left to right |
| `GlyphCount` | number of letters |

### 4.5 Dominants and font names

* **Dominant size**: group letters by `Math.Round(letter.PointSize, 1)`; most frequent
  group key; 0 when there are no letters.
* **Dominant font**: group by normalised `letter.FontDetails.Name`; most frequent.
* **Dominant colour**: group by `#rrggbb` of `letter.Color`; most frequent.
  CMYK becomes red = (1 − c)(1 − k), green = (1 − m)(1 − k), blue = (1 − y)(1 − k); for graphics too.
* **`NormaliseFontName(name)`** (public): null or empty → `(unknown)`; if the name is
  longer than 7 characters and its 7th character (index 6) is `+`, drop the first 7
  characters (the subset tag). `VDMHZV+Liberation Serif` → `Liberation Serif`;
  `Times` → `Times`. FOP.Sharp output yields names such as `Liberation Serif`,
  `Liberation Serif,Bold`, `Liberation Serif,Italic`.

### 4.6 Graphics

For each PdfPig path in `page.Paths`:

1. `box = path.GetBoundingRectangle()`; skip if null. (This is PdfPig's geometric
   bounding box: it does **not** include stroke width.)
2. Colour = `path.FillColor` if `path.IsFilled`, else `path.StrokeColor`. Darkness from
   that colour (2). **Skip** if darkness `< 0.04` (white or near-white paint).
3. Map to a Rect. Skip only if **both** width ≤ 0 and height ≤ 0.
4. `thin = min(w,h)`, `along = max(w,h)`. Kind = `Rule` if `thin ≤ 3.0 && along ≥ 4 × thin`;
   otherwise `Fill` if filled, else `Stroke`. (A zero-thickness horizontal or vertical
   path is therefore always a rule.)
5. Record `Kind`, `Bounds`, `Color` (`#rrggbb`), `Darkness`.

Then for each `page.GetImages()`: kind `Image`, bounds = mapped `image.BoundingBox`,
colour the literal string `(image)`, darkness **0.5** (images are never decoded).

Graphics order: paths in PdfPig order, then images.

### 4.7 Content bounds

Union of every line's bounds and every graphic's bounds (lines first); null when there
are none.

## 5. Layout facts (`StyleAnalyser`, `PageStyleFacts`, `DocumentStyleFacts`)

### 5.1 `FontUsage`

`Font, Size, Bold, Italic, Color, Glyphs, Lines, Sample`, and
`Key = "{Font} {Size:F1}pt"` + `" bold"`? + `" italic"`? + (`" " + Color` **only when
Color is not `#000000`**). Example: `Liberation Serif 10.0pt`,
`Liberation Serif,Bold 18.0pt bold`.

Building a font list from a set of lines: group lines by the 5-tuple
(FontName, FontSize, Bold, Italic, Color) in first-occurrence order; per group
`Glyphs = Σ GlyphCount`, `Lines = count`, `Sample` = the text of the group's **longest**
line (first such on ties), truncated to 60 (see truncation below); order groups by
`Glyphs` descending (stable).

**Truncation to N** (used for samples): if length ≤ N keep; otherwise the first N−1
characters followed by `…` (U+2026). So a truncated sample is exactly N characters.

### 5.2 Per page (`Analyse(PdfPageModel)`)

| field | rule |
|---|---|
| `PageNumber, Width, Height, ContentBounds` | copied |
| `PaperName` | `PaperName(Width, Height)` (5.4) |
| `MarginLeft` | `ContentBounds.Left`, 0 when no content |
| `MarginTop` | `ContentBounds.Top`, 0 when no content |
| `MarginRight` | `Width − ContentBounds.Right`, 0 when no content |
| `MarginBottom` | `Height − ContentBounds.Bottom`, 0 when no content |
| `Fonts` | font list (5.1) over the page's lines |
| `Body` | first of `Fonts`, or null |
| `Leading` | 5.3 |
| `LineHeightRatio` | `Leading / Body.Size` when Body has Size > 0, else 0 |
| `IndentStops` | group the page's lines by `Math.Round(Bounds.Left, 0)` (first-occurrence order), make `(X, count)`, sort by count descending (stable), take 6, then sort by X ascending |
| `HeaderLines` | lines with `Baseline ≤ 0.15 × Height` |
| `FooterLines` | lines with `Baseline ≥ 0.85 × Height` (computed as `Height × (1 − 0.15)`) |
| `Rules` | graphics of kind Rule |
| `Fills` | graphics of kind **Fill or Stroke** |
| `Images` | graphics of kind Image |
| `LineCount`, `WordCount` | counts |

Note the margins are measured from *all* ink (text and graphics), so a page whose content
stops half-way has a huge bottom margin (a one-page fixture shows `bottom 739.8pt`).

### 5.3 Leading (per page)

With the page `Body` (none or size ≤ 0 → leading 0): take the baselines of the lines whose
`FontName` equals `Body.Font` **and** `|FontSize − Body.Size| < 0.05` (bold, italic and
colour are ignored here), sort ascending, take consecutive differences, keep those with
`0.1 < gap < 3 × Body.Size`, and return their median (0 if none).

### 5.4 Paper names (`PaperName(width, height)`, public)

Known sizes, checked in this order, each first portrait then landscape; "close" means
`|a − b| < 2.0`:

| name | width | height |
|---|---|---|
| A3 | 841.89 | 1190.55 |
| A4 | 595.28 | 841.89 |
| A5 | 419.53 | 595.28 |
| US Letter | 612.0 | 792.0 |
| US Legal | 612.0 | 1008.0 |
| US Tabloid | 792.0 | 1224.0 |

Portrait match → the name; landscape match (width close to the height and vice versa) →
`"{name} landscape"`. No match → `"{width:F1}x{height:F1}pt"`. Examples: `A4`,
`A4 landscape` (841.89×595.28), `US Letter`, `400.0x400.0pt`.

### 5.5 Whole document (`Analyse(PdfDocumentModel)`)

| field | rule |
|---|---|
| `Pages` | per-page facts |
| `PaperName, Width, Height` | from the **first** page; with no pages `(none)`, 0, 0 |
| `MarginLeft/Right/Top/Bottom` | the **minimum** of that per-page margin over pages that have content (0 if none). (Minimum, not median: a margin is the closest the ink ever gets to that edge.) |
| `Fonts` | font list (5.1) over **all lines of all pages** |
| `Body` | first of `Fonts` or null |
| `Leading` | median of the per-page `Leading` values that are > 0 |
| `LineHeightRatio` | `Leading / Body.Size` (Body size > 0), else 0 |
| `IndentStops` | over all lines of all pages: group by `Math.Round(Left, 0)`, keep groups with **≥ 2** lines, sort by count desc (stable), take **8**, sort by X asc |
| `RunningHeader` / `RunningFooter` | 5.6 |
| `RuleCount, FillCount, ImageCount` | sums of per-page `Rules`, `Fills` (Fill+Stroke), `Images` |

### 5.6 Running header / footer

* No pages → empty.
* Single-page document: quorum 1, and the band is narrowed to `Baseline ≤ 0.08 × Height`
  (header) or `Baseline ≥ Height − 0.08 × Height` (footer), applied on top of the 15 % band.
* Several pages: quorum 2, band = the page's `HeaderLines` / `FooterLines` (15 %).
* For each page, take the band lines' texts with digits masked (`MaskDigits`), de-duplicated
  within the page, and count on how many pages each masked text occurs (dictionary in
  first-seen order).
* Result: texts with count ≥ quorum, sorted by count descending (stable, so first-seen
  order on ties), at most **6**.

`MaskDigits(text)` (public): every maximal run of consecutive digit characters
(`char.IsDigit`) is replaced by a single `#`. `Page 1 of 12` → `Page # of #`;
`DMC-S1KD-A-00` → `DMC-S#KD-A-#`; `no digits` unchanged.

Because the 15 % band is wide, ordinary first-page text can count as a running head on a
one-page document only if it is inside 8 %; e.g. a single page whose first line
"Heading (page 1)" sits at baseline 66.1 on A4 (8 % = 67.4) reports
`running head   Heading (page #)`.

`ToMillimetres(points)` (public) = `points × 25.4 / 72`.

## 6. Ink raster (`InkRaster`)

A page drawn as an 8-bit **ink** grid: 0 = bare paper, 255 = solid black. It is
**synthetic** — each mark's measured box is painted as a uniform block — so two different
font programs at the same metrics produce no difference.

* `Render(page, dpi = 144.0, canvas = null)`: `scale = dpi / 72` cells per point. Canvas
  size `(W, H)` defaults to the page's size. Grid size
  `max(1, ceil(W × scale)) × max(1, ceil(H × scale))`. (A4 at 144 dpi: 1191 × 1684.)
* **Paint order**: all graphics first (in model order), then for every line every word.
  * Graphic: intensity = mark darkness; minimum extent **1.0 cell** for `Rule`, 0 for
    everything else.
  * Word: intensity = darkness of the line colour × **0.45**; minimum extent **0.5 cell**.
* **Painting a rect** with intensity *I* and minimum extent *m*: if *I* ≤ 0 do nothing.
  Convert to cell coordinates `x0 = Left×scale, y0 = Top×scale, x1 = Right×scale, y1 = Bottom×scale`.
  If `x1 − x0 < m`, re-centre to width *m* around the midpoint; same for y. Visit cells
  `cx` from `max(0, floor(x0))` to `min(Wc−1, ceil(x1)−1)` and `cy` likewise. For each,
  `coverX = min(cx+1, x1) − max(cx, x0)`, `coverY` likewise; skip if either ≤ 0.
  `add = (int)Math.Round(I × coverX × coverY × 255)` (half-to-even); skip if ≤ 0;
  `cell = min(255, cell + add)` (accumulating, saturating).
* `InkThreshold = 24`: a cell ≥ 24 counts as **inked**.
* `InkCoverage()` = inked cells / all cells; `InkCells()` = inked count;
  `RowProfile()` = inked cells per row; `ToPoints(cells) = cells / scale`.
* Properties: `Cells` (row-major bytes), `Width`, `Height` (cells), `Scale`,
  `PageWidth`, `PageHeight` (canvas, pt).

## 7. Ink diff (`InkDiff`)

### 7.1 Options (`InkDiffOptions`)

| member | default | meaning |
|---|---|---|
| `Dpi` | 144.0 | raster resolution |
| `Threshold` | 20 | cells whose ink differs by **more than** this differ |
| `DilatePt` | 1.5 | dilation radius in points |
| `MinRegionFraction` | 0.0004 | minimum region size as a share of page cells |
| `MaxRegions` | 25 | regions kept per page |

### 7.2 `Compare(actual, reference, options = null)` → `InkPageDiff`

1. `GeometryMatches = |Δwidth| < 1.0 && |Δheight| < 1.0`.
2. Canvas = (max of widths, max of heights). Render both pages onto it (both top-left
   aligned).
3. **Unaligned metrics** over all *n* cells, with `a` = ours, `b` = reference:
   * `DifferingFraction` = count(|a−b| > Threshold) / n
   * `MeanAbsError` = Σ|a−b| / n / 255
   * `InkIoU` = count(both inked) / count(either inked); **1.0** when nothing is inked
   * `ActualInkCoverage`, `ReferenceInkCoverage` = `InkCoverage()` of each
   * `InkRatio` = coverageA / coverageB if coverageB > 1e-9; otherwise 1.0 if
     coverageA ≤ 1e-9, else +∞.
4. **Best vertical alignment** (in cells): row profiles `pa`, `pb`, `N = min(lengths)`;
   N = 0 → 0. `limit = min((int)(40 × scale), max(1, N / 4))` (integer division).
   For `shift` from `−limit` to `+limit` ascending: `cost` = mean over the rows `y` with
   `0 ≤ y+shift < N` of `|pa[y] − pb[y+shift]|`; keep the shift with the **strictly**
   smallest cost (so ties go to the most negative shift). Meaning: our row `y`
   corresponds to reference row `y + alignment`.
   * `VerticalShiftPt = −alignment / scale` (positive = our content sits lower).
   * `RegionsShiftCompensated = alignment ≠ 0`.
   * **Quirk:** two blank pages give every shift cost 0, so the search returns `−limit`
     and reports `VerticalShiftPt = +40` (at 144 dpi) and
     `RegionsShiftCompensated = true` although nothing differs. Example
     `pdfdiff/27-blank-pages-json`.
5. **Difference mask** in the reference frame: cell (x, y) is set when
   `|a[x, y − alignment] − b[x, y]| > Threshold`, where `a` outside the grid reads 0.
6. **Dilation**: radius `r = max(1, round(DilatePt × scale))` cells (default 3). A square
   (Chebyshev) dilation: every cell within `r` cells horizontally **and** within `r`
   vertically of a set cell becomes set (separable: rows first, then columns).
7. **Connected components** of the dilated mask, **4-connected**, discovered by scanning
   cells in row-major order. A component is kept if its cell count ≥
   `minCells = max(4, round(MinRegionFraction × n))` (A4 at 144 dpi: 802). Each kept
   component yields its bounding box `(X0, Y0, X1, Y1)` (inclusive) and cell count.
8. **Describe** each component (7.3), then order: non-`Displaced` kinds first, then by
   `Bounds.Area` descending (stable, so discovery order on ties). `TotalRegions` = number
   of components; `Regions` = the first `MaxRegions`.
9. `HasDifference = TotalRegions > 0 || !GeometryMatches`. Also carried:
   `ActualWidth, ActualHeight, ReferenceWidth, ReferenceHeight` (page sizes, not canvas).

### 7.3 Describing a region

* `bw = X1−X0+1`, `bh = Y1−Y0+1`. Sampling step `step = max(1, (bw × bh) / 4000)`
  (integer division). For every row `y` of the box and columns `x = X0, X0+step, …, ≤ X1`:
  add `b[x, y]` to the reference sum and `a[x, y − alignment]` (0 when that row is outside
  the grid) to ours. `ActualInk`, `ReferenceInk` = sum / samples / 255.
* `Bounds` (reference frame, pt) = `(X0/scale, Y0/scale, bw/scale, bh/scale)`.
  `ourBounds` = Bounds moved by `−alignment/scale` in Y.
* `PageFraction` = component cell count (of the **dilated** mask) / (grid width × height).
* `Where`: if `Width > 0.8 × canvasWidth` and `Height > 0.8 × canvasHeight` →
  `the whole page`. Otherwise with `cx = CentreX / max(1, canvasWidth)`,
  `cy = CentreY / max(1, canvasHeight)`: row = `top` if cy < 0.33, `middle` if < 0.67,
  else `bottom`; column = `left` if cx < 0.33, `centre` if < 0.67, else `right`;
  result `"{row}-{column}"` (e.g. `top-left`, `middle-centre`, `bottom-right`).
* `ReferenceText` = texts of reference lines whose `Bounds.IntersectionArea(Bounds)` >
  `0.4 × line area`, in line order, at most 6. `ActualText` = the same over our lines with
  `ourBounds`.
* `InkGap = ActualInk − ReferenceInk`.

**Classification** (`Kind`):

1. `gap = ActualInk − ReferenceInk`; `gapThreshold = max(0.06, 0.35 × max(ActualInk, ReferenceInk))`.
   If `|gap| ≤ gapThreshold` → `Displaced`.
2. Otherwise `missing = gap < 0`. The *source* side is the reference (box = `Bounds`)
   when missing, else ours (box = `ourBounds`); *other* is the opposite side and box.
3. Region is **rule-shaped** when `min(W,H) ≤ 6.0` and `max(W,H) ≥ 6 × min(W,H)`
   (region bounds in pt). If rule-shaped **and** the source page has a `Rule` mark whose
   intersection with the source box is > 25 % of that mark's own area **and** the other
   page has no such Rule in the other box → `MissingRule` / `ExtraRule`. (A zero-area rule
   can never satisfy "> 25 % of its area".)
4. Else if fill coverage of the source box > 0.5 **and** fill coverage of the other box
   < 0.2 → `MissingFill` / `ExtraFill`. Fill coverage = Σ intersection area of `Fill`-kind
   marks (not `Stroke`) with the box ÷ box area, capped at 1; 0 for an empty box.
5. Else → `MissingInk` / `ExtraInk`.

`Summary` text per kind (exact):

| kind | summary |
|---|---|
| `MissingInk` | `ink missing from ours — glyphs, a graphic or a fill` |
| `ExtraInk` | `ink we draw that the reference does not` |
| `MissingRule` | `a rule or border the reference draws and we do not` |
| `ExtraRule` | `a rule or border we draw and the reference does not` |
| `MissingFill` | `a shaded area the reference has and we do not` |
| `ExtraFill` | `a shaded area we draw and the reference does not` |
| `Displaced` | `the same ink, displaced or reshaped` |

Enum order: `MissingInk, ExtraInk, MissingRule, ExtraRule, MissingFill, ExtraFill, Displaced`.

### 7.4 Diagnostic images (`WriteImages(directory, pageNumber, actual, reference, diff, options)`)

Re-renders both pages onto the max canvas at `options.Dpi`, creates the directory, and
writes three PNGs (file names use the page number zero-padded to 3 digits):

| file | content |
|---|---|
| `page-NNN-actual.png` | 8-bit greyscale, pixel = `255 − ink` of ours |
| `page-NNN-reference.png` | 8-bit greyscale, pixel = `255 − ink` of the reference |
| `page-NNN-diff.png` | 24-bit RGB: the reference faded, regions boxed in red |

Diff image: every pixel starts as grey `p = 255 − ink/3` (integer division) in all three
channels. Then for each region of `diff.Regions` (the capped list) in order:
`x0 = clamp((int)(Left×scale), 0, W−1)`, `x1 = clamp((int)(Right×scale), 0, W−1)`, same for
y with Top/Bottom (truncation toward zero). Pixels strictly inside (`x0 < x < x1`,
`y0 < y < y1`) are tinted: `R = min(255, R+40)`, `G = max(0, G−25)`, `B = max(0, B−25)`
(tints accumulate where regions overlap). Then the four border lines (x0 and x1 for
y0..y1, y0 and y1 for x0..x1) are set to `(220, 0, 0)`.

## 8. Structure diff (`StructureDiff`)

`DefaultToleranceP = 0.75` (pt). `Compare(actual, reference, tolerancePt = 0.75)` →
`PageStructureDiff`.

### 8.1 Text normalisation (`Normalise`, public)

Lower-case (invariant), drop leading whitespace, collapse each run of whitespace to one
space, drop trailing whitespace.

### 8.2 Matching

1. **Exact (LCS)**: over the two line lists' normalised texts, compute the standard LCS
   length table from the end (`T[i][j] = T[i+1][j+1]+1` if equal else
   `max(T[i+1][j], T[i][j+1])`), then trace from (0, 0): equal → pair (i, j) and advance
   both; else if `T[i+1][j] ≥ T[i][j+1]` advance i (ours); else advance j.
2. **Fuzzy**: for every unmatched actual line i (ascending) × unmatched reference line j
   (ascending), `score = TokenOverlap` = |shared distinct tokens| ÷ max(|tokens A|, |tokens B|),
   tokens = normalised text split on spaces, distinct, ordinal; 0 if either set is empty.
   Keep candidates with score ≥ **0.5**. Visit candidates by score descending (stable) and
   pair (i, j) if neither is already paired.

### 8.3 Shift

Over **all** pairs (exact and fuzzy): `PageShiftPt` = median of
`actual.Baseline − reference.Baseline`; `PageShiftXPt` = median of
`actual.Left − reference.Left`. (The original's design notes claim exact matches only, but
the fuzzy pairs are included; reproduce the behaviour.)

### 8.4 Entries

For each reference line in order: unpaired → `Missing` entry (Reference set). Paired with
actual line *a*: `dx = a.Left − r.Left`, `dy = a.Baseline − r.Baseline`,
`residual = dy − PageShiftPt`; style changes (below); then

| condition, first that holds | change |
|---|---|
| normalised texts differ | `Retexted` |
| any style change | `Restyled` |
| `|dx| > tolerance` or `|residual| > tolerance` | `Moved` |
| otherwise | `Same` |

Then every unpaired actual line (in order) → `Extra` entry. Finally sort all entries by
(`Reference.Baseline` if present else `Actual.Baseline`), then by the corresponding
`Bounds.Left` (stable). `LineDiffEntry.Text` = reference text if present, else actual text.
`DeltaX/DeltaY/ResidualY` are 0 for Missing/Extra.

Style changes, in this order (`ref → ours`, arrow U+2192):

| when | string |
|---|---|
| font names differ (ordinal) | `font-family {ref} → {ours}` |
| `|size diff| > 0.05` | `font-size {ref:F1}pt → {ours:F1}pt` |
| bold differs | `font-weight bold|normal → bold|normal` |
| italic differs | `font-style italic|normal → italic|normal` |
| colour differs | `color {ref} → {ours}` |

### 8.5 Page-level values

* `TextSimilarity = SequenceSimilarity(actual.Words, reference.Words)`.
* `Rewrapped = TextSimilarity > 0.9 && pairs / max(1, max(lineCountA, lineCountB)) < 0.7`.
* Counts `Same, Moved, Restyled, Retexted, Missing, Extra`;
  `HasDifference` = any entry not `Same`.

### 8.6 `SequenceSimilarity(actual, reference)` (public)

Both empty → 1.0; one empty → 0.0. If `countA × countB > 25,000,000` → **bag similarity**:
multiset intersection size (case-insensitive ordinal) ÷ max(counts). Otherwise words are
lower-cased (invariant) and the result is `LCS length ÷ max(counts)`. Examples:
identical → 1.0; `[alpha, charlie]` vs `[alpha, bravo, charlie, delta]` → 0.5; reversed
order → < 1.

## 9. Style delta (`StyleDelta.Compare(actualFacts, referenceFacts)`)

Produces `StyleFinding { Property, Actual, Reference, Delta ("" when none), FoHint, Severity }`.
Severity enum order: `Structural, Significant, Minor`. Findings are returned sorted by
severity (that order) then by `Property` (ordinal).

**Length findings** (`AddLength`): `delta = actual − reference`; no finding if
`|delta| ≤ tolerance`. With millimetres (default): `Actual = "{a:F1}pt ({mm(a):F1}mm)"`,
`Reference` likewise, `Delta = "{delta:+0.0;-0.0}pt ({mm(delta):+0.0;-0.0}mm)"`.
Without millimetres: `"{a:F1}pt"`, `"{delta:+0.0;-0.0}pt"`.

**Count findings**: only when counts differ; `Actual`/`Reference` = the integers,
`Delta = {a−r:+0;-0}`; severity Significant.

| property | when | Actual / Reference / Delta | FoHint (exact) | severity |
|---|---|---|---|---|
| `page.size` | paper **names** differ (ordinal) | `"{PaperName} ({W:F1}x{H:F1}pt)"`, no delta | `fo:simple-page-master/@page-width, @page-height` | Structural |
| `page.margin-left` | length, tol 1.0, mm | | `fo:simple-page-master/@margin-left` | Structural |
| `page.margin-right` | length, tol 1.0, mm | | `fo:simple-page-master/@margin-right` | Structural |
| `page.margin-top` | length, tol 1.0, mm | | `fo:simple-page-master/@margin-top (or region-before/@extent)` | Structural |
| `page.margin-bottom` | length, tol 1.0, mm | | `fo:simple-page-master/@margin-bottom (or region-after/@extent)` | Structural |
| `body.font-family` | both bodies present, fonts differ | font names, no delta | `fo:flow or the root fo:block/@font-family` | Structural |
| `body.font-size` | both bodies present; length, tol 0.05, no mm | | `fo:block/@font-size` | Structural |
| `body.text` | exactly one side has no body | `no text at all` or the other's `FontUsage.Key` | `fo:flow content` | Structural |
| `body.line-height` | document leading; length, tol 0.2, no mm | | `fo:block/@line-height` | Significant |
| `body.line-height (relative)` | both ratios > 0 and differ by > 0.03 | `"{ratio:F2}× font size"` (× = U+00D7); Delta `"{a−r:+0.00;-0.00}×"` | `fo:block/@line-height as a multiplier` | Significant |
| `text.largest`, `text.size-rank-N` | font roles (below) | | | Significant |
| `page.running-header` | joined strings differ | below | `fo:static-content flow-name="xsl-region-before"` | Structural if the reference has some and ours none, else Significant |
| `page.running-footer` | joined strings differ | below | `fo:static-content flow-name="xsl-region-after"` | same rule |
| `graphics.rules` | count | | `fo:block/@border-*, fo:leader, or table borders` | Significant |
| `graphics.fills` | count (Fill+Stroke marks) | | `@background-color on fo:block / fo:table-cell` | Significant |
| `graphics.images` | count | | `fo:external-graphic` | Significant |
| `text.indent-stops` | below | | `fo:block/@start-indent, @text-indent, or list-block label separation` | Minor |

**Running text**: each side's list joined with `" ⏐ "` (U+23D0 with a space either
side), or `(none)` when empty; finding when the two strings differ.

**Font roles**: for each side, `total = max(1, Σ Glyphs over Fonts)`; keep fonts with
`Glyphs ≥ 0.005 × total`; group them by `Math.Round(Size, 1)` (first-occurrence order);
from each group take the font with most glyphs (first on ties); order by Size descending
(stable); take 6. Then for i = 0 .. max(countA, countR)−1, role name `text.largest` for
i = 0 and `text.size-rank-{i+1}` otherwise:

* one side lacks role i → finding with that side's value `(absent)` and the other's
  `FontUsage.Key`, no delta, FoHint
  `a text style the reference uses and this rendering never produces` (ours absent) or
  `a text style this rendering produces and the reference does not` (reference absent).
* both present and (`|size diff| > 0.05` or bold differs or colour differs — **font name
  and italic are not compared**) → `Actual = "{Key} — e.g. \"{Sample}\""` (em dash and
  straight double quotes), `Reference` likewise, `Delta = "{a−r:+0.0;-0.0}pt"` if the size
  differs by > 0.05 else `""`, FoHint `fo:block/@font-size, @font-weight, @color for this role`.

**Indent stops**: each side's document `IndentStops` with `Lines ≥ 3`, X rounded to whole
points, as a set. `missing` = reference − ours, `extra` = ours − reference (ascending).
Finding only if either is non-empty. `Actual`/`Reference` = `"{x:F0}pt"` joined with `", "`
ascending, or `(none)`. `Delta` = `"absent here: {list}"` if missing, `"; "` if both,
`"only here: {list}"` if extra.

## 10. Comparison (`PdfComparer`, `PdfComparison`, `PageComparison`)

### 10.1 Options (`PdfCompareOptions`)

| member | default |
|---|---|
| `Ink` | `new InkDiffOptions()` |
| `MovementTolerancePt` | 0.75 |
| `DetailPages` | 1 (≤ 0 means every divergent page) |
| `MaxLineEntries` | 80 |
| `ImageDirectory` | null |

### 10.2 Algorithm (`Compare(actualPath, referencePath, options)` loads both with `PdfExtractor.Load` then `Compare(actualModel, referenceModel, options)`)

1. `pageCount = max(pagesA, pagesR)`. For each index, compare page pair (10.3).
2. `divergent` = pages with `HasDifference`, in page order. Mark the first
   `DetailPages` of them `Detailed` (all if `DetailPages ≤ 0`).
3. If `ImageDirectory` is set: for each detailed page present on **both** sides, write
   images (7.4). Nothing is written (and the directory is not created) when no page is
   detailed.
4. Style facts for both documents (5.5) and `StyleFindings` (9).
5. Agreements:
   * `PageCountAgreement` = `min(pages) / pageCount`, 1.0 if pageCount = 0.
   * `denominator = max(1, pageCount)` — **all** page slots, including one-sided pages.
   * `PageTextAgreement` = Σ page `TextSimilarity` (0 for one-sided) / denominator.
   * `InkAmountAgreement` = Σ `AmountAgreement(InkRatio)` (0 for one-sided) / denominator.
   * `InkPlacementAgreement` = Σ `InkIoU` (0 for one-sided) / denominator.
   * `TextAgreement` = `SequenceSimilarity(actual.Words, reference.Words)` (whole document).
   * `AmountAgreement(r)` = 0 if r is ∞ or NaN, else `clamp(1 − |r − 1|, 0, 1)`.
6. **Parity score** = `20 × PageCount + 30 × Text + 10 × PageText + 10 × InkAmount + 30 × InkPlacement`,
   then `Math.Round(·, 2)`. Weights (exact): pages **20**, text **30**, page text **10**,
   ink amount **10**, ink placement **30**.
7. `FirstDivergentPage` = number of the first divergent page, or null.
   `Identical = FirstDivergentPage is null && StyleFindings.Count == 0`.

`ProgressLine` (one line, exact shape):

```
parity={ParityScore:F1} pages={pagesA}/{pagesR} words={wordsA}/{wordsR} text={TextAgreement:F3} pagetext={PageTextAgreement:F3} ink={InkAmountAgreement:F3} place={InkPlacementAgreement:F3} firstdiff={N or none}
```

e.g. `parity=47.1 pages=2/3 words=601/644 text=0.932 pagetext=0.182 ink=0.217 place=0.062 firstdiff=1`.

### 10.3 One page pair

* One side missing: `InActual`/`InReference` accordingly, words from the existing side
  (0 for the other), `Score = 0`, `HasDifference = true`, no `Ink`/`Structure`, verdict
  `PAGE MISSING — the reference has this page and this rendering stops earlier` (ours
  missing) or `PAGE EXTRA — this rendering produces a page the reference does not have`.
* Both present: `Ink = InkDiff.Compare(a, r, options.Ink)`,
  `Structure = StructureDiff.Compare(a, r, options.MovementTolerancePt)`,
  `HasDifference = Ink.HasDifference || Structure.HasDifference`,
  `Score = 0.5 × InkIoU + 0.3 × TextSimilarity + 0.2 × AmountAgreement(InkRatio)` (not rounded).

**Verdict** — the first rule that applies (all texts exact; `—` is U+2014):

| # | condition | verdict |
|---|---|---|
| 1 | `!GeometryMatches` | `PAGE GEOMETRY DIFFERS — {aw:F0}x{ah:F0}pt against {rw:F0}x{rh:F0}pt. Fix the page master first; every other measurement on this page is downstream of it.` |
| 2 | neither ink nor structure differs | `MATCH — the same ink in the same places, set the same way.` |
| 3 | `TextSimilarity < 0.5` | `DIFFERENT CONTENT — only {TextSimilarity:P0} of the words agree. This is probably not the same page: check pagination before reading anything below.` |
| 4 | `Rewrapped` | `REWRAPPED — the same words, broken into different lines. Suspect the measure (region width, indents) or the font metrics, not the content.` |
| 5 | `InkRatio < 0.92` | `CONTENT MISSING — {(1−InkRatio)×100:F0}% less ink than the reference. Look for something the stylesheet never emits.` |
| 6 | `InkRatio > 1.08` | `EXTRA CONTENT — {(InkRatio−1)×100:F0}% more ink than the reference. Something is visible that should not be.` |
| 7 | `|PageShiftPt| > 1.0` | `REFLOW CASCADE — the content is present but the whole page sits {|shift|:F1}pt {lower|higher}. One upstream measurement (a margin, a leading, a space-before) moved everything.` (`lower` when shift > 0) |
| 8 | `Restyled > 0 && Moved == 0 && Missing == 0` | `RESTYLED — {Restyled} line(s) in the right place, set differently.` |
| 9 | `Missing > 0 || Extra > 0` | `CONTENT DIFFERS — {Missing} line(s) missing, {Extra} extra.` |
| 10 | otherwise | `DIFFERS — no single signature dominates; read the regions and the line table below.` |

Note 5 and 6 use `F0` followed directly by `%` (no space), unlike `P0` in 3.

## 11. Markdown report (`MarkdownReport.Write(comparison, options)`)

Lines end in `\n`. Every section ends with one blank line. "Cell" escaping (used for
table cells marked *cell*): null/empty → `—`; otherwise `|` → `\|` and newline → space.
"Trim(text, N)": first replace `|` → `\|` and `` ` `` → `'`, **then** truncate to N as in
5.1 (N−1 chars + `…`). "Short(verdict)": the text before the first `—`, trimmed (if `—`
occurs after position 0), else the whole verdict; if longer than 40, the first 39 chars +
`…`. Signed custom patterns are written below as in 2.

Sections, in order (the example `specs/examples/pdfdiff/05-demo-baseline-md` shows all of
them; `13-reflow-cascade`, `14-missing-line` and `03-identical-md` are short):

1. **Header**
   ```
   # PDF comparison report

   - **this rendering** — `{actual path}` — {pages} page(s), {words} words
   - **reference** — `{reference path}` — {pages} page(s), {words} words

   ```
   followed, when `Identical`, by `**The two renderings agree on every page.**` and a blank line.
2. **Score**: `## Parity score — {ParityScore:F1} / 100`, blank, the table header
   `| component | weight | agreement | points |` / `|---|---:|---:|---:|`, then rows
   `| {name} | {weight:F0} | {agreement:P1} | {weight×agreement:F1} |` for, in order:
   `page count` (20), `text (document-wide, pagination-blind)` (30), `text (per page)` (10),
   `ink quantity` (10), `ink placement (IoU)` (30). Blank, then a fenced block (```` ``` ````)
   holding the progress line, blank, then the fixed paragraph
   `Track the components, not just the total. They fail in a fixed order: text agreement has to reach 1.0 before page count can, and page count before ink placement means anything — a page compared against the wrong page scores nonsense.`
3. **Document metrics**: `## Document metrics`, table header
   `| metric | this rendering | reference | delta |` / `|---|---:|---:|---:|`. Numeric rows
   print both values with the row's format and a delta of `—` when `|a−r| < 1e-9`, else
   `+` (only when a > r) followed by `(a−r)` in the same format (so a tiny non-zero
   difference may print `+0.00` or `-0.00`). Rows:
   * `pages` (F0), `words` (F0),
   * `words per page (mean)` (F1): words ÷ number of page slots present on that side (0 if none),
   * `text lines` (F0): total lines per document,
   * only when at least one page pair was compared (has ink):
     `ink coverage per page (mean %)` (F2, mean of coverage × 100 over compared pages),
     then three literal-format rows:
     `| differing pixels per page (mean %) | {mean DifferingFraction×100:F2} | — | — |`,
     `| ink placement IoU (mean) | {mean IoU:F3} | 1.000 | {mean IoU − 1:+0.000;-0.000} |`,
     `| clustered difference regions | {Σ TotalRegions} | 0 | — |`,
   * text rows (delta `—` if the two strings are equal, else `differs`):
     `paper`, `body style` (`Body.Key` or `(no text)`),
     `margins L/R/T/B (pt)` (`{L:F1}/{R:F1}/{T:F1}/{B:F1}`), `leading (pt)` (`{F1}`).
   Blank, `First page that differs: **{N or none}**.`, blank.
4. **Per-page metrics**: `## Per-page metrics`, blank, the fixed paragraph
   ``` `ink%` is the share of the page carrying ink; `IoU` is how much of the combined ink lands in the same place on both sides; `diff%` is the share of pixels that differ; `shift` is the best-fit vertical displacement of the whole page.```,
   blank, header
   `| page | words | ref words | text | ink% | ref ink% | ink ratio | IoU | diff% | shift | regions | verdict |`
   / `|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|`. Per page:
   one-sided → `| {n} | {words} | {ref words} | — | — | — | — | — | — | — | — | {Short(verdict)} |`;
   otherwise `| {n} | {words} | {ref words} | {TextSimilarity:P0} | {cov×100:F2} | {refcov×100:F2} | {ratio:F3 or ∞} | {IoU:F3} | {diff×100:F2} | {PageShiftPt:+0.0;-0.0;0.0}pt | {Regions.Count} | {Short(verdict)} |`.
   Note *shift* is the **structure** page shift (median baseline delta), not the ink
   shift, and *regions* is the capped count.
5. **Style differences**: `## Style differences`, blank. No findings →
   `None: paper, margins, fonts, leading, running heads and graphic counts all agree.`
   Otherwise the paragraph
   `Measured off the ink of both documents, stated as the property a stylesheet sets. These are document-wide, so one fix here usually removes many page findings.`,
   blank, header `| | property | this rendering | reference | delta | set in |` /
   `|---|---|---|---|---|---|`, rows `| {mark} | `{Property}` | {cell Actual} | {cell Reference} | {cell Delta} | {cell FoHint} |`
   with mark `‼` Structural, `•` Significant, `·` Minor; blank; legend line
   `‼ structural · • significant · · minor`.
6. **One section per detailed page** (page order), described in 11.1.
7. If some differing pages are not detailed: `> {count} further page(s) differ. They are counted in every metric above but not taken apart here: differences cascade, and the page-1-of-them teardown is almost always the cause of the rest. Pass `--all-pages` once the page above is clean.` then blank.
8. **What to change next** (11.2).

### 11.1 Detailed page

```
## Page {n} — first divergence, in detail

**{full verdict}**

```
(the heading says "first divergence" for every detailed page, also with `-a`). If the
page is one-sided: `Only one of the two documents has this page, so there is nothing to lay side by side.`, blank, and nothing more for this page. Otherwise:

```
- page box — this rendering {aw:F1}x{ah:F1}pt, reference {rw:F1}x{rh:F1}pt
- whole-page vertical shift — {PageShiftPt:+0.0;-0.0;0.0}pt (horizontal {PageShiftXPt:+0.0;-0.0;0.0}pt)
- lines — {Same} unchanged, {Moved} moved, {Restyled} restyled, {Retexted} retexted, {Missing} missing, {Extra} extra
```
plus, when an image directory was given,
``- images — `{Path.Combine(dir, "page-NNN-diff.png")}` (reference faded, differing regions boxed in red), plus `-actual.png` and `-reference.png` `` (exact: the path in backticks as built by joining the directory as given and the file name with `/`), then a blank line.

**Where the ink differs** — `### Where the ink differs`, blank. No regions →
`No clustered ink difference: whatever differs on this page is structural rather than visual.`
Otherwise the paragraph
`Differing pixels, dilated and grouped into connected regions. Regions where one side has ink the other does not come first, then the largest. Boxes are in points from the top-left of the **reference** page.`;
if `RegionsShiftCompensated`:
`*The whole page is displaced by {VerticalShiftPt:+0.0;-0.0}pt, and that displacement was compensated for before clustering — otherwise every line on the page would contribute a sliver region saying the same thing. What follows is what differs **beyond** the shift. The metrics above are measured unaligned, so the shift itself still counts against them.*`;
if `TotalRegions > Regions.Count`:
`*{TotalRegions} regions were found; the {Regions.Count} listed here are the ones that carry the most, and the rest are smaller. This is a cap, not the whole picture.*`
(each followed by a blank line). Table header
`| # | where | box (x, y, w×h pt) | % page | ink here (ours → ref) | reading |` /
`|---:|---|---|---:|---|---|`, rows
`| {i} | {Where} | {X:F1}, {Y:F1}, {W:F1}×{H:F1} | {PageFraction×100:F2} | {ActualInk:F3} → {ReferenceInk:F3} | {Summary} |`.
Blank. Then for the first 8 regions (numbering continues through regions that are skipped):
when either text list is non-empty,
```
Region {i} ({Where}) contains:

- reference: {sample}
- ours: {sample}

```
where sample = `*(nothing)*` for an empty list, else each text as `` `Trim(t,70)` `` joined
with ` / `.

**What changed, line by line** — `### What changed, line by line`, blank. Entries = the
page's entries that are not `Same`. None → `Every text line matched in position and style.`
Otherwise the paragraph
``` `Δx`/`Δy` are ours minus the reference, in points. `resid` is `Δy` with the whole-page shift removed — the line where `resid` first jumps is where the cascade started, and everything below it is a consequence.```,
blank, header `| change | ref y | ref x | Δx | Δy | resid | style change | text |` /
`|---|---:|---:|---:|---:|---:|---|---|`, then the first `MaxLineEntries` entries:
`| {label} | {anchor.Baseline:F1} | {anchor.Left:F1} | {dx} | {dy} | {resid} | {cell style} | {text} |`
where anchor = reference line if present else ours; label `**missing**`, `**extra**`,
`retexted`, `restyled`, `moved`; dx/dy/resid = `—` for missing/extra else
`{v:+0.0;-0.0;0.0}`; style = changes joined with `; ` (empty → `—` via cell); text =
for retexted `` `Trim(ref,45)` → `Trim(ours,45)` ``, otherwise `` `Trim(Text,60)` ``.
If entries exceed the cap: blank, then
`*({remaining} further changed line(s) not listed; raise `--max-lines` to see them.)*`.
Blank. If any missing entries:
`Lines the reference draws and this rendering never emits, with the style they are set in:`,
blank, up to 20 bullets `` - `Trim(text,80)` — {StyleKey}, at x={Left:F1} y={Baseline:F1} ``,
blank.

**Structure of the reference**, then **Structure of this rendering** — each:
```
### Structure of {the reference|this rendering}

{W:F1}×{H:F1}pt, {lines} line(s), {graphics} graphic mark(s). Positions are points from the top-left; `y` is the baseline for text and the top edge for graphics.

```
then a fenced block listing every mark, ordered by y then x (stable; lines before
graphics on ties): a line is
`y={Baseline,7:F1} x={Left,6:F1} w={Width,6:F1}  {FontSize,5:F1}pt {FontName}[ bold][ italic][ {Color} unless #000000]  "{Trim(Text,70)}"`
and a graphic is
`y={Top,7:F1} x={Left,6:F1} w={Width,6:F1}  {kind lower-case} h={Height:F1}pt {Color}`
(`,7` = right-aligned in 7 columns, etc.; two spaces before the size/kind and before the
quoted text), then the closing fence and a blank line.

### 11.2 What to change next

Actions, in this order, at most 12 printed:

1. For every **Structural** finding (in finding order):
   `` Set `{Property}` to match the reference ({Reference}, currently {Actual}) — {FoHint}. ``
2. If page counts differ: `Pagination differs ({pagesA} against {pagesR}). Page-by-page comparisons below the first divergence compare unrelated pages until this is resolved, so fix the geometry and leading findings before reading them.`
3. For the **first detailed page**, if it has a structure: if it has missing entries —
   `Emit the {count} missing line(s) on page {n}, starting with "{Trim(first missing text,60)}" ({its StyleKey}).`;
   if rewrapped — `The words agree but the line breaks do not: check the region width and the start/end indents before chasing anything else on the page.`;
   if `|PageShiftPt| > 1.0` —
   `` The whole page sits {PageShiftPt:+0.0;-0.0}pt from where the reference puts it. Find the first line whose `resid` is non-zero — that is where the displacement is introduced. ``
4. Over the first detailed page's (capped) regions of kind MissingRule or MissingFill,
   grouped by kind in first-occurrence order:
   `` The reference draws {count} {rule/border|shaded area}(s) this rendering does not: {where}. Look for `@border-*`, `fo:leader` or `@background-color` in the reference's styling. ``
   where `{where}` = the first 3 regions as `{Where} at y={Y:F0}pt` joined with `, `.
5. Reference has a running header and ours none:
   `` The reference has a running header this rendering has no equivalent of: "{texts joined with " / "}". That needs an `fo:static-content` for `xsl-region-before` and an `@extent` on the region. ``
6. Same for the footer: `` The reference has a running footer this rendering has no equivalent of: "{…}". That needs an `fo:static-content` for `xsl-region-after`. ``

Output: `## What to change next`, blank; no actions → `Nothing: the two renderings agree.`
if Identical, else `No structural finding stands out. Work through the line table above.`,
blank. Otherwise
`In the order they should be tackled — each one can change everything below it, so re-run the comparison after every change rather than batching them.`,
blank, numbered list `1. …`, `2. …`, blank. The report string therefore ends with `\n\n`
(the last line plus one blank line).

## 12. JSON report (`JsonReport.Write(comparison)`)

Serialised with System.Text.Json, `WriteIndented = true`, **default encoder** — so
2-space indentation, `\n` newlines on Linux, `": "` separators, no trailing newline, and
every non-ASCII character plus `"`, `+`, `&`, `'`, `<`, `>` inside strings escaped as
`\uXXXX` with upper-case hex (`—` → `\u2014`, `…` → `\u2026`, `→` → `\u2192`, `×` →
`\u00D7`, `⏐` → `\u23D0`, `"` → `\u0022`, `+` → `\u002B`). Numbers are .NET doubles
written in shortest round-trip form (`12`, `0.5`, `841.89`); integers as integers.
`Round(v, d)` below = `Math.Round(v, d)` for finite values, **0** for non-finite.
Arrays from empty lists are `[]` (printed as `[]` on one line).

Key order is exactly as listed.

```
{
  "schema": "s1kd-pdfdiff/1",
  "actual": DOCUMENT(actual), "reference": DOCUMENT(reference),
  "score": { "parity": Round(score,2), "pageCountAgreement": R4, "textAgreement": R4,
             "pageTextAgreement": R4, "inkAmountAgreement": R4, "inkPlacementAgreement": R4 },
  "firstDivergentPage": int | null,
  "identical": bool,
  "progressLine": string,
  "styleFindings": [ { "property", "actual", "reference", "delta" ("" when none),
                       "foHint", "severity" ("structural"|"significant"|"minor") } ],
  "pages": [ PAGE ... ]
}
```

`DOCUMENT` = `path`, `pages`, `words`, `paper`, `pageWidthPt` (R2), `pageHeightPt` (R2),
`marginsPt` {`left`,`right`,`top`,`bottom`} (R2), `bodyStyle` (`Body.Key` or null),
`leadingPt` (R2), `lineHeightRatio` (R3), `fonts` (first **12** font usages: `font`,
`sizePt` (the stored 0.1-rounded size, unrounded again), `bold`, `italic`, `color`,
`glyphs`, `lines`, `sample`), `runningHeader` [string], `runningFooter` [string], `rules`,
`fills`, `images` (ints).

`PAGE` = `number`, `inActual`, `inReference`, `actualWords`, `referenceWords`,
`score` (R4), `hasDifference`, `detailed`, `verdict`; then, only when the page was
compared on both sides:

* `ink`: `geometryMatches`, `actualCoverage` (R5), `referenceCoverage` (R5), `ratio`
  (R4, **null** when infinite), `iou` (R4), `differingFraction` (R5), `meanAbsError` (R5),
  `verticalShiftPt` (R2), `totalRegions`, `regions` [ `kind` (enum name, PascalCase, e.g.
  `MissingRule`), `where`, `boundsPt` [x, y, w, h] (R1 each), `pageFraction` (R5),
  `actualInk` (R4), `referenceInk` (R4), `summary`, `referenceText` [..], `actualText` [..] ].
* `structure`: `pageShiftPt` (R2), `pageShiftXPt` (R2), `textSimilarity` (R4), `rewrapped`,
  `counts` {`same`,`moved`,`restyled`,`retexted`,`missing`,`extra`}; and, for
  **detailed** pages only, `changes` [ for every non-Same entry in entry order:
  `change` (lower-case), `text`, `actualText` (or null), `referenceText` (or null),
  `deltaXPt`, `deltaYPt`, `residualYPt` (R2, null unless both sides present),
  `styleChanges` [..], `referenceStyle` (StyleKey or null), `actualStyle` (or null),
  `referenceAt` [x R1, baseline R1] or null, `actualAt` likewise ]. Note `changes` is not
  capped by `MaxLineEntries`.
* For detailed pages only (after `structure`): `referenceOutline` then `actualOutline`
  = OUTLINE of that side's page.

`OUTLINE(page)` (public as `JsonReport.Outline`, also used by `pdfdump`) = `widthPt` (R2),
`heightPt` (R2), `lines` [ `text`, `xPt` (R1), `baselinePt` (R1), `widthPt` (R1),
`font`, `sizePt`, `bold`, `italic`, `color` ], `graphics` [ `kind` (lower-case),
`boundsPt` [x,y,w,h] (R1), `color` ] — lines and graphics in model order (not merged).

Full examples: `specs/examples/pdfdiff/06-demo-baseline-json/expected.stdout`,
`04-identical-json`, `15-missing-rule-json`, `16-missing-fill-json`, `27-blank-pages-json`.

## 13. PNG writer (`PngWriter`)

`WriteGray(path, width, height, pixels)` (1 byte per pixel, colour type 0) and
`WriteRgb(path, width, height, pixels)` (3 bytes per pixel, colour type 2). Creates the
parent directory. File layout: the 8-byte PNG signature; `IHDR` (width, height big-endian
uint32, bit depth 8, colour type, compression 0, filter 0, interlace 0); **one** `IDAT`
holding a zlib stream (.NET `ZLibStream`, `CompressionLevel.Optimal`) of the scanlines,
each prefixed with filter byte 0; `IEND`. Chunk CRC is standard CRC-32 over type + data.
Compressed bytes depend on the zlib build, so compare PNGs by decoded size, colour type
and pixels, not byte for byte.

## 14. Public API (signatures)

No MIT consumer references these types (the tools and the sample harness drive them
through the tool classes), so this surface is recommended rather than required. Matching
it keeps tests portable. Namespace `S1kdTools.Pdf`.

```
public readonly record struct Rect(double X, double Y, double Width, double Height)
    Left, Top, Right, Bottom, CentreX, CentreY, Area : double; IsEmpty : bool
    static Rect FromEdges(double left, double top, double right, double bottom)
    Rect Union(Rect other); bool Intersects(Rect other); double IntersectionArea(Rect other)
public enum MarkKind { Text, Rule, Fill, Stroke, Image }
public sealed class WordBox { string Text; Rect Bounds }
public sealed class TextLine { string Text; Rect Bounds; double Baseline; string FontName; double FontSize;
    bool Bold; bool Italic; string Color; IReadOnlyList<WordBox> Words; int GlyphCount; string StyleKey }
public sealed class GraphicMark { MarkKind Kind; Rect Bounds; string Color; double Darkness }
public sealed class PdfPageModel { int Number; double Width; double Height; int Rotation;
    IReadOnlyList<TextLine> Lines; IReadOnlyList<GraphicMark> Graphics; Rect? ContentBounds;
    IReadOnlyList<string> Words; int WordCount; string Text }
public sealed class PdfDocumentModel { string Path; IReadOnlyList<PdfPageModel> Pages; int PageCount; int WordCount; IReadOnlyList<string> Words }
public static class PdfExtractor { PdfDocumentModel Load(string path); string NormaliseFontName(string? name); double DarknessOf(string hex) }

public sealed class FontUsage { string Font; double Size; bool Bold; bool Italic; string Color; int Glyphs; int Lines; string Sample; string Key }
public readonly record struct IndentStop(double X, int Lines)
public sealed class PageStyleFacts { int PageNumber; double Width; double Height; string PaperName; Rect? ContentBounds;
    double MarginLeft, MarginTop, MarginRight, MarginBottom; FontUsage? Body; IReadOnlyList<FontUsage> Fonts;
    double Leading; double LineHeightRatio; IReadOnlyList<IndentStop> IndentStops;
    IReadOnlyList<TextLine> HeaderLines, FooterLines; IReadOnlyList<GraphicMark> Rules, Fills, Images; int LineCount; int WordCount }
public sealed class DocumentStyleFacts { IReadOnlyList<PageStyleFacts> Pages; string PaperName; double Width; double Height;
    double MarginLeft, MarginRight, MarginTop, MarginBottom; FontUsage? Body; IReadOnlyList<FontUsage> Fonts;
    double Leading; double LineHeightRatio; IReadOnlyList<IndentStop> IndentStops;
    IReadOnlyList<string> RunningHeader, RunningFooter; int RuleCount, FillCount, ImageCount }
public static class StyleAnalyser { PageStyleFacts Analyse(PdfPageModel page); DocumentStyleFacts Analyse(PdfDocumentModel document);
    string MaskDigits(string text); string PaperName(double width, double height); double ToMillimetres(double points) }

public sealed class InkRaster { byte[] Cells; int Width; int Height; double Scale; double PageWidth; double PageHeight;
    const byte InkThreshold = 24;
    static InkRaster Render(PdfPageModel page, double dpi = 144.0, (double W, double H)? canvas = null);
    double InkCoverage(); long InkCells(); int[] RowProfile(); double ToPoints(int cells) }
public enum InkRegionKind { MissingInk, ExtraInk, MissingRule, ExtraRule, MissingFill, ExtraFill, Displaced }
public sealed class InkRegion { Rect Bounds; double PageFraction; double ActualInk; double ReferenceInk; double InkGap;
    InkRegionKind Kind; string Where; IReadOnlyList<string> ReferenceText; IReadOnlyList<string> ActualText; string Summary }
public sealed class InkPageDiff { bool GeometryMatches; double ActualWidth, ActualHeight, ReferenceWidth, ReferenceHeight;
    double DifferingFraction; double MeanAbsError; double ActualInkCoverage; double ReferenceInkCoverage; double InkRatio;
    double InkIoU; double VerticalShiftPt; bool RegionsShiftCompensated; IReadOnlyList<InkRegion> Regions; int TotalRegions; bool HasDifference }
public sealed class InkDiffOptions { double Dpi = 144.0; int Threshold = 20; double DilatePt = 1.5; double MinRegionFraction = 0.0004; int MaxRegions = 25 }
public static class InkDiff { InkPageDiff Compare(PdfPageModel actual, PdfPageModel reference, InkDiffOptions? options = null);
    void WriteImages(string directory, int pageNumber, PdfPageModel actual, PdfPageModel reference, InkPageDiff diff, InkDiffOptions options) }

public enum LineChange { Same, Moved, Restyled, Retexted, Missing, Extra }
public sealed class LineDiffEntry { LineChange Change; TextLine? Actual; TextLine? Reference; double DeltaX; double DeltaY; double ResidualY;
    IReadOnlyList<string> StyleChanges; string Text }
public sealed class PageStructureDiff { IReadOnlyList<LineDiffEntry> Entries; double PageShiftPt; double PageShiftXPt; double TextSimilarity;
    bool Rewrapped; int Missing, Extra, Moved, Restyled, Retexted, Same; bool HasDifference }
public static class StructureDiff { const double DefaultToleranceP = 0.75;
    PageStructureDiff Compare(PdfPageModel actual, PdfPageModel reference, double tolerancePt = DefaultToleranceP);
    string Normalise(string text); double SequenceSimilarity(IReadOnlyList<string> actual, IReadOnlyList<string> reference) }

public enum StyleSeverity { Structural, Significant, Minor }
public sealed class StyleFinding { string Property; string Actual; string Reference; string Delta = ""; string FoHint; StyleSeverity Severity }
public static class StyleDelta { IReadOnlyList<StyleFinding> Compare(DocumentStyleFacts actual, DocumentStyleFacts reference) }

public sealed class PdfCompareOptions { InkDiffOptions Ink; double MovementTolerancePt = 0.75; int DetailPages = 1; int MaxLineEntries = 80; string? ImageDirectory }
public sealed class PageComparison { int Number; bool InActual; bool InReference; InkPageDiff? Ink; PageStructureDiff? Structure;
    int ActualWords; int ReferenceWords; double Score; string Verdict; bool HasDifference; bool Detailed /* settable */ }
public sealed class PdfComparison { PdfDocumentModel Actual, Reference; DocumentStyleFacts ActualStyle, ReferenceStyle;
    IReadOnlyList<PageComparison> Pages; IReadOnlyList<StyleFinding> StyleFindings; int? FirstDivergentPage;
    double TextAgreement, PageTextAgreement, InkAmountAgreement, InkPlacementAgreement, PageCountAgreement, ParityScore;
    bool Identical; string ProgressLine }
public static class PdfComparer { PdfComparison Compare(string actualPath, string referencePath, PdfCompareOptions? options = null);
    PdfComparison Compare(PdfDocumentModel actual, PdfDocumentModel reference, PdfCompareOptions? options = null) }
public static class MarkdownReport { string Write(PdfComparison c, PdfCompareOptions options) }
public static class JsonReport { string Write(PdfComparison c); Dictionary<string, object?> Outline(PdfPageModel page) }
public static class PngWriter { void WriteGray(string path, int width, int height, byte[] pixels); void WriteRgb(string path, int width, int height, byte[] pixels) }
```

(Members shown without accessors are read-only/init properties; in the original most
model properties are `required init`.)

## 15. Known limits and quirks (reproduce unless you decide otherwise)

* Glyph **shape** is not compared (raster is synthetic); a wrong typeface at the same
  metrics shows only as a `font-family` style change.
* Images are mid-grey blocks of darkness 0.5; white/near-white marks (< 0.04) are ignored.
* Only **vertical** shift is compensated when locating regions; pages are paired by index.
* Blank-vs-blank pages report `VerticalShiftPt = 40` (7.2 step 4).
* The structural page shift includes fuzzy pairs (8.3).
* `pdfdiff`'s Markdown per-page "shift" column is the structure shift, while the region
  section's "displaced by" sentence is the ink shift; the two can differ (e.g. -34.3pt vs
  -36.5pt on demo page 1).
* A file that is not a PDF makes PdfPig throw an exception that the tools do not catch
  (see the tool specs).

## 16. Test scenarios

Fixtures are FO documents rendered with `s1kd render -F -o X.pdf X.fo`; the FO sources
are in `specs/examples/pdfdiff/fixtures/` (see its README), the PDFs are copied into each
example. "base" = A4, 20mm margins, a 10pt heading line "Heading (page N)" and a 10pt
paragraph of the NATO alphabet that wraps over three lines; 1 page unless stated.

1. Extraction of base: one page, width ≈ 595.3, the paragraph's first line contains
   `Alpha`, size 10.0, colour `#000000`, left ≈ 56.7, baseline 78.1.
2. `NormaliseFontName("VDMHZV+Liberation Serif") = "Liberation Serif"`, `("Times") = "Times"`, `(null) = "(unknown)"`.
3. Two-cell table on one baseline → two lines `LeftCell`, `RightCell`, second ≥ 100pt
   further right (`pdfdump/14-columns`).
4. Identical documents → `Identical`, no divergent page, parity 100.0, placement 1.0,
   verdict starts `MATCH` (`pdfdiff/03`, `04`).
5. Body 12pt vs 10pt → finding `body.font-size`, Structural, actual `12.0pt`, reference
   `10.0pt`, hint contains `font-size`; text agreement 1.0, placement < 0.95 (`pdfdiff/11`).
6. Margins 30mm vs 20mm → `page.margin-left` with mm in Actual, hint mentions
   `simple-page-master`, delta starts `+28` (`pdfdiff/12`).
7. 40pt `space-before` on the paragraph → verdict `REFLOW CASCADE`, page shift ≈ 40,
   no missing/extra, ≥ 1 moved (`pdfdiff/13`).
8. Reference has an extra 14pt bold line `Kilo Lima Mike` → one Missing entry with that
   text, size 14.0, bold (`pdfdiff/14`).
9. Reference has a 1pt border-after under the paragraph → a `MissingRule` region with
   summary containing `rule or border`, width > 10 × height (`pdfdiff/15`).
10. Reference has `#dddddd` background → a `MissingFill` region; ink ratio < 1 (`pdfdiff/16`).
11. Reference has an extra 10pt line `November Oscar Papa Quebec` → some region's
    ReferenceText contains `November Oscar`.
12. 2 pages vs 3 → 3 page comparisons, page-count agreement 2/3, page 3 `InActual=false`,
    verdict `PAGE MISSING…`, score 0; Markdown has `| pages | 2 | 3 | -1 |` (`pdfdiff/17`).
13. Two differing pages, default options → exactly one detailed page (1), Markdown has
    `## Page 1 — first divergence, in detail`, not page 2, has `further page(s) differ`,
    and the per-page table row `| 2 |` (`pdfdiff/19`); with `DetailPages = 0` both are
    detailed (`pdfdiff/18`).
14. Score monotonicity: reference 10pt/25mm; far 14pt/15mm < near 10pt/22mm < exact
    10pt/25mm = 100.0.
15. Progress line starts `parity=` and contains `pages=`, `words=`, `text=`, `pagetext=`,
    `ink=`, `place=`, `firstdiff=`.
16. `SequenceSimilarity`: identical → 1.0; empty vs non-empty → 0.0;
    `[alpha, charlie]` vs `[alpha, bravo, charlie, delta]` → 0.5; reversed → < 1.0.
17. `MaskDigits`, `PaperName` cases from 5.4/5.6.
18. Analyser on an A4 document with 25mm left margin, 10pt Liberation Serif body on
    12.5pt line-height: paper `A4`, margin-left in 69..72, body font `Liberation Serif`
    size 10.0, leading 12.5, ratio 1.25 (`pdfdump/03`: reference demo).
19. Document bottom margin is the closest approach over pages: a 2-page document whose
    second page ends > 200pt higher still reports the first page's bottom margin.
20. Running heads repeat across pages and fold folios: the demo reference reports header
    `AIRCRAFT MAINTENANCE MANUAL` and footer `Page #`.
21. Demo: baseline vs reference → `parity=47.1 … firstdiff=1`; improved vs reference →
    `parity=81.5 … firstdiff=1` (`pdfdiff/05`, `08`).
