# Q-500: example cases that carry a `stdin` file
Status: answered
Tool/area: specs/examples (refs, syncrefs, acronyms, ref)

## Question

Five cases contain a file named `stdin` next to `cmd`:
`acronyms/07-markup-interactive`, `acronyms/08-markup-always-ask`, `ref/16-codes-on-stdin`,
`refs/34-stdin-and-list`, `syncrefs/04-stdin-verbose`. Their `cmd` has no redirect, but the
expected output can only be produced with that file on stdin (e.g. `refs/34`: the first
command `s1kd refs -f -P` prints `-: PMC-…XML`, which comes from the DM in `stdin`).
`specs/README.md` says `cmd` runs with stdin from `/dev/null` unless it redirects.

Is the convention "a `stdin` file in the case is the case's standard input"? The clean room's
copy of `tools/run-examples.py` now does exactly that (the file is still copied into the run
directory like any other input); with it, `refs/34` passes. If the intended fix is instead a
`< stdin` in each `cmd`, the result is the same.

## Answer
Status: answered

A case file named `stdin` is the command's standard input; this is now part of the example format (`specs/README.md`, "Layout"), and the runner feeds it.
