# s1kd-brexcheck

## 1. Purpose

Checks CSDB objects against the business rules of one or more BREX data modules:
structure object (context) rules, optionally object values (`-c`), SNS rules (`-S`)
and notation rules (`-n`). The BREX used for an object is given explicitly (`-b`),
the S1000D default for the object's issue (`-B`), or the one the object references
in `brexDmRef`, optionally followed through further BREX references (`-l`). Results
are an exit status, optional messages and filename lists, and an XML report (`-x`).

All rule evaluation is the library `BrexCheck` (`specs/core/brexcheck.md`); this file
specifies the CLI around it. Program name in messages: `brexcheck: ` (except one
message prefixed `s1kd-brexcheck: `, noted below). Version line:
`brexcheck (s1kd-tools) 6.0.0` (note: **no** `s1kd-` prefix, unlike most tools).

> **Important difference from upstream.** The upstream C tool prints a multi-line
> plain-text report of every BREX error to stderr (`BREX ERROR: …`, see its manpage).
> **The oracle prints no per-error text at all.** Without `-x`, `-f`/`-F` or `-v`,
> a failing check prints nothing; only the exit status says it failed
> (`specs/examples/brexcheck/02-plain-no-output`). Match the oracle.

## 2. Synopsis and options

```
s1kd brexcheck [options] [<object>...]
```

### 2.1 Parsing

* Every argument is matched **whole**: no bundling (`-Bx` → unknown option), no
  `--opt=value` (`--brex=x` → unknown option), no `--` marker.
* An option taking a value consumes the next argument whatever it is. Missing →
  `brexcheck: ERROR: <opt> requires an argument` (where `<opt>` is `-b`, `-d`, `-I`,
  `-X` or `-w` — the **short** form is named even if the long form was typed), exit 2.
* Any other argument starting with `-` and longer than one character:
  `brexcheck: ERROR: Unknown option: <arg>`, exit 2, nothing else done.
* `-` and anything else is an object operand.
* Options are processed left to right; `-h`/`-?`/`--help` and `--version` act
  immediately when reached (later arguments are not examined). `-X` is validated when
  reached: a value other than exactly `1.0` prints
  `brexcheck: ERROR: Unsupported XPath version: <v>` (suppressed only if `-q` was
  **already** seen) and exits 4 immediately.

### 2.2 Options

| option | effect |
|---|---|
| `-B`, `--default-brex` | Use the built-in default BREX for each object (§4.2). Ignored if any `-b` is given. |
| `-b`, `--brex <brex>` | Add a BREX (repeatable; all apply to every object, in the order given). `<brex>` is one of the eight built-in codes (exact, e.g. `DMC-S1000D-G-04-10-0301-00A-022A-D`) — checked **first**, even if a file of that name exists — else a file path, else `-` (the object itself, see §4.1). |
| `-c`, `--values` | Check `objectValue` rules (`BrexCheckOptions.Values`). |
| `-d`, `--dir <dir>` | Directory searched for referenced BREX (default `.`). Last one wins. |
| `-e`, `--ignore-empty` | An object that cannot be read/parsed is silently skipped instead of being an error. |
| `-F`, `--valid-filenames` | Print paths of objects with no errors. |
| `-f`, `--filenames` | Print paths of objects with errors. `-f`/`-F`: last one wins. |
| `-I`, `--include <path>` | Add a further directory to search for referenced BREX (repeatable). |
| `-L`, `--list` | Operands are list files of object paths (§3). |
| `-l`, `--layered` | Layered BREX: also use BREX referenced by the BREX (§4.4). |
| `-n`, `--notations` | Check notation rules. |
| `-q`, `--quiet` | Suppress messages (errors and warnings). |
| `-S`, `--sns` | Check SNS rules. |
| `-t`, `--strict` | Strict SNS mode (only meaningful with `-S`; wins over `-u`). |
| `-u`, `--unstrict` | Unstrict SNS mode (only with `-S`). |
| `-v`, `--verbose` | Print a SUCCESS/FAILED line per object (unless `-q`). |
| `-w`, `--severity-levels <file>` | Severity levels file (§4.5). |
| `-X`, `--xpath-version <v>` | Only `1.0` is accepted (no-op); anything else → exit 4. |
| `-x`, `--xml` | Print the XML report to stdout. |
| `-^`, `--remove-deleted` | Remove elements with `change="delete"` / `changeType="delete"` from each object before checking (`XmlUtils.RemoveDeleteElements`, `specs/core/foundation.md` §2.5). BREX modules are not changed. |
| `-h`, `-?`, `--help` | Help to stdout, exit 0. |
| `--version` | `brexcheck (s1kd-tools) 6.0.0`, exit 0. |
| `-N`/`--omit-issue`, `-o`/`--output-valid`, `-p`/`--progress`, `-r`/`--recursive`, `-s`/`--short`, `-T`/`--summary`, `-8`/`--deep-copy-nodes` | Accepted and **ignored** (no summary, no output of valid objects, no recursion, no deep copy). |

