# s1kd-metadata

## 1. Purpose

Shows and edits the metadata of CSDB objects (data modules, publication modules,
comments, DDNs, DMLs, …, and ICN files by file name) by **key name**: `issueNumber`,
`techName`, `code`, `issueDate`, … It can list all keys, print selected values in
columns, tab- or NUL-delimited, or through a format string, filter objects with
conditions, run a command per object, and set values (printing the edited object or
overwriting the file).

What every key *means* — which node it reads, how its value is formatted, which keys
are editable, what an edit does and creates — is the **`Metadata` library**, specified
in `specs/core/metadata.md`. This file specifies the command-line behaviour around it.
Library calls used below: `Metadata.Keys` (ordered key table: name, description,
editable), `Metadata.IsKnown`, `Metadata.HasNode`, `Metadata.Get(doc, key, dateFormat)`,
`Metadata.Set`, `Metadata.GetConditionContent`, `Metadata.IcnKeys`,
`Metadata.GetIcn(fileName, key)`, `Metadata.Strftime`.

Program name in messages: `s1kd-metadata: ERROR: `. Version line:
`s1kd-metadata (s1kd-tools) 4.8.0`.

## 2. Synopsis and options

```
s1kd metadata [options] [<object>...]
```

### 2.1 Parsing

* Whole-argument matching (no bundling, no `--opt=value`, no `--`).
* Value options consume the next argument; missing →
  `s1kd-metadata: ERROR: <opt> requires an argument` (`<opt>` as typed), exit **2**.
* **Unknown option** (starts with `-`, longer than 1): the help text is printed to
  **stdout** and the exit status is **0** (`specs/examples/metadata/10-errors`).
* `-h`/`-?`/`--help`, `--version`: immediate, exit 0.
* `-v` and `-m` attach to the most recent `-n`, `-w` or `-W` (whichever came last).
  `-v` after `-n` sets that key's new value (edit); `-v` after `-w`/`-W` sets the
  condition's literal value; `-m` after `-w`/`-W` sets a regular-expression value
  (`-m` after `-n`, or `-v`/`-m` before any of them, is ignored). A later `-v`/`-m`
  for the same condition replaces the earlier one.

### 2.2 Options

| option | effect |
|---|---|
| `-0`, `--null` | Field delimiter NUL instead of newline (§4.3). |
| `-c`, `--set <file>` | Set metadata from a definitions file (`-` = stdin) (§4.6). |
| `-d`, `--date-format <fmt>` | strftime-style format for dates (`issueDate`, `modified`, …); default `%Y-%m-%d`. |
| `-E`, `--editable` | With show-all and `-H`: only editable keys. |
| `-e`, `--exec <cmd>` | Run `<cmd>` for each object instead of showing metadata (§4.7). |
| `-F`, `--format <fmt>` | Print one formatted line per object (§4.4). |
| `-f`, `--overwrite` | Edits are written back to the file instead of stdout. |
| `-H`, `--info` | List the available keys and exit (§4.8). |
| `-l`, `--list` | Operands are list files. |
| `-m`, `--matches <regex>` | Regex value for the preceding `-w`/`-W`. |
| `-n`, `--name <name>` | Select a key to show (or edit with `-v`). Repeatable; order kept. |
| `-q`, `--quiet` | Suppress the non-fatal key errors of §5.2. |
| `-T`, `--raw` | Show-all / `-H`: separate key and value by a tab instead of padding. |
| `-t`, `--tab` | Field delimiter TAB. |
| `-v`, `--value <value>` | See §2.1. |
| `-W`, `--where-not <name>` | Condition: key does not equal / match (§4.5). Repeatable. |
| `-w`, `--where <name>` | Condition: key equals / matches. Repeatable. |

Last of `-0`/`-t`/`-F` wins for the delimiter (`-F` means "no delimiter").

### 2.3 Exact help output

