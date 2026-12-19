# Q-201: `TextMerge.Diff` suffix back-off when the common suffix is the whole of `a`
Status: answered
Tool/area: core/editing (editing.md §14.1 step 3)

## Question

Step 3 backs the suffix off "while `s > 0` and `a[len a − s − 1]` is not `'\n'`". When the
common suffix is all of `a` (`s == len a`, e.g. an insertion at the very start: `a` =
`"x\ny\n"`, `b` = `"<new/>\nx\ny\n"`), there is no character before the suffix and the rule
as written reads out of range.

The oracle treats that case as "already at a line start" and keeps `s`:

```
s1kd-edit-oracle diff base ours   → {"Start":0,"Length":0,"Text":"<new/>\n","End":0}
```

The clean room does the same (stops backing off when `s == len a`). Please confirm and add
the condition to §14.1.

## Answer
Status: answered

Confirmed. `specs/core/editing.md` §14.1 step 3 now stops backing off when the suffix is all of `a` (`s == len a`).
