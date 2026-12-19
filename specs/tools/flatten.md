# s1kd-flatten

## 1. Purpose

Flattens a publication module for distribution: every data module / publication
module referenced from its entries is located in the CSDB and copied into the PM in
place of the reference (or replaced by an XInclude element), producing one document
that contains the whole publication. It can also simply wrap a set of objects into a
`<publication>` element.

Version: `flatten (s1kd-tools) 4.0.0`. Message prefix `flatten: `.

## 2. Synopsis and options

```
s1kd flatten [-d <dir>] [-I <path>] [-cDfilmNPpqRruvxh?] <pubmodule> [<dmodule>...]
```

Exact help text: `specs/examples/flatten/01-help/expected.stdout`:

```
Usage: s1kd-flatten [-d <dir>] [-I <path>] [-cDfilmNPpqRruvxh?] <pubmodule> [<dmodule>...]

Options:
  -c, --containers      Flatten referenced container data modules.
  -D, --remove          Remove unresolved references.
  -d, --dir <dir>       Directory to start search in.
  -f, --overwrite       Overwrite publication module.
  -h, -?, --help        Show help/usage message.
  -I, --include <path>  Search <path> for referenced objects.
  -i, --ignore-issue    Always match the latest issue of an object found.
  -l, --list            Treat input as a list of objects.
  -m, --modify          Modiy references without flattening them.
  -N, --omit-issue      Assume issue/inwork numbers are omitted.
  -P, --only-pm-refs    Only flatten PM refs.
  -p, --simple          Output a simple, flat XML file.
  -q, --quiet           Quiet mode.
  -R, --recursively     Recursively flatten referenced PMs.
  -r, --recursive       Search directories recursively.
  -u, --unique          Remove duplicate references.
  -v, --verbose         Verbose output.
  -x, --use-xinclude    Use XInclude references.
      --version          Show version information.
```

(sic: "Modiy", and the extra space before "Show version".)

Parsing: arguments matched whole — **no bundling** (`-vv` is an unknown option),
no `--x=y`. `-d`/`-I` take the next argument; missing →
`flatten: ERROR: <opt> requires an argument`, exit **2**. Unknown option →
`flatten: ERROR: Unknown option: <arg>`, exit **2**. `-h`/`--version` exit 0 at once.

| option | effect |
|---|---|
| `-c` | containers: also copy the refs of a referenced container DM (§4.3) |
| `-D` | remove references that cannot be resolved |
| `-d dir` | search directory (default `.`); searched **after** all `-I` paths |
| `-f` | write the result back to the PM file (PM mode only) |
| `-I path` | additional search directory (repeatable, searched in order) |
| `-i` | ignore the issue in references (always match the latest issue) |
| `-l` | list mode: inputs are lists of files; implies `-p` |
| `-m` | do not flatten references (they are left as they are) |
| `-N` | file names have no issue/in-work part |
| `-P` | only `pmRef`s are processed (`dmRef`s are left untouched) |
| `-p` | simple mode (§4.5) |
| `-q`, `-v` | verbosity −1/+1 (default normal; repeat as separate arguments: `-v -v` = debug) |
| `-R` | recursively flatten referenced PMs |
| `-r` | search directories recursively |
| `-u` | remove duplicate references afterwards (§4.4) |
| `-x` | insert `xi:include` elements instead of copying objects |

## 3. Inputs

* PM mode (default): the first positional argument (or stdin if none) is the PM; any
  further arguments are ignored. Unreadable / not XML / no `content` child of the
  root element: `flatten: ERROR: Bad publication module: <file>` (`-` for stdin),
  exit **1**. Any document whose root has a `content` child is accepted (a DM is
  output unchanged since it has no `pmEntry`).
* Simple/list mode: §4.5.

## 4. Behaviour (PM mode)

Every element child of the root's `content` that is a `pmEntry` (3.0 `pmentry`) is
processed (§4.1), in order. Then `-u` (§4.4). Then output.

