# Editing examples

Captured from the original implementation's library (there is no editing sub-command
in `s1kd-oracle`, so these files *are* the oracle for `specs/core/editing.md`). All
JSON is written with `S1kdTools.Editing.EditJson.Options` plus indentation, so non-ASCII
characters appear as `\uXXXX` escapes; compare JSON **as values**, not as text.

| folder | what each case holds | how it was produced |
|---|---|---|
| `projection/NN-name/` | `input.xml`; `projection.xml` — the raw output of the default editing stylesheet (`EditProjection.Transform`), byte-exact (attribute order within an element is not significant); `model.json` — `EditSession.Parse(input).Model` (projected **and decorated**: `insertSiblings`/`insertChildren` filled); `normalized.xml` — `EditSession.Parse(input).Xml` | default profile |
| `commands/NN-name/` | `input.xml`, `commands.json` (a JSON array of `EditCommand`), `label.txt` (`EditSession.Label(commands)`), and either `expected.xml` (`session.Xml` after `session.Apply(commands)`) or `expected.error` (`FullExceptionTypeName: message` of what `Apply` threw; the session is then unchanged). A few also have `model-after.json` (the model after the edit) | `EditSession.Parse(input)` then `Apply(commands)` |
| `palette/catalogue.json` | `EditPalette.Build()` — the whole default catalogue | |
| `palette/NN-name/` | `input.xml`, `offered.json` = `EditPalette.Build(EditSession.Parse(input).Model)` | |
| `session/01-history/` | `input.xml`, command files, `script.txt` (one step per line: `apply:<file>`, `undo`, `redo`, `setxml:<file>`), `transcript.txt`: after each step, `undo=<UndoDepth>/<UndoLabel or null> redo=<RedoDepth>/<RedoLabel or null> rev=<EditRevision.Of(session.Xml)>`; `undo`/`redo` steps first print their boolean result; a step that threw prints `<step> !! <ExceptionTypeShortName>: <message>` before its state line | |
| `merge/NN-name/` | `base.txt`, `ours.txt`, `theirs.txt`; `hunks-ours.jsonl` / `hunks-theirs.jsonl` = `TextMerge.Diff(base, ours/theirs)`, one hunk per line as `{"Start","Length","Text","End"}`; `textmerge.txt` (merged) or `textmerge.error` (`CONFLICT` when `TryMerge` returned false, otherwise the exception it threw); `rebase-merge.txt` or `rebase-merge.error` = `EditRebase.Merge(base, ours, theirs)` | files hold no trailing newline unless the text has one |
| `house/NN-name/` | a house stylesheet on disk (`house.xsl` + what it imports), `input.xml`, `projection.xml` and `model.json` projected with `new EditProfile(EditStylesheet.FromFile("house.xsl"))`, and `default-projection.xml` for contrast | |
| `revision/` | `strings.tsv`: `EditRevision.Of(s)` and the octal dump of `s`; `procedure-fixture.txt`: the revision of `projection/01-procedure-fixture/input.xml` and of its `normalized.xml` | |

Notable cases:

* `projection/02-descript-inline-probe` — every run kind (text whitespace restoration,
  comments splitting text, each atomic element, styled elements), levelledPara
  numbering, figures/tables numbering, lists, entries as text vs container, graphics,
  fall-through field/unknown/dropped.
* `projection/04-unknown-containers` — the "Another(element, kind)" rule.
* `projection/05-namespaced-elements` — prefixed names in paths and headings.
* `projection/17-publication-module`, `18-dml` — title taken from a referenced DM
  (known bug B2), `dmRef` falling through outside `refs`.
* `commands/08-settext-strips-attributes-bug` — known bug B1.
* `merge/11-…-bug`, `merge/18-delete-vs-edit-same-line` — known bugs B3, B4.
