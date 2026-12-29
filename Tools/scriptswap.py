#!/usr/bin/env python3
"""DLL swap: rebuild only FragileCargo.Game / FragileCargo.UI into the EXISTING dev player (no Unity start-up, ~2-3 s instead of ~20 s).

Compiles with the exact player compiler settings Unity wrote for the last player build (Library/Bee/artifacts/*/FragileCargo.<asm>.rsp),
using Unity's own Roslyn, and copies dll+pdb into <app>/Contents/Resources/Data/Managed. Those two assemblies need no IL post-processing
(no FishNet/Jobs/Burst types in them: guarded by a source scan) and the Mono dev player does not strip them, so the result is byte-for-byte
what Unity would have produced.
swap() returns None when it did the swap, else a string saying why it declined (caller then does the full Unity player build):
  new/removed .cs file in the assembly, [RuntimeInitializeOnLoadMethod] lines changed, weaving-relevant types appeared, compiler error,
  or anything outside Game/UI scripts changed (checked by buildcache via the 'rest' stamp).
"""
import glob, hashlib, os, re, subprocess, shutil
from pathlib import Path

SCAN = re.compile(r"NetworkBehaviour|ServerRpc|ObserversRpc|TargetRpc|SyncVar|SyncObject|\[Replicate|\[Reconcile|BurstCompile|IJob|\[assembly:")
ASMS = [("FragileCargo.UI", "Assets/_Project/Scripts/UI"), ("FragileCargo.Game", "Assets/_Project/Scripts/Game")]


def sources(root, rel):
    nested = [p.parent for p in (root / rel).rglob("*.asmdef") if p.parent != root / rel]
    return sorted(str(p.relative_to(root)) for p in (root / rel).rglob("*.cs") if not any(n in p.parents for n in nested))


def rio_stamp(root):
    h = hashlib.sha1()
    for _, rel in ASMS:
        for s in sources(root, rel):
            lines = (root / s).read_text(errors="replace").split("\n")
            for i, l in enumerate(lines):
                if "RuntimeInitializeOnLoad" in l:
                    h.update((s + l + (lines[i + 1] if i + 1 < len(lines) else "")).encode())
    return h.hexdigest()


def dag_dir(root):
    best = None
    for rsp in glob.glob(str(root / "Library/Bee/artifacts/*/FragileCargo.Game.rsp")):
        if "UNITY_EDITOR" in Path(rsp).read_text(errors="replace"):
            continue
        if best is None or os.path.getmtime(rsp) > os.path.getmtime(best):
            best = rsp
    return Path(best).parent if best else None


def swap(root, app, unity_scripting, changed=None):
    root = Path(root)
    managed = Path(app) / "Contents/Resources/Data/Managed"
    dag = dag_dir(root)
    if dag is None or not managed.is_dir():
        return "no player rsp / player"
    stage = root / ".local/swap"
    shutil.rmtree(stage, ignore_errors=True); stage.mkdir(parents=True)
    for name, rel in ASMS:
        srcs = sources(root, rel)
        for s in srcs:
            if SCAN.search((root / s).read_text(errors="replace")):
                return "weaving-relevant type in " + s
    done = []
    for name, rel in ASMS:
        lines = (dag / (name + ".rsp")).read_text(encoding="utf-8-sig").split("\n")
        recorded = sorted(l.strip().strip('"') for l in lines if l.strip().startswith(('"Assets', "Assets")))
        if recorded != sources(root, rel):
            return "source file set of %s changed" % name
        out = []
        for l in lines:
            if l.startswith("-out:"): l = '-out:"%s/%s.dll"' % (stage, name)
            elif l.startswith("-refout:"): l = '-refout:"%s/%s.ref.dll"' % (stage, name)
            else:
                m = re.match(r'^-r:"?.*/(FragileCargo\.[\w.]+)\.ref\.dll"?$', l)
                if m and (stage / (m.group(1) + ".ref.dll")).exists(): l = '-r:"%s/%s.ref.dll"' % (stage, m.group(1))
            out.append(l)
        rsp = stage / (name + ".rsp"); rsp.write_text("\n".join(out))
        r = subprocess.run([unity_scripting + "/NetCoreRuntime/dotnet", unity_scripting + "/DotNetSdkRoslyn/csc.dll", "/noconfig", "/shared", "@" + str(rsp)],
                           cwd=root, capture_output=True, text=True)
        if r.returncode:
            return "compile error in %s: %s" % (name, next((l for l in (r.stdout + r.stderr).split("\n") if " error " in l), "?"))
        done.append(name)
    for name in done:   # copy only after every assembly compiled
        for ext in (".dll", ".pdb"):
            shutil.copyfile(stage / (name + ext), managed / (name + ext))
    return None
