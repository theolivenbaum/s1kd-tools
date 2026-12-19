#!/bin/sh
# Merge a clean-room worktree branch into the clean workspace's main (dirty side).
#   merge-wave.sh <branch>
# Conflicts that are unions of two branches' additions are resolved by keeping both
# sides; this applies ONLY to files where that is known to be right: the tool registry
# and PROGRESS.md. Question files keep the dirty room's answered copy. Anything else
# that conflicts is left for a clean-room agent to resolve. The schemas symlink a
# worktree may have committed is dropped and the real directory restored.
set -e
B=$1; CLEAN=${CLEANROOM:-/home/user/cleanroom}; REPO=$(cd "$(dirname "$0")/../.." && pwd)
cd "$CLEAN"
git merge --no-edit "$B" >/dev/null 2>&1 || true
for f in $(git diff --name-only --diff-filter=U); do
  case "$f" in
    specs/questions/*) git checkout --ours -- "$f" ;;
    PROGRESS.md|src/S1kdTools.Cli/Tools/ToolRegistry.cs)
      python3 - "$f" "$B" <<'PY'
import re, sys, pathlib
p = pathlib.Path(sys.argv[1]); t = p.read_text()
t = re.sub(r'^<<<<<<< HEAD\n(.*?)^=======\n(.*?)^>>>>>>> ' + re.escape(sys.argv[2]) + r'\n',
           lambda m: m.group(1) + m.group(2), t, flags=re.S | re.M)
assert '<<<<<<<' not in t and '>>>>>>>' not in t
p.write_text(t)
PY
      ;;
    *) echo "UNRESOLVED: $f"; continue ;;
  esac
  git add -- "$f"
done
git ls-files --error-unmatch specs/s1000d/schemas >/dev/null 2>&1 && git rm -q --cached specs/s1000d/schemas
if [ -L specs/s1000d/schemas ]; then rm specs/s1000d/schemas; rsync -a "$REPO/specs/s1000d/schemas" specs/s1000d/; fi
git diff --name-only --diff-filter=U | grep -q . && { echo "conflicts remain: resolve, then git commit"; exit 1; }
git add -A && git commit -qm "Merge $B" && git log --oneline -1
