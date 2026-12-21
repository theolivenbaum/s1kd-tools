# Tool: `render` (`s1kd-render`)

Status: complete for the behaviour of the original as of this writing.
Library: `specs/core/rendering.md` (`FoRenderer`, FOP.Sharp 26.12.9693).
Host conventions (dispatch, multi-call name `s1kd-render`, the tool list line):
`specs/cli.md`. Transcripts: `specs/examples/render/`.

## 1. Purpose

Renders S1000D CSDB objects to PDF, plain text, Markdown or HTML in-process. A
presentation stylesheet (`-s`) transforms each object into XSL-FO, which FOP.Sharp
lays out; with `-F` the inputs are already XSL-FO. This tool has **no upstream C
counterpart** (upstream leaves rendering to an external FO processor); its version is
`1.0.0` and its tool-list description is
`Render CSDB objects to PDF, text, Markdown or HTML (via FOP.Sharp).`

## 2. Synopsis and options

```
s1kd render (-s <stylesheet> | -F) [-t <format>] [-o <file>] [options] [<object>...]
```

`-h` output (exact, to stdout, exit 0):

```
Usage: s1kd-render (-s <stylesheet> | -F) [-t <format>] [-o <file>] [options] [<object>...]

Render S1000D CSDB objects to a presentation format using FOP.Sharp.
A presentation stylesheet (-s) transforms each object into XSL-FO, which is
then rendered. Use -F when the input is already XSL-FO.

With several inputs and an explicit -o, the objects are merged into a single
rendered document (e.g. one combined PDF). Without -o, each input renders to
its own file (named after the input); a lone stdin object renders to stdout.

Options:
  -s, --stylesheet <xsl>  XSLT stylesheet that produces XSL-FO from the object.
  -F, --fo                Input is already XSL-FO; skip the transform.
  -t, --format <fmt>      Output format: pdf (default), text, md or html.
  -o, --out <file>        Output file. With multiple inputs they are merged
                          into this one file. Default: derived from each input
                          name, or stdout when reading stdin.
  -p, --param <n=v>       Pass a parameter to the stylesheet (repeatable).
  -d, --fontdir <dir>     Register TTF/OTF fonts from <dir> (repeatable, PDF).
  -n, --native            Use the native (PdfSharp-free) PDF renderer.
  -q, --quiet             Quiet mode.
  -v, --verbose           Verbose output.
  -h, -?, --help          Show usage message.
      --version           Show version information.

If -t is omitted, the format is inferred from the output extension, else PDF.
```

`--version` prints `s1kd-render (s1kd-tools) 1.0.0` to stdout, exit 0.

| option | argument | effect |
|---|---|---|
| `-s`, `--stylesheet` | path | XSLT 1.0 presentation stylesheet (ignored entirely when `-F` is given — not even loaded) |
| `-F`, `--fo` | — | inputs are XSL-FO; no transform |
| `-t`, `--format` | `pdf` \| `txt`/`text` \| `md`/`markdown` \| `html`/`htm` (case-insensitive) | output format; validated when the option is parsed |
| `-o`, `--out` | path | single output file for all inputs (§4.2); taken literally — `-o -` writes a file named `-` |
| `-p`, `--param` | `name=value` | stylesheet parameter; split at the first `=`; repeatable; a later value for the same name replaces the earlier one; the value may be empty (`a=`) |
| `-d`, `--fontdir` | dir | font directory for PDF (repeatable; nonexistent directories silently ignored; unused for text formats) |
| `-n`, `--native` | — | FOP.Sharp's native PDF renderer |
| `-q`, `--quiet` | — | verbosity quiet: suppresses error and info messages |
| `-v`, `--verbose` | — | verbosity verbose: adds an INFO line per successful render |
| `-h`, `-?`, `--help` | — | print help, exit 0 |
| `--version` | — | print version, exit 0 |

Parsing rules (arguments are processed strictly left to right):

* Exact matches only. There are no attached forms: `-ofile`, `--out=file`,
  `--format=md` are unknown options.
* A value option consumes the **next argument whatever it is** (`-o -v` writes to a
  file named `-v`). With no next argument: `{option as typed} requires an argument.`
  (e.g. `-o requires an argument.`, `--out requires an argument.`), exit 2.
