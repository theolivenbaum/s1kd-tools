# s1kd-upissue

## 1. Purpose

Creates the next issue of a CSDB object: increments the inwork number (default) or
the issue number (`-i`, making it official), updates the issue date, issue type,
quality assurance, reasons for update (RFUs) and change marks according to the
S1000D workflow, and writes the result under a file name carrying the new
issue/inwork numbers (or overwrites in place with `-N`). Non-XML files (ICNs, other
files with an issue in their name) are copied to the new name. `-m` applies the same
metadata modifications without upissuing.

Program name in messages: `upissue: `. Version line: `s1kd-upissue (s1kd-tools) 5.0.1`.

## 2. Synopsis and options

```
s1kd upissue [options] [<file>...]
```

### 2.1 Parsing (getopt-like — unlike most other tools)

* Arguments starting with `--` are long options, one per argument (no `--opt=value`:
  `--reason=x` is unknown). A long option with a value takes the **next** argument.
* Other arguments starting with `-` (and not exactly `-`) are **bundles of short
  flags**: `-ife` = `-i -f -e`. A short flag that takes a value takes the **rest of
  the bundle** if any (`-cReasonText`, `-5dcReasonText` = `-5 -d -c ReasonText`),
  else the next argument.
* A missing value → `upissue: ERROR: <opt> requires an argument` (`-c` for short
  flags, the long name e.g. `--reason` for long ones), exit 2.
* Unknown short flag → `upissue: ERROR: Unknown option: -<char>` (just that
  character, e.g. `-x`); unknown long option → `upissue: ERROR: Unknown option: --bogus`;
  exit 2. Flags before the bad one in the same bundle have already been applied, but
  nothing has been processed yet.
* `-h`, `-?`, `--help` → help on stdout, exit 0; `--version` → version line, exit 0.
  Both stop parsing immediately.
* Everything else (including `-`) is an operand. Operands and options may be mixed;
  all options are parsed before any file is processed.

### 2.2 Options

| short | long | effect |
|---|---|---|
| `-0` | `--unverified` | Set QA to unverified (§4.5). |
| `-1 <type>` | `--first-ver <type>` | Set the first verification type (§4.5). |
| `-2 <type>` | `--second-ver <type>` | Set the second verification type (§4.5). |
| `-4` | `--remove-marks` | Remove change marks (not RFUs) (§4.6). |
| `-5` | `--print` | Print the new file name of each upissued object. |
| `-c <reason>` | `--reason <reason>` | Add an RFU with this text (repeatable, order kept). |
| `-d` | `--dry-run` | Compute everything but create, modify or delete no file. |
| `-e` | `--erase` | Delete the old issue's file. |
| `-f` | `--overwrite` | Allow overwriting an existing target file. |
| `-H` | `--highlight` | Mark the most recent `-c` RFU `updateHighlight="1"` (no effect before any `-c`). |
| `-I <date>` | `--date <date>` | Issue date `YYYY-MM-DD` to use instead of today. |
| `-i` | `--official` | Increment the issue number, inwork → `00`. |
| `-l` | `--list` | Operands are list files. |
| `-m` | `--modify` | Modify metadata without upissuing (§4.8); implies the `-N` file handling (overwrite flag *not* set). |
| `-N` | `--omit-issue` | File names have no issue part: write back to the same file (sets overwrite). |
| `-Q` | `--keep-qa` | Do not reset QA when upissuing an official object. |
| `-q` | `--quiet` | One step less verbose (default normal → quiet silences errors). |
| `-R` | `--keep-unassoc-marks` | When removing RFUs, only remove change marks associated with an RFU. |
| `-r` | `--keep-changes`, `--remove-changes` | Keep RFUs and change marks when leaving an official issue. In `-m` mode: remove them. |
| `-s` | `--keep-date`, `--change-date` | Do not change the issue date. In `-m` mode: do change it. |
| `-t <urt>` | `--type <urt>` | Set `updateReasonType` on the most recent `-c` RFU. |
| `-u` | `--clean-rfus` | Remove RFUs that nothing references (§4.6). |
| `-v` | `--verbose` | One step more verbose (prints the INFO line). |
| `-w` | `--lock` | Make the old issue (and an official new issue) read-only. |
| `-z <type>` | `--issue-type <type>` | Set the issue type of the new issue; any value other than `changed` or `rinstate-changed` also implies `-4`. |
| `-^` | `--remove-deleted` | Remove elements marked as deleted (when not leaving an official issue). |

Accepted and ignored (libxml2 parser options): `--dtdload`, `--huge`, `--net`,
`--noent`, `--parser-errors`, `--parser-warnings`, `--xinclude`, and
`--xml-catalog <file>` (value consumed). These have no short forms.

