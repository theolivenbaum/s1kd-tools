#!/bin/bash
# capture.sh <example-dir>  (dirty side) : run the example's cmd with the oracle in a
# temp copy and store expected.stdout/.stderr/.exit, expected-files/ and expected.deleted.
set -u
ex=$(readlink -f "$1")
tmp=$(mktemp -d)
work=$(dirname "$ex")/.cap-$(basename "$ex"); rm -rf "$work"; mkdir -p "$work"
( cd "$ex" && tar cf - --exclude=expected.stdout --exclude=expected.stderr --exclude=expected.exit --exclude=expected-files --exclude=cmd --exclude=expected.deleted . ) | ( cd $work && tar xf - )
( cd $work && find . -type f -exec md5sum {} + | LC_ALL=C sort > $tmp/before )
cmd=$(cat "$ex/cmd")
( cd $work && s1kd(){ s1kd-oracle "$@"; }; export -f s1kd; bash -c "$cmd" > $tmp/out 2> $tmp/err < /dev/null; echo $? > $tmp/exit )
cp $tmp/out "$ex/expected.stdout"; cp $tmp/err "$ex/expected.stderr"; cp $tmp/exit "$ex/expected.exit"
( cd $work && find . -type f -exec md5sum {} + | LC_ALL=C sort > $tmp/after )
rm -rf "$ex/expected-files"
LC_ALL=C comm -13 $tmp/before $tmp/after | awk '{print $2}' | while read f; do mkdir -p "$ex/expected-files/$(dirname $f)"; cp -p "$work/$f" "$ex/expected-files/$f"; done
# deleted files
comm -23 <(awk "{print \$2}" $tmp/before | LC_ALL=C sort) <(awk "{print \$2}" $tmp/after | LC_ALL=C sort) > $tmp/deleted
if [ -s $tmp/deleted ]; then cp $tmp/deleted "$ex/expected.deleted"; else rm -f "$ex/expected.deleted"; fi
rm -rf "$tmp" "$work"
echo "== $(basename $ex): exit $(cat $ex/expected.exit)"
