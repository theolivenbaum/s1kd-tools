#!/bin/sh
# (Re)create the clean-room environment on this machine:
#   1. the oracle: the original CLI, compiled, at /opt/s1kd-oracle + /usr/local/bin/s1kd-oracle
#   2. the clean workspace at $CLEANROOM (default /home/user/cleanroom): a fresh git
#      repository holding only specs/, the MIT projects, sample data, user docs, and
#      whatever reimplementation code this repository already has.
# Run from the dirty side. Safe to re-run: an existing workspace is left alone
# unless --force is given.
set -e
REPO=$(cd "$(dirname "$0")/../.." && pwd)
CLEAN=${CLEANROOM:-/home/user/cleanroom}

if [ ! -f /opt/s1kd-oracle/s1kd-original.dll ] || [ "$1" = "--force" ]; then
  dotnet publish "$REPO/original/src/S1kdTools.Cli.Original" -c Release -o /opt/s1kd-oracle -v q
  rm -f /opt/s1kd-oracle/*.pdb
  printf '#!/bin/sh\nexec %s /opt/s1kd-oracle/s1kd-original.dll "$@"\n' "$(command -v dotnet)" > /usr/local/bin/s1kd-oracle
  chmod +x /usr/local/bin/s1kd-oracle
  dotnet publish "$REPO/original/tools/EditOracle" -c Release -o /opt/s1kd-oracle/edit -v q
  rm -f /opt/s1kd-oracle/edit/*.pdb
  printf '#!/bin/sh\nexec %s /opt/s1kd-oracle/edit/s1kd-edit-original.dll "$@"\n' "$(command -v dotnet)" > /usr/local/bin/s1kd-edit-oracle
  chmod +x /usr/local/bin/s1kd-edit-oracle
fi

[ -d "$REPO/specs/s1000d/schemas" ] || "$REPO/specs/s1000d/fetch-schemas.sh"
SPECS=${S1KD_SPECS:-/home/user/s1kd-specs}   # clone of the private curiosity-ai/s1kd-specs

if [ -d "$CLEAN/.git" ] && [ "$1" != "--force" ]; then
  echo "clean workspace exists: $CLEAN (use --force to rebuild)"; exit 0
fi
rm -rf "$CLEAN"; mkdir -p "$CLEAN/src" "$CLEAN/samples" "$CLEAN/tests" /tmp/cleanroom
X="--exclude bin/ --exclude obj/"
rsync -a $X "$REPO/src/S1kdTools.Interfaces" "$REPO/src/S1kdTools.Editor.Server" "$REPO/src/S1kdTools.Editor" "$CLEAN/src/"
for d in S1kdTools.Core S1kdTools.Cli S1kdTools.Schemas; do [ -d "$REPO/src/$d" ] && rsync -a $X "$REPO/src/$d" "$CLEAN/src/"; done
[ -d "$REPO/tests/S1kdTools.Tests" ] && rsync -a $X "$REPO/tests/S1kdTools.Tests" "$CLEAN/tests/"
rsync -a $X "$REPO/samples/datasets" "$REPO/samples/editor" "$REPO/samples/README.md" "$CLEAN/samples/"
rsync -a "$REPO/doc" "$REPO/specs" "$CLEAN/"
for f in README.md INTRO.md TUTORIAL.md DEFAULTS.md EXAMPLE.md COMPATIBILITY.md INSTALL.md S1kdTools.Editor.slnx .gitignore; do cp "$REPO/$f" "$CLEAN/"; done
rsync -a "$REPO/tools/cleanroom/workspace/" "$CLEAN/"
[ -f "$REPO/S1kdTools.slnx" ] && cp "$REPO/S1kdTools.slnx" "$CLEAN/"
[ -f "$REPO/PROGRESS.md" ] && cp "$REPO/PROGRESS.md" "$CLEAN/" || printf '# PROGRESS\n\nNothing implemented yet.\n' > "$CLEAN/PROGRESS.md"
# The specs repository is stored unpacked (issue-*/…, text/S1000D_Issue_<issue>.txt):
# copy it as it is.
if [ -f "$SPECS/text/S1000D_Issue_7.txt" ]; then
  rsync -a --delete --exclude .git "$SPECS/" "$CLEAN/specs/s1000d/spec/"
  ln -sfn spec "$CLEAN/specs/s1000d/spec-unpacked"   # older name, kept for scripts that use it
elif [ -d "$SPECS" ]; then
  echo "warning: $SPECS is not the unpacked s1kd-specs layout (no text/); not copied" >&2
fi
grep -qx 'specs/s1000d/spec' "$CLEAN/.gitignore" || printf 'specs/s1000d/spec\n' >> "$CLEAN/.gitignore"
grep -qx 'specs/s1000d/schemas' "$CLEAN/.gitignore" || printf 'specs/s1000d/schemas\n' >> "$CLEAN/.gitignore"
cd "$CLEAN" && git init -q -b main && git config user.name "clean room" && git config user.email "cleanroom@localhost" \
  && git add -A && git commit -qm "Clean-room workspace" && echo "clean workspace created: $CLEAN"
