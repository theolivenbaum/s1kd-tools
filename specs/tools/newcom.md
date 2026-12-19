# s1kd-newcom — create a new comment

Version line: `s1kd-newcom (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newcom/`.

## 1. Purpose

Creates an S1000D comment (`comment` root) from the built-in `comment.xml` template with
the comment code and metadata from options, `.defaults` and — with `-p` — answers typed
on stdin. Optionally down-issues it.

## 2. Synopsis and options

```
s1kd newcom [options]
```

Exact-match parsing (common §2). Arguments that do not start with `-` (and a lone `-`) are
**ignored** (`14-positional-ignored`). An unknown option:
`s1kd-newcom: ERROR: Unknown option: <arg>`, exit **1**. A missing value:
`s1kd-newcom: ERROR: <opt as typed> requires an argument`, exit 1.

Help (`01-help`):

```
Usage: s1kd-newcom [options]

Options:
  -$, --issue <issue>         Specify which S1000D issue to use.
  -@, --out <path>            Output to specified file or directory.
  -%, --templates <dir>       Use templates in specified directory.
  -~, --dump-templates <dir>  Dump built-in XML template to directory.
  -d, --defaults <file>       Specify the .defaults file name.
  -f, --overwrite             Overwrite existing file.
  -p, --prompt                Prompt the user for each value.
  -q, --quiet                 Don't report an error if file exists.
  -v, --verbose               Print file name of comment.
  --version                   Show version information.

In addition, the following pieces of meta data can be set:
  -#, --code <code>           Comment code
  -b, --brex <BREX>           BREX data module code
  -C, --country <country>     Country ISO code
  -c, --security <sec>        Security classification
  -I, --date <date>           Issue date
  -m, --remarks <remarks>     Remarks
  -L, --language <lang>       Language ISO code
  -o, --origname <orig>       Originator
  -P, --priority <code>       Priority code
  -r, --response <type>       Response type
  -t, --title <title>         Comment title
  -z, --issue-type <type>     Issue type
```

| short | long | arg | effect | `.defaults` key |
|---|---|---|---|---|
| `-#` | `--code` | code | comment code (§4.1) | `modelIdentCode`, `senderIdent`, `yearOfDataIssue`, `seqNumber`, `commentType` |
| `-$` | `--issue` | issue | all 11 issues; bad: `s1kd-newcom: ERROR: Unsupported issue: <v>`, exit 5 | `issue` (an unsupported value is silently ignored) |
| `-@` | `--out` | path | common §8 | |
| `-%` | `--templates` | dir | `<dir>/comment.xml` | `templates` |
| `-~` | `--dump-templates` | dir | write `comment.xml`, exit 0; missing dir: `s1kd-newcom: ERROR: Cannot dump template in directory: <dir>`, exit 7 | |
| `-d` | `--defaults` | file | `.defaults` | |
| `-f` | `--overwrite` | | overwrite | |
| `-p` | `--prompt` | | prompt for values on stdin (§4.2) | |
| `-q` | `--quiet` | | existing file: exit 0 | |
| `-v` | `--verbose` | | print the path written | |
| `-b` | `--brex` | code | BREX reference (§4.4) | `brex` |
| `-C` | `--country` | text | country, **first 2 characters** | `countryIsoCode` |
| `-c` | `--security` | text | security classification, **first 2 characters** (fallback `01`) | `securityClassification` |
| `-I` | `--date` | date | common §5 **scanf style**; bad: `s1kd-newcom: ERROR: Bad issue date: <v>`, exit 4 | |
| `-L` | `--language` | text | language, **first 3 characters** | `languageIsoCode` |
| `-m` | `--remarks` | text | remarks (else removed) | `remarks` |
| `-o` | `--origname` | text | originator enterprise name | `originator` |
| `-P` | `--priority` | code | `commentPriorityCode`, **first 4 characters** (fallback `cp01`) | `commentPriorityCode` |
| `-r` | `--response` | type | `responseType`, **first 4 characters** (fallback `rt02`) | (none) |
| `-t` | `--title` | text | `commentTitle` | |
| `-z` | `--issue-type` | text | `commentStatus/@issueType` | `issueType` |

