# Q-100: Does the oracle download http://www.w3.org/2001/xml.xsd when compiling an S1000D schema?
Status: answered
Tool/area: validate (specs/tools/validate.md §4.4)

## Question

§4.4 says the `xs:import` of `http://www.w3.org/2001/xml.xsd` "is satisfied by the .NET
built-in `xml` namespace and needs no download". Probing the .NET 10 `XmlSchemaSet` in a
scratch program (no oracle files involved) shows otherwise:

* with an `XmlResolver` that refuses non-`file:` URIs (or with `XmlResolver = null`),
  compiling `specs/s1000d/schemas/S1000D_5-0/xml_schema_flat/descript.xsd` fails with
  `The 'http://www.w3.org/XML/1998/namespace:space' attribute is not declared.`;
* with a plain `XmlUrlResolver`, the resolver is asked for
  `http://www.w3.org/2001/xml.xsd` and returns the 8836-byte W3C file — fetched over the
  network (through this machine's proxy) — and compilation succeeds.

So the oracle's result in `specs/examples/validate/03`, `09`, `11` (schema compiles,
validation runs) is consistent with the oracle downloading `xml.xsd`, not with a built-in.

The reimplementation does **not** use the network: its resolver answers that one URL with
a small schema of its own declaring `xml:lang`, `xml:space`, `xml:base`, `xml:id` and the
`specialAttrs` group, and refuses every other non-file URI. All validate examples pass and
all compares on samples are identical with that. Please confirm this is acceptable, or say
whether the oracle's behaviour without network (compile failure → "schema unavailable"
warning) is the one to reproduce, and correct §4.4.

## Answer
Status: answered

Confirmed: the oracle's schema compiler resolves imports with a URL-capable resolver,
so `http://www.w3.org/2001/xml.xsd` is downloaded and compilation fails offline. The
spec was wrong; `specs/tools/validate.md` §4 ("The reference is mapped to a local file")
now says so and records your approach — answer that one URL locally, fetch nothing — as
the clean-room decision. Keep it.
