# S1kdTools.Schemas — licence and notices

This package has two parts with different terms.

## 1. The code — MIT

The assembly's code (`S1000DSchemas` and the build step that packs the schemas) is
Copyright (c) S1kdTools contributors and is licensed under the MIT licence:

> Permission is hereby granted, free of charge, to any person obtaining a copy of this
> software and associated documentation files (the "Software"), to deal in the Software
> without restriction, including without limitation the rights to use, copy, modify, merge,
> publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons
> to whom the Software is furnished to do so, subject to the following conditions:
>
> The above copyright notice and this permission notice shall be included in all copies or
> substantial portions of the Software.
>
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
> INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
> PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE
> FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
> OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
> DEALINGS IN THE SOFTWARE.

The MIT licence does **not** apply to the schema files.

## 2. The S1000D schema files — © ASD and the S1000D organisations

The embedded XML schema files (`schemas/S1000D_<issue>/xml_schema_flat/*.xsd` in the source
repository) are the official flat schemas of S1000D, *International specification for
technical publications using a common source database*, as published at
`http://www.s1000d.org/S1000D_<issue>/xml_schema_flat/` by the S1000D organisation — ASD
(AeroSpace and Defence Industries Association of Europe), AIA (Aerospace Industries
Association of America) and the ATA e-Business Program (A4A) — see <https://s1000d.org>. They
are included byte for byte; this package does not modify them.

The S1000D organisation offers the schemas free of charge but publishes no separate
redistribution terms. Each schema carries its copyright notice and limitations of liability
in its `xs:annotation`; they are reproduced below verbatim (only the indentation is removed),
per issue and, where the files of one issue differ, per group of files. The issue 2.3 and 3.0
schemas carry no notice: they are attributed to the S1000D organisation as their publisher
(<https://s1000d.org>). The `xlink.xsd` and `xml.xsd` files that issues 6 and 7 include without
an S1000D notice are the W3C's schemas for the XLink and XML namespaces, as the S1000D
organisation distributes them with those issues. The `http://www.w3.org/2001/xml.xsd` import is
answered with a short declaration of the `xml:` attributes written for this package (MIT).

### Issue 2.3 (`S1000D_2-3/xml_schema_flat/`)

No copyright notice in: `brex.xsd`, `comment.xsd`, `container.xsd`, `crew.xsd`, `dc.xsd`, `ddn.xsd`, `descript.xsd`, `dml.xsd`, `fault.xsd`, `ipd.xsd`, `pm.xsd`, `prdcrossreftable.xsd`, `proced.xsd`, `process.xsd`, `rdf.xsd`, `schedul.xsd`, `techcondcrossreftable.xsd`, `techrep.xsd`, `wrngdata.xsd`, `wrngflds.xsd`, `xcf.xsd`, `xlink.xsd`.

### Issue 3.0 (`S1000D_3-0/xml_schema_flat/`)

No copyright notice in: `appliccrossreftable.xsd`, `brex.xsd`, `comment.xsd`, `condcrossreftable.xsd`, `container.xsd`, `crew.xsd`, `dc.xsd`, `ddn.xsd`, `descript.xsd`, `dml.xsd`, `fault.xsd`, `ipd.xsd`, `pm.xsd`, `prdcrossreftable.xsd`, `proced.xsd`, `process.xsd`, `rdf.xsd`, `schedul.xsd`, `techrep.xsd`, `wrngdata.xsd`, `wrngflds.xsd`, `xcf.xsd`, `xlink.xsd`.

### Issue 4.0 (`S1000D_4-0/xml_schema_flat/`)

In every other file (26):

```text
Copyright:
Copyright (C) 2008 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

No copyright notice in: `notations.xsd`.

### Issue 4.0.1 (`S1000D_4-0-1/xml_schema_flat/`)

In every other file (26):

```text
Copyright:
Copyright (C) 2008 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

No copyright notice in: `notations.xsd`.

### Issue 4.1 (`S1000D_4-1/xml_schema_flat/`)

In every other file (25):

```text
Copyright:
Copyright (C) 2012 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

In `dc.xsd`, `rdf.xsd`, `xcf.xsd`, `xlink.xsd`:

```text
Copyright:
Copyright (C) 2011 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

In `frontmatter.xsd`:

```text
Copyright:
Copyright (C) 2010 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

### Issue 4.2 (`S1000D_4-2/xml_schema_flat/`)

In every file:

```text
Copyright:
Copyright (C) 1989, 2004, 2005, 2007, 2008, 2009, 2011, 2012, 2016 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

### Issue 5.0 (`S1000D_5-0/xml_schema_flat/`)

In every file:

```text
Copyright:
Copyright (C) 1989, 2004, 2005, 2007, 2008, 2009, 2011, 2012, 2016, 2017, 2018, 2019 by each of the following organizations:
1.  AeroSpace and Defence Industries Associations of Europe - ASD.
2.  Ministries of Defence of the member countries of ASD.

Limitations of Liability:

1.  This material is provided "As Is" and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance.  The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.
```

### Issue 6 (`S1000D_6/xml_schema_flat/`)

In every other file (32):

```text
Copyright © 2024 by Aerospace, Security and Defence Industries Association of Europe - ASD

Publishers:
Aerospace, Security and Defence Industries Association of Europe
Aerospace Industries Association of America
ATA e-Business Program

Limitations of Liability:
1.  This material is provided 'As Is' and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance. The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.

The details for copyright can be found in the S1000D Specification.
```

No copyright notice in: `xml.xsd`.

### Issue 7 (`S1000D_7/xml_schema_flat/`)

In every other file (31):

```text
Copyright (C) 2026 by Aerospace, Security and Defence Industries Association of Europe - ASD

Publishers:
1) Aerospace, Security and Defence Industries Association of Europe
2) Aerospace Industries Association of America
3) ATA e-Business Program

Limitations of Liability:
1.  This material is provided 'As Is' and neither ASD nor any person who has contributed to the creation, revision or maintenance of the material makes any representations or warranties, express or implied, including but not limited to, warranties of merchantability or fitness for any particular purpose.
2.  Neither ASD nor any person who has contributed to the creation, revision or maintenance of this material shall be liable for any direct, indirect, special or consequential damages or any other liability arising from any use of this material.
3.  Revisions to this document may occur after its issuance. The user is responsible for determining if revisions to the material contained in this document have occurred and are applicable.

The details for copyright can be found in the S1000D Specification.
```

No copyright notice in: `xlink.xsd`, `xml.xsd`.