Not accepted (unknown option, exit 2): `--zenity-progress` and the libxml2 parser
options (`--dtdload`, `--huge`, `--net`, `--noent`, `--parser-errors`,
`--parser-warnings`, `--xinclude`, `--xml-catalog`).

### 2.3 Exact help output

```
Usage: s1kd-brexcheck [-b <brex>] [-d <dir>] [-I <path>] [-X <version>] [-F|-f] [-BceLNnqrSvx^h?] [<object>...]

Options:
  -B, --default-brex     Use the default BREX.
  -b, --brex <brex>      Use <brex> as the BREX data module.
  -c, --values           Check object values.
  -d, --dir <dir>        Directory to start search for BREX in.
  -e, --ignore-empty     Ignore empty/non-XML files.
  -F, --valid-filenames  Print the filenames of valid objects.
  -f, --filenames        Print the filenames of invalid objects.
  -I, --include <path>   Add <path> to BREX search path.
  -L, --list             Input is a list of data module filenames.
  -l, --layered          Check BREX referenced by other BREX.
  -n, --notations        Check notation rules.
  -q, --quiet            Quiet mode. Do not print errors.
  -S, --sns              Check SNS rules.
  -t, --strict           Strict SNS checking.
  -u, --unstrict         Unstrict SNS checking.
  -v, --verbose          Verbose mode.
  -w, --severity-levels <file>  Use <file> as the severity levels list.
  -X, --xpath-version    Force XPath version (only 1.0 supported).
  -x, --xml              XML output.
  -^, --remove-deleted   Check with "delete" elements removed.
      --version          Show version information.
  <object>               CSDB object(s) to check.
```

(Byte-exact copy: the `s1kd brexcheck -h` part of
`specs/examples/brexcheck/11-errors/expected.stdout`.)

## 3. Inputs

* Operands are object files. With no operand, the single object is **stdin** (path
  `-`), also when `-L` is given (then stdin is read as an *object*, not a list).
* With `-L`, each operand is a list file: every line, trimmed of surrounding
  whitespace, that is non-empty is an object path. An unreadable list prints
  `s1kd-brexcheck: ERROR: Could not read list: <file>` (note the `s1kd-` prefix; not
  suppressed by `-q`) and contributes nothing; processing continues.
* Objects are parsed with whitespace preserved; a DOCTYPE internal subset is parsed
  (needed for `-n`).
* Configuration file: `.brseveritylevels` (§4.5). `.brexmap` is **not** used by this
  tool (it belongs to `newdm`/`defaults`).

## 4. Behaviour

Before any object is read: the severity file is located and loaded (§4.5). Then
objects are processed in order. For each:

1. **Read.** Failure (missing, unreadable, not well-formed, empty):
   * with `-e`: skip silently, continue;
   * else: `brexcheck: ERROR: Could not read file "<path>".` — or, when the object list
     came from stdin (no operands), `brexcheck: ERROR: stdin does not contain valid XML.`
     — (unless `-q`) and **exit 2 immediately**, printing nothing more (no report, no
     filename lists, even for objects already processed).
