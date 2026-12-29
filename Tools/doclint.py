#!/usr/bin/env python3
"""Doc/tooling drift lint (engine-free, <1 s). Fails when agent-facing docs point at things that no longer exist.

  CLAUDE.md <= 150 lines; every `Tools/...` / `Docs/...` / `Assets/...` path named in CLAUDE.md, AGENTS.md, Docs/ARCHITECTURE.md and
  .claude/{skills,commands,agents} exists (globs and <placeholders> skipped); 
  checks ('missing path') only backticked paths.
"""
import os, re, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
DOCS = ["CLAUDE.md", "AGENTS.md", "Docs/ARCHITECTURE.md"]
problems = []


def files():
    out = list(DOCS)
    for d in (".claude/skills", ".claude/commands", ".claude/agents"):
        for r, _, fs in os.walk(os.path.join(ROOT, d)):
            out += [os.path.relpath(os.path.join(r, f), ROOT) for f in fs if f.endswith(".md")]
    return out


PATH = re.compile(r"`((?:Tools|Docs|Assets/_Project|\.claude)/[A-Za-z0-9_./-]+)`")
for rel in files():
    p = os.path.join(ROOT, rel)
    if not os.path.exists(p):
        continue
    text = open(p, encoding="utf-8").read()
    if rel == "CLAUDE.md" and text.count("\n") > 150:
        problems.append("CLAUDE.md has %d lines (limit 150)" % text.count("\n"))
    for m in PATH.finditer(text):
        ref = m.group(1).rstrip(".,:;")
        if any(c in ref for c in "*<>{}") or ref.endswith("/..."):
            continue
        if not os.path.exists(os.path.join(ROOT, ref)):
            problems.append("%s: missing path %s" % (rel, ref))

# size guard: GitHub rejects files > 100 MB and every committed version of a big text asset bloats history: no tracked file may exceed 50 MB (generated scenes are gitignored: Game_Amazon.unity was 94 MB)
import subprocess as _sp
_tracked = _sp.run(["git", "ls-files"], capture_output=True, text=True, cwd=ROOT).stdout.splitlines()
for _f in _tracked:
    try:
        _sz = os.path.getsize(os.path.join(ROOT, _f))
    except OSError:
        continue
    if _sz > 50 * 1024 * 1024 and not _f.endswith((".fbx", ".png", ".jpg", ".tga", ".wav", ".ogg", ".mp3", ".psd", ".exr", ".hdr", ".tif", ".zip", ".tgz")):
        problems.append("%s is %d MB and tracked (limit 50 MB, GitHub rejects > 100 MB): gitignore it or move it to Git LFS" % (_f, _sz // (1024 * 1024)))

# settings-drift gate: builders/Editor sessions rewrite these (layer matrix, scene list); a physics change must never slip into a commit unseen
import hashlib as _hl, subprocess as _sp
for _ln in open(os.path.join(ROOT, "Tools", "dynamics_expected.txt")).read().splitlines():
    if not _ln.strip() or _ln.startswith("#"):
        continue
    _want, _rel = _ln.split()
    # the gate is on what would be COMMITTED (the index = HEAD unless staged); Unity runs (compile, tests, builds) rewrite the working copy constantly, that is only a note
    _r = _sp.run(["git", "show", ":" + _rel], cwd=ROOT, capture_output=True)
    _got = _hl.sha256(_r.stdout).hexdigest() if _r.returncode == 0 else "missing"
    if _got != _want:
        problems.append("%s (committed/staged) differs from Tools/dynamics_expected.txt: a physics/scene-list change must update that hash in the same commit with a DECISIONS line; unstage a build rewrite with `git restore --staged --worktree %s`" % (_rel, _rel))
    _wp = os.path.join(ROOT, _rel)
    if os.path.exists(_wp) and _hl.sha256(open(_wp, "rb").read()).hexdigest() != _got:
        print("doclint: note: %s is modified in the working tree (a Unity run rewrote it): do not commit it; `git checkout -- %s`" % (_rel, _rel))

for p in problems:
    print("doclint:", p)
print("doclint: %s (%d problem%s)" % ("FAIL" if problems else "ok", len(problems), "" if len(problems) == 1 else "s"))
sys.exit(1 if problems else 0)
