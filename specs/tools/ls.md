# s1kd-ls

## 1. Purpose

Lists the CSDB object files in a directory (or in the given directories/files/lists),
grouped by object type and sorted, optionally restricted by type, by official or
inwork status, to the latest or the old issues, by writability, recursively, with
NUL-delimited output, or running a command for each listed file.

Program name in messages: `ls: `. Version line: `s1kd-ls (s1kd-tools) 1.16.0`.

## 2. Synopsis and options

```
s1kd ls [options] [<object>|<dir> ...]
```

### 2.1 Parsing

* Whole-argument matching (no bundling: `-rn` → unknown option; no `--opt=value`).
* `-e` takes the next argument; missing → `ls: ERROR: -e requires an argument`, exit 2.
* Unknown option (starts with `-`, longer than 1): `ls: ERROR: Unknown option: <arg>`,
  exit 2, nothing listed. A lone `-` is an operand (and, as a path that does not
  exist, contributes nothing).
* `-h`/`-?`/`--help`, `--version`: immediate, exit 0.

### 2.2 Options

| option | effect |
|---|---|
| `-0`, `--null` | Terminate each path with NUL instead of `\n`. |
| `-C`, `--com` | Select comments (`COM-`). |
| `-D`, `--dm` | Select data modules (`DMC-`). |
| `-G`, `--icn` | Select ICN files (`ICN-`). |
| `-L`, `--dml` | Select DMLs (`DML-`). |
| `-M`, `--imf` | Select ICN metadata files (`IMF-`). |
| `-P`, `--pm` | Select publication modules (`PMC-`). |
| `-S`, `--smc` | Select SCORM content packages (`SMC-`, `SME-`). |
| `-U`, `--upf` | Select data update files (`UPF-`, `UPE-`). |
| `-X`, `--ddn` | Select DDNs (`DDN-`). |
| `-n`, `--other` | Select non-S1000D files (§4.1). |
| `-e`, `--exec <cmd>` | Run a command per listed file instead of printing (§5). |
| `-I`, `--inwork` | Only inwork issues (§4.4). |
| `-i`, `--official` | Only official issues (wins over `-I`). |
| `-l`, `--latest` | Only the latest issue of each object (wins over `-o`). |
| `-o`, `--old` | Only the issues that are not the latest. |
| `-N`, `--omit-issue` | File names carry no issue: read the inwork number from the file content. |
| `-R`, `--read-only` | Only entries that are not writable. |
| `-w`, `--writable` | Only writable entries. |
| `-r`, `--recursive` | Descend into subdirectories. |
| `-7`, `--list` | Operands are list files (§3). |

Type selectors combine (union). With none, all nine S1000D types are selected but
**not** `-n` (other files).

### 2.3 Exact help output

```
Usage: s1kd-ls [-0CDGIiLlMNnoPRrSUwX7] [<object>|<dir> ...]

Options:
  -0, --null        Output null-delimited list.
  -C, --com         List comments.
  -D, --dm          List data modules.
  -e, --exec <cmd>  Execute <cmd> for each CSDB object.
  -G, --icn         List ICN files.
  -I, --inwork      Show only inwork issues.
  -i, --official    Show only official issues.
  -L, --dml         List DMLs.
  -l, --latest      Show only latest official/inwork issue.
  -M, --imf         List ICN metadata files.
  -N, --omit-issue  Assume issue/inwork numbers are omitted.
  -n, --other       List non-S1000D files.
  -o, --old         Show only old official/inwork issues.
  -P, --pm          List publication modules.
  -R, --read-only   Show only non-writable object files.
  -r, --recursive   Recursively search directories.
  -S, --smc         List SCORM content packages.
  -U, --upf         List data update files.
  -w, --writable    Show only writable object files.
  -X, --ddn         List DDNs.
  -7, --list        Treat input as list of CSDB objects.
      --version     Show version information.
```

## 3. Inputs

* No operand: the current directory is listed (paths without a `./` prefix). With
  `-7` and no operand, a list is read from stdin.
* An operand that is a directory is listed like the current directory, with paths
  prefixed by the operand — the operand followed by `/` unless it already ends in
  `/` (`sub` → `sub/X`, `sub/` → `sub/X`, `./` → `./X`, `.` → `X`, an absolute
  directory → absolute paths).
* An operand that is an existing file is classified by its base name (§4.1) and,
  if selected and passing the `-w`/`-R` test, listed **as given**. Non-existent
  operands are silently ignored.
* `-7`: each operand is a list file; each line is cut at the first tab, trailing CR/LF
  removed, and if non-empty treated exactly like an operand (directory or file). A
  list file that does not exist makes the oracle **crash** with an unhandled .NET
  exception (stack trace on stderr, exit 134) — a bug; any non-zero exit with an error
  message is an acceptable reimplementation.

## 4. Behaviour

### 4.1 Classification (by base name)

First matching rule wins; the prefix test is case-sensitive, the `.XML` suffix test
case-insensitive:

| type | rule |
|---|---|
| data module | starts `DMC-`, ends `.XML` |
| publication module | starts `PMC-`, ends `.XML` |
| comment | starts `COM-`, ends `.XML` |
| ICN metadata file | starts `IMF-`, ends `.XML` |
| ICN | starts `ICN-` (any extension) |
| DDN | starts `DDN-`, ends `.XML` |
| DML | starts `DML-`, ends `.XML` |
| SCORM content package | starts `SMC-` or `SME-`, ends `.XML` |
| data update file | starts `UPF-` or `UPE-`, ends `.XML` |

