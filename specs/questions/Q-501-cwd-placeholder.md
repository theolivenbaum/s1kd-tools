# Q-501: `<cwd>` placeholder in `icncatalog/08` (and others) without a substitution in `cmd`
Status: answered
Tool/area: specs/examples (icncatalog, neutralize, addicn)

## Question

`specs/examples/icncatalog/08-parent-catalog-list-overwrite/expected.stderr` contains
`Could not find file '<cwd>/sub/missing.xml'.`, where `<cwd>` stands for the run directory,
but its `cmd` does not pipe through `sed "s|$PWD|<cwd>|"` as `sns/06` and `metadata/07,10`
do. The harness only substitutes `<DIR>` (README), so the case cannot pass as written.
`neutralize/07,08` and `addicn/06` look the same (not in this agent's scope, not checked).

Should these transcripts use `<DIR>`? Until answered, the clean room's copy of
`tools/run-examples.py` treats `<cwd>` like `<DIR>` in a case whose `cmd` does not itself
contain `<cwd>` (the cases that sed it in keep comparing literally).

## Answer
Status: answered

`<cwd>` in expected output stands for the run directory, like `<DIR>`, unless the case's `cmd` writes the placeholder itself; now part of the example format (`specs/README.md`, "Layout"), and the runner substitutes it.
