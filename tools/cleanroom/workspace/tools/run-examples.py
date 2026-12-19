#!/usr/bin/env python3
"""Run the captured oracle transcripts in specs/examples against the reimplementation.

    tools/run-examples.py [TOOL ...] [-v]

Each example is a directory specs/examples/<tool>/<case>/ holding input files, `cmd`
(a shell command line using `s1kd`), `expected.stdout`, `expected.stderr`,
`expected.exit` and optionally `expected-files/`. The case is copied to a scratch
directory, `cmd` is run there by bash, with `s1kd` resolving to tools/s1kd, and the results
are compared. Prints one line per case and a summary; exit 1 if any case fails.
"""
import os, re, shutil, subprocess, sys, tempfile

# Stderr lines this build adds on purpose and the transcripts cannot have: the new* tools' warning
# for an object written without a responsible partner company (PROGRESS.md, review F18). They are
# removed before comparing, so the cases keep their coverage instead of being marked DEVIATION.
DELIBERATE_STDERR = re.compile(
    r"^[^\n]*: WARNING: [^\n]*: no responsible partner company given \(-R/-r or \.defaults\); "
    r"S1000D requires its name or CAGE code\.\n", re.M)

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EX = os.path.join(ROOT, "specs", "examples")
LISTED = os.path.join(ROOT, "tests", "S1kdTools.Tests", "deliberate-deviations.txt")
EXPECTED = {"cmd", "expected.stdout", "expected.stderr", "expected.exit", "expected-files", "expected.deleted", "README.md", "NOTES.md", "NOTE", "DEVIATION"}


def read(p):
    try:
        with open(p, "rb") as f:
            return f.read().decode("utf-8", "replace").replace("s1kd-original", "s1kd")
    except FileNotFoundError:
        return None


