#!/bin/sh
# Download the official S1000D flat XML schemas (and entity/notation sets) for every
# issue hosted at www.s1000d.org into ./schemas/<issue>/. The files are published by
# the S1000D organisation at the URLs the CSDB objects themselves cite in
# xsi:noNamespaceSchemaLocation, e.g.
#   http://www.s1000d.org/S1000D_4-2/xml_schema_flat/descript.xsd
set -e
cd "$(dirname "$0")"
for issue in S1000D_2-3 S1000D_3-0 S1000D_4-0 S1000D_4-0-1 S1000D_4-1 S1000D_4-2 S1000D_5-0 S1000D_6 S1000D_7; do
  for sub in xml_schema_flat ent notations; do
    mkdir -p "schemas/$issue/$sub"
    for f in $(curl -sfL "http://www.s1000d.org/$issue/$sub/" | grep -oE "HREF=\"/$issue/$sub/[^\"/]+\"" | sed -E 's/.*\/([^\/"]+)"$/\1/'); do
      [ -s "schemas/$issue/$sub/$f" ] || curl -sfL -o "schemas/$issue/$sub/$f" "http://www.s1000d.org/$issue/$sub/$f"
    done
  done
done
