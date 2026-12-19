# s1kd-dmrl — create CSDB objects from a DML / DMRL

Version line: `dmrl (1.12.0)`

Transcripts: `specs/examples/dmrl/`. The `new*` tools it drives: `new-common.md` and
their specs.

## 1. Purpose

Reads one or more data management lists (DMLs, in particular data management
requirements lists) and, for every entry, creates the referenced object with the matching
`new*` tool — data modules with `newdm`, publication modules with `newpm`, comments with
`newcom`, DMLs with `newdml`, ICN metadata with `newimf` — passing the entry's code and
metadata as options. With `-s` it prints the equivalent command lines instead.

## 2. Synopsis and options

```
s1kd dmrl [options] <DML>...
```

Exact-match parsing (`new-common.md` §2). Non-option arguments are DML files; `-` is
stdin. Unknown option: `dmrl: ERROR: Unknown option: <arg>`, exit 2. Missing value:
`dmrl: ERROR: <opt as typed> requires an argument`, exit 2.

Help (`01-help`):

```
Usage: s1kd-dmrl [options] <DML>...

Options:
  -$, --issue <iss>      Which issue of the spec to use.
  -@, --out <dir>        Output to specified directory.
  -%, --templates <dir>  Custom XML template directory.
  -D, --dmtypes <path>   Specify .dmtypes file name.
  -d, --defaults <path>  Specify .defaults file name.
  -F, --fail             Fail on first error from s1kd-new* commands.
  -f, --overwrite        Overwrite existing CSDB objects.
  -h, -?, --help         Show usage message.
  -m, --use-remarks      Use the remarks for entries in the objects.
  -N, --omit-issue       Omit issue/inwork numbers.
  -q, --quiet            Don't report errors if objects exist.
  -s, --commands         Output s1kd-new* commands only.
  -v, --verbose          Print the names of newly created objects.
      --version          Show version information.
```

| option | passed on as |
|---|---|
| `-$ <iss>` | `-$ <iss>` to every tool (not validated here) |
| `-@ <dir>` | `-@ <dir>` to every tool |
| `-% <dir>` | `-% <dir>` to every tool |
| `-D <path>` | `-D <path>` to `newdm` only |
| `-d <path>` | `-d <path>` to every tool |
| `-F` | stop at the first failing entry (§4.3) |
| `-f` | `-f` to every tool |
| `-m` | emit `-m <remarks>` from the entries' `remarks` (§4.2) |
| `-N` | `-N` to `newdm`, `newpm`, `newdml` only |
| `-q` | `-q` to every tool |
| `-s` | print commands instead of running them |
| `-v` | `-v` to every tool (so each tool prints its file name) |

## 3. Inputs

Each DML file is read as XML (`-` = stdin). A file that cannot be read or parsed:
`dmrl: ERROR: Could not read <file>: <runtime message>` on stderr, the file is skipped and
the exit code is unaffected (the message tail is runtime-specific; see
`10-unreadable-input/NOTE`). Any issue's DML vocabulary is accepted: the 4.x+ names and
the pre-4.0 ones (`dmentry`, `addresdm`, `dmc`/`avee`, `issno`, `issdate`, `dmtitle`, `rpc`,
`security/@class`…).

## 4. Behaviour

### 4.1 Entries and tool choice

The entries are all elements named `dmlEntry` or `dmentry` (by local name) anywhere below
the root, in document order. For each, the tool is chosen by its **first matching child**
test, in this order:

| entry has a child | tool |
|---|---|
| `dmRef` or `addresdm` | `newdm` |
| `pmRef` | `newpm` |
| `commentRef` | `newcom` |
| `dmlRef` | `newdml` |
| `infoEntityRef` | `newimf` |
| none of these | entry skipped silently |

### 4.2 Arguments

The argument list is, in this order:

1. `-N` (if given and the tool is `newdm`, `newpm` or `newdml`); `-D <path>` (if given and
   the tool is `newdm`);
2. `-$ <iss>`, `-f`, `-q`, `-v`, `-% <dir>`, `-@ <dir>`, `-d <path>` — each if given, in
   this order;
3. options from the entry's content: a walk over the entry's child elements, recursively,
   in document order. An element of one of the names below produces the options shown and
   is not descended into; any other element is descended into:

