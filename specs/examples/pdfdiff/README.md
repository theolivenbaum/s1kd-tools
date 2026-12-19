# s1kd-pdfdiff examples

Each directory: the input PDFs, `cmd` (run from that directory), `expected.stdout`,
`expected.stderr`, `expected.exit`, and `expected-files/` for files the command writes
(paths relative to the directory). Captured from the oracle. Inputs are described in
`fixtures/README.md`. PNGs under `expected-files` should be compared decoded (size,
colour type, pixels), not byte for byte: the zlib stream inside depends on the deflate
implementation.

| dir | shows |
|---|---|
| 01-help, 02-version | `-h`, `--version` |
| 03-identical-md, 04-identical-json | identical documents: exit 0, "agree on every page", parity 100 |
| 05-demo-baseline-md, 06-demo-baseline-json | the demo baseline vs reference: every report section, 3-page vs 2-page, PAGE MISSING, region cap (40 found, 25 listed), style findings incl. font roles, running heads, indent stops |
| 07-demo-improved-out-and-json | `-o` and `-j` to files in a new subdirectory; nothing on stdout |
| 08-demo-summary | `-f summary`: the progress line only |
| 09/10-quiet-fail-under-* | `-q -F n`: progress line, exit decided by the score |
| 11-body-font-size | 12pt vs 10pt body |
| 12-margins-json | 30mm vs 20mm margins |
| 13-reflow-cascade | 40pt displacement: REFLOW CASCADE, shift-compensated regions, `resid` |
| 14-missing-line | a missing 14pt bold line |
| 15-missing-rule-json, 16-missing-fill-json | MissingRule / MissingFill regions |
| 17-fewer-pages | 2 pages vs 3 |
| 18-all-pages, 19-default-detail-two-pages | `-a` vs default detailing on two differing pages |
| 20-images, 41-images-md | `-I`: the three PNGs, and the "images —" bullet |
| 21-max-lines | `-l 3` truncation note |
| 22-tuning-options-json | `-d -t -D -m -T` together |
| 23-detail-pages-2-json | `-p 2` |
| 24-quiet-json-to-file | `-q -f json -j`: JSON report discarded, `-j` ignored, progress line printed |
| 25-quiet-md-with-json | `-q -j`: JSON file written, progress line printed |
| 26-quiet-summary-prints-nothing | `-q -f summary` prints nothing (quirk) |
| 27-blank-pages-json | blank vs blank: identical, but verticalShiftPt 40 (quirk) |
| 28/29-paper-size-differs* | US Letter vs A4: PAGE GEOMETRY DIFFERS, page.size, union canvas images |
| 30-39 | usage errors (exit 2) |
| 40-format-case-and-alias | `-f LINE` (case-insensitive alias of summary) |