### 4.1 Processing a pmEntry

For each element child, in order (the next sibling is noted *before* the child is
processed, so nodes inserted after it are not visited):

* `dmRef` / `refdm` → §4.2;
* `pmRef` / `refpm` → §4.3;
* `pmEntry` / `pmentry` → processed recursively;
* anything else (e.g. `pmEntryTitle`) is kept.

Afterwards the entry is **removed** if it has no element child, or if its last element
child is a `pmEntryTitle` or `title` (e.g. an entry whose references all vanished,
or a title-only entry).

### 4.2 Resolving a reference to a file name

* DM: from the first descendant `dmCode` (3.0 `avee`):
  `DMC-MIC-SDC-SC-SSSSS-AC-DCDCV-ICICV-ILC` (attributes, or 3.0 child elements
  `modelic`, `sdc`, `chapnum`, `section`, `subsect`, `subject`, `discode`,
  `discodev`, `incode`, `incodev`, `itemloc`). Learn codes are not used.
* PM: from the first descendant `pmCode`/`pmc`: `PMC-MIC-ISSUER-NUMBER-VOLUME`.
* Then, unless `-N`: if the reference has a descendant `issueInfo`/`issno` (and not
  `-i`), `_<issueNumber>-<inWork>` (in-work `00` when empty); else if it has a
  `language`, `_???-??`. Then, if it has a `language`:
  `_<LANGUAGE>-<country>` with the language code **upper-cased** and the country as
  written.

Search: for each search path in order (`-I` paths, then `-d`), with debug verbosity
`flatten: INFO: Searching for <name> in '<path>' ...`; in that directory (and, with
`-r`, its sub-directories recursively), consider every file whose name starts with
`DMC-` (resp. `PMC-`), ends with `.XML` in any case, and starts with the built name
compared **case-insensitively**, where each `?` in the built name matches any one
character. The candidate with the greatest file name (case-insensitive ordinal
comparison of base names; first found wins ties) is the result, reported as
`<path>/<name>` (just `<name>` when the path is exactly `.`; sub-directories appended
with `/`). The first search path with a match wins (debug: `flatten: INFO: Found
<file>`). So a reference without issue information resolves to the **latest issue**
present, e.g. `_002-00` over `_001-00`.

### 4.3 dmRef and pmRef

**dmRef** (skipped entirely with `-P`, or with `-m` unless `-D`/`-c`):

* Found:
  * with `-c`, if the file contains `container/refs`: that `refs` element (in the
    container document) is first processed as in §4.1 (so its `dmRef`s are
    themselves resolved/flattened), then copies of its element children are
    inserted after the `dmRef`, in their original order;
  * unless `-m`: with `-v`, `flatten: INFO: Including <file>...`; with `-x` an
    `<xi:include href="FILE" xmlns:xi="http://www.w3.org/2001/XInclude"/>` is inserted
    before the `dmRef`; otherwise the referenced document's root element (prolog and
    DOCTYPE dropped) is inserted before it — and if the `dmRef` has a non-empty
    `applicRefId`, that attribute is set on the inserted root element;
  * unless `-m`, the `dmRef` is then removed.
* Not found: with `-D` (verbose: `flatten: INFO: Removing <name>...`) the `dmRef` is
  removed; otherwise `flatten: WARNING: Could not read referenced object: <name>`
  (normal verbosity) and it is kept. `<name>` is the built name (without `.XML`).

**pmRef** (skipped unless flattening, `-D` or `-R`):

* Found and not `-m`: `flatten: INFO: Including <file>...`; with `-x` and not `-R`:
  an `xi:include` before the `pmRef`; otherwise the referenced PM is read, and with
  `-R` its first `content` element is processed as a pmEntry (§4.1 — recursion; note
  the entry-removal rule then also applies to that `content`), and its root element is
  inserted before the `pmRef`. The `pmRef` is removed (also when found with `-R -m`).