`-q`/`-v` are counted: verbosity starts at *normal*; messages marked "(normal)" are
printed at normal or higher, "(verbose)" at verbose or higher.

### 2.3 Exact help output

```
Usage: s1kd-upissue [-045defHilmNQqRrsuvw^] [-1 <type>] [-2 <type>] [-c <reason>] [-I <date>] [-t <urt>] [-z <type>] [<file>...]

Options:
  -0, --unverified             Set the quality assurance to unverified.
  -1, --first-ver <type>       Set first verification type.
  -2, --second-ver <type>      Set second verification type.
  -4, --remove-marks           Remove change marks (but not RFUs).
  -5, --print                  Print filenames of upissued objects.
  -c, --reason <reason>        Add an RFU to the upissued object.
  -d, --dry-run                Do not create or modify any files.
  -e, --erase                  Remove old issue.
  -f, --overwrite              Overwrite existing upissued object.
  -H, --highlight              Highlight the last RFU.
  -h, -?, --help               Show usage message.
  -I, --date <date>            The issue date to use for the upissued objects.
  -i, --official               Increase issue number instead of inwork.
  -l, --list                   Treat input as list of objects.
  -m, --modify                 Modify metadata without upissuing.
  -N, --omit-issue             Omit issue/inwork numbers from filename.
  -Q, --keep-qa                Keep quality assurance from old issue.
  -q, --quiet                  Quiet mode.
  -R, --keep-unassoc-marks     Only delete change marks associated with an RFU.
  -r, --(keep|remove)-changes  Keep RFUs and change marks from old issue. In -m mode, remove them.
  -s, --(keep|change)-date     Do not change issue date. In -m mode, change issue date.
  -t, --type <urt>             Set the updateReasonType of the last RFU.
  -u, --clean-rfus             Remove unassociated RFUs.
  -w, --lock                   Make old and official issues read-only.
  -z, --issue-type <type>      Set the issue type of the new issue.
  -^, --remove-deleted         Remove "delete"d elements.
      --version                Show version information

XML parser options:
  --dtdload             Load external DTD.
  --huge                Remove any internal arbitrary parser limits.
  --net                 Allow network access.
  --noent               Resolve entities.
  --parser-errors       Emit errors from parser.
  --parser-warnings     Emit warnings from parser.
  --xinclude            Do XInclude processing.
  --xml-catalog <file>  Use an XML catalog.
```

(Note "Show version information" has no final period.)

## 3. Inputs