Also from `.defaults` only: `city`, `country` (the originator's address). Truncation
applies to the command-line values only, not to `.defaults` values or prompt answers
(`05-all-metadata`: `-L ENG -C USA -c 0234 -P cp02x -r rt01x` → `eng`, `US`, `02`,
`cp02`, `rt01`).

`--version` prints `s1kd-newcom (s1kd-tools) 4.0.0`.

## 3. Inputs

`.defaults` (common §3), stdin for `-p`.

## 4. Behaviour

Order: parse; read `.defaults`; **load the template** (`-%` errors come first); parse
`-#`; prompts (`-p`); required-component check; fallbacks (issue 7, security `01`,
response `rt02`, priority `cp01`, language/country common §4); lower-case language and
**comment type**, upper-case country; set metadata; older issue → default BREX (only if no
`-b`) and down-issue (fresh document); write.

### 4.1 Comment code

A leading `COM-` (case-sensitive) is removed; the rest split at `-` must give **exactly 5
non-empty** parts: `modelIdentCode`, `senderIdent`, `yearOfDataIssue`, `seqNumber`,
`commentType`. Otherwise `s1kd-newcom: ERROR: Invalid comment code: '<code as given>'`,
exit 1 (`06-bad-code`). The type is case-insensitive on input (`-# …-q` and `…-Q` give the
same object): it is written lower-case in `commentCode/@commentType` and upper-case in
the file name. After code, defaults and prompts, any empty component gives
`s1kd-newcom: ERROR: Missing required comment code components: COM-<a>-<b>-<c>-<d>-<e>`
with `???` for empty parts, exit 1 (`07-missing-components`).

### 4.2 Prompting (`-p`)

For each value below, in this order, the tool writes a prompt to **stdout without a
newline** — `<label>: ` if the current value is empty, `<label> [<current>]: ` otherwise —
then reads one line from stdin. A non-empty line replaces the value (no truncation); an
empty line or end of input keeps it. The five code prompts are skipped when `-#` was
given.

1. `Model ident code` 2. `Sender ident` 3. `Year of data issue` 4. `Sequence numer`
   (sic) 5. `Comment type` 6. `Language ISO code` 7. `Country ISO code`
8. `Originator enterprise name` 9. `Originator city` 10. `Originator country`
11. `Security classification` 12. `Comment priority code`

The current values shown are those from options and `.defaults` (fallbacks such as `01`
are applied only afterwards). With `-v` the file name follows the last prompt on the same
line (`18-prompt-eof-keeps-values`:
`Language ISO code [en]: Country ISO code [US]: … Comment priority code: COM-…XML`).

### 4.3 Metadata

| element (under `comment/identAndStatusSection`) | rule |
|---|---|
| `commentAddress/commentIdent/commentCode` | the five attributes |
| `commentIdent/language` | set |
| `commentAddressItems/commentTitle` | if `-t` is non-empty: a new `commentTitle` inserted **immediately before** `issueDate` (no whitespace) |
| `commentAddressItems/issueDate` | set |
| `commentStatus/@issueType` | only with `-z`/`issueType` |
| `commentOriginator/dispatchAddress/enterprise/enterpriseName` | text always set (empty → `<enterpriseName></enterpriseName>`) |
| `…/dispatchAddress/address/city`, `…/address/country` | text always set (empty → `<city></city>`) |
| `commentStatus/security/@securityClassification` | set |
| `commentStatus/commentPriority/@commentPriorityCode` | set |
| `commentStatus/commentResponse/@responseType` | set |
| BREX | with `-b`: first `brexDmRef/dmRef/dmRefIdent/dmCode` (§4.4) |
| `remarks` | `simplePara` appended, or element removed |

### 4.4 BREX code

Used **as given** (no directory stripping, no `DMC-` removal: `-b DMC-EX-…` is an error,
`08-bad-brex`). Split at `-`: exactly **8 or 10** fields; field 4 ≥ 2 characters, field 6
≥ 3, field 7 ≥ 4, field 8 ≥ 1; components as in common §6.3 without truncation; with 10
fields `learnCode` = the whole 9th field and `learnEventCode` = the whole 10th.
Otherwise `s1kd-newcom: ERROR: Bad BREX data module code.`, exit 3.

## 5. Outputs

File name: `COM-<MIC>-<SENDER>-<YEAR>-<SEQ>-<TYPE>_<LANG>-<COUNTRY>.XML` (type and
language upper-cased). No issue part, no `-N`. `-@` per common §8. Existing file:
`s1kd-newcom: ERROR: <path> already exists. Use -f to overwrite.` (`<path>` = `<dir>/<name>`
for a directory `-@`), exit 2. `-v` prints the same path. A write failure:
`s1kd-newcom: ERROR: Could not write <path>: <system message>`, exit 8.

XML per common §9; down-issued output is a fresh document (no DOCTYPE).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q` |
| 1 | invalid code; missing code components; unknown option; missing value |
| 2 | output exists |
| 3 | bad BREX code |
| 4 | bad date |
| 5 | unsupported `-$` issue |
| 6 | `comment.xml` missing in `-%` dir: `s1kd-newcom: ERROR: No schema comment in template directory "<dir>".` |
| 7 | `-~` directory missing |
| 8 | write failure |

## 7. Built-in data

`comment.xml` (`15-dump-template`; the dump writes the template's bytes exactly).
Down-issue: common §10 (comment rules in §10.5).

## 8. Known deviations

The `issue` default is not validated (unsupported values ignored). Upstream also prompts
for `-p` interactively; here prompts read stdin line by line, which makes them scriptable.

## 9. Test scenarios (`specs/examples/newcom/`)

`01-help`, `02-version`, `03-basic`, `04-com-prefix-defaults` (lower-case type, `UND-ZZ`),
`05-all-metadata` (truncations), `06-bad-code`, `07-missing-components`, `08-bad-brex`
(`DMC-` prefix rejected), `09-bad-date` (`not-a-date`, `20240-01-02`), `10-bad-issue`,
`11-exists`, `12-out-dir`, `13-unknown-option` (exit 1), `14-positional-ignored`,
`15-dump-template`, `16-defaults` (all keys incl. `city`, `country`), `17-prompt`
(answers from a file; an empty answer keeps the value), `18-prompt-eof-keeps-values`,
`19-missing-argument`, `20-custom-template`, `30-issue-matrix`.