* `-t` with an unknown value: `Unknown format: {value}`, exit 2.
* `-p` whose `=` is missing or first (`foo`, `=x`):
  `Invalid parameter (expected name=value): {value}`, exit 2.
* Bundled flags: an argument of length > 2 starting with `-` but not `--` is read
  character by character: `F`, `n`, `q`, `v` set their flags; `h` or `?` prints help
  and exits 0 immediately; the first other character (including value options `s`,
  `o`, `t`, `d`, `p`) makes the whole argument an unknown option (`Unknown option: -Fx`)
  — flags set by earlier characters of that argument stay set, but the run ends
  anyway with exit 2.
* Any other argument that starts with `-` and is longer than one character (including
  `--` and `--bogus`): `Unknown option: {arg}`, exit 2.
* `-` alone is an input meaning stdin. Everything else is an input path.
* `-h`/`--version` act when reached: earlier parse errors win, later arguments are not
  looked at.
* Verbosity applies from the point it is parsed: `-q --bogus` is silent,
  `--bogus -q` prints the error. The last of `-q`/`-v` wins.

All messages go to **stderr** with the prefix `s1kd-render: ERROR: ` or
`s1kd-render: INFO: `, are printed unless quiet (INFO only when verbose), and end with
a newline.

## 3. Inputs

Each input is read as XML with whitespace preserved: a path (`XmlUtils.ReadDoc`) or
stdin for `-` (`XmlUtils.ReadStream`). No inputs → one input, `-`. No CSDB-object
recognition, no list files, no configuration files. In messages stdin is called
`<stdin>`.

## 4. Behaviour

### 4.1 Before any input is read

1. If `-F` was not given and there is no `-s`:
   `A presentation stylesheet is required (-s), or pass -F for XSL-FO input.`, exit 2.
2. Without `-F`, load the stylesheet from its path: DTD processing ignored; compiled
   with `XsltSettings.TrustedXslt` (`document()` and embedded script **enabled**), and
   `xsl:import`/`xsl:include`/`document()` hrefs resolved by the standard URL resolver
   relative to the stylesheet's own location (the file system). Any I/O, XML, XSLT or
   access error → `Could not load stylesheet {path as given}: {exception message}`,
   exit 1 (e.g. `Could not load stylesheet nosheet.xsl: Could not find file '/abs/dir/nosheet.xsl'.`).

### 4.2 Output strategy

* **With `-o`**: format = `-t` if given, else from the extension of the `-o` path,
  case-insensitive: `.txt`, `.text` → text; `.md`, `.markdown` → Markdown; `.html`,
  `.htm` → HTML; anything else (including none) → PDF. *All* inputs, in order, are
  turned into FO (§4.3); if any fails, its error is printed and nothing is written
  (exit 1). Otherwise the FO documents are merged (`FoRenderer.MergeFo`, base = first
  input) and rendered once to the `-o` file (§4.4).
* **Without `-o`**: format = `-t` if given, else PDF. Each input is processed on its
  own, in order: FO (§4.3) then render (§4.4) to a *derived* target — the input's
  directory + the input's file name with its last extension replaced by `.pdf`,
  `.txt`, `.md` or `.html` (`dir/DMC-X.XML` → `dir/DMC-X.pdf`; a name with no
  extension gets one added). The stdin input renders to **stdout**. A failing input
  prints its error and the tool **continues** with the next; the exit code is then 1.

### 4.3 Producing the FO for one input

Read the input (§3). With `-F`, the parsed document *is* the FO. Otherwise transform it
with the stylesheet, passing every `-p` parameter as a string parameter in no
namespace, writing into an `XmlWriter` (default settings) and loading the result into a
whitespace-preserving `XmlDocument`. Any I/O, XML, XSLT or access error →
`Could not process {input as given, or <stdin>}: {exception message}` (e.g.
`Could not process nofile.fo: Could not find file '/abs/dir/nofile.fo'.`) and the
target fails.

### 4.4 Rendering a target

Open the destination — the target file is **created/truncated before rendering
starts**, or stdout as a raw byte stream — serialise the (merged) FO with
`FoRenderer.SerializeFo` and call `FoRenderer.Render(fo, destination, format, fontDirs, native)`
(no resources: illustrations are resolved by FOP.Sharp from the file system). Any
exception → `Failed to render to {target path, or stdout}: {exception message}` and the
target fails; the created file is left behind (possibly empty — e.g. input that is not
FO gives `Failed to render to bad.pdf: Document does not contain an fo:root element.`
and a 0-byte `bad.pdf`).

