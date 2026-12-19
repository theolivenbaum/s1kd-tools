# s1kd-mvref — change references to one object into references to another

Version string: `s1kd-mvref (s1kd-tools) 2.6.0`

## 1. Purpose

`mvref` rewrites data module and publication module references inside a set of
CSDB objects: every `dmRef`/`refdm`/`pmRef`/`refpm` that points at a *registered*
object (normally the `-s` source) is recoded to point at the `-t` target — code,
issue, language, title and issue date are replaced by the target's.

## 2. Synopsis and options

```
s1kd mvref [-d <dir>] [-s <source>] [-t <target>] [-cflqvh?] [<object>...]
```

Parsing: exact match of each argument; **no bundling** (`-cf` is unknown). An
unknown option (`-` + anything, not `-` alone): stderr
`mvref: ERROR: Unknown option: <arg>`, exit 2. A value option without its value:
`mvref: ERROR: -s requires an argument` (always the short letter: `-s`, `-d`,
`-t`), exit 2. For `-s`, `-d`, `-t` the **first** occurrence wins (later ones are
ignored). `-h`/`--version` act when reached.

| option | arg | effect |
|---|---|---|
| `-c`, `--content` | | Only change references inside `content` (§4.3). |
| `-d`, `--dir` | `<dir>` | Register and update every S1000D-named file directly in `<dir>` (§4.1). |
| `-f`, `--overwrite` | | Write changed objects back to their files instead of stdout. |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-l`, `--list` | | Operands (or stdin) are lists of object paths. |
| `-q`, `--quiet` | | Verbosity −1 (quiet: error messages other than option errors suppressed). |
| `-s`, `--source` | `<source>` | The object whose references are moved. |
| `-t`, `--target` | `<target>` | The object the references are moved to. |
| `-v`, `--verbose` | | Verbosity +1 (verbose: progress messages). |
| `--version` | | `s1kd-mvref (s1kd-tools) 2.6.0`, exit 0. |

### Help (`-h`), exact

```
Usage: s1kd-mvref [-d <dir>] [-s <source>] [-t <target>] [-cflqvh?] [<object>...]

Options:
  -c, --content          Only move references in content section of targets.
  -d, --dir <dir>        Update data modules in directory <dir>.
  -f, --overwrite        Overwrite input objects.
  -h, -?, --help         Show help/usage message.
  -l, --list             Input is a list of data module filenames.
  -q, --quiet            Quiet mode.
  -s, --source <source>  Source object.
  -t, --target <target>  Change refs to <source> into refs to <target>.
  -v, --verbose          Verbose output.
      --version          Show version information.
  <object>...            Objects to change refs in.
