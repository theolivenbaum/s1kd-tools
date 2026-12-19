# s1kd-pdfdump examples

Each directory: input PDF, `cmd` (run from that directory), `expected.stdout`,
`expected.stderr`, `expected.exit`, and `expected-files/` for written files. Captured from
the oracle. Inputs are described in `../pdfdiff/fixtures/README.md` (`reference.pdf`,
`baseline.pdf` are the pdfdiff-demo renderings; `base.pdf`, `columns.pdf`, `rule.pdf`,
`shade.pdf`, `blank.pdf`, `letter.pdf` are rendered from the FO fixtures there).

| dir | shows |
|---|---|
| 01-help, 02-version | `-h`, `--version` |
| 03-default-reference | full readable dump of the 3-page demo reference |
| 04-style-only, 05-text-only, 18-text-and-style | `-s`, `-x`, `-x -s` (= `-x`) |
| 06-json, 07-json-style, 08-json-text | `-J`, `-J -s`, `-J -x` |
| 09-page-2, 10-page-list, 11-page-range-reversed, 12-page-out-of-range, 37-empty-page-spec | `-p` forms |
| 13-out-file | `-o` into a new subdirectory |
| 14-columns | a two-cell table row split into two lines |
| 15-single-page-base, 16-rule-and-fill, 17-shade, 19-blank-page, 20-paper-letter-json | small fixtures |
| 30-37 | errors (exit 2) |