2. `-^`: remove deleted elements.
3. **Resolve the BREX chain** (§4.1–4.4). A resolution failure exits 2 or 3
   immediately, as described there. An object that references no BREX (when neither
   `-b` nor `-B`) is skipped with a warning and does not appear in the report.
4. **Check** with `BrexCheck.Check(doc, chain, options, objectPath, layered, brsl, …)`
   where options = `Values` (-c) | `Sns` (-S) | `StrictSns` (-t) | `UnstrictSns` (-u)
   | `Notations` (-n). The `document` element of that report is appended to the
   combined report; the combined root receives the configuration attributes of the
   **first** object's report (so if no object was checked, the root has no
   attributes: `<brexCheck />`).
5. `-v` (and not `-q`): to stderr,
   `brexcheck: SUCCESS: <path> validated successfully against BREX <brex>.` or
   `brexcheck: FAILED: <path> failed to validate against BREX <brex>.` where
   `<brex>` is the `Path` of the **first** module of the chain only, and `<path>` is
   the operand as given (`-` for stdin).
6. The object's error count is added to the total.

After all objects: `-f`/`-F` filename lines (§5), then the `-x` report, then exit.

### 4.1 Explicit BREX (`-b`)

Every `-b` value is loaded per object, in order, and each becomes a chain entry whose
`Path` is the `-b` value as given (e.g. `brex.xml`, or the code
`DMC-S1000D-G-04-10-0301-00A-022A-D` for a built-in). Resolution of a value: (1)
built-in code → embedded module; (2) `-` → a copy of the object being checked (the
object checked against itself; meaningful with stdin); (3) an existing file → parse
it; unparseable → `brexcheck: ERROR: Could not read file "<name>".`, exit 2;
(4) otherwise `brexcheck: ERROR: Could not find BREX data module: <name>`, exit 2.

### 4.2 Default BREX (`-B`, no `-b`)

Chain = the one built-in module `BrexCheck.DefaultBrexDmc(object)`
(`specs/core/brexcheck.md` §3.7 has the full issue → code table), `Path` = the bare
code, e.g. `DMC-S1000D-F-04-10-0301-00A-022A-D`. (If it could not be loaded:
`brexcheck: ERROR: No default BREX data module found for <code>.`, exit 3 — cannot
happen with the built-ins.)

### 4.3 Referenced BREX (neither `-b` nor `-B`)

1. Find the first `brexDmRef` (or Issue 3.0 `brexref`) element anywhere in the
   object. None → warning `brexcheck: WARNING: <path> does not reference a BREX data module.`
   (stdin: `brexcheck: WARNING: Object on stdin does not reference a BREX data module.`),
   unless `-q`; skip the object (exit status unaffected).
2. Take the first `dmCode` descendant of it. None (e.g. a 3.0 `brexref/refdm/avee`)
   → treated exactly as "does not reference a BREX" (warning, skip).
3. Build a file-name pattern from the dmCode attributes:
   `DMC-<modelIdentCode>-<systemDiffCode>-<systemCode>-<subSystemCode><subSubSystemCode>-<assyCode>-<disassyCode><disassyCodeVariant>-<infoCode><infoCodeVariant>-<itemLocationCode>_???-??`,
   plus `_??-??` if the `brexDmRef` contains a `language` element. (`?` matches any
   one character; learn codes, issue and language values are not used.)
4. Search, in order, stopping at the first hit that parses:
   * the `-d` directory, then each `-I` directory in order: the **non-recursive**
     list of files there whose name ends in `.XML` (any case) and whose name matches
     the pattern as a case-insensitive *prefix* match with `?` wildcards
     (`Csdb.StrMatch`, `specs/core/foundation.md` §3.3). Only the **first** matching
     file of a directory is tried, in directory enumeration order (unsorted, file
     system order — if several issues of the BREX are present, which one is used is
     not defined; keep one per directory in tests). The recorded path is
     `<dir>/<name>` — with the default `.` that is `./DMC-…XML`;
   * the object operands (list entries with `-L`), skipping `-`: an operand whose
     base name matches the pattern; recorded path = the operand as given;
   * the built-in modules: the first 34 characters of the pattern looked up with
     `LoadDefaultBrex`; recorded path = the **whole pattern**, e.g.
     `DMC-S1000D-G-04-10-0301-00A-022A-D_???-??`
     (`specs/examples/brexcheck/13-brexdmref-layered`). (Because the AECMA code is
     shorter than 34 characters, a reference to `DMC-AE-A-…` never falls back to the
     built-in — a deviation; reproduce.)
