# s1kd-syncrefs — rebuild a data module's references table

Version string: `s1kd-syncrefs (s1kd-tools) 1.9.0`

## 1. Purpose

`syncrefs` regenerates the `refs` element of a data module's `content` from the
references actually used in its body: data module, publication module and
external publication references are collected, de-duplicated, sorted and copied
into a new `refs` that replaces the old one. `-d` only deletes the table.

## 2. Synopsis and options

```
s1kd syncrefs [-dflqvh?] [-o <out>] [<dms>]
```

Parsing: exact match per argument, **no bundling** (`-df` is unknown). Unknown
option: `syncrefs: ERROR: Unknown option: <arg>`, exit 2. `-o` without value:
`syncrefs: ERROR: -o requires an argument`, exit 2. `-h`/`--version` act when
reached.

| option | arg | effect |
|---|---|---|
| `-d`, `--delete` | | Only delete the existing `refs`. |
| `-f`, `--overwrite` | | Write each result back to its file (not for stdin). |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-l`, `--list` | | Operands (or stdin) are lists of DM paths. |
| `-o`, `--out` | `<out>` | Write the result to `<out>` (each object overwrites it; ignored for an object written with `-f`). |
| `-q`, `--quiet` | | Verbosity −1 (no error messages). |
| `-v`, `--verbose` | | Verbosity +1 (INFO messages). |
| `--version` | | `s1kd-syncrefs (s1kd-tools) 1.9.0`. |

### Help, exact

```
Usage: s1kd-syncrefs [-dflqvh?] [-o <out>] [<dms>]

Options:
  -d, --delete     Delete the references table.
  -f, --overwrite  Overwrite the data modules automatically.
  -h, -?, --help   Show help/usage message.
  -l, --list       Treat input as list of CSDB objects.
  -o, --out <out>  Output to <out> instead of stdout.
  -q, --quiet      Quiet mode.
  -v, --verbose    Verbose output.
      --version    Show version information.
  <dms>            Any number of data modules. Otherwise, read from stdin.
```

## 3. Inputs

Operands are data modules; with none, the DM is read from stdin (`-f` then has no
effect). With `-l` each operand (or stdin) is a list: per line the text before the
first TAB/CR/LF, blank lines skipped. Unopenable list: `syncrefs: ERROR: Could not
read list: <path>` (unless quiet), continue, exit status unaffected. An object that
cannot be read or parsed is silently skipped (nothing written, status 0) — the
verbose INFO line is printed before reading, so it appears even for missing files.

## 4. Behaviour

Verbose (before reading each object): `syncrefs: INFO: Synchronizing references in
<path>...` or, with `-d`, `syncrefs: INFO: Deleting refs table in <path>...`
(`-` for stdin).

For the document element (whatever its name):

1. Find its first child element named `content`. If none: with `-d` the document is
   output unchanged; otherwise error `syncrefs: ERROR: Invalid data module.` (unless
   quiet), exit status 1, nothing is output for this object.
2. Remove the first child element `refs` of `content` (if any), remembering
   whether it had a 3.0 grouping child (`norefs`, `refdms`, `reftp` or `rdandrt`).
   The whitespace around it stays.
3. With `-d`: output and stop.
4. Search element = the **last element child** of `content` (after removal; e.g.
   `description`, `procedure`, `descript`). If `content` has no element child:
   `Invalid data module.`, status 1, no output.
5. Walk the search element depth first in document order; every element named
   `dmRef`, `refdm`, `pmRef`, `reftp` or `externalPubRef` is a reference (its
   descendants are not searched further). Its **key**:
   - DM (`dmRef`, `refdm`): `0` + `MIC-SDC-SYS-SUBSUBSUB-ASSY-DISDISV-INFINFV-ILC`
     from the first descendant `dmCode` (attributes) or `avee` (3.0 children), plus
     `-<learnCode><learnEventCode>` if both are non-empty. Issue and language are
     not part of the key.
   - PM (`pmRef`, `reftp`): `1` + `MIC-ISSUER-NUMBER-VOLUME` from the **attributes**
     of the first descendant `pmCode`/`pmc` (so 3.0 `reftp`/`pmc` all give `1---`).
   - `externalPubRef`: `2` + text of the first descendant `externalPubCode`, else of
     the first `externalPubTitle`, else just `2`.
   A reference whose key was already seen is ignored (the **first** occurrence in
   document order is kept).
6. If no reference was found: output the document (old table removed, nothing added).
7. Sort the kept references by key, ordinal (byte) comparison: all DMs, then PMs,
   then external pubs, each ascending.
8. Create a new `refs` element as the **first child** of `content` (before any
   leading whitespace) and fill it:
   - **4.x mode** (the old table had no 3.0 grouping child, or there was none):
     a deep copy of each reference, in sorted order, directly in `refs`.
   - **3.0 mode**: create `refdms`, `reftp`, `rdandrt` children (in that order);
     each `refdm` is copied into `refdms` (and `rdandrt`); each `reftp` is copied
     into `reftp` **twice** (bug, §7); other kinds (`dmRef`, `pmRef`,
     `externalPubRef`) are not copied. Then: if `refdms` is empty, remove `refdms`
     and `rdandrt`; else if `reftp` is empty, remove `reftp` and `rdandrt`; else
     remove `rdandrt`. (`rdandrt` therefore never survives; an empty `reftp`
     survives when `refdms` is empty.)
   - Every copy has its own `id` attribute removed (descendant ids are kept).
9. Output.

## 5. Outputs

Output destination per object: `-f` (and not stdin) → the object's file; else
`-o <out>` → that file; else stdout followed by an extra `\n`. Serialisation:
`<?xml version="1.0" encoding="utf-8"?>` immediately followed by the document as
parsed (whitespace preserved; the root follows `?>` directly unless the input had a
newline after its own declaration), empty elements as `<x />`; files UTF-8 without
BOM and without the extra newline.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success |
| 1 | an object had no `content` (or no element in it) — status of the run is the last non-zero object status |
| 2 | unknown option / missing `-o` value |

## 7. Known deviations / bugs

- 3.0 `reftp` references are copied twice into the grouped `reftp`; all `reftp`
  have the same key so only the first one is ever kept.
- 3.0 grouped mode drops `externalPubRef`, `dmRef` and `pmRef` from the table.
- Only the last element child of `content` is searched; references in earlier
  siblings (other than the removed `refs`) are ignored.
- Upstream exit 2 "too many references" cannot occur.

## 8. Test scenarios (`specs/examples/syncrefs/`)

1. `01-sync-4x` — old `refs` replaced; two refs to the same DM with different issues
   collapse to the first (its `id` dropped); DM < PM < external pub ordering, each
   sorted; whitespace of the removed table remains.
2. `02-delete`.
3. `03-invalid-and-empty` — `<content/>` (error, exit 1; `-d` outputs it),
   no `content` (error; `-d` outputs), content without references (unchanged),
   quiet.
4. `04-stdin-verbose` — source shown as `-`.
5. `05-issue30-groups` — `norefs` → refdms + duplicated reftp; `refdms` only;
   `reftp` only (P2 deduplicated, external pub dropped, empty refdms removed).
6. `06-overwrite-out-list` — `-o`, `-f -l` with a missing listed file, unreadable
   list (see `expected-files/`).
7. `07-help-and-errors`.