| element | options |
|---|---|
| `dmCode` | `-# <MIC>-<SDC>-<SYS>-<SUB><SUBSUB>-<ASSY>-<DIS><DISV>-<INFO><INFOV>-<ILC>`, plus `-<learnCode><learnEventCode>` if it has a `learnCode` attribute |
| `dmc` | `-#` code built from its `avee` child (or itself): each component is the 4.x attribute if present, else the text of the old child element (`modelic`, `sdc`, `chapnum`, `section`+`subsect`, `subject`, `discode`+`discodev`, `incode`+`incodev`, `itemloc`) |
| `pmCode` | `-# <MIC>-<ISSUER>-<NUMBER>-<VOLUME>` |
| `commentCode` | `-# <MIC>-<SENDER>-<YEAR>-<SEQ>-<TYPE upper-cased>` |
| `dmlCode` | `-# <MIC>-<SENDER>-<TYPE upper-cased>-<YEAR>-<SEQ>` |
| `infoEntityRef` | its `infoEntityRefIdent` value as a bare argument |
| `issueInfo` | `-n <issueNumber> -w <inWork>` |
| `issno` | `-n <issno>`, and `-w <inwork>` if that attribute exists |
| `language` | `-L <languageIsoCode or language> -C <countryIsoCode or country>` |
| `issueDate`, `issdate` | `-I <year>-<month>-<day>` |
| `dmTitle`, `dmtitle` | `-t <techName text>` if it has a `techName`/`techname` child; `-i <infoName text>` if it has `infoName`/`infoname`, **else `-!`**; `-V <infoNameVariant text>` if it has one |
| `pmTitle` | `-t <text>` |
| `shortPmTitle` | `-s <text>` |
| `responsiblePartnerCompany` | `-R <enterpriseCode>` if the attribute exists; `-r <enterpriseName text>` if the child exists |
| `rpc` | `-R <its own text>` if non-empty; `-r <rpcname>` if the attribute exists |
| `security` | `-c <securityClassification or class>` |
| `remarks` | with `-m` only: `-m <text of its first simplePara or p child>` (empty if none) |

Texts are the full text content of the element (descendant text, whitespace included).
A missing attribute is the empty string. Transcripts `03`–`06`, `13`.

### 4.3 Running or printing

With `-s`, each command is printed on stdout as one line:
`s1kd-<tool>` followed, for each argument, by a space and the argument — written as is,
or, if it is empty or contains whitespace or `"`, wrapped in `"` with each `"` written as
`\"` (`05`: `-t "Wheel \"main\" gear"`). Nothing is created; exit 0.

Otherwise each command is run (in-process, with the same current directory, stdout and
stderr — the tools' own messages and `-v` output appear directly). The exit status is the
**sum** of the tools' exit codes. With `-F`, processing stops after the first entry that
leaves the sum non-zero, and that sum is the exit status (`09`). Unknown entries count 0.

## 5. Outputs

stdout: command lines (`-s`), or whatever the tools print. stderr: read errors and the
tools' messages. Created files: as the tools name them, in the current directory (or the
`-@` directory).

## 6. Exit codes

| code | when |
|---|---|
| 0 | success; `-s`; no DML files given |
| 2 | unknown option; missing value |
| n | sum of the `new*` exit codes (e.g. 3 when one `newdm` fails with a bad code, `08`) |

## 7. Built-in data

None. (Upstream builds the command lines with an XSLT stylesheet and runs them through
the shell; the oracle walks the DOM, following the same mapping.)

## 8. Known deviations / interactions

**State leaks between in-process runs (oracle bug, not to be reproduced — Q-601).** When
the oracle runs `newdm` in-process for successive DML entries, values set by one run
(info name, schema/template choice, RPC name) carry into the next, even against options
such as `-!`. Running each printed command separately gives the correct files. The
intended behaviour is that every entry is created exactly as its printed command would
create it on its own; a correct reimplementation will therefore differ from the oracle on
DMLs where an entry relies on a value the previous entry set (e.g. the fossig DML).

1. A `dmCode` with a learn code produces `-# …-D-H10A`, which the oracle's `newdm` rejects
   (`newdm.md` §4.2): such entries fail with exit 3 (`08`, `09`).
2. An `infoEntityRef` produces a bare ident with no file extension
   (`ICN-EX-…-001-01`), which `newimf` skips silently — no IMF is created and the exit
   code is 0 (`08`).
3. Options are passed even when the target tool lacks them (e.g. `-R`/`-r` for a comment
   entry with an RPC would make `newcom` fail with `Unknown option`; `-c` to `newimf` is
   fine).
4. Objects whose DML entry carries no issue date (comments, DMLs, PMs without
   `issueDate`) are created with today's date (`08-execute-all-kinds/NOTE`).
5. The read-error message embeds a runtime exception text.

## 9. Test scenarios (`specs/examples/dmrl/`)

1. `01-help`, `02-version`.
2. `03-commands-dm-and-pm` — the original test fixture: one `newdm` and one `newpm` line.
3. `04-commands-global-flags` — `-N`/`-D` placement, global flag order.
4. `05-commands-all-kinds` — `dmRef` with learn code and title without info name (`-!`),
   remarks with `-m`, `pmRef` with issue info/language/date/short title/RPC code,
   `commentRef`, `dmlRef`, `infoEntityRef`, and an unknown entry (skipped).
5. `06-commands-old-issue` — a pre-4.0 `dmentry`/`addresdm` entry.
6. `07-execute` — objects created, `-v` names printed by the tools.
7. `08-execute-all-kinds` — mixed success; exit = 3; no IMF created.
8. `09-execute-fail-first` — `-F` stops at the first failure.
9. `10-unreadable-input`, `11-unknown-option`, `12-missing-argument`, `13-stdin`.
10. `14-existing-objects` — second run: the tools' "already exists" errors, exit 3
    (1 + 2); with `-q` exit 0.
11. `15-no-files` — nothing happens, exit 0.
