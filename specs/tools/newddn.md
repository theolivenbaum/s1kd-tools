# s1kd-newddn — create a new data dispatch note

Version line: `s1kd-newddn (s1kd-tools) 4.0.0`

Shared behaviour: `specs/tools/new-common.md` ("common §n"). Transcripts:
`specs/examples/newddn/`.

## 1. Purpose

Creates an S1000D data dispatch note (`ddn`) from the built-in `ddn.xml` template with the
DDN code, sender/receiver addresses, authorization and a delivery list of the file names
given as arguments.

## 2. Synopsis and options

```
s1kd newddn [options] [<files>...]
```

Exact-match parsing (common §2). Non-option arguments (and `-`) are delivery-list files.
Unknown option: `s1kd-newddn: ERROR: Unknown option: <arg>`, exit 2. Missing value:
`s1kd-newddn: ERROR: -<c> requires an argument` (short letter, also for long forms),
exit 2.

Help (`01-help`):

```
Usage: s1kd-newddn [options] [<files>...]

Options:
  -$, --issue <issue>               Specify which S1000D issue to use.
  -@, --out <path>                  Output to specified file or directory.
  -%, --templates <dir>             Use templates in specified directory.
  -~, --dump-templates <dir>        Dump built-in XML template to directory.
  -d, --defaults <file>             Specify the .defaults file name.
  -f, --overwrite                   Overwrite existing file.
  -p, --prompt                      Prompt user for values.
  -q, --quiet                       Don't report an error if file exists.
  -v, --verbose                     Print file name of DDN.
  --version                         Show version information.

In addition, the following metadata can be set:
  -#, --code <code>                 The DDN code (MIC-SENDER-RECEIVER-YEAR-SEQ)
  -a, --authorization <auth>        Authorization
  -b, --brex <BREX>                 BREX data module code
  -I, --date <date>                 Issue date
  -m, --remarks <remarks>           Remarks
  -N, --receiver-country <country>  Receiver country
  -n, --sender-country <country>    Sender country
  -o, --sender <sender>             Sender enterprise name
  -r, --receiver <receiver>         Receiver enterprise name
  -T, --receiver-city <city>        Receiver city
  -t, --sender-city <city>          Sender city
```

| short | long | arg | effect | `.defaults` key |
|---|---|---|---|---|
| `-#` | `--code` | code | DDN code (§4.1) | `modelIdentCode`, `senderIdent`, `receiverIdent`, `yearOfDataIssue`, `seqNumber` |
| `-$` | `--issue` | issue | all 11; bad: `s1kd-newddn: ERROR: Unsupported issue: <v>`, exit 5 | `issue` (validated the same way) |
| `-@` | `--out` | path | common §8 | |
| `-%` | `--templates` | dir | `<dir>/ddn.xml` | `templates` |
| `-~` | `--dump-templates` | dir | write `ddn.xml`; missing dir: `s1kd-newddn: ERROR: Cannot dump template to directory: <dir>`, exit 7 | |
| `-d` | `--defaults` | file | `.defaults` | |
| `-f`, `-q`, `-v` | `--overwrite`, `--quiet`, `--verbose` | | common §8 | |
| `-p` | `--prompt` | | accepted, **ignored** | |
| `-a` | `--authorization` | text | `ddnStatus/authorization` text | `authorization` |
| `-b` | `--brex` | code | BREX reference (§4.3) | `brex` |
| `-I` | `--date` | date | common §5 split style, ≥ 3 parts; bad: exit 4, **no message** | |
| `-m` | `--remarks` | text | remarks (else removed) | `remarks` |
| `-N` | `--receiver-country` | text | `dispatchTo/…/address/country` | `receiverCountry` |
| `-n` | `--sender-country` | text | `dispatchFrom/…/address/country` | `country` |
| `-o` | `--sender` | text | `dispatchFrom/…/enterprise/enterpriseName` | `originator` |
| `-r` | `--receiver` | text | `dispatchTo/…/enterprise/enterpriseName` | `receiver` |
| `-T` | `--receiver-city` | text | `dispatchTo/…/address/city` | `receiverCity` |
| `-t` | `--sender-city` | text | `dispatchFrom/…/address/city` | `city` |

Security has no option: `.defaults` key `securityClassification` (fallback `01`). There
is no language, no issue number, no `-z`, no `-N` for the file name (`-N` is the receiver
country).

