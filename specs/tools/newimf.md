# s1kd-newimf — create ICN metadata files

Version line: `s1kd-newimf (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newimf/`.

## 1. Purpose

Creates one S1000D ICN metadata file (`icnMetadataFile`) per ICN file name given on the
command line, from the built-in `icnmetadata.xml` template.

## 2. Synopsis and options

```
s1kd newimf [options] <icns>...
```

Exact-match parsing (common §2). Non-option arguments are ICN file names. Unknown option:
`s1kd-newimf: ERROR: Unknown option: <arg>`, exit 2. Missing value:
`s1kd-newimf: ERROR: <opt as typed> requires an argument.` (**trailing period**), exit 2.

Help (`01-help`):

```
Usage: s1kd-newimf [options] <icns>...

Options:
  -@, --out <path>            Output to specified file or directory.
  -%, --templates <dir>       Use template in specified directory.
  -~, --dump-templates <dir>  Dump built-in template to directory.
  -d, --defaults <file>       Specify .defaults file path.
  -f, --overwrite             Overwrite existing file.
  -N, --omit-issue            Omit issue/inwork numbers from filename.
  -p, --prompt                Show prompts.
  -q, --quiet                 Don't report an error if file exists.
  -v, --verbose               Print file name of IMF.
  --version                   Show version information.
  <icns>                      1 or more ICNs to generate a metadata file for.

In addition, the following metadata can be set:
  -b, --brex <BREX>           BREX data module code
  -c, --security <sec>        Security classification
  -I, --date <date>           Issue date
  -m, --remarks <remarks>     Remarks
  -n, --issno <iss>           Issue number
  -O, --origcode <CAGE>       Originator CAGE code
  -o, --origname <orig>       Originator
  -R, --rpccode <CAGE>        Responsible partner company CAGE code
  -r, --rpcname <RPC>         Responsible partner company
  -t, --title <title>         ICN title
  -w, --inwork <inwork>       Inwork issue
```

| short | long | arg | effect | truncation | `.defaults` key |
|---|---|---|---|---|---|
| `-$` | `--issue` | issue | 7, 6, 5.0, 4.2 only; else `s1kd-newimf: ERROR: Unsupported issue: <v>`, exit 8 (not in the help text) | | `issue` (validated likewise) |
| `-@` | `--out` | path | common §8 | | |
| `-%` | `--templates` | dir | `<dir>/icnmetadata.xml` | | `templates` |
| `-~` | `--dump-templates` | dir | write `icnmetadata.xml`; missing dir: `s1kd-newimf: ERROR: Cannot dump template in directory: <dir>`, exit 5 | | |
| `-d` | `--defaults` | file | `.defaults` | | |
| `-f`, `-q`, `-v` | | | common §8 (see §4.3) | | |
| `-N` | `--omit-issue` | | `IMF-<icn>.XML` | | |
| `-p` | **`--prompts`** | | prompt on stdin (§4.2). The help says `--prompt`, but only `--prompts` is accepted (`--prompt` is an unknown option, `16-prompt-short-help-spelling`) | | |
| `-b` | `--brex` | code | BREX reference (§4.4) | 255 | `brex` |
| `-c` | `--security` | text | security (fallback `01`) | 2 | `securityClassification` |
| `-I` | `--date` | date | common §5 split style, exactly 3 parts; bad: `s1kd-newimf: ERROR: Bad issue date: <v>`, exit 3 | 15 | |
| `-m` | `--remarks` | text | remarks (else removed) | | `remarks` |
| `-n` | `--issno` | text | issue number (fallback `000`) | 6 | `issueNumber` |
| `-O` | `--origcode` | text | originator `enterpriseCode` | 5 | `originatorCode` |
| `-o` | `--origname` | text | originator name | 255 | `originator` |
| `-R` | `--rpccode` | text | RPC `enterpriseCode` | 5 | `responsiblePartnerCompanyCode` |
| `-r` | `--rpcname` | text | RPC name | 255 | `responsiblePartnerCompany` |
| `-t` | `--title` | text | `icnTitle` | 255 | |
| `-w` | `--inwork` | text | in-work (fallback `01`) | 3 | `inWork` |

"Truncation" = the command-line value is cut to that many characters
(`05-all-metadata`: `-n 0012345 -w 0099 -c 0345 -R 1234567` → `001234`, `009`, `03`,
`12345`). `.defaults` values and prompt answers are not truncated.

## 4. Behaviour

Order: parse; read `.defaults`; prompts (`-p`); fallbacks; resolve `-@`; then for each
ICN argument in order: recognise it (§4.1) or skip it; load the template (a bad `-%` is
therefore only reported when there is a valid ICN); set metadata; older issue → default
BREX if no `-b`, down-issue (fresh document); name; exists check; write; `-v`. With no
(valid) ICN arguments nothing happens and the exit code is 0.

