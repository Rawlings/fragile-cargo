#!/usr/bin/env python3
"""Engine-free tests for perf_gate.py. Fixtures Tools/testdata/perf/*.log are the real Amazon probe logs (filtered):
pb = old baseline session, pa = old trees merge build, pc = plain-main control, pt = restored trees build (same session as pc)."""
import sys, os, re, tempfile
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import perf_gate as g

def load(n): return open(os.path.join(HERE, "testdata", "perf", n + ".log")).read()
T = {n: load(n) for n in ("pb_1", "pa_1", "pc_1", "pt_1")}
MS = {n: g.parse(t) for n, t in T.items()}
CT = {n: g.parse_counters(t) for n, t in T.items()}
assert len(MS["pc_1"]) == 25 and len(CT["pc_1"]) == 20 and next(iter(MS["pt_1"])) == "t01_basecamp"
assert CT["pc_1"]["t01_basecamp"] == {"tris": 3395714, "draws": 2123, "batches": 1207, "setPass": 223}

# counters, baseline = pc. pb's c02_logjam_car (3.65M) turned out to be the CORRECT single-render value: pa/pc/pt read 7.8M because the
# RigReflectionProbe's 6-face capture (+4.16M tris, every 3 s) landed in the measured frame (also t02/t10/t01f, 4 of 25 poses per run; see DECISIONS).
# Direction matters: pb as CURRENT vs baseline pc is -53 % on c02 (the 'half the scene' signature) and now FAILS; pc vs baseline pb is +114 % and fails.
ok, rows, notes = g.compare_counters(CT["pc_1"], CT["pb_1"]); assert not ok and any("c02_logjam_car" in n and "half" in n for n in notes), notes
c02 = [r for r in rows if r[0] == "c02_logjam_car"][0]; assert c02[3] < -50, c02
same = [r for r in rows if r[0] != "c02_logjam_car"]; assert max(abs(r[3]) for r in same) < 0.01, same[:3]   # everything else identical
ok, rows, notes = g.compare_counters(CT["pb_1"], CT["pc_1"]); assert not ok and any("c02_logjam_car" in n for n in notes)
# the -30 % rule alone: scale ONE pose to 0.69 -> fail, 0.71 -> pass, all poses 0.8 -> fails nothing by the pose rule (median rule is upward only)
def one_pose(k): d = {p: dict(v) for p, v in CT["pc_1"].items()}; d["t06_village"]["tris"] = int(d["t06_village"]["tris"] * k); return d
assert not g.compare_counters(CT["pc_1"], one_pose(0.69))[0] and g.compare_counters(CT["pc_1"], one_pose(0.71))[0]
assert g.parse_unstable("[PERF] a counters: tris=1 draws=2 batches=3 setPass=4 samples=10 unstable=1\n[PERF] b counters: tris=1 draws=2 batches=3 setPass=4 samples=2 unstable=0\n") == ["a"]
assert g.parse_counters("[PERF] a counters: tris=1 draws=2 batches=3 setPass=4 samples=2 unstable=0\n") == {"a": {"tris": 1, "draws": 2, "batches": 3, "setPass": 4}}
ok, rows, notes = g.compare_counters(CT["pc_1"], CT["pt_1"]); assert ok, notes
t01 = [r for r in rows if r[0] == "t01_basecamp"][0]; assert 0.4 < t01[3] < 0.6, t01
ok, rows, notes = g.compare_counters(CT["pc_1"], CT["pa_1"]); assert ok, notes
# synthetic +3 % tris fails, +6 % draws fails, +1.9 % tris passes, one pose +11 % tris fails
def scale(c, f, k): return {p: {**v, f: int(v[f] * k)} for p, v in c.items()}
assert not g.compare_counters(CT["pc_1"], scale(CT["pc_1"], "tris", 1.03))[0]
assert not g.compare_counters(CT["pc_1"], scale(CT["pc_1"], "draws", 1.06))[0]
assert g.compare_counters(CT["pc_1"], scale(CT["pc_1"], "tris", 1.019))[0]
assert g.compare_counters(CT["pc_1"], scale(CT["pc_1"], "draws", 1.04))[0]
one = {p: dict(v) for p, v in CT["pc_1"].items()}; one["t04_ridge_view"]["tris"] = int(one["t04_ridge_view"]["tris"] * 1.11)
assert not g.compare_counters(CT["pc_1"], one)[0]
assert not g.compare_counters(CT["pc_1"], {"zz": CT["pc_1"]["t01_basecamp"]})[0]