* Operands are processed in order. **Processing stops at the first error** (the
  error's exit code is returned; later files are untouched).
* `-l`: each operand is a list file; each line is cut at the first tab/CR/LF;
  non-empty entries are processed as operands. Unreadable list:
  `upissue: ERROR: Could not read list: <file>` (normal), skipped, exit status
  unaffected. `-l` without operands reads the list from stdin.
* No operand (and no `-l`): the object is read from stdin, and `-N` and overwrite are
  forced (see §8 for what the oracle then does).
* A file that does not exist → `upissue: ERROR: Could not read file <path>.` (normal),
  exit 1.
* An existing file that is not well-formed XML is a *non-XML object*: it has no
  metadata and is handled purely by file name (§4.2), then copied.

## 4. Behaviour

### 4.1 The vocabulary switch

The issue element is the first `issueInfo` (4.x+) or `issno` (3.0 and earlier)
anywhere. If it is `issno`, the 3.0 names are used throughout:

| concept | 4.x | 3.0 |
|---|---|---|
| issue / inwork attributes | `issueNumber` / `inWork` on `issueInfo` | `issno` / `inwork` on `issno` |
| issue type | `issueType` on the first `dmStatus` or `pmStatus` | `type` on `issno` |
| issue date | first `issueDate` (or `issdate`) — `year`, `month`, `day` | same |
| QA container | first `qualityAssurance` | first `qa` |
| unverified | `unverified` | `unverif` |
| verifications | `firstVerification` / `secondVerification` with `verificationType` | `firstver` / `secver` with `type` |
| RFU | `reasonForUpdate` with a `simplePara` holding the text | `rfu` with text |
| change attributes | `changeType`, `changeMark`, `reasonForUpdateRefIds` | `change`, `mark`, `rfc`, `level` |
| inline change element | `changeInline` | `change` |

### 4.2 Current issue and inwork

* XML with an issue element: issue = its issue attribute (missing → treated as 0),
  inwork = its inwork attribute, **`00` if absent**.
* No issue element (or non-XML): if `-N` (or `-m`, or stdin) →
  `upissue: ERROR: Cannot use -m, -N or read from stdin when file does not contain issue info metadata.`
  (normal), exit 2. Otherwise, from the operand string (the whole path):
  * if it contains `_`: let *i* = the index after the **first** `_` of the path. If
    fewer than 6 characters remain from *i*, → `upissue: ERROR: Filename does not contain issue info and -N not specified.`,
    exit 3. Else issue = the 3 characters at *i*, inwork = the 2 characters at *i*+4.
  * else if it contains `-` (ICN-style): requires `-i`, otherwise
    `upissue: ERROR: ICNs cannot have inwork issues.` (normal), exit 5. The issue
    is the 3 characters after the **second-to-last** `-` (if there are fewer than two
    `-`, or fewer than 6 characters follow it → the "Filename does not contain issue
    info" error, exit 3). There is no inwork.
  * else → the "Filename does not contain issue info" error, exit 3.
* Numbers are parsed like C `atoi` (leading digits; non-digits → 0).
* issue ≥ 999 → `upissue: ERROR: <path> is at the max issue number.`, exit 6
  (checked first). Inwork (when there is one) ≥ 99 →
  `upissue: ERROR: <path> is at the max inwork number.`, exit 6 — even with `-i`.

### 4.3 New numbers

* `-i`: issue + 1, inwork `00`.
* otherwise: same issue, inwork + 1 (no inwork for ICNs: their non-`-i` case is an
  error).

Formatted as 3 and 2 digits with leading zeros. For an XML object both attributes are
**set** on the issue element (the inwork attribute is added if it was missing).

### 4.4 Metadata changes when upissuing (XML objects with an issue element)

In this order, after setting the numbers:

1. `-u` (4.x only): remove every `reasonForUpdate` whose `id` is not one of the
   space-separated tokens of any `reasonForUpdateRefIds` attribute in the document.
2. If the **old** inwork was `00` (leaving an official issue):
   * unless `-r`: remove RFUs and change marks (§4.6, honouring `-R`);
   * unless `-Q`: set QA to unverified (§4.5).
   
   Otherwise (old inwork ≠ `00`):
   * `-^`: remove elements with `change="delete"` or `changeType="delete"`
     (`specs/core/foundation.md` §2.5);
   * `-0`: set QA to unverified.
3. Unless `-s`: set the issue date: `-I` value split on `-` into year (first field,
   at most 4 chars), month and day (at most 2 chars each; missing fields → empty
   strings; no validation), else today's local date (`YYYY`, `MM`, `DD`). The three
   attributes are set on the first `issueDate`/`issdate`; nothing happens if there is
   none.
4. `-1`/`-2`: verifications (§4.5).
5. `-c`: add RFUs (§4.7).
6. Issue type: `-z <type>` if given; else, if the **old** inwork number was 0, set it
   to the literal `status` (upstream behaviour: an issue leaving an official state is
   a "status" change until told otherwise); else leave it.
7. `-4` (also implied by `-z` with a type other than `changed`/`rinstate-changed`):
   remove change marks (§4.6, "marks only").

### 4.5 Quality assurance

*Unverified*: remove all children of the first QA container and append an empty
`unverified` (`unverif`). (Original whitespace children are removed too:
`<qualityAssurance><unverified /></qualityAssurance>`.) Nothing happens without a QA
container.

*Verifications* (`-1 A`, `-2 B`; nothing unless at least one is given; nothing
without a QA container):
1. remove the first `unverified` element anywhere;
2. with `-1` but no `-2`: remove the first `secondVerification` anywhere;
3. with `-1`: remove the first `firstVerification`, append a new
   `firstVerification verificationType="A"` at the end of the QA container;
4. with `-2`: if there is no `firstVerification` at this point, append one with
   `verificationType="B"` (sic: the second type); then remove any existing
   `secondVerification` and append `secondVerification verificationType="B"`.

New elements are appended without whitespace (`-Q -1 tabtop` keeps the old
whitespace text nodes and appends after them; see `specs/examples/upissue/03-qa`).

### 4.6 Removing RFUs and change marks

*Remove RFUs* (when leaving an official issue without `-r`; or `-m -r`):
1. If the document has any `reasonForUpdate` element (4.x name, also in 3.0
   documents — so 3.0 `rfu`s are never removed):
   * with `-R`: for each RFU, every element whose `reasonForUpdateRefIds` tokens
     contain the RFU's `id` loses its `changeType`, `changeMark` and
     `reasonForUpdateRefIds`; then the RFU is removed. Unassociated change marks
     stay, as do `changeType="delete"` elements;
   * without `-R`: remove all RFUs, then apply *remove marks* step 1 below.
2. In all cases, then apply *remove marks* step 2.

*Remove marks* (`-4`):
1. every element having any change attribute (4.x: `changeType`, `changeMark`,
   `reasonForUpdateRefIds`; 3.0: `change`, `mark`, `rfc`, `level`): if its change
   type attribute is `delete` the element is removed with its content; otherwise the
   change attributes are removed;
2. every inline change element (`changeInline` / 3.0 `change`) that has **none** of
   the change attributes (`changeMark`, `changeType`, `reasonForUpdateRefIds` /
   `mark`, `change`, `rfc`) is unwrapped: replaced by its children (nested ones
   handled inside-out). Since step 1 already stripped their attributes, after
   *remove marks* no `changeInline` remains. With `-R` (step 1 skipped), marked
   `changeInline`s survive.

Removing an element leaves the surrounding whitespace text nodes (blank indented
lines remain, as in `specs/examples/upissue/01-official-to-inwork`).

### 4.7 Adding RFUs (`-c`)

Nothing if no `-c`. Find the anchor: the **last in document order** of all elements
named `qualityAssurance`, `systemBreakdownCode`, `functionalItemCode`,
`functionalItemRef` (only inside `identAndStatusSection`), `skillLevel`,
`reasonForUpdate` (3.0: `qa`, `sbc`, `fic`, `ein` inside `idstatus`, `skill`, `rfu`).
None → nothing added. Skip forward over directly following element siblings named
`reasonForUpdate` or `rfu`. Insert the new RFUs right after the anchor, in `-c`
order, without whitespace between them:
* 4.x: `<reasonForUpdate [updateReasonType="…"] [updateHighlight="1"]><simplePara>TEXT</simplePara></reasonForUpdate>`
  (no `id`; attribute order: `updateReasonType` then `updateHighlight` if `-t` was
  given before `-H`, i.e. in the order they were applied);
* 3.0: `<rfu>TEXT</rfu>` (`-t`/`-H` are dropped).

### 4.8 `-m` (modify only)

The object must have an issue element (else the exit-2 error of §4.2). The numbers
are not changed and QA is not reset. In this order:
1. `-u` (4.x only); 2. `-^`; 3. `-0`; 4. `-c` RFUs; 5. `-1`/`-2`; 6. `-z` issue
type (no `status` default); 7. if `-s`: set the date (§4.4 step 3); 8. if `-r`:
remove RFUs and marks (§4.6, honouring `-R`), else if `-4` (or implied by `-z`):
remove marks.

Output: with `-f` the file is overwritten in place; otherwise the document is
written to **stdout** followed by `\n`. No renaming, no `-5`, no INFO line.

Further `-m` rules, confirmed against the oracle (Q-101):

- the maximum issue/inwork checks of §4.2 are **not** made in `-m` mode
  (`upissue -m` on an object with `inWork="99"` prints it and exits 0);
- `-d` is ignored in `-m` mode (with `-f` the source is overwritten in place);
- with stdin input, `-m` writes the file named `-` (overwrite is forced for stdin,
  §3), not stdout.

### 4.9 File names and writing

Let *new name* = the operand, and unless `-N`: if the operand contains a `_` (XML
objects: at the first `_` of the whole path; non-XML: as found in §4.2) or, for ICNs,
at the issue position: overwrite the 3 characters at *i* with the new issue number
and, when there is an inwork, the 2 characters at *i*+4 with the new inwork number
(only characters that exist are replaced). This is purely positional on the **whole
path string**:

* `DMC-…_001-00_EN-CA.XML` → `DMC-…_001-01_EN-CA.XML`; `-i` → `_002-00_`;
* `ICN-…-A-001-01.PNG` with `-i` → `ICN-…-A-002-01.PNG`;
* `DMC-FOO_003-02_X.txt` (non-XML) → `DMC-FOO_003-03_X.txt`;
* **bug**: an XML object whose name has a `_` but no issue part
  (`DMC-…-D_EN-CA.XML`) gets `DMC-…-D_001C02XML` (the language field is overwritten);
* **bug**: a `_` in a directory name is used (`my_dir/…` → `my_001/02C-…`), and the
  write then fails with an unhandled exception (exit 134).

XML object without any `_` in the path and without `-N`: the new name equals the
operand.

Then, unless `-d`:
1. if not `-N`: `-e` on an XML object deletes the old file now; else `-w` makes the
   old file read-only (sets the read-only attribute: clears write permission);
2. if the target exists and overwrite is not set (`-f`, `-N`, stdin):
   `upissue: ERROR: <new name> already exists. Use -f to overwrite.` (normal),
   exit 2 (with `-e` the old file has already been deleted at this point — avoid);
3. XML: save the document to the new name with the shared serialiser
   (`specs/cli.md` §10: `<?xml version="1.0" encoding="utf-8"?>`, original
   whitespace kept, `<x />` for empty elements, no newline added after the root).
   Non-XML: copy the old file to the new name (unless it is the same file), then
   with `-e` delete the old one;
4. `-w` and `-i`: make the new file read-only.

Then (also with `-d`): verbose → `upissue: INFO: Upissued <operand> to <new name>`
on stderr; `-5` → `<new name>` on stdout.

## 5. Outputs

`-q` suppresses **every** error message the tool prints, including the maximum
issue/inwork messages and "Filename does not contain issue info" (Q-101;
`examples/upissue/09-errors`).


* stdout: `-5` names; `-m` documents (without `-f`).
* stderr: the messages above, each ending in `\n`.
* Files: the new issue (or the overwritten file); deletions with `-e`; mode changes
  with `-w`.

## 6. Exit codes

| code | name | when |
|---|---|---|
| 0 | | success (all operands) |
| 1 | no file | an operand does not exist |
| 2 | no overwrite | target exists without `-f`; `-m`/`-N`/stdin on an object without issue metadata; unknown option; missing option value |
| 3 | bad filename | no issue information in the file name |
| 4 | bad date | (never produced: `-I` is not validated) |
| 5 | ICN inwork | upissuing an ICN-style name without `-i` |
| 6 | issue too large | issue ≥ 999 or inwork ≥ 99 |
| 134 | | crash (bad target directory, §4.9) |

## 7. Built-in data

None.

## 8. Known deviations / bugs

1. **stdin**: with no operand, the object is read from stdin and then **saved to a
   file named `-`** in the current directory (nothing on stdout)
   (`specs/examples/upissue/11-stdin-bug`). Upstream writes to stdout.
2. Positional renaming on the whole path (§4.9).
3. In 3.0 objects, `rfu`s and the 3.0 change attributes are not removed when leaving
   an official issue (only inline `change` elements without attributes are
   unwrapped), because the RFU removal looks only for `reasonForUpdate`. `-4` does
   remove 3.0 change attributes (`specs/examples/upissue/10-issue30`).
4. `-2` alone creates a `firstVerification` with the second type (upstream does the
   same).
5. `-I` is not validated (exit 4 never happens).
6. Processing stops at the first failing operand.

## 9. Test scenarios

Transcripts in `specs/examples/upissue/` (conventions in
`specs/tools/brexcheck.md` §9; `expected-files/` holds every file created or changed,
`expected.deleted` lists removed files). All use `-I` or `-s` so that no date depends
on the day of capture.

1. `01-official-to-inwork` — 001-00 → 001-01: QA reset, RFU and change attributes
   removed, `changeType="delete"` paragraph removed, `changeInline` unwrapped, issue
   type `status`, `-v` INFO line.
2. `02-rfus-and-reasons` — two `-c` RFUs with `-t`/`-H` on the first, inserted after
   `qualityAssurance`.
3. `03-qa` — `-1`/`-2` combinations, `-Q`, `-Q -r` (everything kept), `-R`.
4. `04-inwork-marks` — from inwork 01: plain, `-u`, `-4`, `-^ -0`, `-z new` (implies
   marks removal), `-z rinstate-changed`, `-z changed`.
5. `05-inwork-to-official` — `-i` 001-01 → 002-00 (issue type kept); `-i -e`.
6. `06-modify` — `-m` with `-c`/`-z`; `-m -s -I … -r`; `-m -f -0`.
7. `07-files-rename` — `-d`, existing target (exit 2), `-e`, `-w -i` (modes),
   `-N`, list file, long options, bundles `-5ds`, `-5dcReasonText`.
8. `08-icn-nonxml` — ICN without `-i` (exit 5), with `-i`, with `-e`; non-XML with an
   issue in the name; no issue info (exit 3); `a_1.txt` (exit 3); `-N` on non-XML
   (exit 2).
9. `09-errors` — max issue/inwork (exit 6), `-q`, missing file (exit 1), unknown short
   and long options, missing values, ignored libxml2 options, help, version.
10. `10-issue30` — 3.0 vocabulary: `rfu` added, `issno` attributes, `type="status"`,
    `unverif`, `-4` removing `change`/`mark`/`rfc`/`level`.
11. `11-stdin-bug` — stdin written to a file named `-`; stdin without issue info.
12. `12-filename-splice-bug` — `_` without issue part; `_` in a directory name.