```

## 3. Inputs

- An *S1000D-named* file (for `-d`): base name starts with one of `DMC- DME- PMC-
  PME- COM- IMF- DDN- DML- UPF- UPE- SMC- SME-` (case-sensitive) and ends in
  `.XML` (case-insensitive). Only the files directly in the directory (not
  subdirectories), in directory enumeration order (unsorted); paths are formed as
  `<dir>/<name>`.
- Lists (`-l`): one path per line, text before the first TAB/CR/LF, empty lines
  skipped; with no operand, stdin. An unopenable list: `mvref: ERROR: Could not
  read list: <path>` (unless quiet), continue; exit status unaffected.
- Unreadable or non-XML objects are silently skipped everywhere.

## 4. Behaviour

### 4.1 Registration and work set

1. If `-t` is given but not `-s`: stderr (unless quiet)
   `mvref: ERROR: Source object must be specified with -s to be moved with -m.`,
   exit 2.
2. **Registered addresses** (the objects whose references will be changed):
   - with `-d`: every S1000D-named file in the directory (if the directory cannot
     be listed: `mvref: ERROR: Directory <dir> does not exist.` unless quiet,
     exit 2);
   - plus, if `-s` is given: the source;
   - otherwise (no `-s`): every operand (with `-l`: every path in the lists).
   For each, the first `dmAddress`, `dmaddres`, `pmAddress` or `pmaddres`
   (document order) is kept. Verbose: `Registering <path>...` (no tool prefix).
3. **Objects updated**:
   - with `-d`: the S1000D-named files of the directory (operands are not updated);
   - else the operands;
   - with `-l`: the paths read from the lists — but lists are only read in step 2,
     i.e. **only when `-s` is not given**; so `-l` together with `-s` updates
     nothing (§8).
4. The target is read once; its first `dmAddress|dmaddres|pmAddress|pmaddres`
   is the *recode address*. If `-t` is not given, or unreadable, there is no
   recode address (see §4.4).

### 4.2 Codes used for matching

A code string is built from an ident (`dmRefIdent`/`dmIdent`, or for 3.0 the
`refdm`/`dmaddres` element itself; `pmRefIdent`/`pmIdent`, or `refpm`/`pmaddres`):

DM: `[<extProducer>-<extCode>-]MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFINFV-ILC[-<learnCode><learnEventCode>]`
(no `DMC-` prefix; attributes of `dmCode` or 3.0 children of any descendant
`avee`; extension from `identExtension` attributes or `dmcextension` children;
learn part only if both attributes exist), then
`_<issue>-<inwork>` (inwork defaults to `00`) and `_<language>-<country>`
**as written** (no case change).

PM: `[<extProducer>-<extCode>-]MIC-ISSUER-NUMBER-VOLUME` then issue and language
as for DMs.

A reference matches a registered address when its code equals the address's code
**exactly** (case-sensitive), where both are built *with the issue part only if
the reference contains an issue element* (`issueInfo`/`issno` anywhere inside
the DM reference; directly in `pmRefIdent` for a PM) and *with the language part
only if the reference contains a `language`*. A reference with an issue
different from the source's does not match. DM references only match DM addresses,
PM only PM. The first matching registered address wins.

### 4.3 References considered

In each updated object, in document order: every `dmRef`, `pmRef`, `refdm` that
has at least one child element, and `refpm`. With `-c`: only `dmRef`,
`refdm[*]`, `pmRef` that are descendants of any `content` element, and `refpm`
that are **children** of `content`. Verbose: `Checking refs in <path>...` per
object.

### 4.4 Recoding a matched reference

Verbose, on match: `    Updating reference to data module <code>...` (or
`pub module`), the code being the address's code built as in §4.2; then, if there
is a recode address, `      Recoding to <code>...` (target code with issue/
language only if the reference has them).

For a DM reference, with *R* = the target's `dmIdent` (or `dmaddres`):

| part in the reference | replaced by (copy, renamed to the reference's element name, same position) |
|---|---|
| `dmCode` (or 3.0 descendant `avee`) | target's `dmCode` / `avee` |
| `issueInfo`/`issno` in the ref ident | target's `issueInfo`/`issno` |
| `language` (direct child of the ref ident) | target's `language` |
| `dmRefAddressItems/issueDate` (3.0: `refdm/issueDate`) | target's `dmAddressItems/issueDate` |
| `dmRefAddressItems/dmTitle` (3.0 `refdm/dmtitle`) | target's `dmTitle`/`dmtitle` |

Only parts that **exist in the reference** are replaced; nothing is added. If the
target lacks the part (or there is no target at all), the reference's part is
**removed**. So `mvref -s SRC OBJ` without `-t` strips the code, issue, language,
title and date out of every matching reference, leaving e.g.
`<dmRef><dmRefIdent></dmRefIdent></dmRef>` (an emptied element serialises with a
start and end tag). The copy keeps the target's attributes and children; when the
names differ (e.g. 4.x reference, 3.0 target) the copy is renamed to the
reference's name but its *content* stays in the target's vocabulary.

PM references likewise: `pmCode`/`pmc`, `issueInfo`/`issno`, `language`,
`pmRefAddressItems` (3.0 `refpm`) `issueDate`/`issdate` and `pmTitle`/`pmtitle`.

### 4.5 Output

Each updated object is written: with `-f` back to its file (UTF-8, no BOM), else
to stdout followed by an extra `\n`. Serialisation: `<?xml version="1.0"
encoding="utf-8"?>` then the document with original whitespace (root directly
after `?>` if the input had nothing in between), empty elements `<x />`. Objects
are written even when nothing changed.

## 5. Exit codes

| code | when |
|---|---|
| 0 | normal completion (also when nothing matched) |
| 2 | unknown option, missing option value, `-t` without `-s`, `-d` directory missing |

(The upstream "encoding error" exit 1 is never produced.)

## 6. Built-in data

None.

## 7. Known deviations / bugs

- `-l` with `-s`: lists are never read, nothing is updated (`examples/mvref/07`).
- Without `-t`, matching references are stripped (§4.4).
- With `-d`, every object in the directory is registered too, so references to
  *any* of them are recoded to the target, not just references to `-s`.
- Directory order is unsorted.

## 8. Test scenarios (`specs/examples/mvref/`)

1. `01-move-dm-refs` — four refs in OBJ: plain ref to SRC (code replaced), ref with
   issue+language+title+date (all replaced, positions kept), ref with another issue
   (unchanged), ref to an unregistered DM (unchanged).
2. `02-verbose` — the progress lines on stderr.
3. `03-no-target-removes-idents`.
4. `04-target-without-source` — error, exit 2; quiet suppresses the message.
5. `05-overwrite` — file rewritten (`expected-files/`), nothing on stdout.
6. `06-directory` — `-d` (non-S1000D file skipped), missing directory.
7. `07-list` — `-l` alone (registers and updates the listed object: refs to itself
   only), `-l -s -t` (no output), unreadable list.
8. `08-content-only` — PM refs: `-c` vs all.
9. `09-issue30-refdm` — 4.x source, 3.0 target and object: `refdm` recoded with the
   target's `avee` and `dmtitle`.
10. `10-help-and-errors`.