```
Usage: s1kd-metadata [options] [<object>...]

Options:
  -0, --null               Use null-delimited fields.
  -c, --set <file>         Set metadata using definitions in <file> (- for stdin).
  -d, --date-format <fmt>  Format to use for printing dates.
  -E, --editable           Include only editable metadata when showing all.
  -e, --exec <cmd>         Execute <cmd> for each CSDB object.
  -F, --format <fmt>       Print a formatted line for each CSDB object.
  -f, --overwrite          Overwrite modules when editing metadata.
  -H, --info               List information on available metadata.
  -l, --list               Input is a list of filenames.
  -m, --matches <regex>    Use a pattern instead of a literal value (-v) with -w/-W.
  -n, --name <name>        Specific metadata name to view/edit.
  -q, --quiet              Quiet mode, do not show non-fatal errors.
  -T, --raw                Do not format columns in output.
  -t, --tab                Use tab-delimited fields.
  -v, --value <value>      The value to set or match.
  -W, --where-not <name>   Only list/edit objects where metadata <name> does not equal a value.
  -w, --where <name>       Only list/edit objects where metadata <name> equals a value.
      --version            Show version information.
  <object>                 CSDB object(s) to view/edit metadata on.
```

## 3. Inputs

* Operands: object files, in order. None → stdin (`-`), or with `-l` a list on stdin.
* List file: each line cut at the first tab or CR; empty lines skipped. Unreadable
  list file: `s1kd-metadata: ERROR: Could not read list file '<file>'.` (not
  suppressed by `-q`), that list contributes **7** to the status (§6).
* A file whose **base name starts with `ICN-`** is an ICN: its metadata comes from the
  file name (`Metadata.GetIcn`); its content is read only if it is XML and otherwise
  ignored (no error for a binary/non-XML ICN).
* Any other object that cannot be read/parsed:
  `s1kd-metadata: ERROR: Could not read <path>: <.NET message>` (always printed, e.g.
  `Could not find file '<absolute path>'.`), status 7 for that object.

## 4. Behaviour per object

1. Read (§3).
2. Evaluate all conditions (§4.5). If any is unmet, the object's status is **8** and
   nothing is printed for it (not even a delimiter); go to the next object.
3. Exactly one of, by priority: `-e` (§4.7); `-F` (§4.4); `-n` keys (§4.2); `-c`
   (§4.6); show all (§4.1).
4. Output an edited object (§4.6) or the final delimiter (§4.3).

The file-derived pseudo-keys work everywhere a key does (`-n`, `-F`, `-w`), for
objects and ICNs alike, and are **not** in `Metadata.Keys` (not shown by show-all or
`-H`):

| key | value |
|---|---|
| `path` | the operand as given |
| `format` | the base name after its **first** `.` (e.g. `XML`, `PNG`), `""` if no dot |
| `modified` | the file's last-write time (local time) formatted with `-d`; `""` if unavailable |

### 4.1 Show all

For objects: every key of `Metadata.Keys`, in table order, for which
`Metadata.HasNode` is true (with `-E`, only editable ones). For ICNs: every key of
`Metadata.IcnKeys` (`code`, `issueNumber`, `securityClassification`, `type`), always.

* Newline delimiter (default): `KEY` padded with spaces to **31** columns (no padding
  if the key is 31 or longer), then the value, then `\n`. With `-T`: `KEY\tVALUE\n`.
* `-t`/`-0`: values only, each followed by the delimiter, then one final `\n` (§4.3):
  `All\t0000\t…\tdmodule\t\n`.

A value of `null` from `Get` prints as empty (e.g. `issue` and `schemaUrl` show empty
for an object with no schema).

### 4.2 Selected keys (`-n`)

For each `-n` key in order:

* with a value (`-v`): edit (§4.6);
* `path`, `format`, `modified`: print the value;
* ICN: `GetIcn(basename, key)`; unknown → status 1;
* otherwise: unknown key (`!IsKnown`) → status 1; known but no node (`!HasNode`) →
  status 4; else print `Get(…)` (null → nothing).

After each **shown** key (once any key has been edited in this object, no more
delimiters are written), write the delimiter (`\n`, `\t`, NUL; nothing with `-F`).
When a key fails (status 1 or 4), an **extra** delimiter is written before the
regular one — so an unknown key shows as an empty line *twice* with the default
delimiter (`specs/examples/metadata/10-errors`). Then the error message (§5.2) unless
`-q`. The object's status is the status of the **last** `-n` key (earlier failures
are forgotten).

### 4.3 Delimiters

The delimiter is `\n` (default), `\t` (`-t`), NUL (`-0`) or none (`-F`). After the
object's output, if the delimiter is not `\n` and the object's status is not 8, a
single `\n` is written (`000\tChapter 1.1\t\n`, `000\0Chapter 1.1\0\n`). An object
that was edited successfully gets no final newline from this rule (the document is
printed instead, §4.6); an edited object whose final status is not 0 does get it.

