#!/usr/bin/env python3
"""Engine-free test for sunk_triage.py (synthetic tsv in the FloatAudit format)."""
import os, sys, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import sunk_triage as s

H = "depth\troute_m\tsize_y\tshadowOnly\tx\ty\tz\tpath\n"
T = H + "\n".join([
    "0.50\t3.0\t1.00\t0\t1.0\t2.0\t3.0\tAmazon/DesertProps/Own_Prop_Barrel",            # prop 0.5 m sunk on the road: SUSP
    "0.50\t3.0\t1.00\t0\t1.0\t2.0\t3.0\tAmazon/DesertProps/Own_Prop_Barrel/Own_Prop_Barrel_LOD1",   # LOD child: merged
    "0.80\t2.0\t4.00\t0\t5.0\t2.0\t3.0\tAmazon/DesertScatter/Outcrop/Own_Desert_Outcrop_01",       # rock near route: expected
    "0.25\t4.0\t1.00\t0\t9.0\t2.0\t3.0\tAmazon/DesertProps/Own_Prop_Sign",              # < 0.3: ok
    "2.00\t90.0\t2.00\t0\t9.0\t2.0\t93.0\tAmazon/DesertProps/Own_Prop_Crate",          # far, 100 % buried: SUSP (invisible)
    "0.40\t40.0\t3.00\t0\t9.0\t2.0\t53.0\tAmazon/DesertScatter/Saguaro/Own_Desert_Saguaro_03",    # plant far: expected
]) + "\n"
rows = s.read_rows(T)
assert len(rows) == 5, len(rows)                       # the LOD child merged
assert s.kind("A/Own_Desert_Outcrop_01").startswith("rock") and s.kind("A/Saguaro/X").startswith("plant") and s.kind("A/Own_Prop_Barrel") == "prop/structure"
sus = [r for r in rows if s.suspicious(r)]
assert sorted(r[5].rsplit("/", 1)[-1] for r in sus) == ["Own_Prop_Barrel", "Own_Prop_Crate"], sus
lines = []; bad = s.report(rows, out=lines.append)
assert len(bad) == 1 and bad[0][5].endswith("Own_Prop_Barrel")                  # near-route suspicious only
txt = "\n".join(lines); assert "SUSP" in txt and "<= 6 m" in txt and "> 20 m" in txt
p = os.path.join(tempfile.mkdtemp(), "t.tsv"); open(p, "w").write(T)
assert s.main(["--tsv", p]) == 0 and s.main(["--tsv", p, "--strict"]) == 1 and s.main(["--tsv", p + ".none"]) == 2
print("test_sunk_triage: ok")
