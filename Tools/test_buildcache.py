#!/usr/bin/env python3
"""Pure test: scene_fresh() is False when a sentinel generated output is missing, even with a matching stamp."""
import sys, tempfile, pathlib
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import buildcache as b

with tempfile.TemporaryDirectory() as t:
    root = pathlib.Path(t); b.ROOT = root; b.STATE = root / ".local" / "buildcache.json"
    for f in b._LANES["sentinels"]:
        (root / f).parent.mkdir(parents=True, exist_ok=True); (root / f).write_text("x")
    b._save({"scene": b.stamp(b.SCENE_INPUTS, b.SCENE_SKIP)})
    assert b.scene_fresh(), "all sentinels present + matching stamp must be fresh"
    (root / b._LANES["sentinels"][2]).unlink()
    assert not b.scene_fresh(), "a missing sentinel must force a rebuild"
print("test_buildcache: ok")

# Atmosphere guard: a failed player build must surface the mismatch line from the Unity log.
import buildcache as _bc
_log = "x\n[FragileCargo] ATMOSPHERE GUARD FAILED: Atmosphere.mat was last written by the DESERT scene build; rebuild the AMAZON scene first\ny"
assert len(_bc.guard_lines(_log)) == 1 and _bc.guard_lines("clean log") == []
_src = (pathlib.Path(__file__).resolve().parent.parent / "Assets/_Project/Scripts/Editor/Levels/Shared/VisualSetup.cs").read_text()
assert 'WriteAtmosphereMarker(Desert ? "desert" : "amazon")' in _src and _bc.GUARD_TAG in _src
print("test_buildcache: atmosphere guard ok")

# Exit code 1 + the guard line in the Unity log: _run must return 1 and print the line.
import io, contextlib, subprocess as _sp
with tempfile.TemporaryDirectory() as _t:
    _bc.ROOT = pathlib.Path(_t); (_bc.ROOT / "Logs").mkdir()
    (_bc.ROOT / "Logs" / "p.log").write_text(_log)
    _orig_run, _orig_exe = _sp.run, _bc.unity_exe
    class _R: returncode = 1
    _sp.run = lambda *a, **k: _R(); _bc.unity_exe = lambda: "unity-fake"
    try:
        _buf = io.StringIO()
        with contextlib.redirect_stdout(_buf): _rc = _bc._run("BuildPlayerDesert", "p.log")
    finally:
        _sp.run, _bc.unity_exe = _orig_run, _orig_exe
assert _rc == 1 and "ATMOSPHERE GUARD FAILED" in _buf.getvalue(), (_rc, _buf.getvalue())
print("test_buildcache: guard exit-code case ok")
