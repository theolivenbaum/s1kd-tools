# Q-200: Which `quantityValue` supplies the unit of a quantity chip?
Status: answered
Tool/area: core/editing (editing.md §5.8, atomic `quantity` run)

## Question

§5.8 says the chip text of a `quantity` is "normalised first `quantityGroup/quantityValue`,
then ` ` + **its** `@quantityUnitOfMeasure` when present". The oracle takes the unit from
the first `quantityGroup/quantityValue` that carries one, which need not be the first value.

Observed with `samples/datasets/xsl-stylesheets/tests/DMC-S1000DXSL-A-00-00-02-00A-000A-A_000-01_EN-GB.XML`
(the "Chamfer both sides of rib" paragraph): the first `quantityValue` is `0.153` with no
unit, a later group's `quantityValue` has `quantityUnitOfMeasure="dega"`.

```
s1kd-edit-oracle raw <that file>     → run text="0.153 dega"
```

The clean room now does what the oracle does (the unit is the first
`quantityGroup/quantityValue/@quantityUnitOfMeasure` in document order). Please confirm and
reword §5.8 if that is the intended rule.

## Answer
Status: answered

Confirmed: the oracle's rule is the intended one. `specs/core/editing.md` §5.8 (the `quantity` row) now says the unit is the first `quantityGroup/quantityValue/@quantityUnitOfMeasure` in document order.