### 4.4 Format string (`-F`)

Characters are copied to stdout, except:

* `%%` → `%`;
* `%KEY%` → the key's value (pseudo-keys and ICN keys included); an unknown key or a
  missing node prints nothing and the §5.2 message (unless `-q`); the status is **not**
  affected;
* `%` with no closing `%` → output of the format **stops** there;
* `\n`, `\t`, `\0` (backslash + letter) → newline, tab, NUL; any other backslash is
  copied literally (`\x` → `\x`).

Then the final `\n` (§4.3). Status 0. Example: `-F '%issueNumber%-%inWork% %path% %format% 100%% \t|\x|'`
→ `000-01 dm.XML XML 100% <TAB>|\x|`.

### 4.5 Conditions (`-w`, `-W`)

Each condition has a key, an operator (`-w` equals, `-W` not-equals), and optionally
a literal (`-v`) or regex (`-m`) value. The *content* is:

* ICN: if the key is not one of the four ICN keys → condition **unmet**; else
  `GetIcn`.
* `path`/`format`/`modified`: as in §4.
* unknown key → **unmet**.
* otherwise `Metadata.GetConditionContent(doc, key, -d)` — `null` when the key's node
  is absent.

Evaluation:

| | no value | literal V | regex R |
|---|---|---|---|
| `-w` | content ≠ null | content == V (ordinal) | content ≠ null and R matches the whole content |
| `-W` | content == null | content ≠ V | not (content ≠ null and R matches) |

R uses .NET regex syntax anchored at both ends; an invalid R never matches.

**Known bug (reproduce).** `GetConditionContent` returns the key's formatted value
only for the keys `act`, `brex`, `code`, `commentCode`, `dmCode`, `ddnCode`,
`dmlCode`, `issue`, `issueDate`, `issueInfo`, `language`, `pmCode`,
`qualityAssurance`, `reasonForUpdate`, `remarks`, `schema`, `sourceDmCode`,
`sourcePmCode`. For every other key it returns the **text content of the element**
holding the key's node (the owner element for an attribute key). So
`-w issueNumber -v 000` is *unmet* on an object at issue 000 (the `issueInfo` element
has no text; `-w issueNumber -v ''` is met), `-w issueType -v new` compares against
the whole text of `dmStatus`, while `-w techName -v 'Chapter 1.1'`,
`-w code -v …`, `-w language -v en-CA` work as expected
(`specs/examples/metadata/04-conditions`). See `specs/core/metadata.md` for the
library side.

### 4.6 Editing

`-n KEY -v VALUE` edits; any number of `-n/-v` pairs may be mixed with shown keys
(shown values are printed as they are reached, before the document). An edit's
status: unknown key → 1 (message `Cannot edit metadata: KEY`); `Metadata.Set`
succeeded → 0; failed and the node was absent → 5; failed with the node present →
2 for the value-checked keys `act`, `brex`, `code`, `dmCode`, `pmCode`, `issueDate`,
`issue`, `sourceDmCode`, `sourcePmCode` (message `Invalid value for KEY: VALUE`),
else 5.

`-c FILE`: each line is `KEY<whitespace>VALUE` — leading whitespace skipped, the key
is the first whitespace-delimited token, the value the rest of the line with leading
whitespace removed; lines without a value are ignored; each pair is applied with
`Metadata.Set` semantics, **errors silently ignored** (unknown keys too). The object
status is 0. Unreadable FILE: `s1kd-metadata: ERROR: Could not read <file>: <.NET message>`,
status 7, nothing output.

If an edit happened in this object (any `-v` pair, or `-c`) **and** the object's
final status is 0:

* `-f` and not stdin: the document is saved to the same file with the shared
  serialiser (`specs/cli.md` §10). If the file exists but is not writable:
  `s1kd-metadata: ERROR: <path> does not have write permission.`, status 3.
* otherwise the document is written to stdout (shared serialiser) followed by `\n`.

The serialiser writes `<?xml version="1.0" encoding="utf-8"?>` (replacing the
original declaration's text), keeps the original whitespace text nodes (so original
indentation is kept and inserted elements have none), writes empty elements as
`<x />` and keeps any whitespace after the root (then the added `\n` makes a blank
line). If the final status is not 0 (e.g. the last `-n` failed), nothing is output
(the edit is lost).

