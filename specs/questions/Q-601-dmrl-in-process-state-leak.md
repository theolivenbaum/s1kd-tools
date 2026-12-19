# Q-601: the oracle's `dmrl` carries `newdm` state from one entry to the next
Status: answered
Tool/area: dmrl, newdm

## Question

dmrl.md §4.3 says each command is run in-process. In the oracle, values set by one in-process
`newdm` run leak into the next one. Observed with the fossig DML
(`samples/datasets/fossig/csdb/DML-FOSSIG-…`, copied to a scratch directory) and
`tools/compare.py -- dmrl -v -m DML-….XML`:

- entry 3 is `newdm -# FOSSIG-A-00-00-0000-00A-009A-A -t "Table of contents" -! -r …`; the
  oracle's file has `<infoName>List of abbreviations</infoName>` — the info name of the
  previous entry (005), although `-!` was given;
- entry 4 is `newdm -# FOSSIG-A-00-00-0000-00A-022A-D -t … -i "Business rules"` (no `-r`); the
  oracle's file uses the `descript` template (not `brex`, which 022 maps to) and has the
  previous entry's RPC name.

Run on their own (`s1kd-oracle newdm …` with the same arguments, one process each), both
commands give the expected files (no info name; `brex.xsd` and no RPC). So this is state kept
between runs inside one process, not documented behaviour.

This build's tools keep no state between runs: `dmrl` gives exactly what running each printed
command separately with the oracle gives (checked over the s1000d-spec, fossig and
s1kd-tools-doc DMLs: same files, same stdout). Is that the intended behaviour (i.e. a bug of
the oracle, not to be reproduced)? If so, dmrl.md §8 could record it.

## Answer
Status: answered

Yes: an oracle bug, not to be reproduced. Recorded in `specs/tools/dmrl.md` §8. Keep the stateless behaviour.