5. Not found → `brexcheck: ERROR: Could not find BREX data module: <pattern>` then
   `brexcheck: ERROR: No BREX data module found for <path>.` (stdin: `… for object on stdin.`),
   unless `-q`; **exit 3** immediately.
6. If the object is not stdin, its path differs from the BREX path found, and the
   object itself contains a `brex` element anywhere (it is itself a BREX module),
   the object is appended to the chain as a second entry with `Path` = the object
   path — a BREX is checked against its own rules too.

### 4.4 Layered (`-l`)

After the chain is resolved by any of §4.1–4.3, walk it from the first entry,
including entries added during the walk: for each entry, resolve *its* `brexDmRef`
exactly as in §4.3 steps 1–4 (search dirs, operands, built-ins). No reference → that
entry adds nothing. Found → appended unless an entry with the same `Path` (exact
string) is already present (this stops cycles and the self-reference of the S1000D
default BREX). Not found → `brexcheck: ERROR: Could not find BREX data module: <pattern>`
and `brexcheck: ERROR: No BREX data module found for BREX <brexpath>.`, exit 3.

The report root then says `layered="yes"` (it says `"no"` without `-l` even when the
chain has two entries because of §4.3 step 6).

### 4.5 Severity levels

If `-w` was not given, look for `.brseveritylevels` in the **current working
directory and then each parent directory up to the root** (`Csdb.FindConfig`,
`specs/core/foundation.md` §3.6) — not relative to the objects. If a file is given or
found it is parsed into a `BrexSeverityLevels`; failure →
`brexcheck: ERROR: Could not read severity levels file "<file>".` (unless `-q`; the
path is as given with `-w`, the full path when found), exit 2 — before any object is
read. Semantics (types, `fail="no"`) are in `specs/core/brexcheck.md` §3.9 and §5.2.
Errors whose severity does not fail are reported but do not make the exit status 1.

### 4.6 XPath

Object paths are XPath 1.0 only. Paths using XPath 2.0, EXSLT or other prefixed
functions, or namespace prefixes, become `xpathError` elements in the `-x` report and
are otherwise ignored — **no warning is printed** (the upstream manpage promises a
stderr warning; the oracle prints none). There is no automatic XPath 2.0 selection by
BREX issue. The issue-4.0+ default BREX modules shipped in `specs/s1000d/default-brex`
evaluate without xpathErrors against sample modules.

## 5. Outputs

* stdout, in this order: the `-f`/`-F` lines (one object path per line, `\n`, in
  processing order; with `-f` objects whose report has an error under a `brex`
  element, with `-F` the others — note **only `brex/error` counts here**: an object
  failing only SNS or notation checks is listed by `-F`, not `-f`); then the `-x`
  report: the combined report serialised by the shared serialiser
  (`specs/cli.md` §10; format in `specs/core/brexcheck.md` §5) followed by one `\n`.
  The `document` elements appear in processing order; skipped objects are absent.
* stderr: the messages quoted above, each followed by `\n`.
* No files are written.

## 6. Exit codes

| code | meaning |
|---|---|
| 0 | all checked objects conform (also: nothing was checked, or every error had a non-failing severity, or every object was skipped) |
| 1 | at least one counted error (structure rule, SNS, or notation) |
| 2 | bad option / missing option argument / unreadable object or BREX file / unreadable severity file |
| 3 | a referenced BREX (or layered BREX) could not be found |
| 4 | `-X` with a version other than `1.0` |

