# specs/ — the clean-room specification

This folder is the **only description of the original implementation** that the
clean-room implementers see. Everything here is written in prose, tables and
example transcripts. It contains no source code from the original.

## Why there is a clean room

The original .NET port (`original/`, together with the upstream C it was ported
from) is **GPL-3.0-or-later**. The reimplementation in `src/S1kdTools.Core` and
`src/S1kdTools.Cli` is written from scratch, by agents that have never seen
`original/`, so that it is an independent work and can be licensed **MIT** like the
rest of `src/`.

The two sides:

| | Dirty room (spec writers) | Clean room (implementers) |
|---|---|---|
| Reads | `original/` (C, C#, XSLT, tests), these specs | these specs, S1000D material, MIT code, sample data, **the oracle's output** |
| Writes | `specs/` (prose only) | `src/S1kdTools.Core`, `src/S1kdTools.Cli`, `tests/`, `specs/questions/` |
| Never | writes implementation code | reads `original/`, git history, or the oracle's files |

The boundary is enforced by a `PreToolUse` hook (`.claude/hooks/cleanroom-guard.py`)
as well as by instruction: every subagent except the dirty-room type is confined to
the clean workspace (`/home/user/cleanroom`), may run the oracle but not open its
files, and may not fetch the original from the web.

## The oracle

`s1kd-oracle` is the original implementation, **compiled**. It behaves exactly like
`s1kd` and is the arbiter of behaviour: when a spec is silent or ambiguous, run the
same command against `s1kd-oracle` and the reimplementation and compare stdout,
stderr, exit code and any files written.

```
s1kd-oracle <tool> [options] [files]    # e.g.  s1kd-oracle metadata -n issueNumber DM.XML
```

The editing library has no command-line tool, so it has an oracle of its own,
`s1kd-edit-oracle` (run it with no arguments for its modes): it projects a document,
applies an `EditCommand` batch, builds palettes, diffs and merges, and prints
`XPathOf` paths, all with the original library, so editing behaviour can be compared
the same way.

The oracles may be run freely, with one exception: the options that print one of the
original's built-in **XSLT stylesheets** (`aspp -,`/`--dump-xsl`, `fmgen -D`/`--dump-xsl`,
`instance -D`/`--dump`) are off limits, because a stylesheet is code. Options that
dump *data* (templates, `.dmtypes`, `.fmtypes`, `.disptext`, `.uom`, `.brexmap`) are
fine: their output is a data file, and the reimplementation must produce the same one.

## Layout

| path | contents |
|---|---|
| `README.md` | this file: the protocol |
| `cli.md` | the `s1kd` host: dispatch, multi-call, option parsing, help/version, shared conventions |
| `core/*.md` | the shared library and its public API (what `S1kdTools.Interfaces`, `S1kdTools.Editor.Server` and the tools need from it) |
| `tools/<tool>.md` | one file per tool: options, exit codes, messages, output formats, behaviour, test scenarios |
| `examples/<tool>/` | captured oracle transcripts: inputs, `cmd` (a **bash** command line, run in a copy of the case directory with stdin from `/dev/null` unless it redirects, `s1kd` as the program), expected stdout/stderr/exit code/files; a case file named `stdin` is fed as standard input; `<DIR>` (and `<cwd>`, unless `cmd` writes it itself) in expected output stands for the run directory; PNG files compare decoded (size, colour type, pixels); a `DEVIATION` file marks a case whose original behaviour (usually a crash) the reimplementation deliberately changes, and says how |
| `s1000d/` | official S1000D material: schemas (via `fetch-schemas.sh`), the S1000D-issued default BREX data modules, pointers to the specification |
| `questions/` | the clean room's questions and the dirty room's answers |

## Where the reimplementation deliberately differs

The specs describe the original program. Where the reimplementation deliberately
behaves differently — a crash turned into an error, a bug of the original fixed, or a
**S1000D-conformance fix** (behaviour corrected to what the S1000D specification
requires, decided after a review against the official specification) — the list in
`PROGRESS.md`, "Deliberate deviations from the oracle", is authoritative and overrides
the spec text. Examples affected carry a `DEVIATION` file.

## Asking for guidance

If a clean-room implementer is stuck — a spec is wrong, silent, or contradicts the
oracle in a way comparison cannot resolve — it **does not guess at the original's
internals and does not look**. It writes a question:

```
specs/questions/Q-<NNN>-<short-topic>.md

# Q-<NNN>: <one-line question>
Status: open
Tool/area: <tool or core area>
## Question
<what is unclear, what was tried, oracle commands run and what they showed>
```

and reports it. The dirty room answers by **updating the relevant spec** (prose, no
code), appending an `## Answer` section to the question that names the spec section
changed, and setting `Status: answered`. The implementer then reads the updated spec
and continues.

## Rules for spec writers

1. Describe *behaviour*: inputs, outputs, options, exit codes, messages, file names,
   ordering, edge cases, and the observable algorithm (e.g. "ranges are inclusive and
   compared component by component"). Do not describe code structure.
2. No source code — not C, not C#, not XSLT — and no copied comments. Public API
   **signatures** that consumers depend on (types and members used by
   `S1kdTools.Interfaces`, `S1kdTools.Editor.Server`, the samples) may be listed, as
   signatures only.
3. Program *output* is fair game and should be quoted exactly where parity matters:
   help text, error and warning messages, report formats.
4. For a built-in stylesheet, describe the transformation it performs as rules in
   prose (what it matches, what it emits), never its text.
5. Where the oracle shows the answer more reliably than prose, say so and give the
   command that shows it.
6. Record known bugs or deliberate deviations of the original as such, so the clean
   room can decide whether to reproduce them.
