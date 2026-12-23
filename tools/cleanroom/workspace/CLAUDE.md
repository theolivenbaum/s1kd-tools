# CLAUDE.md — the clean room

You are implementing **S1kdTools.Core** and **S1kdTools.Cli** — a .NET library and a
single `s1kd` command-line program for S1000D technical-publication data — **from
scratch**, from the specifications in `specs/` and by comparing your program's
behaviour against a compiled reference program, the **oracle** (`s1kd-oracle`).

This is a clean-room reimplementation. You have never seen the reference program's
source and you must not try to. Everything you need is in this workspace or can be
learned by running the oracle. Read `specs/README.md` before anything else.

## Workspace (`/home/user/cleanroom`)

```
specs/                     The specification (read-only for you, except specs/questions/)
  README.md                The clean-room protocol — read first
  cli.md, core/, tools/    What to build
  examples/<tool>/<case>/  Captured oracle transcripts (inputs, cmd, expected output)
  s1000d/                  Official S1000D schemas (schemas/<issue>/xml_schema_flat), default BREX modules
  questions/               Where you ask for guidance (see below)
src/
  S1kdTools.Interfaces/    MIT contract Core must implement (do not change without a question)
  S1kdTools.Editor.Server/ MIT consumer of Core's public API — must compile against your Core
  S1kdTools.Editor/        MIT browser components (Transpose; not part of S1kdTools.slnx)
  S1kdTools.Core/          YOU WRITE THIS (assembly S1kdTools.Core, MIT)
  S1kdTools.Cli/           YOU WRITE THIS (assembly s1kd, MIT)
tests/S1kdTools.Tests/     YOU WRITE THIS (xUnit)
samples/datasets/          Real CSDBs to test against (fossig, s1000d-spec, s1kd-tools-doc, …)
samples/editor/            The editor sample: host, demo CSDB, presentation stylesheets
doc/, *.md                 Upstream user documentation (behaviour, not code)
tools/
  s1kd                     Runs your build: tools/s1kd <tool> [args]
  compare.py               Differential test: tools/compare.py [-C dir] -- <tool> [args]
  run-examples.py          Runs specs/examples against your build
```

Two oracles are on PATH: `s1kd-oracle <tool> …` (the command-line tools) and
`s1kd-edit-oracle <mode> …` (the editing library: projection, commands, palette,
merge, XPathOf — run it without arguments for usage).

## Rules

1. **Every Bash command starts with `cd /home/user/cleanroom` (or a subdirectory)**,
   and every file-tool path is absolute and inside `/home/user/cleanroom` or
   `/tmp/cleanroom`. A guard enforces this and refuses anything else.
2. Never try to read the oracle's files, decompile it, find its source on disk or on
   the web, or reach this machine's other directories. If the guard refuses
   something, do not work around it — ask (below).
3. The oracle may be run freely, **except** the options that print its built-in XSLT
   stylesheets (`aspp -,`, `fmgen -D`, `instance -D` and their long forms). Data
   dumps (templates, `.dmtypes`, `.uom`, …) are allowed.
4. Write original code. Use the BCL (`System.Xml`, `System.Xml.Xsl`,
   `System.Xml.Schema`) and the NuGet packages the spec names (FOP.Sharp, X-Ray.Pdf).
   Any stylesheet you need, you write yourself from the spec's description.
5. Licence: everything you write is **MIT** (`<PackageLicenseExpression>MIT</PackageLicenseExpression>`).
6. Commit your work to this workspace's git repository in coherent steps
   (`git add -A && git commit -m "..."`), so progress is never lost.

## How to work

- Target `net11.0`, `Nullable` and `ImplicitUsings` enabled, warnings treated seriously.
- Core is the library (pure, testable); the CLI is a thin consumer. Tools are classes
  with a `Run(args, stdin, stdout, stderr)`-style entry point so tests run in-process.
- `S1kdTools.Editor.Server` must build against your Core unchanged: its use of Core is
  the public API you must provide (`specs/core/public-api.md`).
- Verify behaviour three ways: unit tests, `tools/run-examples.py`, and
  `tools/compare.py` on your own inputs and on `samples/datasets`. When the oracle
  and a spec disagree, the oracle wins — note the discrepancy in a question so the
  spec gets fixed.
- Build: `dotnet build S1kdTools.slnx`; test: `dotnet test S1kdTools.slnx`.

## When you are stuck

Do not guess at the original's internals. Write `specs/questions/Q-<NNN>-<topic>.md`
in the format given in `specs/README.md` (what is unclear, what you tried, the oracle
commands you ran and what they showed), continue with other work if you can, and say
in your final report which questions are open. The answer will arrive as an updated
spec.

Keep `PROGRESS.md` at the workspace root up to date: per tool/area, status
(not started / partial / done), how much of its examples pass, and known gaps.
