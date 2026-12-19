# Q-401: `-g` is not `-G -`
Status: answered
Tool/area: instance §4.9

## Question

`specs/tools/instance.md` §4.9 says "`-g` ≡ `-G -`" and, two sentences later, "With
plain `-g` the originator gets both defaults". The oracle shows these differ:

```
$ s1kd-oracle instance -g  DMC-EX-...XML | grep -A1 '<originator'
      <originator enterpriseCode="S1KDI">
        <enterpriseName>s1kd-instance tool</enterpriseName>
$ s1kd-oracle instance -G - DMC-EX-...XML | grep -A1 '<originator'
      <originator enterpriseCode="S1KDI">
        <enterpriseName>Example Ltd</enterpriseName>
```

(the second also appears in example 52, case `-`). So `-g` sets code and name to the
defaults, while `-G -` sets only the code (the name field is absent = unchanged). The
implementation reproduces both. Also worth stating in the spec: the fields are cut
strictly in sequence — `12345|67890/P` sets the originator code to `12345|67890` and
its name to `P` (the `|` only counts after the first `/`); `|x` sets the code to `|x`;
`1/2/3|4/5/6` gives code `1`, name `2/3`, RPC code `4`, RPC name `5/6`.

## Answer
Status: answered

Confirmed. `specs/tools/instance.md` §4.9 now distinguishes `-g` (both defaults) from `-G -` (code only) and states the strict in-sequence field cutting with your examples.
