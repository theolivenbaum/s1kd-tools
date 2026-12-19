#!/bin/sh
# Unpack a clone of the private curiosity-ai/s1kd-specs repository for use by tools and tests.
#   unpack-specs.sh [SPECS_CLONE] [DEST]
# SPECS_CLONE defaults to $S1KD_SPECS or /home/user/s1kd-specs; DEST to
# <SPECS_CLONE>/.unpacked. Every zip (nested ones too) is extracted next to itself
# (zip-slip safe), issues 4.2-7 in full; each specification PDF is converted to text
# (pdftotext, from poppler-utils) under DEST/text/S1000D_Issue_<issue>.txt.
# Idempotent: an existing DEST is left alone unless --force is given.
set -e
SPECS=${1:-${S1KD_SPECS:-/home/user/s1kd-specs}}
DEST=${2:-$SPECS/.unpacked}
[ -d "$SPECS/issue-7" ] || { echo "no s1kd-specs clone at $SPECS" >&2; exit 2; }
if [ -d "$DEST/text" ] && [ "$3" != "--force" ]; then echo "already unpacked: $DEST"; exit 0; fi
command -v pdftotext >/dev/null || apt-get install -y -qq poppler-utils >/dev/null 2>&1 || true
rm -rf "$DEST"; mkdir -p "$DEST/text"
for i in 4.2 5.0 6 7; do cp -r "$SPECS/issue-$i" "$DEST/issue-$i"; done
python3 -I - "$DEST" <<'PY'
import pathlib, sys, zipfile
root = pathlib.Path(sys.argv[1])
for _ in range(3):
    for z in list(root.rglob('*.zip')):
        out = z.with_suffix('').resolve(); out.mkdir(exist_ok=True)
        zf = zipfile.ZipFile(z)
        for i in zf.infolist():
            if i.is_dir() or '..' in i.filename.split('/'):
                continue
            t = (out / i.filename).resolve()
            assert out in t.parents, i.filename
            t.parent.mkdir(parents=True, exist_ok=True)
            t.write_bytes(zf.read(i))
        z.unlink()
PY
if command -v pdftotext >/dev/null; then
  find "$DEST" -iname '*.pdf' -size +10M | while read -r f; do
    i=$(echo "$f" | sed -n 's#.*/issue-\([0-9.]*\)/.*#\1#p')
    pdftotext -layout "$f" "$DEST/text/S1000D_Issue_$i.txt"
  done
fi
echo "unpacked to $DEST"