*Other* (`-n`): a name that matches none of these and does not start with `.` (so
`dmc-lower.xml`, `readme.txt` are other; `.hidden` is never listed).

### 4.2 Directory listing

For each entry of the directory (files **and** subdirectories, any order — sorting
comes later), with `path` = prefix + name:

1. If `-w` or `-R` is given and the entry fails the writability test, skip it
   (this applies to directories too: with `-R`, writable subdirectories are neither
   listed nor descended into).
2. If the name classifies as a **selected** S1000D type → add `path` to that type's
   group (a *directory* with such a name is added too).
3. Else if `-r` and the entry is a directory → list it recursively (prefix
   `path/`).
4. Else if `-n` is selected and the name is *other* → add to the other group. Without
   `-r`, subdirectory names are therefore listed as *other* (`sub`).

Writability: an entry is writable unless .NET reports it read-only, which on Unix
means the write permission bit for the current user's class (owner, group or other)
is clear — mode `0444` is read-only even for root.

### 4.3 Sorting and printing order

Each group is sorted by **base name**, ordinal case-insensitive (so in recursive
listings `sub/DMC-…050A…` sorts among the top-level data modules by its base name).
ICNs are sorted by a key made of the base name's extension part (from the first `.`)
followed by the part before it, case-insensitive — i.e. grouped by extension
(`.CGM` before `.PNG`), then by name.

Groups are printed in this order: comments, DDNs, data modules, DMLs, ICNs, ICN
metadata files, publication modules, SCORM content packages, data update files,
other.

### 4.4 Filters

* **Comments, DDNs**: never filtered by `-i`/`-I`/`-l`; omitted entirely with `-o`.
* **Other files**: never filtered.
* **ICNs**: omitted entirely with `-I`; `-i` has no effect; `-l`/`-o` use the ICN
  grouping below.
* **All other types**: first `-i` (keep official) or else `-I` (keep inwork), then
  `-l` (latest) or else `-o` (old).

*Official* (file-name form): take the base name; find the first `_`. If there is
none, or fewer than 6 characters follow it, or the 4th character after it is not
`-`, the object counts as **official**. Otherwise the inwork number is the two
characters at positions 5–6 after the `_` (`…_001-02…` → `02`): official iff `00`.
(Consequences: `DMC-…_EN-CA.XML` and `IMF-…-001-01.XML` count as official; a DML
`…_001-00.XML` is official.)

*Official* with `-N`: parse the file; the first `inWork` (or `inwork`) attribute
anywhere decides (`00` or absent → official); an unparseable file is official.

*Latest* (non-ICN): walk the sorted group; an entry starts a new object unless its
base name agrees with the previous entry's base name on all characters before the
entry's first `_` (if the entry has no `_`, the whole base names must be equal). Keep
the **last** entry of each run.

*Old* (non-ICN): keep an entry if its base name contains at least **two** `_` and the
**next** entry's base name agrees with it on all characters before its first `_`.
(So objects named with one `_`, e.g. DMLs, are never "old".)

*ICN latest/old*: an ICN's group identity is the pair (everything before the
three-character issue field that precedes the last `-`; everything from the last `-`
to the end, i.e. security classification and extension). Consecutive sorted ICNs with
the same pair are issues of one ICN: latest keeps the last of each run, old keeps every
ICN followed by one of the same pair.

## 5. Outputs

* Each listed path followed by `\n` (or NUL with `-0`; no trailing newline then).
* With `-e CMD`: nothing is printed by the tool; for each listed path, in printing
  order, every `{}` in CMD is replaced by the path and the result is run with
  `/bin/sh -c` (output of the command goes straight to stdout/stderr); the commands'
  exit statuses are ignored.
* No files written.

## 6. Exit codes

| code | when |
|---|---|
| 0 | always after a listing (even if nothing matched or operands do not exist) |
| 2 | unknown option, or `-e` without argument |
| 134 | crash on a missing `-7` list file (bug) |

## 7. Built-in data

None.

## 8. Known deviations / bugs

1. Missing list file crashes (§3).
2. `-n` without `-r` lists subdirectory names; `-w`/`-R` filter directories too.
3. The official/inwork test from file names is the simple positional one above.

## 9. Test scenarios

`specs/examples/ls/01-listing-modes/` holds one CSDB-like tree (each file contains
`<x inWork="01"/>`; `nod/` has issue-less names with inWork 01 and 00) and a `cmd`
that runs ~30 listings, each preceded by a `## ls <options>` line and followed by
`exit=N`; the PMC is made read-only by the script for `-R`/`-w`. Covered: default,
`-r`, `-n`, `-n -r`, bundled `-rn` (error), `-l`, `-o`, `-i -D`, `-I`, `-l -i -D`,
`-l -I -D`, `-R`, `-w -P`, `-G -l`, `-G -o`, `-C -X -0`, file/dir/missing operands,
`sub/`, `./`, `.`, `-7`, `-N -i`/`-N -I` versus `-i`, `-e` without argument, help,
version, `-e 'echo [{}] {}'`, list on stdin.
