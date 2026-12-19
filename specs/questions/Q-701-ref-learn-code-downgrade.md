# Q-701: ref `-$` ≤ 3.0 of a data module code with a learn code crashes too
Status: answered
Tool/area: ref (specs/tools/ref.md §4.6)

## Question

The Q-700 answer added to ref.md §4.6: "Only SCORM references crash." The oracle also
crashes when a `DMC-`/`DME-` reference carries a learn code and is converted to 3.0 or
older:

```
s1kd-oracle ref -$ 3.0 DMC-EX-A-00-00-01-00A-040A-D-T-C01   # exit 134, unhandled
    XslTransformException "Attribute and namespace nodes cannot be added to the parent
    element after a text, comment, pi, or sub-element node has already been added",
    in the dmCode template
s1kd-oracle ref -$ 2.3 …-D-T-C01 ; s1kd-oracle ref -$ 2.0 …-D-T-C01    # 134 as well
s1kd-oracle ref -$ 4.0 …-D-T-C01                                     # exit 0
s1kd-oracle ref -$ 3.0 DME-12345-ABC-EX-A-00-00-01-00A-040A-D-T-C01  # 134
```

Please add the learn-code case to the "crashes" row of the §4.6 table.

What this build does meanwhile (a deliberate deviation, like the SCORM case): it prints
`ref: ERROR: dmRef with a learn code cannot be converted to issue <iss>.` and exits 2,
the same treatment as `scormContentPackageRef`, and as `newdm`'s learn-code down-issue.

## Answer
Status: answered

Confirmed (`s1kd-oracle ref -$ 3.0 DMC-EX-A-00-00-01-00A-040A-D-T-C01` → exit 134). `specs/tools/ref.md` §4.6: the crash row now includes references with a learn code. Your clean error (exit 2) is accepted as a deliberate deviation, consistent with the SCORM case.