### 4.1 ICN arguments

The argument itself (not its file name part) must start with `ICN-`; the ident is
everything after `ICN-` up to the first `.`, which must be preceded by at least one
character and followed by at least one character. Arguments that fail are silently
skipped: `img/ICN-C-3.PNG` (directory), `notanicn.png`, `ICN-noext`, `ICN-.png`,
`ICN-D-4.` (`04-multiple-and-skipped`). `ICN-B-2.CGM.gz` → ident `B-2`. The ident is
**without** the `ICN-` prefix: `imfCode/@imfIdentIcn="EX-A-000000-A-00001-00001-A-001-01"`.

### 4.2 Prompting (`-p`)

As in `newcom.md` §4.2, prompts are written to stdout without newlines and answered from
stdin lines (empty line or end of input keeps the value). Order: `Issue number`,
`In-work issue`, `Security classification`, `Responsible partner company`, `Originator`,
`ICN title`. They are asked once, before any file is made (`15-prompt`).

### 4.3 Metadata, names, existing files

| element (under `imfIdentAndStatusSection`) | rule |
|---|---|
| `imfAddress/imfIdent/imfCode/@imfIdentIcn` | the ident |
| `imfIdent/issueInfo` | `issueNumber`, `inWork` |
| `imfAddressItems/icnTitle` | text always set |
| `imfAddressItems/issueDate` | set |
| `imfStatus/security/@securityClassification` | set |
| `imfStatus/responsiblePartnerCompany` | `enterpriseCode` attribute if a code; a new `enterpriseName` child if a name |
| `imfStatus/originator` | the same with the originator values |
| BREX | §4.4 |
| `remarks` | `simplePara` appended, or element removed |

File name: `IMF-<ident>_<ISSNO>-<INWORK>.XML`, or `IMF-<ident>.XML` with `-N`, or the `-@`
file name (used for **every** ICN, so a second ICN finds it existing). With a directory
`-@` the file goes inside it. If the file exists and `-f` is not given: with `-q` the tool
**exits 0 at once** (later ICNs are not processed); otherwise
`s1kd-newimf: ERROR: <name> already exists. Use -f to overwrite.` (`<dir>/<name>` with a
directory `-@`) and **exit 1 at once**. `-v` prints `<name>` or `<dir>/<name>` per file. A
write failure is an unhandled exception (exit 134).

### 4.4 BREX code

Parsed character by character in the manner of a C `scanf` with the pattern
`MIC-SDC-SYS-<s><ss>-ASSY-<DIS><DISV>-<INFO><IV>-<ILC>[-<LEARN><EV>]`: MIC = 1–14
characters other than `-`; then `-`; SDC = 1–4 non-`-`; `-`; SYS = 1–3 non-`-`; `-`; one
character each for sub-system and sub-sub-system (any character); `-`; ASSY = 1–4
non-`-`; `-`; DIS = 1–2 non-`-`, DISV = 1–3 non-`-`; `-`; INFO = 1–3 non-`-`, IV = one
character; `-`; ILC = one character; then optionally `-`, LEARN = 1–3 non-`-`, EV = 1
non-`-`. Valid if everything through ILC matched and either nothing more matched or both
learn parts did; **anything after that is ignored** (so a trailing `_001-00_EN-US.XML`
after the item location is harmless, but a `DMC-` prefix fails). Failure:
`s1kd-newimf: ERROR: Bad BREX data module code.`, exit 2.

## 5. Outputs

stdout: `-v` names, prompts. XML: common §9 (the template has **no DOCTYPE**; down-issued
output for 6/5.0/4.2 is a fresh document).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (also no ICNs); help/version/dump; existing file with `-q` |
| 1 | output exists |
| 2 | bad BREX code; unknown option; missing value |
| 3 | bad date |
| 4 | `icnmetadata.xml` missing in `-%` dir: `s1kd-newimf: ERROR: No schema icnmetadata in template directory "<dir>".` |
| 5 | `-~` directory missing |
| 8 | unsupported issue |

(6 and 7 are defined upstream but not produced.)

## 7. Built-in data

`icnmetadata.xml` (`13-dump-template`). Down-issue: common §10.2–10.3.

## 9. Test scenarios (`specs/examples/newimf/`)

`01-help`, `02-version`, `03-basic`, `04-multiple-and-skipped`, `05-all-metadata`
(truncations, BREX, remarks), `06-omit-issue`, `07-bad-brex`, `08-bad-date`,
`09-bad-issue` (4.1 unsupported), `10-exists` (error, `-q`, then `-f`),
`11-out-dir-and-file`, `12-unknown-option` (`-L`), `13-dump-template`, `14-defaults`
(`issue 5.0` default → 5.0 output), `15-prompt`, `16-prompt-short-help-spelling`,
`17-no-icns`, `30-issue-matrix`.
