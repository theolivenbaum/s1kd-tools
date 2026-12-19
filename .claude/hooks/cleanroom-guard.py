#!/usr/bin/env python3
"""PreToolUse guard for the clean-room reimplementation.

Who is fenced:
  * the main session (no agent_id)            -> unrestricted (it is the dirty room)
  * subagents of type "claude"                -> unrestricted (dirty-room spec writers)
  * every other subagent (general-purpose, ...) -> CLEAN ROOM, enforced below

A clean-room agent may only touch the clean workspace (/home/user/cleanroom), its
scratch area (/tmp/cleanroom), toolchain directories, and the oracle *command*
`s1kd-oracle` (never its files, and never the options that print the original's
built-in XSLT). It may not read the GPL tree (original/), this repository's git
history, session transcripts, or the oracle's assemblies.

This is defence in depth for a cooperative agent, not a sandbox: a determined
process running as the same user could get around it. Its job is to make an
accidental look at the original impossible and an intentional one visible.
"""
import json
import os
import re
import shlex
import sys

CLEAN = "/home/user/cleanroom"
SCRATCH = "/tmp/cleanroom"

# Readable roots for a clean agent (realpath-prefix match).
READ_ROOTS = [CLEAN, SCRATCH, "/root/.nuget/packages", "/root/.dotnet", "/usr", "/etc",
              "/bin", "/lib", "/dev/null", "/opt/pw-browsers"]
WRITE_ROOTS = [CLEAN, SCRATCH]

# Substrings that may never appear in a clean agent's shell command.
FORBIDDEN = [
    "/home/user/s1kd", "original", "..", "$HOME", "${HOME}", "/root/.claude",
    "/tmp/claude", "/opt/s1kd-oracle", "/proc/", "ilspy", "ildasm", "monodis", "dnspy",
    "dotpeek", "base64", "xxd", "eval ", "strings ", "git -C",
    # The original is public: upstream C (kibook/khzae) and this repository's history.
    "github", "gitlab", "kibook", "khzae", "theolivenbaum", "sourcegraph", "codeberg",
]

# Web hosts a clean agent may fetch from (the S1000D organisation and toolchain docs).
WEB_ALLOW = ("s1000d.org", "learn.microsoft.com", "www.nuget.org", "api.nuget.org",
             "www.w3.org", "docs.oasis-open.org")

# Oracle options that print the original's built-in XSLT (code, not data).
XSL_DUMPS = {
    "aspp": (",", ["--dump-xsl"]),
    "fmgen": ("D", ["--dump-xsl"]),
    "instance": ("D", ["--dump"]),
}

ABS_PATH = re.compile(r"""(?:(?<=^)|(?<=[\s=:'"(<>|;&]))(/[^\s'"`;|&<>()]*)""")


def deny(reason: str) -> None:
    print(json.dumps({
        "hookSpecificOutput": {
            "hookEventName": "PreToolUse",
            "permissionDecision": "deny",
            "permissionDecisionReason": "CLEAN-ROOM GUARD: " + reason +
            " (You may use only /home/user/cleanroom, /tmp/cleanroom, toolchains and the "
            "`s1kd-oracle` command. If you need something you cannot reach, write a question "
            "in /home/user/cleanroom/specs/questions/ and report it.)",
        }
    }))
    sys.exit(0)


def under(path: str, roots) -> bool:
    real = os.path.realpath(path)
    return any(real == r or real.startswith(r.rstrip("/") + "/") for r in roots)


def check_path(path, roots, what):
    if not path:
        deny(f"{what} needs an explicit absolute path inside the clean workspace")
    if not os.path.isabs(path):
        deny(f"{what} path must be absolute: {path!r}")
    if not under(path, roots):
        deny(f"{what} outside the clean room: {path!r}")


