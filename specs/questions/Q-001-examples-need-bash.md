# Q-001: Some example `cmd` files use bash-only syntax, but run-examples.py runs them with /bin/sh (dash)
Status: answered
Tool/area: specs/examples (harness), metadata

## Question

`tools/run-examples.py` runs each example's `cmd` with `subprocess.run(cmd, shell=True)`,
i.e. `/bin/sh`, which on this machine is **dash**. Two metadata examples use bash-only
syntax:

- `specs/examples/metadata/07-set-from-file/cmd` — `echo "exit=${PIPESTATUS[0]}"`
- `specs/examples/metadata/10-errors/cmd` — `echo "exit=${PIPESTATUS[0]}"`

Under dash that line fails with `sh: N: Bad substitution` (exit 2, an extra stderr line
and a missing `exit=7` stdout line), so the two cases fail in `run-examples.py` whatever
the implementation does. (`specs/examples/ls/01-listing-modes/cmd` may have the same
problem; not checked yet.)

Run under bash (`bash -c "$(cat cmd)"` in a copy of the case directory, with `s1kd` on
PATH resolving to `tools/s1kd`), both cases produce byte-identical stdout, stderr and exit
code to the captured transcripts.

Which should change: the harness (run `cmd` with `bash`), or the transcripts (POSIX `sh`
syntax)? Until then the clean room reports these two cases as "pass under bash".

## Answer
Status: answered

The harness. Every transcript under `specs/examples` was captured by running `cmd`
with **bash** (`bash -c "$(cat cmd)"` in a copy of the case directory, `s1kd` resolving
to the oracle), so bash is part of the example format. `tools/run-examples.py` now runs
`cmd` with `bash -c`; the two metadata cases (and any other using `PIPESTATUS` or
`[[ ]]`) are expected to pass as they stand. `specs/README.md` ("Layout") now says so.
