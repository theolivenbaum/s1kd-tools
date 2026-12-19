# S1kdTools.Schemas

The official flat XML schemas of every S1000D issue hosted at s1000d.org — **2.3, 3.0, 4.0,
4.0.1, 4.1, 4.2, 5.0, 6 and 7** — embedded in a .NET assembly, with a provider that answers the
schema locations CSDB objects cite without going to the network:

```
http://www.s1000d.org/S1000D_7/xml_schema_flat/proced.xsd
```

`S1kdTools.Core` depends on this package and uses it by default: `s1kd validate` (and
`appcheck`, which runs it) validates objects that cite an S1000D schema URL against the
embedded schema, and the editing engine checks what it offers to insert against the object's
schema out of the box.

## Use

```csharp
using S1kdTools.Schemas;

IS1kdSchemaProvider schemas = S1000DSchemas.Default;
using Stream? xsd = schemas.Open(new Uri("http://www.s1000d.org/S1000D_4-2/xml_schema_flat/descript.xsd"));

IReadOnlyList<string> issues = S1000DSchemas.Issues;          // "2-3", "3-0", …, "6", "7"
IReadOnlyList<string> files  = S1000DSchemas.Default.Files("7"); // "appliccrossreftable.xsd", …
byte[]? bytes = S1000DSchemas.Default.GetBytes("7", "proced.xsd");
Uri url = S1000DSchemas.LocationOf("6", "crew.xsd");
bool ok = S1000DSchemas.TryParseLocation(url, out string issue, out string name);
string notices = S1000DSchemas.Notice;                         // NOTICE.md
```

- Locations: `http` or `https`, `www.s1000d.org` or `s1000d.org`; the `S1000D_<issue>` folder,
  `xml_schema_flat` and the file name are matched ignoring case. The schemas' relative imports
  (`xlink.xsd`, `rdf.xsd`, `dc.xsd`, `xml.xsd`) resolve against the citing URL and are answered
  the same way, and the `http://www.w3.org/2001/xml.xsd` import is answered with a local
  declaration of the `xml:` attributes. Anything else: `Open` returns null.
- `IS1kdSchemaProvider` (in `S1kdTools.Interfaces`) is one method, `Stream? Open(Uri)`, so a
  project's own schemas can be put in front: `SchemaProviders.Compose(mine, S1000DSchemas.Default)`
  in `S1kdTools.Core`, which also has providers over a file system or an `IResourceResolver`.
- Size: the 55 MB of XSD are packed per issue into one Brotli stream at build time (about 0.6 MB
  in the assembly). An issue is unpacked the first time one of its files is asked for and kept
  in memory (≈ 3–8.5 MB per issue); the provider is thread-safe.

## Licence

The code is MIT. **The schema files are not**: they are copyright ASD and the other S1000D
organisations (ASD, AIA, ATA e-Business Program — <https://s1000d.org>), distributed unchanged
with the copyright notices and limitations of liability they carry. The issue 2.3 and 3.0
schemas carry no notice and are attributed to the S1000D organisation as publisher. The full
text, per issue, is in `NOTICE.md` (the package's licence file) and at run time in
`S1000DSchemas.Notice`. In summary, for issues 4.0 to 5.0:

> Copyright (C) … by each of the following organizations: 1. AeroSpace and Defence Industries
> Associations of Europe - ASD. 2. Ministries of Defence of the member countries of ASD.
>
> Limitations of Liability: 1. This material is provided "As Is" and neither ASD nor any
> person who has contributed to the creation, revision or maintenance of the material makes
> any representations or warranties, express or implied, including but not limited to,
> warranties of merchantability or fitness for any particular purpose. 2. Neither ASD nor any
> person who has contributed to the creation, revision or maintenance of this material shall be
> liable for any direct, indirect, special or consequential damages or any other liability
> arising from any use of this material. 3. Revisions to this document may occur after its
> issuance. The user is responsible for determining if revisions to the material contained in
> this document have occurred and are applicable.

and for issues 6 and 7:

> Copyright © 2024 (issue 7: Copyright (C) 2026) by Aerospace, Security and Defence Industries
> Association of Europe - ASD. Publishers: Aerospace, Security and Defence Industries
> Association of Europe; Aerospace Industries Association of America; ATA e-Business Program.
> Limitations of Liability: (as above, with 'As Is'). The details for copyright can be found in
> the S1000D Specification.
