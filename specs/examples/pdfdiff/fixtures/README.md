# FO fixtures for the pdfdiff / pdfdump examples

Hand-written XSL-FO inputs (data, written for this spec). Each example directory holds the
PDF already rendered from one of these, so the examples do not depend on re-rendering. To
reproduce a PDF:

    s1kd render -F -o base.pdf base.fo

| fixture | what it is |
|---|---|
| `base.fo` | A4, `margin="20mm"`, serif; a 10pt block `Heading (page 1)` then a 10pt paragraph (NATO alphabet, wraps over 3 lines). 1 page. |
| `base-copy.fo` | identical to `base.fo` (renders to a separately produced but equivalent PDF). |
| `size12.fo` | as base, both blocks at 12pt. |
| `margin30.fo` | as base, `margin="30mm"`. |
| `pad40.fo` | as base, the paragraph has `space-before="40pt"` (pushes it 40pt down). |
| `rule.fo` | as base, the paragraph has a 1pt solid `border-after`. |
| `shade.fo` | as base, the paragraph has `background-color="#dddddd"`. |
| `extraline.fo` | as base plus a third block, 14pt bold, `Kilo Lima Mike`. |
| `pages2.fo`, `pages3.fo` | base repeated as 2 / 3 page-sequences (`Heading (page N)`). |
| `base-p2.fo`, `size12p2.fo` | 2 pages at 10pt / 12pt. |
| `letter.fo` | as base on 8.5in x 11in (US Letter). |
| `blank.fo` | one A4 page with an empty block (no marks at all). |
| `columns.fo` | a fixed 2-column table (70mm + 70mm), one row: `LeftCell`, `RightCell`, 10pt. |

The demo PDFs (`reference.pdf`, `baseline.pdf`, `improved.pdf`) are the
`samples/datasets/pdfdiff-demo` data module rendered with each of its three stylesheets:

    s1kd render -s samples/datasets/pdfdiff-demo/stylesheets/reference.xsl -o reference.pdf \
        samples/datasets/pdfdiff-demo/csdb/DMC-S1KDPDF-A-00-00-00-00A-040A-D_EN-CA.XML