## 4. Behaviour

Order: parse; read `.defaults`; parse `-#`; required-component check; fallbacks (issue 7,
security `01`); **then** load the template (so a bad code is reported before a bad `-%`);
set metadata; delivery list; older issue → default BREX (only if no `-b`) and down-issue
(fresh document); write.

### 4.1 DDN code

A leading `DDN-` (case-sensitive) is removed; the rest is split at `-`; there must be **at
least 5** parts and the first five must be non-empty (extra parts are ignored:
`04-ddn-prefix-no-files` uses `DDN-EX-12345-54321-2024-00001-extra`). Otherwise
`s1kd-newddn: ERROR: Bad DDN code.`, exit 2. Components: `modelIdentCode`, `senderIdent`,
`receiverIdent`, `yearOfDataIssue`, `seqNumber`. Missing ones (after defaults):
`s1kd-newddn: ERROR: Missing required DDN code components: DDN-<a>-<b>-<c>-<d>-<e>` with
`???`, exit 2.

### 4.2 Metadata and delivery list

| element | rule |
|---|---|
| `ddnIdent/ddnCode` | the five attributes |
| `ddnAddressItems/issueDate` | set |
| sender/receiver names, cities, countries (table above) | text always set (empty → `<city></city>`) |
| `ddnStatus/security/@securityClassification` | set |
| `ddnStatus/authorization` | text always set |
| BREX | with `-b`: §4.3 |
| `remarks` | `simplePara` appended, or element removed |
| `ddnContent/deliveryList` | with file arguments: for each, in order, `<deliveryListItem><dispatchFileName>BASE</dispatchFileName></deliveryListItem>` is appended, BASE being the argument's **file name without directory** (the file need not exist); with no file arguments the `deliveryList` element is **removed** |

### 4.3 BREX code

Used as given. Split at `-`: exactly **8 or 10** fields. Field 1 truncated to 14
characters, 2 to 4, 3 to 3; field 4 ≥ 2 characters; field 5 truncated to 4; field 6 ≥ 3
characters (disassy = 2, variant = the rest truncated to 3); field 7 ≥ 4; field 8 ≥ 1
(first character). With 10 fields: field 9 ≥ 1 (learn code, truncated to 3), field 10 ≥ 1
(its first character). Failure: `s1kd-newddn: ERROR: Bad BREX data module code.`, exit 3.

## 5. Outputs

File name: `DDN-<MIC>-<SENDER>-<RECEIVER>-<YEAR>-<SEQ>.XML`. `-@` per common §8. Existing
file: `s1kd-newddn: ERROR: <name> already exists. Use -f to overwrite.` (or
`<dir>/<name>`), exit 1. Write failure: `s1kd-newddn: ERROR: Could not write <path>:
<message>`, exit 8. XML: common §9 (`03-basic-with-files`; note the template's
namespace declaration `xmlns:link` — template data, kept).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; help/version/dump; existing file with `-q` |
| 1 | output exists |
| 2 | bad or incomplete DDN code; unknown option; missing value |
| 3 | bad BREX code |
| 4 | bad date (silent) |
| 5 | unsupported issue |
| 6 | `ddn.xml` missing in `-%` dir: `s1kd-newddn: ERROR: No schema ddn in template directory "<dir>".` |
| 7 | `-~` directory missing |
| 8 | write failure |

## 7. Built-in data

`ddn.xml` (`14-dump-template`). Down-issue: common §10 (DDN rules §10.5; 2.0 adds a fixed
`issno`).

## 8. Known deviations

`-p` ignored (upstream prompts).

## 9. Test scenarios (`specs/examples/newddn/`)

`01-help`, `02-version`, `03-basic-with-files` (`dir/DMC-A.XML` → `DMC-A.XML`),
`04-ddn-prefix-no-files` (delivery list removed; extra code part ignored),
`05-all-metadata`, `06-missing-components`, `07-malformed-code`, `08-bad-brex`,
`09-bad-date`, `10-bad-issue`, `11-exists` (exit 1, then `-q` → 0), `12-out-dir-and-file`,
`13-unknown-option` (`-z` is unknown), `14-dump-template`, `15-defaults` (all keys),
`16-prompt-noop`, `30-issue-matrix`.
