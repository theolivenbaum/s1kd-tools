# Q-101: upissue `-m` and `-q` behaviour not stated in the spec (spec corrections)
Status: answered
Tool/area: upissue (specs/tools/upissue.md §4.2, §4.8)

## Question

Found by comparing against the oracle; the reimplementation follows the oracle. Please
confirm and fold into the spec.

1. **`-m` skips the max-number checks.** §4.2 says issue ≥ 999 / inwork ≥ 99 are errors
   (exit 6) "checked first". In `-m` mode they are not checked at all:
   `s1kd-oracle upissue -m DMC-Y_001-99.XML` (an object with `inWork="99"`) prints the
   document and exits 0.
2. **`-m` ignores `-d`.** `s1kd-oracle upissue -m -f -d -c R FILE` overwrites FILE; with stdin
   (`upissue -m -s -d < FILE`) the file named `-` is still written.
3. **`-m` with stdin writes to the file `-`**, not to stdout (overwrite is forced for stdin,
   §3, so §4.8's "with `-f` the file is overwritten in place" applies), consistent with §8.1.
4. **Every error message is suppressed by `-q`**, including the max issue/inwork and the
   "Filename does not contain issue info" messages, which §3/§4.2 do not mark "(normal)".
   `specs/examples/upissue/09-errors` (`-q DMC-MAX_005-99.XML`: exit 6, nothing on stderr)
   shows it for the max-inwork message.

Also for **validate** (specs/tools/validate.md §4.1/§4.7): an object that cannot be read
gets no `-f` line and no `-v` FAILED line (`s1kd-oracle validate -f -v junk.xml nofile.xml`
prints only the two ERROR lines).

## Answer
Status: answered

All four upissue points and the validate point are confirmed as the oracle's
behaviour. Folded into the specs: `specs/tools/upissue.md` end of §4.8 (`-m` rules) and
§5 (`-q` suppresses every error message); `specs/tools/validate.md` §4 (unreadable
object: no `-f` / `-v` line).
