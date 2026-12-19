# s1kd-index — flag index keywords in data modules

Version string: `s1kd-index (s1kd-tools) 1.10.0`

## 1. Purpose

`index` inserts `indexFlag` elements into the paragraphs of data modules after
every occurrence of a term listed in an `.indexflags` file, or deletes all
existing index flags (`-D`). Issue 3.0 modules get the 3.0 form `indxflag`.

## 2. Synopsis and options

```
s1kd index [-I <index>] [-filqv] [<module>...]
s1kd index -D [-filqv] [<module>...]
```

Parsing: exact match per argument. **Unknown options are silently ignored**
(any argument starting with `-` that is not `-` and not listed below, e.g.
`--dtdload`, `-Z`, `-fi` — so bundles are ignored too, *not* expanded). `-I`
without a value: stderr `s1kd-index: ERROR: -I requires an argument`, exit 2.
`-h`/`--version` act when reached.

| option | arg | effect |
|---|---|---|
| `-D`, `--delete` | | Delete all `indexFlag` elements instead of adding flags. |
| `-f`, `--overwrite` | | Write results back to the input files (not stdin). |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-I`, `--indexflags` | `<index>` | Use this index-flags file. It is **read immediately when the option is parsed** (failure → exit 1, even with `-D`). Only the first `-I` counts; later ones are not even read. |
| `-i`, `--ignore-case` | | Case-insensitive term matching (ordinal, invariant). |
| `-l`, `--list` | | Operands (or stdin) are lists of module paths. |
| `-q`, `--quiet` | | Verbosity −1 (each occurrence, unbounded). |
| `-v`, `--verbose` | | Verbosity +1 (each occurrence, unbounded). |
| `--version` | | Print version. |

Messages are prefixed `s1kd-index: ERROR: ` / `s1kd-index: INFO: `.

### Help, exact

```
Usage:
  s1kd-index -h?
  s1kd-index [-I <index>] [-filqv] [<module>...]
  s1kd-index -D [-filqv] [<module>...]

Options:
  -D, --delete              Delete current index flags.
  -f, --overwrite           Overwrite input module(s).
  -h, -?, --help            Show help/usage message.
  -I, --indexflags <index>  Specify a custom .indexflags file
  -i, --ignore-case         Ignore case when flagging terms.
  -l, --list                Input is a list of file names.
  -q, --quiet               Quiet mode.
  -v, --verbose             Verbose output.
  --version                 Show version information.
```

## 3. Inputs

### 3.1 The `.indexflags` file

Any XML document; every `indexFlag` element in it (anywhere, document order) is a
flag definition, e.g.

```
<indexFlags>
  <indexFlag indexLevelOne="valve"/>
  <indexFlag indexLevelOne="Engine" indexLevelTwo="oil filter"/>