def png_pixels(p):
    """Decode a non-interlaced 8-bit PNG: (width, height, colour type, raw pixel rows), or None."""
    import struct, zlib
    try:
        with open(p, "rb") as f:
            data = f.read()
    except FileNotFoundError:
        return None
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        return None
    pos, idat, hdr = 8, b"", None
    while pos < len(data):
        n, typ = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + n]
        if typ == b"IHDR":
            hdr = struct.unpack(">IIBBBBB", body)
        elif typ == b"IDAT":
            idat += body
        pos += 12 + n
    w, h, depth, ctype = hdr[0], hdr[1], hdr[2], hdr[3]
    bpp = {0: 1, 2: 3, 4: 2, 6: 4}[ctype] * depth // 8
    raw = zlib.decompress(idat)
    stride = w * bpp
    rows, prev, i = [], bytearray(stride), 0
    for _ in range(h):
        ft = raw[i]; line = bytearray(raw[i + 1:i + 1 + stride]); i += 1 + stride
        for x in range(stride):
            a = line[x - bpp] if x >= bpp else 0
            b = prev[x]
            c = prev[x - bpp] if x >= bpp else 0
            if ft == 1: line[x] = (line[x] + a) & 255
            elif ft == 2: line[x] = (line[x] + b) & 255
            elif ft == 3: line[x] = (line[x] + (a + b) // 2) & 255
            elif ft == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                line[x] = (line[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(bytes(line)); prev = line
    return (w, h, ctype, b"".join(rows))


def same_file(expected, got):
    """Expected vs produced file. PNGs compare decoded (size, colour type, pixels): the
    deflate stream inside depends on the zlib build (specs/examples/pdfdiff/README.md)."""
    if expected.lower().endswith(".png"):
        e = png_pixels(expected)
        if e is not None:
            return e == png_pixels(got)
        # Not a decodable PNG (e.g. a placeholder ICN file): compare bytes.
    return read(expected) == read(got)


def main():
    verbose = "-v" in sys.argv
    tools = [a for a in sys.argv[1:] if not a.startswith("-")] or sorted(os.listdir(EX)) if os.path.isdir(EX) else []
    bindir = tempfile.mkdtemp(prefix="bin-", dir="/tmp/cleanroom")
    os.symlink(os.path.join(ROOT, "tools", "s1kd"), os.path.join(bindir, "s1kd"))
    env = dict(os.environ, PATH=bindir + os.pathsep + os.environ["PATH"])
    ok = bad = dev = listed_dev = 0
    # Cases that differ on purpose but have no DEVIATION file yet (the dirty room marks them): they
    # still run; a difference is reported as a listed deviation, a match as a stale list entry.
    listed = set()
    if os.path.isfile(LISTED):
        with open(LISTED) as f:
            listed = {l.split()[0] for l in f if l.strip() and not l.lstrip().startswith("#")}
    for tool in tools:
        tdir = os.path.join(EX, tool)
        if not os.path.isdir(tdir):
            continue
        for case in sorted(os.listdir(tdir)):
            cdir = os.path.join(tdir, case)
            if not os.path.isfile(os.path.join(cdir, "cmd")):
                continue
            if os.path.isfile(os.path.join(cdir, "DEVIATION")):
                # The case records an original behaviour (usually a crash) that the
                # reimplementation changes on purpose; its DEVIATION file says how.
                dev += 1
                if verbose:
                    print(f"dev  {tool}/{case}")
                continue
            # The case runs at <scratch>/examples/<tool>/<case>, beside <scratch>/s1000d, so that
            # commands naming ../../../s1000d/schemas (as captured in specs/examples) resolve.
            scratch = tempfile.mkdtemp(prefix="ex-", dir="/tmp/cleanroom")
            os.symlink(os.path.join(ROOT, "specs", "s1000d"), os.path.join(scratch, "s1000d"))
            work = os.path.join(scratch, "examples", tool, case)
            os.makedirs(work)
            for f in os.listdir(cdir):
                if f in EXPECTED:
                    continue
                s = os.path.join(cdir, f)
                (shutil.copytree if os.path.isdir(s) else shutil.copy2)(s, os.path.join(work, f))
            cmd = read(os.path.join(cdir, "cmd")).strip()
            # A case may carry a `stdin` file: the transcript was captured with it as stdin (Q-500).
            stdin_path = os.path.join(cdir, "stdin")
            with open(stdin_path, "rb") if os.path.isfile(stdin_path) else open(os.devnull, "rb") as fin:
                p = subprocess.run(["bash", "-c", cmd], cwd=work, env=env, stdin=fin, capture_output=True, timeout=600)
            fails = []
            exp_exit = read(os.path.join(cdir, "expected.exit"))
            if exp_exit is not None and int(exp_exit.strip() or 0) != p.returncode:
                fails.append(f"exit {p.returncode} != {exp_exit.strip()}")
            for name, got in (("stdout", p.stdout), ("stderr", p.stderr)):
                exp = read(os.path.join(cdir, "expected." + name))
                if exp is not None:
                    # <DIR> in a transcript stands for the directory the command ran in.
                    exp = exp.replace("<DIR>", work)
                    # Some transcripts write <cwd> for the same thing without a sed in `cmd` (Q-501).
                    if "<cwd>" not in cmd:
                        exp = exp.replace("<cwd>", work)
                text = got.decode("utf-8", "replace")
                if name == "stderr":
                    text = DELIBERATE_STDERR.sub("", text)
                if exp is not None and exp != text:
                    fails.append(name)
            ef = os.path.join(cdir, "expected-files")
            if os.path.isdir(ef):
                for base, _, files in os.walk(ef):
                    for f in files:
                        rel = os.path.relpath(os.path.join(base, f), ef)
                        if not same_file(os.path.join(ef, rel), os.path.join(work, rel)):
                            fails.append("file " + rel)
            gone = read(os.path.join(cdir, "expected.deleted"))
            for rel in (gone or "").split():
                if os.path.exists(os.path.join(work, rel)):
                    fails.append("not deleted " + rel)
            name = f"{tool}/{case}"
            if name in listed:
                if fails:
                    listed_dev += 1
                    if verbose:
                        print(f"dev* {name}: {', '.join(fails)}")
                    shutil.rmtree(scratch, ignore_errors=True)
                else:
                    bad += 1
                    print(f"STALE {name}: listed in deliberate-deviations.txt but matches the oracle")
                continue
            if fails:
                bad += 1
                print(f"FAIL {name}: {', '.join(fails)}" + (f"  [work: {work}]" if verbose else ""))
            else:
                ok += 1
                if verbose:
                    print(f"ok   {name}")
                shutil.rmtree(scratch, ignore_errors=True)
    print(f"{ok} passed, {bad} failed" + (f", {dev} deliberate deviations" if dev else "")
          + (f", {listed_dev} listed deviations (deliberate-deviations.txt)" if listed_dev else ""))
    sys.exit(1 if bad else 0)


if __name__ == "__main__":
    main()