# ms: cross-session (pc vs pb, +2.6 median) is advisory and never fails; enforced it WOULD fail
ok, rows, notes = g.compare(MS["pb_1"], MS["pc_1"], enforce=False); assert ok and any("ADVISORY" in n for n in notes), notes
assert not g.compare(MS["pb_1"], MS["pc_1"], enforce=True)[0]
# same-session A/B: pt vs pc median ~ -1.1, passes enforced; warm-up pose (30.4 ms) excluded
ok, rows, notes = g.compare(MS["pc_1"], MS["pt_1"], enforce=True); assert ok, notes
assert "t01_basecamp" not in [r[0] for r in rows] and len(rows) == 24
import statistics
assert -1.3 < statistics.median(r[3] for r in rows) < -0.9
# a real regression in the same session still fails (+0.9 on every pose; one pose +1.6)
bad = {p: v + 0.9 for p, v in MS["pc_1"].items()}; assert not g.compare(MS["pc_1"], bad, True)[0]
one = dict(MS["pc_1"]); k = list(one)[3]; one[k] += 1.6; assert not g.compare(MS["pc_1"], one, True)[0]
one[k] = MS["pc_1"][k] + 1.4; assert g.compare(MS["pc_1"], one, True)[0]
# medians
assert g.median_logs([{"a": 1.0}, {"a": 3.0}, {"a": 2.0, "b": 5.0}]) == {"a": 2.0, "b": 5.0}
assert g.parse("junk\nt01 cam-only 5.0 1 1 1\nt01 full 4.0 1 1 1\n") == {"t01": 4.0}

# end to end through main(): record pc_1 into a temp baseline, then gate
import json, io, contextlib
tmp = tempfile.mkdtemp(); g.baseline_path = lambda level: __import__("pathlib").Path(tmp) / ("b_%s.json" % level)
def cli(*args):
    buf = io.StringIO()
    with contextlib.redirect_stdout(buf): rc = g.main(list(args))
    return rc, buf.getvalue()
P = lambda n: os.path.join(HERE, "testdata", "perf", n + ".log")
assert cli("--level", "amazon", "--record", "--session", "pc", "--log", P("pc_1"))[0] == 0
b = json.load(open(g.baseline_path("amazon"))); assert b["session"]["label"] == "pc" and len(b["counters"]) == 20 and len(b["poses"]) == 25
rc, out = cli("--level", "amazon", "--log", P("pb_1")); assert rc == 1 and "c02_logjam_car" in out and "half" in out, out   # c02 -53 %
rc, out = cli("--level", "amazon", "--log", P("pt_1")); assert rc == 0, out
rc, out = cli("--level", "amazon", "--log", P("pt_1"), "--same-session-control", P("pc_1")); assert rc == 0 and "same-session control" in out, out
rc, out = cli("--level", "amazon", "--log", P("pa_1")); assert rc == 0, out
bad3 = os.path.join(tmp, "t3.log"); open(bad3, "w").write(re.sub(r"tris=(\d+)", lambda m: "tris=%d" % int(int(m.group(1)) * 1.03), T["pc_1"]))
assert cli("--level", "amazon", "--log", bad3)[0] == 1
uns = os.path.join(tmp, "u.log"); open(uns, "w").write(T["pc_1"].replace("setPass=223", "setPass=223 samples=10 unstable=1", 1))
rc, out = cli("--level", "amazon", "--log", uns); assert rc == 1 and "unstable" in out, out
bad6 = os.path.join(tmp, "d6.log"); open(bad6, "w").write(re.sub(r"draws=(\d+)", lambda m: "draws=%d" % int(int(m.group(1)) * 1.06), T["pc_1"]))
assert cli("--level", "amazon", "--log", bad6)[0] == 1
print("test_perf_gate: ok")
