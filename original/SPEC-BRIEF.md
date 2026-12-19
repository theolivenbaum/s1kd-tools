# Brief for dirty-room spec writers

You are writing the specification a **clean-room team** will reimplement this
software from. They will never see `original/`. They will see only what you write
under `specs/`, the MIT code under `src/S1kdTools.Interfaces`, `src/S1kdTools.Editor`
and `src/S1kdTools.Editor.Server`, the sample data under `samples/datasets` and
`samples/editor`, the upstream user documentation (root `*.md`, `doc/`), the
official S1000D material in `specs/s1000d/`, and a compiled **oracle**
(`s1kd-oracle <tool> …`, the original implementation) they can run and compare
against.

Read `specs/README.md` first: its "Rules for spec writers" are binding.

## Sources you should read for your area

- `original/src/S1kdTools.Cli.Original/Tools/<Tool>Tool.cs` and the Core files it uses
- `original/reference/tools/s1kd-<tool>/` — the upstream C, its manpage (`doc/*.1`), README, and any `xsl/` stylesheets
- `original/tests/S1kdTools.Tests.Original/<Tool>ToolTests.cs` — turn each test into a prose test scenario
- `original/todo.md` — known deviations, limits, decisions
- Run `s1kd-oracle` (or `dotnet /opt/s1kd-oracle/s1kd-original.dll`) to confirm what you write.

## What each spec file must contain

For a tool, `specs/tools/<tool>.md`:

1. **Purpose** — two or three sentences.
2. **Synopsis and options** — every short and long option, its argument, its effect,
   defaults, how repeated/combined options behave, and option-parsing quirks
   (bundled short flags, `-` for stdin, `--` handling, unknown-option behaviour).
   Include the exact `-h` output (capture it from the oracle).
3. **Inputs** — what files/stdin are read, how a CSDB object is recognised, how
   lists of files (`-l`) work, configuration files consulted (e.g. `.defaults`,
   `.dmtypes`, `.brexmap`, `.acronyms`) and how they are located.
4. **Behaviour** — the observable algorithm, in prose and tables, precise enough to
   reimplement: which elements/attributes are read and written (S1000D element names
   are fine — they are the vocabulary), ordering, sorting, formatting of numbers and
   dates, how issues of S1000D differ, error handling.
5. **Outputs** — stdout/stderr formats, exact message texts (with placeholders),
   files written and their names, XML serialisation details that affect parity
   (indentation, XML declaration, DOCTYPE, encoding, trailing newline).
6. **Exit codes** — a table: number, name, when.
7. **Built-in data and stylesheets** — for each embedded resource: if it is *data*
   (template, `.dmtypes`, `.uom` …) say which oracle option dumps it, or describe its
   structure; if it is an *XSLT stylesheet*, describe the transformation as rules in
   prose — never its text. If it is an S1000D-issued file, point to `specs/s1000d/`.
8. **Known deviations / bugs** of the original, and platform limits.
9. **Test scenarios** — a numbered list of concrete scenarios (input, command,
   expected result), derived from the original tests and from your own oracle runs.
   For the most important ones, capture a transcript under `specs/examples/<tool>/<n>-<name>/`:
   input files, `cmd` (the exact command line, run from that directory, using
   `s1kd` as the program name), and `expected.stdout`, `expected.stderr`,
   `expected.exit`, plus any expected output files under `expected-files/`. Use small
   inputs: copy them from `samples/datasets`, from the upstream test data, or write
   new ones. Generate the expected files by running the oracle.

For a library area, `specs/core/<area>.md`: purpose, the **public API signatures**
that consumers depend on (namespace, type, member, parameter and return types — no
bodies), the semantics of each member, invariants, error behaviour, and test
scenarios.

## Hard rules

- **No source code** of the original (C, C#, XSLT, XPath strings copied from code
  are code) and no copied comments. Describe; do not transcribe. S1000D element and
  attribute names, CLI option letters, and public API signatures are allowed.
  An XPath *you* write to explain which elements are affected is fine when it is the
  natural way to state a rule ("every `dmRef` inside `content`"), but do not lift
  expressions wholesale from the implementation.
- Program output (help, messages, generated XML) may be quoted exactly.
- Write only under `specs/`. Do not modify anything else.
- Be complete rather than brief: the clean room cannot ask the code, only you.
  Where behaviour is intricate, say so and give oracle commands that expose it.
- At the end, report: files written, anything you could not determine, and any
  behaviour you think the clean room will find hardest.