</indexFlags>
```

The **term** of a definition is the value of its deepest *present* level
attribute, checked in the order `indexLevelFour`, `indexLevelThree`,
`indexLevelTwo`, `indexLevelOne`. A present but empty attribute is the term (empty
→ the definition flags nothing; so `indexLevelOne="pump" indexLevelTwo=""` flags
nothing). Definitions without any level attribute flag nothing.

Location: `-I <file>`; otherwise (and unless `-D`) `.indexflags` is searched in
the current directory then each parent directory; if none is found the name
`.indexflags` is tried in the current directory. Unreadable/malformed: stderr
`s1kd-index: ERROR: Could not read index flags from <path>` (`<path>` is the full
path when found by the search, else exactly as given / `.indexflags`; suppressed
when quiet), exit 1 before any module is processed.

### 3.2 Modules

Operands are modules; none → stdin (never overwritten). `-l`: each operand (or
stdin) is a list: per line text before the first TAB/CR/LF, blank lines skipped;
unopenable list: `s1kd-index: ERROR: Could not read list: <path>` (unless quiet),
continue. A module that cannot be read: `s1kd-index: ERROR: Could not read file:
<path>` (unless quiet), skipped; exit status unaffected.

## 4. Behaviour

### 4.1 Adding flags

Verbose (≥ 2): `s1kd-index: INFO: Adding index flags to <path>...` (before
reading). Then, for each flag definition in order:

1. Take the current set of text nodes that are **direct children of a `para`
   element** (any `para`, anywhere — titles, `emphasis` text etc. are not
   searched). The set is re-evaluated for each definition, so text split by an
   earlier definition is searched by later ones.
2. In each text node, scan positions `i` from 0 while `i + len(term) <= len(text)`:
   position `i` is a match when
   - the character before it is a space, or `i == 0`; and
   - the `len(term)` characters at `i` equal the term (case-sensitive, or
     ordinal-ignore-case with `-i`); and
   - the character after the term is a space, `.` or `,` — **or** the term ends at
     or beyond the second-to-last character of the text (`i + len(term) >=
     len(text) − 1`), in which case the following character is treated as a space
     whatever it is.
   On a match the text node is split after the term: the first part keeps the text
   up to and including the term, then a deep copy of the definition element (all its
   attributes and children, as written in the flags file) is inserted, then a new
   text node with the rest; scanning continues on the rest from its position 0
   (whose "previous character" counts as a space).
3. Consequences (see `examples/index/03`): `valve.`, `valve,`, `valve` at end are
   flagged; `(valve)`, `valves`, `avalve` are not; `the valvex` **is** flagged
   (`valve<indexFlag/>x`) because only one character follows; `the valvexy` is not.
4. After all definitions: if the first element child of the root is `idstatus`
   (Issue 3.0), every `indexFlag` in the document (new and pre-existing) is
   converted to Issue 3.0 form: element renamed `indxflag`; attributes
   `indexLevelOne..Four` renamed `ref1..ref4` (written first, in that order), other
   attributes copied after them, children moved.
5. Output (§5).

### 4.2 Deleting flags (`-D`)

Verbose: `s1kd-index: INFO: Deleting index flags from <path>...`. Every
`indexFlag` element is removed (Issue 3.0 `indxflag` elements are **not**
removed). The text nodes around a removed flag are not merged. Output.

## 5. Outputs

With `-f` (and not stdin) the module file is rewritten (UTF-8, no BOM); otherwise
stdout plus an extra `\n`. Serialisation: `<?xml version="1.0" encoding="utf-8"?>`
then the document (original whitespace; root directly after `?>` when the input had
nothing in between), empty elements `<x />`. A module is always written, even with
no matches.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (unreadable modules/lists do not change it) |
| 1 | index-flags file unreadable |
| 2 | `-I` without a value |

## 7. Built-in stylesheets (described)

- *delete*: identity copy that drops every `indexFlag` element (§4.2).
- *iss30*: identity copy that renames `indexFlag` → `indxflag` and its level
  attributes → `ref1..ref4` (§4.1 step 4).

## 8. Known deviations / bugs

- The end-of-text boundary quirk (§4.1.3) matches upstream C.
- Only a space counts as a delimiter before a term; only space, `.`, `,` after.
- Unknown options are ignored rather than rejected.

## 9. Test scenarios (`specs/examples/index/`)

1. `01-flag-terms` — multiple occurrences, `.`/`,`/end delimiters, `Valve` not
   matched case-sensitively, two-level flag with extra `id` attribute copied,
   `emphasis` and `title` text not searched, empty level-two term flags nothing.
2. `02-ignore-case`.
3. `03-boundaries` — `valvex` vs `valvexy`, whole-text term, `avalve`.
4. `04-issue30-conversion` — new and existing flags become `indxflag ref1/ref2`;
   `-D` on 3.0 keeps `indxflag`.
5. `05-delete` — verbose message; no flags file needed.
6. `06-custom-file-and-errors` — `-I` (second `-I` ignored), missing default file
   (exit 1), missing `-I` file, quiet, `-D -I nofile` (exit 1), `-I` without value.
7. `07-overwrite-list-stdin-unknown` — `-f -l -v` with a missing listed file;
   unreadable list; unknown options ignored with stdin input.
8. `08-help`.
9. `09-parent-dir-config` — `.indexflags` found in the parent directory.