### 4.7 Exec (`-e CMD`)

Every `{}` in CMD is replaced with the object path, and the result is run with
`/bin/sh -c` (stdin/stdout/stderr inherited). Status 1 if the command exits non-zero,
else 0. Conditions still filter. Nothing else is printed for the object.

### 4.8 Key list (`-H`)

Prints, for every entry of `Metadata.Keys` (72 keys, table order; `path`, `format`,
`modified` are not listed), restricted to the `-n` names if any `-n` was given and to
editable keys with `-E`: `KEY` padded to 31 columns (or `KEY\t` with `-T`), then the
description, then `\n`. Exit 0; operands ignored. The full list is
`specs/examples/metadata/08-info/expected.stdout` (it is data: run
`s1kd-oracle metadata -H` freely).

## 5. Outputs

### 5.1 Streams

Values, documents and the final newlines go to stdout; error messages to stderr,
each followed by `\n`.

### 5.2 Key error messages (suppressed by `-q`)

| status | message |
|---|---|
| 1, showing | `s1kd-metadata: ERROR: Invalid metadata name: KEY` |
| 1, editing | `s1kd-metadata: ERROR: Cannot edit metadata: KEY` |
| 2 | `s1kd-metadata: ERROR: Invalid value for KEY: VALUE` |
| 4 | `s1kd-metadata: ERROR: Data has no metadata: KEY` |
| 5 | `s1kd-metadata: ERROR: Cannot edit metadata: KEY` |

## 6. Exit codes

The exit status is the **sum** of the per-object statuses (two objects failing a
condition → 16; a failed list file adds 7) — a deviation from upstream that is
observable (`specs/examples/metadata/04-conditions`). Per-object statuses:

| code | name | when |
|---|---|---|
| 0 | success | |
| 1 | invalid metadata | unknown key; `-e` command failed |
| 2 | invalid value | bad value for a value-checked key; also missing option argument (whole run) |
| 3 | no write | `-f` target not writable |
| 4 | missing metadata | key known but absent |
| 5 | no edit | key cannot be edited / created |
| 6 | invalid create | (never produced) |
| 7 | no file | object, list or `-c` file unreadable |
| 8 | condition unmet | a `-w`/`-W` failed |

## 7. Built-in data

None beyond the `Metadata` key table (`specs/core/metadata.md`).

## 8. Known deviations / bugs

1. Unknown options print help and exit 0.
2. Exit status is a sum over objects.
3. Conditions on attribute-valued keys compare element text (§4.5).
4. A failed key prints its delimiter twice (§4.2).
5. `path`, `format`, `modified` are absent from show-all and `-H`.
6. `-F`'s per-key errors do not change the status.

## 9. Test scenarios

Transcripts in `specs/examples/metadata/` (conventions in
`specs/tools/brexcheck.md` §9). `small.XML` is a minimal 4.x data module (issue
001-01, date 2026-06-25, techName `Example`, no schema); `dm.XML` is a fossig sample.

1. `01-show-all` — padded columns, `-T`, `-t`, `-0`, `-E`.
2. `02-show-keys` — two keys; tab; NUL; `-d '%d/%m/%Y'`; `path`/`format`; stdin.
3. `03-format` — escapes, `%%`, unknown/missing keys inside `-F`, unterminated `%`,
   two objects.
4. `04-conditions` — every condition form, the attribute-key bug, summed exit 16.
5. `05-edit-stdout` — edit to stdout (original declaration replaced, whitespace kept,
   created `infoName` appended inside `dmTitle`), mixed show+edit.
6. `06-edit-overwrite` — `-f` with two edits; `expected-files/small.XML` is the
   rewritten file.
7. `07-set-from-file` — `-c` file with spacing variants, an unknown key and a line
   without value; `-c -`; unreadable `-c` file.
8. `08-info` — `-H`, `-H -T -n …`, `-H -E -n …`, help, version.
9. `09-icn` — show-all for an ICN file name, `-n` with unknown key (double
   newline), condition on an ICN key.
10. `10-errors` — every error status and message; unknown option prints help.
11. `11-exec-list` — `-e 'echo got {}'`, failing command (status 1), list file with
    a tab-suffixed line, list on stdin, missing list (7).
