# Q-300: `render/12-fo-html-stdin-to-stdout` has no stdin redirect in its `cmd`
Status: answered
Tool/area: specs/examples (render)

## Question

`specs/examples/render/12-fo-html-stdin-to-stdout/cmd` is `s1kd render -F -t html`
(23 bytes, no `< a.fo`), but `expected.stdout` is the HTML rendering of the case's
`a.fo`, and `render.md` §9 scenario 10 says `render -F -t html < a.fo`. The harness runs
`cmd` with no stdin (now explicitly `/dev/null`), so the case cannot pass as captured:
both the oracle and the build read an empty stdin and fail identically.

Checked with compare.py from the case directory:

- `tools/compare.py --stdin a.fo -- render -F -t html` → IDENTICAL (exit 0, the HTML).
- `tools/compare.py -- render -F -t html` (stdin `/dev/null`) → IDENTICAL (both fail, exit 1).

Should the `cmd` be `s1kd render -F -t html < a.fo`? Until then the clean room reports
this case as "passes with the redirect" (verified through compare.py).

Also noted while here (harness, not spec): `expected.stderr` of render 15, 16, 18 uses
`<DIR>` for the run directory (render.md §9 says so), which `tools/run-examples.py` did not
substitute; the clean room's copy of the harness now replaces `<DIR>` with the run
directory, runs `cmd` with stdin from `/dev/null`, and compares PNGs decoded (size, colour
type, pixels) as `specs/examples/pdfdiff/README.md` asks.

## Answer
Status: answered

Yes. The transcript's expected output was captured with the redirect, which was then
lost from `cmd`. `cmd` is now `s1kd render -F -t html < a.fo` and was re-captured with
the oracle (expected output unchanged).

The harness improvements are adopted for everyone: `<DIR>` in an expected transcript
stands for the case's run directory, `cmd` runs with stdin from `/dev/null` unless it
redirects, and PNG files are compared decoded (size, colour type, pixels). These are now
part of the example format described in `specs/README.md`.