def check_oracle(command: str) -> None:
    for segment in re.split(r"&&|\|\||[;|\n]", command):
        if "s1kd-oracle" not in segment:
            continue
        try:
            toks = shlex.split(segment)
        except ValueError:
            deny("could not parse an s1kd-oracle invocation")
        i = next((k for k, t in enumerate(toks) if t.endswith("s1kd-oracle")), None)
        if i is None or i + 1 >= len(toks):
            continue
        tool = toks[i + 1].removeprefix("s1kd-")
        if tool not in XSL_DUMPS:
            continue
        short, longs = XSL_DUMPS[tool]
        for t in toks[i + 2:]:
            if t in longs or any(t.startswith(l + "=") for l in longs):
                deny(f"`{tool} {t}` prints the original's built-in XSLT")
            if t.startswith("-") and not t.startswith("--") and short in t[1:]:
                deny(f"`{tool} {t}` prints the original's built-in XSLT")


def check_bash(command: str) -> None:
    if not re.match(r"^\s*cd\s+/home/user/cleanroom(/[^\s;&|]*)?\s*(&&|;|\n|$)", command):
        deny("every Bash command must start with `cd /home/user/cleanroom[/subdir] &&`")
    low = command.lower()
    for f in FORBIDDEN:
        if f.lower() in low:
            deny(f"command contains forbidden token {f!r}")
    if re.search(r"(^|[\s=:'\"(])~", command):
        deny("home-directory expansion (~) is outside the clean room")
    for m in ABS_PATH.finditer(command):
        p = m.group(1)
        before, after = command[:m.start(1)], command[m.end(1):m.end(1) + 1]
        if re.search(r"(?i)\b(https?|ftp|file):$", before) and p.startswith("//") and not p.startswith("///"):
            continue  # the authority part of a URL, not a path (web access is policed separately)
        if p == "/" and after == ">":
            continue  # XML empty-element tag "/>"
        if p in ("/", "//"):
            deny("absolute path '/' is outside the clean room")
        if not under(p, READ_ROOTS + ["/usr/local/bin/s1kd-oracle", "/usr/local/bin/s1kd-edit-oracle"]):
            deny(f"absolute path outside the clean room: {p!r}")
    check_oracle(command)


def main() -> None:
    try:
        data = json.load(sys.stdin)
    except Exception:
        sys.exit(0)
    if not data.get("agent_id") or data.get("agent_type") == "claude":
        sys.exit(0)  # main session or dirty-room spec writer

    tool = data.get("tool_name", "")
    ti = data.get("tool_input") or {}

    if tool == "Read":
        check_path(ti.get("file_path"), READ_ROOTS, "Read")
    elif tool in ("Write", "Edit", "NotebookEdit"):
        check_path(ti.get("file_path") or ti.get("notebook_path"), WRITE_ROOTS, tool)
    elif tool in ("Grep", "Glob"):
        check_path(ti.get("path"), READ_ROOTS, tool)
        pat = str(ti.get("pattern", "")) + str(ti.get("glob", ""))
        if ".." in pat or pat.startswith("/"):
            deny(f"{tool} pattern must be relative and must not contain '..'")
    elif tool == "Bash":
        if ti.get("_host"):
            deny("remote hosts are not available to the clean room")
        check_bash(ti.get("command", ""))
    elif tool in ("Agent", "Task", "Workflow"):
        deny("clean-room agents may not spawn agents (a spawned agent could be a dirty-room type)")
    elif tool == "WebFetch":
        from urllib.parse import urlparse
        host = (urlparse(str(ti.get("url", ""))).hostname or "").lower()
        if not any(host == h or host.endswith("." + h) for h in WEB_ALLOW):
            deny(f"web host {host!r} is not on the clean-room allowlist {WEB_ALLOW}")
    elif tool == "WebSearch":
        deny("web search could surface the original source; ask a question instead")
    elif tool.startswith("mcp__memory__") or tool.startswith("mcp__claude-code-remote__"):
        deny(f"{tool} is not available to the clean room")
    sys.exit(0)


if __name__ == "__main__":
    main()
