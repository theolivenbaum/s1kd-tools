# The `s1kd` command-line host

This file specifies the `s1kd` executable itself: how a tool is chosen, the top-level
help and version output, and the conventions that every tool shares (or, just as
important, the conventions that look shared but are not). Individual tools are
specified in `specs/tools/<tool>.md`; when a tool file and this file disagree, the
tool file wins, because the original's tools parse their own arguments.

Transcripts: `specs/examples/cli/` (help, version, unknown tool, prefix spelling,
non-bundling). The library pieces the tools stand on are in `specs/core/`.

---

## 1. Purpose and shape

The upstream C project ships one executable per tool (`s1kd-metadata`,
`s1kd-newdm`, ...). The .NET original ships **one** executable, `s1kd`, whose first
argument names the tool:

```
s1kd <tool> [options] [files]       e.g.  s1kd metadata -n issueNumber DM.XML
```

It also supports **multi-call dispatch**: when the executable is invoked under a
name that starts with `s1kd-` (a symlink, a copy, a renamed apphost), the rest of the
name selects the tool and *every* argument goes to that tool.

Packaging facts (from the original's project file, relevant to drop-in parity):

| property | value |
|---|---|
| executable / tool command name | `s1kd` (packed as a .NET global tool, package id `S1kdTools.Cli`, version `0.1.0`) |
| target framework | net11.0 (the original: net10.0) |
| `InvariantGlobalization` | true (culture-independent formatting everywhere) |
| root namespace of tool classes | `S1kdTools.Tools` (not a public contract; see §4) |

The oracle (`s1kd-oracle`) is the same program started as `dotnet s1kd-original.dll`,
so the process name is `dotnet` and multi-call dispatch never triggers through it.
Test multi-call dispatch against your own build only.

---

## 2. Dispatch algorithm

Exactly this, in this order:

1. **Determine the invoked name**: the file name, without directory and without
   extension, of the running executable's main module (so `s1kd-ls.exe` on Windows
   and `s1kd-ls` on Unix both give `s1kd-ls`). If it cannot be determined, use `s1kd`.
2. **Multi-call**: if the invoked name starts with `s1kd-` (ordinal, case-sensitive),
   resolve it as a tool name (§3). If a tool is found, run it with **all** command-line
   arguments, unchanged, and exit with its exit code. If no tool is found (e.g. the
   executable is called `s1kd-original` or `s1kd-foo`), fall through to step 3 as if
   the name were `s1kd`.