On success, when verbose:
`Rendered {source} to {target path, or stdout} ({Format}).` where *source* is the input
as given (`<stdin>` for stdin) for a single input, or `{n} objects` for a merge, and
*Format* is `Pdf`, `Text`, `Markdown` or `Html`. Example:
`s1kd-render: INFO: Rendered 2 objects to out.md (Markdown).`

## 5. Outputs

Rendered bytes only (to files or stdout); nothing else is written to stdout except help
and version. Text formats are UTF-8. PDFs are not byte-reproducible.

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | EXIT_SUCCESS | everything rendered; help; version |
| 1 | EXIT_ERROR | stylesheet could not be loaded; an input could not be read/transformed; a render failed |
| 2 | EXIT_BAD_ARGS | unknown option, missing option argument, unknown format, malformed `-p`, neither `-s` nor `-F` |

## 7. Built-in data and stylesheets

None. Presentation stylesheets are supplied by the user (the repository's
`samples/editor/presentation/*.xsl` are examples, not built in).

## 8. Known deviations / limits

* `-o -` is a file named `-`, not stdout, although stdin is `-` on input.
* A failed render leaves an empty or partial output file.
* The stylesheet is trusted (`document()`, script) — unlike every other stylesheet the
  library compiles.
* An unknown character in a bundled flag argument still leaves earlier flags of it set
  (irrelevant in practice: the run ends with exit 2).

## 9. Test scenarios

(Transcripts in `specs/examples/render/NN-name/`: input files, `cmd` (run from that
directory), `expected.stdout`, `expected.stderr`, `expected.exit`, and
`expected-files/` holding every file the run created. In `expected.stderr`, `<DIR>`
stands for the absolute path of the directory the command ran in.)

1. `render -h` → help (above), exit 0 (`01-help`); `render --version` (`02-version`).
2. `render a.xml` (no `-s`, no `-F`) → stylesheet-required error, exit 2 (`03`).
3. `render -F -t docx a.fo` → `Unknown format: docx`, exit 2 (`04`).
4. `render -F -o` → `-o requires an argument.`, exit 2 (`05`).
5. `render -s sheet.xsl -p banner dm.xml` → invalid parameter, exit 2 (`06`).
6. `render -F --bogus a.fo` / `render -Fx a.fo` → `Unknown option: …`, exit 2 (`07`, `08`).
7. `render -q --bogus` → no output, exit 2 (`09`).
8. `render -F -t text a.fo` → `a.txt` with the laid-out text, exit 0 (`10`).
9. `render -F -v -o out.md a.fo b.fo` → one merged `out.md` with both headings in order,
   INFO line `Rendered 2 objects to out.md (Markdown).` (`11`).
10. `render -F -t html < a.fo` → HTML document on stdout (`12`).
11. `render -s sheet.xsl -p banner=FIRST -p banner=SECOND -t text dm.xml` → `dm.txt`
    shows `SECOND` (last value wins) (`13`); without `-p` the stylesheet default
    applies, `-v` prints `Rendered dm.xml to dm.md (Markdown).` (`14`).
12. `render -F -t text a.fo nofile.fo b.fo` → `a.txt` and `b.txt` written, error for
    `nofile.fo`, exit 1 (`15`); with `-o merged.txt` nothing is written, exit 1 (`16`).
13. `render -F -o bad.pdf bad.fo` where `bad.fo` is `<notfo/>` → render error, 0-byte
    `bad.pdf`, exit 1 (`17`).
14. `render -s nosheet.xsl dm.xml` → load error, exit 1 (`18`); with `-F` the same
    missing `-s` is ignored and the render succeeds (`19`).
15. `render -F -t text -o - a.fo` → a file named `-` (`20`).
16. `render -F a.fo` → `a.pdf` beginning with `%PDF-` (`21`; PDF bytes not compared).
17. (original tests) the transform path applies the stylesheet and a parameter; a
    `-F` input with `-o x.pdf` infers PDF from the extension; `-t md` without `-o`
    writes `<input stem>.md`; several `-F` inputs with `-o x.pdf` give one PDF.
