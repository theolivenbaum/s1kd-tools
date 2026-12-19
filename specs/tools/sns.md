# s1kd-sns — organise data modules into an SNS directory tree

Version string: `s1kd-sns (s1kd-tools) 1.8.0`

## 1. Purpose

`sns` reads the Standard Numbering System (SNS) declared in a BREX data module
(`snsRules/snsDescr`) and either prints it as an indented outline (`-p`) or builds
a matching directory hierarchy (one directory per system / subsystem /
subsubsystem / assembly) and places each data module of a source directory into
the deepest directory that matches its code (by copy, move or symlink).

## 2. Synopsis and options

```
s1kd sns [-D <dir>] [-d <dir>] [-cmnpsh?] [<BREX> ...]
```

Parsing: exact match per argument; **no bundling** (`-cn` is unknown). Unknown
option: stderr `s1kd-sns: ERROR: Unknown option: <arg>` (note the `s1kd-sns:`
prefix, unlike most tools), exit 2. Missing value: `s1kd-sns: ERROR: -d requires
an argument` (`-D` likewise), exit 2. `-h`/`--version` act when reached. When
several of `-c`, `-m`, `-s` are given the last one wins.

| option | arg | effect |
|---|---|---|
| `-c`, `--copy` | | Copy files into the tree. |
| `-D`, `--srcdir` | `<dir>` | Directory holding the DMs (default: current directory). Resolved to an absolute path when parsed. |
| `-d`, `--outdir` | `<dir>` | Root of the SNS tree (default `SNS`), relative to the current directory. |
| `-h`, `-?`, `--help` | | Help, exit 0. |
| `-m`, `--move` | | Move the files into the tree. |
| `-n`, `--only-code` | | Name directories with the SNS code only (no ` - title`). |
| `-p`, `--print` | | Print the SNS outline instead of organising. |
| `-s`, `--symlink` | | Create symbolic links (target = absolute path of the source file). |
| `--version` | | Print version. |

Default placement mode is "hard link", which the oracle implements as a **copy**
(§7).

### Help, exact

```
Usage: s1kd-sns [-D <dir>] [-d <dir>] [-cmnpsh?] [<BREX> ...]

Options:
  -c, --copy          Copy files instead of linking.
  -D, --srcdir <dir>  Directory where DMs are stored. Default is current directory.
  -d, --outdir <dir>  Directory to organize DMs in to. Default is "SNS"
  -h, -?, --help      Show usage message.
  -m, --move          Move files instead of linking.
  -n, --only-code     Only use the SNS code to name directories.
  -p, --print         Print SNS instead of organizing.
  -s, --symlink       Use symbolic links.
  --version           Show version information.
  <BREX>              BREX data module to read SNS structure from.
```

## 3. Inputs

Each operand is a BREX data module (any XML); with none, stdin. If it cannot be read
or parsed: stderr `s1kd-sns: ERROR: Could not read BREX data module: <path>`
(`-` for stdin), exit 3 immediately. The SNS root is the first `snsDescr` that is a
child of a `snsRules` element anywhere in the document. If there is none, the
operand is silently ignored (no output, nothing created, exit 0). Several operands
are processed in order with the same options.

## 4. Behaviour

### 4.1 Printing (`-p`)

Walk the children of `snsDescr` recursively (`snsDescr` is level −1, its child
elements level 0, their child elements level 1, …). For each child node in
document order:

- `snsCode`: write `4 × level` spaces, then its text (no newline);
- `snsTitle`: write ` - ` + its text + `\n`;
- any other element: recurse into it with level + 1;
- text/comments are ignored.

So `snsSystem` entries are flush left, subsystems indented 4 spaces, subsubsystems
8, assemblies 12. An entry with a code but **no title** gets no newline, so the next
entry's indentation and code follow it on the same line (e.g. `    1` followed by
`21 - Air conditioning` prints `    121 - Air conditioning`) — oracle behaviour.
Title text is printed raw (no cleaning).

### 4.2 Building the tree

If the output directory (`-d`, default `SNS`) does **not** already exist, it is
created and the structure is built under it:

- Walk the children of each container (starting with `snsDescr` and the output
  directory). An `snsCode` child creates directory `<current>/<code>` (if it does
  not exist). A following `snsTitle` (unless `-n`) renames that directory to
  `<code> - <title>` where in the title each of `/ < > : " \ | ? *` is replaced by a
  space. Any other element child is descended into, inside the directory of the
  most recent code/title of this container (or the container's own directory if
  there was none yet).
- So `snsSystem 00 "General"` → `SNS/00 - General`, its `snsSubSystem 0
  "Gen/Sub"` → `SNS/00 - General/0 - Gen Sub`.

If the output directory already exists, the structure is **not** (re)built; the
existing directories are used as they are (e.g. a hand-made `T/99`).

Errors creating or renaming a directory: `s1kd-sns: ERROR: Cannot create directory
<path>: <reason>` / `Cannot rename directory <old> to <new>: <reason>`, exit 2.

### 4.3 Placing data modules

For every regular file directly in the source directory (enumeration order; not
recursive) whose name starts with `DMC-` or `DME-` and ends with `.XML`
(case-insensitive):

1. Parse the name: drop everything up to and including the first `-`, split the
   rest on `-`; fields 3, 4, 5 (1-based) are system code, sub+subsub field,
   assembly code. Required: at least 5 fields, non-empty system and assy, and the
   sub field at least 2 characters (first = subsystem, second = subsubsystem).
   Otherwise the file is skipped silently. (Consequence: `DME-` names, whose third
   field is the model ident code, normally fail and are skipped.)
2. Starting at the output directory, descend: find a subdirectory whose name
   **starts with** the system code (first match in enumeration order); if found,
   descend into it and look for one starting with the subsystem code, then the
   subsubsystem code, then the assembly code. Stop at the first level without a
   match. The file goes into the directory reached (the root if even the system did
   not match).
3. If a file of that name already exists there, it is deleted first — unless the
   destination directory is the source directory itself, in which case nothing is
   done.
4. Place it: copy (`-c` and the default), move (`-m`), or symlink (`-s`, link
   pointing to `<absolute srcdir>/<name>`). A failure: `s1kd-sns: ERROR: <reason>:
   <src> => <dest>`, exit 2.

Non-DM files (PMs, other names) are left alone.

## 5. Outputs

stdout only for `-p` (and help/version). Otherwise the directory tree and files.

## 6. Exit codes

| code | when |
|---|---|
| 0 | success (also: BREX without SNS rules) |
| 2 | option error; directory creation/rename failure; placement failure |
| 3 | BREX unreadable |

(Upstream exit 1 "encoding error" is never produced.)

## 7. Built-in data

None.

## 8. Known deviations / platform notes

- Default "hard link" mode copies the file (no portable hard-link API).
- Symlink targets are absolute.
- Directory matching is by name prefix and depends on directory enumeration order
  when several names share a prefix.
- Printing an untitled entry runs it together with the next line.

## 9. Test scenarios (`specs/examples/sns/`)

1. `01-print-structure` — 4-level SNS with an untitled subsystem (merged line);
   stdin input.
2. `02-print-sample-brex` — the s1kd-tools documentation BREX (31 systems).
3. `03-organize-default` — titles cleaned (`Gen/Sub` → `Gen Sub`, `A:B*C` → `A B C`);
   DMs placed at the deepest matching level (assy `05` not in SNS → stays in the
   subsubsystem directory; system `99` → root); DME, PMC and malformed names
   ignored; source files remain (copied).
4. `04-only-code-outdir` — `-n -d OUT`.
5. `05-move-srcdir` — `-m -D src -d out`: files leave `src`.
6. `06-symlink` — links with absolute targets (shown with `<cwd>` substituted).
7. `07-existing-tree-and-rerun` — running twice is harmless; an existing `-d`
   directory is used as is (`T/99`).
8. `08-errors` — help, version, unreadable BREX (exit 3), BREX without SNS (no
   output, no directory), bad option, missing value, nonexistent `-D` (tree built,
   nothing placed).
