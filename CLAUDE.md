# CLAUDE.md — s1kd-tools for .NET (clean-room reimplementation)

The **s1kd-tools** are command-line tools and a library for creating and
manipulating [S1000D](https://s1000d.org) data. This repository holds two
implementations, kept apart on purpose:

| | licence | where | status |
|---|---|---|---|
| **The original** — a C# port of the upstream C tools, plus that C | GPL-3.0-or-later | `original/` | frozen; the behavioural reference |
| **The reimplementation** — written from scratch from `specs/` | MIT | `src/S1kdTools.Core`, `src/S1kdTools.Cli`, `tests/S1kdTools.Tests` | all 35 tools + editing, rendering, PDF; status and deviations in `PROGRESS.md` |

`S1kdTools.Interfaces`, `S1kdTools.Editor` and `S1kdTools.Editor.Server` were always
MIT and are shared: the original's test suite compiles Editor.Server in against the
original Core; the main solution builds it against the reimplementation.

## The clean room — read before touching anything

The reimplementation is a **clean-room** work. The people (agents) writing it must
never see `original/`, its git history, or anything derived from it except
`specs/`.

- **Dirty room**: the main session and subagents of type `claude`. They read
  `original/` and write *prose* specifications into `specs/` (rules:
  `specs/README.md`, brief: `original/SPEC-BRIEF.md`). They never write
  implementation code for `src/S1kdTools.Core` / `src/S1kdTools.Cli`.
- **Clean room**: every other subagent type. They work only in
  `/home/user/cleanroom` (a separate git repository containing specs, MIT code and
  sample data, no history), implement from `specs/`, and check behaviour against
  the compiled original, `s1kd-oracle`. Their orientation is
  `/home/user/cleanroom/CLAUDE.md`.
- **Enforcement**: `.claude/hooks/cleanroom-guard.py` (a `PreToolUse` hook) confines
  clean-room subagents to that workspace, blocks the oracle options that print its
  built-in XSLT, and blocks web access to the original's public sources.
- **Crossing the boundary**: `tools/cleanroom/sync.sh specs` pushes specs in (and
  brings questions back); `tools/cleanroom/sync.sh code` brings the clean room's code
  out into `src/` and `tests/`. Nothing else crosses.
- **Questions**: a stuck implementer writes `specs/questions/Q-NNN-*.md`; the dirty
  room answers by updating the spec, never by sending code.
- **Audit**: `tools/cleanroom/provenance-audit.py [-v]` counts lines of the
  reimplementation that are textually identical to the original. At the end of the
  first full pass: 512 of 6,642 substantial lines (7.7%) — 215 public signatures the
  spec prescribes, 139 XSLT lines that are S1000D element lists, 32 message texts, and
  ~125 short idiomatic lines and catalogue entries built from the spec's tables. Re-run
  it after clean-room work; a jump in the "other" group is worth a look.

Consequences for anyone working here:

- Do not edit `src/S1kdTools.Core`, `src/S1kdTools.Cli` or `tests/S1kdTools.Tests` by
  hand from the dirty side: changes come from the clean room via `sync.sh code`.
- Do not paste anything from `original/` into `specs/` except program *output*.
- Do not spawn a non-`claude` subagent with instructions that quote `original/`.

## Layout

```
original/                       GPL. Everything the clean room may not see.
  reference/                    upstream C (libxml2/libxslt), manpages, test data
  src/S1kdTools.Core.Original/  the original C# library  (assembly S1kdTools.Core.Original)
  src/S1kdTools.Cli.Original/   the original CLI         (assembly s1kd-original)
  tests/S1kdTools.Tests.Original/  its 860-test suite
  samples/harnesses/            sample harness programs built on the original
  S1kdTools.Original.slnx       builds and tests all of the above
  CLAUDE.md, todo.md            the original port's design notes and task list
specs/                          the specification the clean room works from
src/                            MIT: Interfaces, Editor, Editor.Server, and the reimplemented Core + Cli
tests/S1kdTools.Tests/          the reimplementation's tests
samples/                        datasets and the editor sample
tools/cleanroom/                boundary tooling: setup, sync, merge-wave, capture, provenance-audit
```

## Build & test

```
dotnet build original/S1kdTools.Original.slnx      # the original
dotnet test  original/S1kdTools.Original.slnx
dotnet build S1kdTools.slnx                         # the reimplementation
dotnet test  S1kdTools.slnx
```

The oracle used by the clean room is the original CLI published to
`/opt/s1kd-oracle` and run as `s1kd-oracle`:

```
dotnet publish original/src/S1kdTools.Cli.Original -c Release -o /opt/s1kd-oracle
```

(`/usr/local/bin/s1kd-oracle` is a two-line wrapper around
`dotnet /opt/s1kd-oracle/s1kd-original.dll`.)