(Upstream's 5 "too many paths" does not occur.)

## 7. Built-in data

The eight S1000D-issued BREX data modules, byte-identical to the files in
`specs/s1000d/default-brex/`; mapping in `specs/core/brexcheck.md` §3.7–3.8. No
built-in stylesheets are used by the oracle (upstream's `stats.xsl` summary is not
implemented: `-T` is a no-op).

## 8. Known deviations / bugs (oracle vs. upstream)

1. No plain-text error report; no `line` attribute in the XML report (§1).
2. `-s`, `-T`, `-o`, `-p`, `-r`, `-N`, `-8` are no-ops; `--zenity-progress` and the
   libxml2 options are rejected as unknown.
3. No warning for invalid object paths (§4.6).
4. Referenced-BREX search takes the first file in directory order, not the latest
   issue (§4.3).
5. A `brexDmRef` to the AECMA BREX does not fall back to the built-in (§4.3).
6. Notation rules: omitted `allowedNotationFlag` rejects; `objectUse` is always the
   first rule's (`specs/core/brexcheck.md` §3.5).
7. `-f`/`-F` look only at `brex/error` (§5).
8. A read error stops the whole run with exit 2 and suppresses all output, even for
   earlier objects.

## 9. Test scenarios

Transcripts live in `specs/examples/brexcheck/<n>-<name>/` — inputs, `cmd` (run in
that directory with `s1kd` as the program), `expected.stdout`, `expected.stderr`,
`expected.exit` (exit of the *last* command of `cmd`; many `cmd`s echo
`exit=$?` after each step). They were captured by running a temporary copy of the
directory, so paths are relative.

1. `01-xml-report` — one flag-0 violation, `-x`: full report, exit 1.
2. `02-plain-no-output` — same without `-x`: no output at all, exit 1.
3. `03-verbose-multi` — `-v` with a passing and a failing object: SUCCESS then
   FAILED lines, exit 1.
4. `04-filenames` — `-f` lists `bad.xml`; `-F` lists `good.xml`.
5. `05-xpath-errors` — five unevaluable rules produce `xpathError`s; flag 1 on a
   missing element and a text()/comment() path produce errors (text nodes are copied
   as text).
6. `06-values` — without `-c` no errors; with `-c` single/range/pattern violations,
   allowed values omitted from the object list, `objectValue`s copied.
7. `07-sns` — five dmCodes × normal/strict/unstrict.
8. `08-notations` — png (excluded), gif (unlisted), svg (listed without flag) are all
   errors, jpg passes, every `objectUse` is the first rule's; unused `cgm` ignored.
9. `09-severity` — `.brseveritylevels` found in cwd: rule in a matching
   `rulesContext`, brsl02 warning (`fail="no"`, `<type>Warning</type>`), unknown
   brsl09 (`<type></type>`, counted); a rule in a non-matching context is not applied;
   `-w nope.xml` → exit 2.
10. `10-default-brex` — `-B` picks F for a 4.2 schema and J for no schema.
11. `11-errors` — bundled flags, missing object, junk file, junk on stdin, `-e`,
    missing `-b` file, object without `brexDmRef` (warning, exit 0), `-X 2.0` (with and
    without preceding `-q`), missing argument, `--opt=value`, help, version.
12. `12-stdin-list` — `-L` list with blank and space-padded lines; object on stdin
    (`document path="-"`); unreadable list (message with `s1kd-` prefix, exit 0).
13. `13-brexdmref-layered` — object → BREX B → BREX A: without `-l` passes against
    `./…022B…`, with `-l` fails against `./…022A…`; with `-^` the `change="delete"`
    match disappears; a reference to the S1000D Issue 5.0 BREX falls back to the
    built-in with path `DMC-S1000D-G-…_???-??`; a BREX module checked via its own
    reference is also checked against itself (only the first BREX named in the `-v`
    line).

Further scenarios (from the original unit tests): unknown option `--bogus` → exit 2
and "Unknown option" on stderr; `-q -w /nonexistent/path` → exit 2 with empty stderr.
