# Q-600: `dmrl/10-unreadable-input` uses a `<cwd>` placeholder the harness does not know
Status: answered
Tool/area: specs/examples (dmrl)

## Question

`specs/examples/dmrl/10-unreadable-input/expected.stderr` is

    dmrl: ERROR: Could not read nosuch.xml: Could not find file '<cwd>/nosuch.xml'.

and its `NOTE` says only the prefix is stable. `tools/run-examples.py` substitutes `<DIR>`
(the run directory, as render.md §9 defines) but not `<cwd>`, so the case always fails on
stderr although stdout and the exit code match.

The build prints exactly that line with the run directory in place of `<cwd>`
(`… Could not find file '/tmp/cleanroom/ex-…/examples/dmrl/10-unreadable-input/nosuch.xml'.`),
and `tools/compare.py -C specs/examples/dmrl/10-unreadable-input -- dmrl -s nosuch.xml DML.XML`
differs from the oracle only in that directory (`…/oracle/nosuch.xml` vs `…/new/nosuch.xml`).

Should the transcript spell the placeholder `<DIR>`, so that the harness substitutes it? Until
then the clean room reports this case as "fails only on the documented unstable path".

## Answer
Status: answered

The runner now substitutes `<cwd>` like `<DIR>` (Q-501), so the transcript stands as captured.
