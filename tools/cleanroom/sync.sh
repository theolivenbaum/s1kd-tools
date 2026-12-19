#!/bin/sh
# Move material across the clean-room boundary. Run from the dirty side only.
#
#   sync.sh specs   specs/ (dirty, master)  ->  clean workspace specs/   (questions merged both ways)
#   sync.sh code    clean workspace src/S1kdTools.{Core,Cli}, tests/S1kdTools.Tests, PROGRESS.md -> this repository
#
# Nothing from original/ ever crosses: only specs/ goes in, and only the clean
# room's own output comes back.
set -e
REPO=$(cd "$(dirname "$0")/../.." && pwd)
CLEAN=${CLEANROOM:-/home/user/cleanroom}
case "$1" in
  specs)
    # Questions are written in the clean room and answered here: newest copy wins.
    mkdir -p "$REPO/specs/questions" "$CLEAN/specs/questions"
    rsync -a --update "$CLEAN/specs/questions/" "$REPO/specs/questions/"
    rsync -a --delete --exclude questions/ --exclude s1000d/schemas/ --exclude s1000d/spec/ --exclude s1000d/spec-unpacked "$REPO/specs/" "$CLEAN/specs/"
    rsync -a --update "$REPO/specs/questions/" "$CLEAN/specs/questions/"
    [ -d "$CLEAN/specs/s1000d/schemas" ] || rsync -a "$REPO/specs/s1000d/schemas" "$CLEAN/specs/s1000d/"
    ;;
  code)
    # Core, Cli and tests are the clean room's own work; Schemas is new there; Interfaces and
    # Editor.Server are shared MIT projects the clean room may extend (additively).
    for d in src/S1kdTools.Core src/S1kdTools.Cli src/S1kdTools.Schemas src/S1kdTools.Interfaces src/S1kdTools.Editor.Server tests/S1kdTools.Tests; do
      [ -d "$CLEAN/$d" ] && rsync -a --delete --exclude bin/ --exclude obj/ "$CLEAN/$d/" "$REPO/$d/"
    done
    [ -f "$CLEAN/PROGRESS.md" ] && cp "$CLEAN/PROGRESS.md" "$REPO/PROGRESS.md"
    cp "$CLEAN/S1kdTools.slnx" "$REPO/S1kdTools.slnx"
    ;;
  *) echo "usage: $0 specs|code" >&2; exit 2 ;;
esac
