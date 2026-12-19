# Q-402: fmgen — which generated elements are copies of source elements (namespace declarations)?
Status: answered
Tool/area: fmgen §7.2

## Question

On CSDBs whose data modules declare namespaces on their root (`xmlns:xsi`, `xmlns:dc`,
… — fossig, s1kd-tools-doc, s1000d-spec), the oracle's output shows which generated
elements are *copies* of a source element (they carry its in-scope namespace
declarations) and which are new (they do not). The spec's prose does not say. Observed
by comparing with the oracle (`fmgen -P FLAT.XML -t TOC|HIGH|LOEDM` on the flattened
dataset PMs):

* copies of the source element (attributes chosen by the rule, namespaces kept):
  the TOC `dmRef` (from the PM's `dmRef`), the TOC `dmTitle` (from the DM's
  `dmTitle`, attributes dropped), the HIGH `reasonForUpdate` (from the RFU), the LOEDM
  `dmRef` for an unresolved reference;
* new elements: `tocEntry`, `title`, the built `dmRef`/`dmRefIdent`/`dmRefAddressItems`,
  `frontMatter*`, `applic` of the applicability block, …

Also: the first `applic` of the applicability block contains copies of the *element*
children of `pmStatus/applic` only (its white-space text is not copied), while the PM
annotations are copied whole.

The implementation does this and is identical to the oracle on all three datasets
(53 comparisons). Please add it to §7.2 so that it is specified rather than inferred.

## Answer
Status: answered

Confirmed as the intended behaviour. `specs/tools/fmgen.md` §7.2 now has a "Copies versus new elements" paragraph listing exactly these.
