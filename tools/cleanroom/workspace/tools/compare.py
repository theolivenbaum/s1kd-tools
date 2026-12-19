#!/usr/bin/env python3
"""Differential comparison: run one command against the oracle and the reimplementation.

    tools/compare.py [-C DIR] [--stdin FILE] [--keep] -- <tool> [args...]

The working directory (DIR, default the current one) is copied twice into
a fresh /tmp/cleanroom/compare-*/{oracle,new}; the command runs in each copy, as
`s1kd-oracle <tool> args` and `tools/s1kd <tool> args`. Then stdout, stderr, the
exit code and every file created, changed or deleted in the copy are compared.
Exit status: 0 identical, 1 different, 2 usage error.

Program names are normalised before comparing, so "s1kd-original"/"s1kd" in
messages do not count as a difference.
"""
import argparse, difflib, filecmp, os, shutil, subprocess, sys, tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NEW = os.path.join(ROOT, "tools", "s1kd")


def snapshot(d):
    out = {}
    for base, _, files in os.walk(d):
        for f in files:
            p = os.path.join(base, f)
            with open(p, "rb") as fh:
                out[os.path.relpath(p, d)] = fh.read()
    return out


def norm(b: bytes) -> str:
    s = b.decode("utf-8", "replace")
    return s.replace("s1kd-original", "s1kd")


def run(argv, cwd, stdin):
    with open(stdin, "rb") if stdin else open(os.devnull, "rb") as fin:
        p = subprocess.run(argv, cwd=cwd, stdin=fin, capture_output=True, timeout=600)
    return p.returncode, p.stdout, p.stderr


def show(name, a, b):
    if a == b:
        return False
    print(f"--- {name} differs")
    for line in list(difflib.unified_diff(a.splitlines(), b.splitlines(), "oracle", "new", lineterm=""))[:200]:
        print(line)
    return True


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("-C", dest="dir", default=".")
    ap.add_argument("--stdin")
    ap.add_argument("--keep", action="store_true")
    ap.add_argument("cmd", nargs=argparse.REMAINDER)
    a = ap.parse_args()
    cmd = a.cmd[1:] if a.cmd[:1] == ["--"] else a.cmd
    if not cmd:
        ap.error("no command")
    src = os.path.abspath(a.dir)
    before = snapshot(src)
    os.makedirs("/tmp/cleanroom", exist_ok=True)
    WORK = tempfile.mkdtemp(prefix="compare-", dir="/tmp/cleanroom")
    results = {}
    for side, prog in (("oracle", ["s1kd-oracle"]), ("new", [NEW])):
        d = os.path.join(WORK, side)
        shutil.rmtree(d, ignore_errors=True)
        shutil.copytree(src, d, symlinks=True)
        code, out, err = run(prog + cmd, d, a.stdin and os.path.abspath(a.stdin))
        results[side] = (code, norm(out), norm(err), snapshot(d))
    o, n = results["oracle"], results["new"]
    diff = False
    if o[0] != n[0]:
        print(f"--- exit code differs: oracle {o[0]}, new {n[0]}")
        diff = True
    diff |= show("stdout", o[1], n[1])
    diff |= show("stderr", o[2], n[2])
    for f in sorted(set(o[3]) | set(n[3])):
        ob, nb = o[3].get(f), n[3].get(f)
        if ob == nb:
            continue
        diff = True
        if ob is None or nb is None:
            print(f"--- file {f}: only in {'new' if ob is None else 'oracle'}"
                  f"{' (input)' if f in before else ''}")
        else:
            show(f"file {f}", norm(ob), norm(nb))
    if not a.keep:
        shutil.rmtree(WORK, ignore_errors=True)
    else:
        print("kept:", WORK)
    print("IDENTICAL" if not diff else "DIFFERENT")
    sys.exit(1 if diff else 0)


if __name__ == "__main__":
    main()
