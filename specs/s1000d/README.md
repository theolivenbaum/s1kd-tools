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

Every issue of the specification, 1.7 to 7, as the S1000D organisation distributes it
(specification documents, schema and DTD packages, data dictionaries, default BREX,
example SNS, bike sample data, business-rule templates, functionality matrices,
patches), is kept in a separate **private** repository, not in this one:

- <https://github.com/curiosity-ai/s1kd-specs> — one folder per issue
  (`issue-1.7/` … `issue-7/`), stored unpacked, with the text of every PDF extracted and
  each issue's specification text in `text/S1000D_Issue_<issue>.txt`; index in its README.

The material is copyright the S1000D organisation and free from the user portal,
<https://users.s1000d.org/> (registration required); its redistribution terms are not
published, so it stays private and out of this repository.

For the clean room, `tools/cleanroom/setup.sh` copies a local clone of that repository
(default `/home/user/s1kd-specs`, override with `S1KD_SPECS`) into the clean workspace
as `specs/s1000d/spec/`, which is not committed there either:

```
specs/s1000d/spec/issue-<issue>/…              e.g. specs/s1000d/spec/issue-7/S1000D Issue 7.pdf
specs/s1000d/spec/text/S1000D_Issue_<issue>.txt  the specification as searchable text
```

The Issue 4.2 specification CSDB (above) remains the easiest one to search, since its
data modules are plain XML.

## Finding a topic in the specification CSDB

Search the data module titles, for example:

```
grep -l "<techName>.*Applicability" ../../samples/datasets/s1000d-spec/csdb/DMC-*.XML
grep -ho "<infoName>[^<]*" ../../samples/datasets/s1000d-spec/csdb/DMC-*.XML | sort | uniq -c
```