3. **No arguments**: print the top-level help (§5) to stdout, exit **0**.
4. Let *command* = the first argument.
   - `-h`, `--help` or `help` → top-level help to stdout, exit **0**. Any further
     arguments are ignored (`s1kd help ls` prints the top-level help, not `ls`'s).
   - `--version` → print the version line (§6) to stdout, exit **0**. Further
     arguments ignored.
5. Resolve *command* as a tool name (§3). If no tool matches, write these two lines to
   **stderr** and exit **127**:

   ```
   s1kd: unknown tool '<command>'
   Run 's1kd help' for the list of available tools.
   ```

   `<command>` is echoed verbatim, so `s1kd -v` reports `unknown tool '-v'` and
   `s1kd ""` reports `unknown tool ''`. Nothing is written to stdout.
6. Otherwise remove the first argument and run the tool with the remaining arguments.
   The process exit code is the tool's return value.

The tool receives the process's stdout and stderr writers. Output uses `\n` line
endings on Linux (the platform newline) and UTF-8 without a BOM.

There is no host-level option other than `-h`/`--help`/`help`/`--version`; options
before the tool name are not supported (`s1kd -q ls` → unknown tool `-q`).

---

## 3. Tool names and resolution

- A tool has a **name** without the `s1kd-` prefix (`metadata`, `ls`, ...).
- Resolution strips one leading `s1kd-` if present, then looks for an exact,
  **case-sensitive** ordinal match. So `s1kd s1kd-ls` works exactly like `s1kd ls`
  (transcript 7), `s1kd LS` is an unknown tool (transcript 11).
- Some tools run other tools in-process by the same resolution (`appcheck -e`,
  `dmrl`, `defaults`): the clean room needs an equivalent name→tool lookup that
  those tools can call. How tools are registered is not observable; the original
  discovers every tool class in the CLI assembly by reflection and sorts them by name,
  but a hand-written table is equally acceptable as long as the set of names and the
  help listing match.

### The tool set

35 tools. The name, one-line description (shown by top-level help) and the line each
prints for `--version` (stdout, exit 0). The version line is **not uniform** across
tools: reproduce it exactly.

| name | description (help listing) | `--version` output |
|---|---|---|
| acronyms | Manage acronyms in S1000D data modules. | `s1kd-acronyms (s1kd-tools) 2.0.0` |
| addicn | Add entity/notation declarations for an ICN. | `s1kd-addicn (s1kd-tools) 1.5.1` |
| appcheck | Validate the applicability of S1000D CSDB objects. | `s1kd-appcheck (s1kd-tools) 6.9.2` |
| aspp | Applicability statement preprocessor. | `aspp (s1kd-tools) 5.1.0` |
| brexcheck | Check CSDB objects against BREX data modules. | `brexcheck (s1kd-tools) 6.0.0` |
| defaults | .defaults, .dmtypes and .fmtypes files management tool. | `defaults (4.0.0)` |
| dmrl | Create CSDB objects from a DMRL. | `dmrl (1.12.0)` |
| flatten | Flatten a publication module for distribution. | `flatten (s1kd-tools) 4.0.0` |
| fmgen | Generate front matter content for a data module from a publication module. | `s1kd-fmgen (s1kd-tools) 4.0.0` |
| icncatalog | Manage the catalog used to resolve ICNs. | `s1kd-icncatalog (s1kd-tools) 3.3.2` |
| index | Flag index keywords in a data module. | `s1kd-index (s1kd-tools) 1.10.0` |
| instance | Produce filtered instances of S1000D CSDB objects. | `s1kd-instance (s1kd-tools) 14.0.0` |
| ls | List CSDB objects in a directory. | `s1kd-ls (s1kd-tools) 1.16.0` |
| metadata | View and edit S1000D metadata on CSDB objects. | `s1kd-metadata (s1kd-tools) 4.8.0` |
| mvref | Change one reference into another in S1000D CSDB objects. | `s1kd-mvref (s1kd-tools) 2.6.0` |
| neutralize | Generate IETP-neutral metadata for CSDB objects. | `s1kd-neutralize (s1kd-tools) 1.11.0` |
| newcom | Create a new S1000D comment. | `s1kd-newcom (s1kd-tools) 4.0.0` |
| newddn | Create a new data dispatch note. | `s1kd-newddn (s1kd-tools) 4.0.0` |
| newdm | Create a new S1000D data module. | `newdm (s1kd-tools) 6.0.0` |
| newdml | Create a new data management list (DML). | `s1kd-newdml (s1kd-tools) 4.0.0` |
| newimf | Create a new ICN metadata file (IMF). | `s1kd-newimf (s1kd-tools) 4.0.0` |
| newpm | Create a new S1000D publication module. | `newpm (4.0.0)` |
| newsmc | Create a new SCORM content package (SMC). | `s1kd-newsmc (s1kd-tools) 4.0.0` |
| newupf | Create a new data update file. | `s1kd-newupf (s1kd-tools) 4.0.0` |
| pdfdiff | Compare two PDFs and report the differences (for stylesheet work). | `s1kd-pdfdiff (s1kd-tools) 1.0.0` |
| pdfdump | Dump a PDF's page structure and layout measurements. | `s1kd-pdfdump (s1kd-tools) 1.0.0` |
| ref | Generate XML to reference CSDB objects. | `ref (3.8.1)` |
| refs | List references in CSDB objects. | `s1kd-refs (s1kd-tools) 5.2.3` |
| render | Render CSDB objects to PDF, text, Markdown or HTML (via FOP.Sharp). | `s1kd-render (s1kd-tools) 1.0.0` |
| repcheck | Validate CIR references in S1000D CSDB objects. | `s1kd-repcheck (s1kd-tools) 1.10.0` |
| sns | Organize a CSDB into a directory structure based on an SNS. | `s1kd-sns (s1kd-tools) 1.8.0` |
| syncrefs | Synchronize references in a data module. | `s1kd-syncrefs (s1kd-tools) 1.9.0` |
| uom | Convert units of measure in quantity data. | `s1kd-uom (s1kd-tools) 1.20.0` |
| upissue | Create a new issue of a CSDB object. | `s1kd-upissue (s1kd-tools) 5.0.1` |
| validate | Validate S1000D CSDB objects against their schema. | `s1kd-validate (s1kd-tools) 4.3.3` |

(`render`, `pdfdiff`, `pdfdump` have no upstream C counterpart.) Confirm any line with
`s1kd-oracle <tool> --version`.

---

## 4. The tool contract (in-process)

Not a published API, but the shape the tests and the in-process callers (§3) rely on:
each tool has a name, a one-line description, a version, and an entry point

```
int Run(IReadOnlyList<string> args, TextWriter stdout, TextWriter stderr)
```

that returns the process exit code. All tool output goes through the two writers
given, so a tool can be run and captured without a process. (A few tools additionally
read the real process stdin directly when told to read `-`; that is not injectable in
the original.) The clean room may shape this however it likes; it is listed so that
tests written against the oracle's behaviour can also drive tools in-process.

---

## 5. Top-level help (exact)

Printed to stdout for no arguments, `help`, `-h` and `--help`; exit 0. The exact
bytes are in `specs/examples/cli/2-help/expected.stdout`. Structure:

```
s1kd-tools — tools for S1000D data (C# port)
<blank>
Usage: s1kd <tool> [options] [files]
<blank>
Available tools:
  <name padded with spaces to 14 columns> <description>      (one line per tool)
<blank>
Run 's1kd <tool> --help' for tool-specific options.
```

- The first line contains an EM DASH (U+2014), encoded as UTF-8.
- Tool lines: two spaces, the name left-justified in a 14-character field, one space,
  the description. Ordered by name, ordinal (which here is plain alphabetical).
- Every line ends with `\n`; there is no trailing blank line after the last line.

## 6. Version line (exact)

`s1kd --version` prints `s1kd-tools (C# port) 0.1.0.0` + `\n` (the four-part assembly
version of the CLI, which is package version 0.1.0). This is the host's version; each
tool's own `--version` is in the table in §3.

---

## 7. Option parsing conventions

### 7.1 The upstream convention, and why it does not apply wholesale

Every upstream C tool parses with `getopt_long`, so upstream supports: bundled short
flags (`-lD`), option arguments attached or separate (`-nissueNumber`, `-n issueNumber`),
long options with `=` or separate (`--name=x`, `--name x`), `--` ending options, and
options anywhere among the operands (GNU permutation).

**The original .NET port does not reproduce that uniformly.** Each tool has its own
hand-written parser, and the large majority compare each argument literally against
their option spellings. Parity with the oracle therefore means *per-tool* parsing
behaviour. The tool specs state the behaviour of their tool; this section gives the
classes and the probes that reveal which class a tool is in.

### 7.2 The three parser classes

**Literal parsers** (the default; 27 of the 35 tools):

- Each argument is matched as a whole against the tool's spellings, e.g. `-n` or
  `--name`. Short and long spellings are listed side by side in the tool's help.
- An option that takes an argument takes the **next** argument, whatever it is
  (`-n -v` gives `-n` the value `-v`). If there is no next argument the tool reports
  `<prefix>: ERROR: <opt> requires an argument` (most tools; exact wording and exit code
  per tool).
- **No bundling**: `ls -lD` is the unknown option `-lD` (transcript 9).
- **No attached argument**: `metadata -nissueNumber` is an unrecognised option.
- **No `--opt=value`**: `metadata --name=issueNumber` is an unrecognised option.
- **No `--`**: `--` is an unrecognised option (transcript 10), or — in the lenient tools
  below — whatever the lenient rule does with it.
- Options and operands may be interleaved freely; arguments are processed left to right
  and anything that is not an option is an operand.
- `-` on its own is an operand (stdin, §8), never an option.

**getopt-style parsers** — `appcheck`, `defaults`, `newdml`, `newpm`, `upissue`:

- An argument starting with `-` (other than `-` itself and, where supported, long
  options) is a cluster of short options, processed left to right:
  `appcheck -av` ≡ `appcheck -a -v`.
- An option that takes an argument takes the **rest of the cluster** if any, otherwise
  the next argument (`defaults -o.` sets the directory to `.`).
- An unknown letter in a cluster reports `Unknown option: -<letter>` (just that letter).
- Long options are still matched literally (`--opt=value` is not split). `--` is
  rejected by `upissue` (`Unknown option: --`); `appcheck` treats it per its spec.
- **`addicn` is a variant of this class**: its clusters work as above — `s` and `o`
  take the rest of the cluster or else the next argument (`addicn -fsDM.XML ICN…` ≡
  `addicn -f -s DM.XML ICN…`), and `h`/`?` print help at once — but an unknown letter
  reports the **whole argument**, not the letter: `s1kd-addicn: ERROR: Unknown option:
  -fZ`, exit 2. A value letter with nothing after it and no next argument reports
  `s1kd-addicn: ERROR: -s requires an argument.` (`addicn -Fs`), exit 2. See
  `tools/addicn.md` §2.

**Flag-cluster parsers** — `ref`, `neutralize`:

- An argument that is not one of the tool's spellings, starts with `-` and is longer
  than two characters is accepted as a cluster **only if every letter in it is a flag
  that takes no argument**; the flags are then applied left to right
  (`ref -dt` ≡ `ref -d -t`, `neutralize -qf` ≡ `neutralize -q -f`).
- Options that take an argument are never bundled and never take an attached argument:
  they must be given alone, with the argument as the next word.
- If any letter is unknown, or takes an argument, the **whole argument** is reported:
  `ref: ERROR: Unknown option: -tz`, `s1kd-neutralize: ERROR: Unknown option: -Zq`
  (exit 2). The flag letters `ref` accepts in a cluster are `c d f g i L l r R S t u`;
  for the others, see their tool specs.

### 7.3 Unknown options — four different behaviours

| behaviour | tools |
|---|---|
| `<prefix>: ERROR: Unknown option: <arg>` on stderr, non-zero exit | most tools (exit code per tool: 2 for most; 1 for appcheck, newcom, validate; 3 for newupf; 8 for newpm; 7 for any unknown option, short or long, in instance, whose message is `Unknown or unsupported option: <arg>` — Q-400) |
| same message but exit **0** | repcheck |
| show the tool's usage on stdout, exit 0 | metadata |
| silently ignored (any unrecognised argument that starts with `-` and is longer than one character); with no other operand the tool then reads stdin | index, acronyms; defaults for unknown *long* options only (an unknown short letter is an error, exit 2) |

`refs` is in the first row: any unknown option, short or long, is an error with exit 2
(`refs: ERROR: Unknown option: -Mc`). Beware that `-Z` is a real `refs` option
(`--source`), so probe `refs` with a letter it does not define.

Probe any tool with `s1kd-oracle <tool> -Z` and `s1kd-oracle <tool> --zzz` (choosing a
letter the tool does not define). The tool
specs carry the exact behaviour.

### 7.4 Help and version

Every tool accepts `-h` and `--help` (and most `-?`), prints its usage to **stdout** and
exits **0**, regardless of other arguments seen before it (it stops parsing there).
Every tool accepts `--version`, prints its line (§3) to stdout and exits 0. Each tool's
exact usage text is in its tool spec; capture it with `s1kd-oracle <tool> -h`.

### 7.5 libxml2 parser options

Upstream tools share a set of long options that tune libxml2's parser:

```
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

In the original .NET port these **have no effect anywhere**: the XML reader always
behaves as described in §9 regardless. What differs is whether a tool *accepts* them:

- `upissue` accepts all eight (consuming the argument of `--xml-catalog`) and is the only
  tool whose `-h` output includes the block above.
- `index`, `acronyms`, `defaults` accept them through their lenient unknown-option rule;
  `metadata` "accepts" them by printing its usage and exiting 0.
- **Every other tool rejects them** as unknown options.

### 7.6 Verbosity

There is no host-level verbosity. Tools that have one use `-q`/`--quiet` (one step
quieter) and `-v`/`--verbose` (one step more verbose), cumulative, starting from a
"normal" level; upstream's levels are silent < normal < verbose < debug. What each level
prints is per tool.

---

## 8. Inputs: operands, stdin, list files

These are conventions the tools follow; each tool spec is authoritative.

- **Operands** are paths to CSDB objects (or directories, for tools that search).
- **`-` means stdin** where the tool reads XML from an operand. Most tools that read
  objects read **stdin when no operand is given**.
- **List files** (`-l`/`--list` in most tools): the operands are not objects but files
  that each contain a list of object paths, one per line; with `-l` and no operand the
  list is read from stdin. For each line, the path is the text up to the first TAB or CR
  (so a list may carry extra TAB-separated columns, and CRLF files work); empty paths are
  skipped. A list file that cannot be opened is an error reported by the tool
  (e.g. metadata: `s1kd-metadata: ERROR: Could not read list file '<name>'.`).
- **Configuration files** (`.defaults`, `.dmtypes`, `.brexmap`, `.acronyms`, `.uom`, …)
  are found by searching the current directory and then each parent directory in turn;
  see `specs/core/foundation.md` §3.6.
- **Searching for objects by code** in a directory (used by tools that resolve
  references): upstream lists the directory, matches each file name against the code with
  the prefix wildcard match (`StrMatch`, foundation §3.3), and, when several match, keeps
  the one whose base name compares greatest case-insensitively (i.e. the latest issue).
  With recursion it descends into subdirectories (skipping `.` and `..` only, so hidden
  directories are searched) and applies the same "greatest wins" rule across levels. Paths
  are built as `<dir>/<name>`, except that a search of `.` yields bare `<name>`. The
  original port reimplements this per tool, and not identically (for example `repcheck`
  takes the first match found rather than the latest); the tool specs say which.

---

## 9. Reading XML (shared by all tools)

All tools read XML the same way (the shared reader in `specs/core/foundation.md` §2):

- Whitespace is preserved exactly (whitespace-only text nodes are kept).
- An internal DTD subset is parsed: internal general entities are expanded for reading
  *but the entity references are preserved* in the tree and written back as `&name;`.
  Default attribute values declared in the internal subset are visible when reading
  (`metadata -n inWork` prints a defaulted `07`) but are **not** written out when the
  document is saved (they are not "specified" attributes).
- **External DTDs are not loaded**, and nothing is fetched from the network. An entity
  declared only in an external DTD is an error: the document fails to load with a
  message like `Reference to undeclared entity 'extent'. Line 22, position 22.` (tools
  that print the exception text show this).
- **XInclude is never processed** (`--xinclude` notwithstanding). `flatten -x` produces
  XInclude elements itself; that is tool behaviour, not reader behaviour.
- The declared encoding is honoured when reading (ISO-8859-1 input is read correctly).

---

## 10. Writing XML (the shared serialiser)

Unless a tool spec says otherwise, a tool that writes an XML document (to a file or to
stdout) serialises it like this. Observed with `s1kd-oracle metadata -f -n techName -v X`:

1. **XML declaration** always present: `<?xml version="1.0" encoding="utf-8"?>`.
   - `encoding` is always rewritten to lowercase `utf-8`, whatever the source declared
     (`UTF-8`, `ISO-8859-1`, ...), and the output bytes are UTF-8 with **no BOM**.
   - `standalone="yes|no"` is kept if the source had it:
     `<?xml version="1.0" encoding="utf-8" standalone="yes"?>`.
   - A document that had no declaration gets one.
2. **No indentation is added and none is removed.** Every whitespace node is kept,
   including whitespace *between prolog items and after the root*: the output has a
   newline after the declaration, a comment, a PI or the DOCTYPE exactly where the source
   had one. A source with no declaration gets `<?xml version="1.0" encoding="utf-8"?>`
   immediately followed by whatever came first (`…?><dmodule>`, `…?><!--c--><dmodule>`).
   In practice: `XmlDocument` loaded with `PreserveWhitespace = true`, saved through an
   `XmlWriter` with `Indent = false`, UTF-8 without BOM, declaration not omitted. Compare
   byte-for-byte against the oracle.
3. **Attributes** are written in document order, each as ` name="value"` separated by a
   single space; line breaks and extra spaces between attributes in the source are **not**
   preserved (a start tag the source spread over three lines comes out on one line).
   Values are written with double quotes. Escaped: `<` `&lt;`, `&` `&amp;`, `>` `&gt;`,
   `"` `&quot;`, TAB `&#x9;`, LF `&#xA;`, CR `&#xD;`. An apostrophe is written literally.
4. **Empty elements**: an element written in the source as `<a/>` or `<a />` is written
   `<a />` (space before the slash). An element written `<a></a>` stays `<a></a>`. A newly
   created element with no children is written `<a />`.
5. **Text**: `<` → `&lt;`, `&` → `&amp;`, `>` → `&gt;`; quotes and apostrophes literal
   (`&apos;` in the source comes out as `'`). Character references in the
   source (`&#233;`, `&#x2014;`) are written as the literal UTF-8 characters. CDATA
   sections are preserved as CDATA. Comments and processing instructions are preserved.
6. **Entity references** to internal entities are written back as `&name;` (see §9).
7. **DOCTYPE** is preserved, but re-spelled:
   - no external ID: `<!DOCTYPE dmodule [<subset>]>` — note `[]` appears even for a
     source `<!DOCTYPE dmodule>` with no subset at all;
   - with a system ID: `<!DOCTYPE dmodule SYSTEM "x.dtd"[<subset>]>` — **no space** before `[`;
   - with public and system IDs: `<!DOCTYPE dmodule PUBLIC "pub" "sys"[<subset>]>`;
   - the internal subset text is written verbatim as it appeared in the source (including
     its line breaks).
8. **End of output**: nothing is appended after the root element. If the source had
   trailing whitespace/newline after the root end tag it is kept (it is a preserved
   whitespace node); otherwise the output ends with `>` and **no newline**. That is what
   goes into a *file*. When a tool writes a document to *stdout*, whether it appends a
   newline is tool-specific (see each tool spec): `metadata`, for example, appends exactly
   one `\n` after the serialised document on stdout but none in the file it overwrites.
9. **Namespaces**: namespace declarations are kept where they were; prefixes unchanged.

Tools that write a document *with a DOCTYPE they changed* (e.g. `addicn`) use the special
serialiser in `specs/core/foundation.md` §7.3, which differs (it always emits a newline
after the declaration and after the DOCTYPE, and drops prolog comments/PIs).

Several tools write XML differently on purpose — indented reports (`acronyms`, `defaults`
data dumps), fragments without a declaration (`ref`, `aspp`, `fmgen`, `neutralize`,
`newdml`), or compact one-line output. Those are specified in their tool files.

---

## 11. Messages

### Format

Tool diagnostics go to **stderr**, one per line:

```
<prefix>: ERROR: <text>
<prefix>: WARNING: <text>
<prefix>: INFO: <text>
<prefix>: SUCCESS: <text>     (validate, brexcheck, refs, appcheck)
<prefix>: FAILED: <text>      (validate, brexcheck)   /  FAILURE: (refs)
```

`<prefix>` is upstream's program name `s1kd-<tool>` — **except** that the original port
uses the **bare tool name** for 16 tools. This is a deviation from upstream that the
oracle exhibits for every message of those tools, and the clean room must reproduce it
for parity:

| prefix form | tools |
|---|---|
| bare `<tool>:` | aspp, brexcheck, defaults, dmrl, flatten, instance, ls, mvref, newdm, newpm, newsmc, ref, refs, syncrefs, upissue, validate |
| `s1kd-<tool>:` | acronyms, addicn, appcheck, fmgen, icncatalog, index, metadata, neutralize, newcom, newddn, newdml, newimf, newupf, pdfdiff, pdfdump, render, repcheck, sns, uom |

(Usage lines still say `Usage: s1kd-<tool> …` in every tool.) Within one tool the prefix
is consistent; check any doubtful case with an error-provoking oracle run.

### Common message texts

- `<prefix>: ERROR: Unknown option: <arg>` (literal parsers: the whole argument; getopt-style:
  `-<letter>`).
- `<prefix>: ERROR: <opt> requires an argument` (some tools end it with `.`).
- File read failures are tool-specific; several tools print the underlying parser error
  text after a colon (`s1kd-metadata: ERROR: Could not read <file>: <parser message>`), whose
  exact wording is that of the .NET XML parser (e.g. `Reference to undeclared entity 'x'.
  Line 22, position 22.`, `Could not find file '<absolute path>'.`). The clean room will get
  the same texts if it uses `System.Xml` and `System.IO` the same way.

### Exit codes

There are no shared exit codes beyond: help/version → 0; the host's unknown tool → 127.
Every tool defines its own codes (tool specs, "Exit codes").

---

## 12. Test scenarios

1. `s1kd` → top-level help on stdout, stderr empty, exit 0 (`examples/cli/1-no-arguments`).
2. `s1kd help`, `s1kd -h`, `s1kd --help`, `s1kd help ls` → byte-identical help, exit 0.
3. `s1kd --version` → `s1kd-tools (C# port) 0.1.0.0\n`, exit 0.
4. `s1kd frobnicate` → stdout empty; stderr the two "unknown tool" lines; exit 127.
5. `s1kd -v`, `s1kd ""`, `s1kd LS` → unknown tool, exit 127 (the argument echoed verbatim).
6. `s1kd s1kd-ls --version` ≡ `s1kd ls --version` → `s1kd-ls (s1kd-tools) 1.16.0`.
7. Multi-call: copy/symlink the built executable as `s1kd-ls`; `s1kd-ls --version` →
   `s1kd-ls (s1kd-tools) 1.16.0`; `s1kd-ls ls` treats `ls` as an operand of `ls`, not as a
   tool name. Rename it `s1kd-nothing`; `s1kd-nothing ls --version` behaves like
   `s1kd ls --version`. (Not testable through the oracle.)
8. For each tool in §3: `--version` line exact; `-h` exits 0 with output on stdout.
9. `s1kd ls -lD .` → `ls: ERROR: Unknown option: -lD`, exit 2; `s1kd ls -l -D .` → succeeds.
10. `s1kd ref -dt DM.XML` ≡ `s1kd ref -d -t DM.XML` (getopt-style cluster).
11. `s1kd metadata -nissueNumber DM.XML` and `--name=issueNumber` → usage on stdout, exit 0;
    `s1kd metadata --name issueNumber DM.XML` → the issue number.
12. `s1kd metadata -n issueNumber -` (stdin) and with no operand at all → reads stdin.
13. `s1kd upissue --dtdload -h` → help, exit 0; `s1kd ls --dtdload` → `ls: ERROR: Unknown option: --dtdload`, exit 2.
14. Serialisation round-trip: take a DM whose start tags span several lines, whose prolog has
    `encoding="UTF-8"` and a `<!DOCTYPE dmodule SYSTEM "x.dtd" [ <!ENTITY e "E"> ]>`, and whose
    text contains `&e;`, `&#233;`, a CDATA section and `<a></a>`; run
    `s1kd metadata -f -n techName -v New FILE` and compare bytes with the oracle's result
    (lowercase `utf-8`, `SYSTEM "x.dtd"[`, attributes on one line, `&e;` kept, `é` literal,
    CDATA kept, `<a></a>` kept, `<b/>` → `<b />`).
15. A document with no declaration and no trailing newline, edited the same way, starts
    `<?xml version="1.0" encoding="utf-8"?><dmodule>` and ends with `</dmodule>` (no newline).
16. A DM that uses an entity declared only in an external DTD fails to load in every tool.