* Not found: as for dmRef (`-D` removes it, otherwise warning).

With `-R -x` the sub-PM is copied (not included) and *its* references become
`xi:include`s.

### 4.4 Removing duplicates (`-u`)

Verbose: `flatten: INFO: Removing duplicate references...`. Every `dmRef`, `pmRef`,
`refdm`, `refpm` **anywhere below the root** (including inside copied data modules,
e.g. their `applicCrossRefTableRef` or `brexDmRef`) whose serialised XML (outer
markup, attributes included) equals that of an earlier one of the same name is
removed. Then repeatedly, until nothing changes, every `pmEntry`/`pmentry` with no
element child or whose last element child is `pmEntryTitle`/`title` is removed.
`xi:include`s are not deduplicated.

### 4.5 Simple mode (`-p`) and list mode (`-l`)

The output is `<publication>` containing, for each input file in order, either the
file's root element (read; an unreadable file makes the oracle **crash** with an
unhandled exception) or, with `-x`, `<xi:include href="FILE"/>` (not read). No
reference processing happens in this mode (`-c -D -R -m -P -N -i -I -d` have no
effect); `-u` still applies. No input → stdin.

With `-l` each positional argument (stdin when none) is a list: each line is cut at
its first TAB, trailing CR/LF removed, **leading spaces kept**; empty results are
skipped; each remaining line is a file as above. An unreadable list:
`flatten: ERROR: Could not read list: <file>` (normal verbosity), skipped.

## 5. Outputs

stdout: the resulting document, serialised (shared serialiser: `<?xml version="1.0"
encoding="utf-8"?>`, white space preserved, inserted nodes without white space)
followed by `\n`. With `-f` in PM mode (and a real file), the PM file is overwritten
instead (write failure: `flatten: ERROR: <file> does not have write permission.`,
exit 2); in simple/list mode `-f` is ignored.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (unresolved references and unreadable lists do not change it) |
| 1 | bad publication module |
| 2 | bad option / missing value / write failure |

## 7. Built-in data

None. (The C's `-u` stylesheets are replaced by the rule in §4.4.)

## 8. Known deviations / quirks

1. `-u` deduplicates references inside inlined data modules too.
2. Simple mode crashes on an unreadable input.
3. No bundled short options.
4. Language code upper-cased in the built name; country not.
5. `-m` without `-c`/`-D` leaves the PM unchanged (apart from empty-entry removal);
   with `-c` container refs are copied after the container reference, which is kept.

## 9. Test scenarios

`specs/examples/flatten/` — CSDB: main PM `00001` (entry 1: three refs to EX…040A —
no issue, issue 001 with language, language only — and a nested entry referencing
container AJ…00A-520A; entry 2: unresolved ZZ ref; entry 3: pmRef to PM `00002`;
entry 4: title only), DM EX…040A issues 001 and 002, the container and its targets
00B/00C.

| # | command | expected |
|---|---|---|
| 01, 02 | `-h`, `--version` | exact |
| 03 | default `-v` | refs replaced by DMs (latest 002 twice, 001 once); container DM copied; ZZ warned and kept; sub-PM copied; empty entry removed |
| 04 | `-c` | container's B and C DMs copied after it |
| 05 | `-m`, `-c -m` | unchanged / container refs copied |
| 06 | `-D -v` | ZZ removed, its entry removed |
| 07 | `-x` | `xi:include`s |
| 08 | `-R`, `-R -x` | sub-PM flattened recursively |
| 09 | `-P` | only the pmRef flattened |
| 10, 11 | `-i`, `-N` | resolution messages |
| 12 | `-u -v` | duplicate dmRefs inside inlined DMs removed |
| 13 | `-p`, `-p -x` | publication wrapper |
| 14 | `-l -x` | tab cut, leading space kept, CRLF |
| 15 | `-I`, `-r`, debug | search order and recursion |
| 16 | `-f` | file rewritten |
| 17 | errors | |
