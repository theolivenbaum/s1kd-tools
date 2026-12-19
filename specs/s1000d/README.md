# Official S1000D material

S1000D ("International specification for technical publications using a common
source database") is published by ASD, AIA and A4A at <https://s1000d.org/>. This
folder gathers what the reimplementation needs from it.

## What is here

| path | what | source |
|---|---|---|
| `schemas/<issue>/xml_schema_flat/*.xsd` | the flat XML schemas of every hosted issue (2.3, 3.0, 4.0, 4.0.1, 4.1, 4.2, 5.0, 6, 7) | `http://www.s1000d.org/S1000D_<issue>/xml_schema_flat/` — the same URLs CSDB objects cite in `xsi:noNamespaceSchemaLocation` |
| `schemas/<issue>/ent/`, `notations/` | ISO entity sets and notations, where published | same host |
| `default-brex/DMC-S1000D-?-04-10-0301-00A-022A-D_*.XML` | the S1000D-issued **default BREX data modules**, one per issue (A = 2.x, D = 3.0, E = 4.0/4.1, F = 4.1/4.2, G = 5.0, H = 6, J = 7), plus the older AECMA one (`DMC-AE-A-…`) | issued by the S1000D organisation with each issue of the specification |
| `../../samples/datasets/s1000d-spec/csdb/` | **the S1000D specification itself (Issue 4.2), authored as a CSDB** — ~330 data modules covering every chapter, including the information-set and business-rule chapters | <https://github.com/kibook/S1000D> (see that dataset's README for its licence caveats) |

`schemas/` is not committed (56 MB, and the site states no redistribution terms);
recreate it with:

```
specs/s1000d/fetch-schemas.sh
```

The issue → default-BREX mapping and which schema an object uses are part of the
tool specs (`specs/core/`); the files here are the data those rules point to.

## The specification document

The current issues of the specification (PDF and S1000D-format downloads) are free,
but are served from the **user portal**, <https://users.s1000d.org/> (`ProductList.aspx`),
which requires a free registration. They have not been downloaded automatically. To
make them available to the clean room, register, download, and place them under:

```
specs/s1000d/spec/<issue>/        e.g. specs/s1000d/spec/6/S1000D_Issue_6.pdf
```

Until then, the Issue 4.2 specification CSDB above is the readable reference: its
data modules are plain XML and can be searched directly (see below).

## Finding a topic in the specification CSDB

Search the data module titles, for example:

```
grep -l "<techName>.*Applicability" ../../samples/datasets/s1000d-spec/csdb/DMC-*.XML
grep -ho "<infoName>[^<]*" ../../samples/datasets/s1000d-spec/csdb/DMC-*.XML | sort | uniq -c
```
