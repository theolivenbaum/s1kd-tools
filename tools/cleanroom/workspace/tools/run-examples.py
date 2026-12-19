#!/usr/bin/env python3
"""Run the captured oracle transcripts in specs/examples against the reimplementation.

    tools/run-examples.py [TOOL ...] [-v]

Each example is a directory specs/examples/<tool>/<case>/ holding input files, `cmd`
(a shell command line using `s1kd`), `expected.stdout`, `expected.stderr`,
`expected.exit` and optionally `expected-files/`. The case is copied to a scratch
directory, `cmd` is run there by bash, with `s1kd` resolving to tools/s1kd, and the results
are compared. Prints one line per case and a summary; exit 1 if any case fails.
"""
import os, shutil, subprocess, sys, tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EX = os.path.join(ROOT, "specs", "examples")
EXPECTED = {"cmd", "expected.stdout", "expected.stderr", "expected.exit", "expected-files", "expected.deleted", "README.md", "NOTES.md", "NOTE"}


def read(p):
    try:
        with open(p, "rb") as f:
            return f.read().decode("utf-8", "replace").replace("s1kd-original", "s1kd")
    except FileNotFoundError:
        return None


def main():
    verbose = "-v" in sys.argv
    tools = [a for a in sys.argv[1:] if not a.startswith("-")] or sorted(os.listdir(EX)) if os.path.isdir(EX) else []
    bindir = tempfile.mkdtemp(prefix="bin-", dir="/tmp/cleanroom")
    os.symlink(os.path.join(ROOT, "tools", "s1kd"), os.path.join(bindir, "s1kd"))
    env = dict(os.environ, PATH=bindir + os.pathsep + os.environ["PATH"])
    ok = bad = 0
    for tool in tools:
        tdir = os.path.join(EX, tool)
        if not os.path.isdir(tdir):
            continue
        for case in sorted(os.listdir(tdir)):
            cdir = os.path.join(tdir, case)
            if not os.path.isfile(os.path.join(cdir, "cmd")):
                continue
            work = tempfile.mkdtemp(prefix="ex-", dir="/tmp/cleanroom")
            for f in os.listdir(cdir):
                if f in EXPECTED:
                    continue
                s = os.path.join(cdir, f)
                (shutil.copytree if os.path.isdir(s) else shutil.copy2)(s, os.path.join(work, f))
            cmd = read(os.path.join(cdir, "cmd")).strip()
            p = subprocess.run(["bash", "-c", cmd], cwd=work, env=env, capture_output=True, timeout=600)
            fails = []
            exp_exit = read(os.path.join(cdir, "expected.exit"))
            if exp_exit is not None and int(exp_exit.strip() or 0) != p.returncode:
                fails.append(f"exit {p.returncode} != {exp_exit.strip()}")
            for name, got in (("stdout", p.stdout), ("stderr", p.stderr)):
                exp = read(os.path.join(cdir, "expected." + name))
                if exp is not None and exp != got.decode("utf-8", "replace"):
                    fails.append(name)
            ef = os.path.join(cdir, "expected-files")
            if os.path.isdir(ef):
                for base, _, files in os.walk(ef):
                    for f in files:
                        rel = os.path.relpath(os.path.join(base, f), ef)
                        if read(os.path.join(ef, rel)) != read(os.path.join(work, rel)):
                            fails.append("file " + rel)
            gone = read(os.path.join(cdir, "expected.deleted"))
            for rel in (gone or "").split():
                if os.path.exists(os.path.join(work, rel)):
                    fails.append("not deleted " + rel)
            name = f"{tool}/{case}"
            if fails:
                bad += 1
                print(f"FAIL {name}: {', '.join(fails)}" + (f"  [work: {work}]" if verbose else ""))
            else:
                ok += 1
                if verbose:
                    print(f"ok   {name}")
                shutil.rmtree(work, ignore_errors=True)
    print(f"{ok} passed, {bad} failed")
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
