#!/usr/bin/env python3
"""Collision-fidelity audit of the BUILT scenes (drawn vs collider vs on-foot capsule). One Unity launch per scene, ~30-60 s, no window.
  python3 Tools/collision_audit.py [--scene desert|amazon|both] [--project .] [--head 40]
Writes Logs/scenecollision_<scene>.txt (header 'SCENECOLLISION <scene> candidates N NOCOL a SMALL b THROUGH c WALL d', then rows ranked worst first).
Flags: NOCOL no collider touching the drawn prop; SMALL colliders cover < 40 % of its bounds; THROUGH capsule enters the drawn mesh > 0.25 m in half the rays; WALL collider stops the capsule > 0.5 m short.
The rig (bus/trailer) has its own gate: python3 Tools/rig_audit.py. Extends Tools/float_gate.py (that one only asks 'is there any collider within 3 parents')."""
import argparse, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser(); ap.add_argument("--scene", default="desert"); ap.add_argument("--project", default="."); ap.add_argument("--head", type=int, default=40)
a = ap.parse_args(); proj = Path(a.project).resolve()
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
(proj / "Logs").mkdir(exist_ok=True)
rc_all = 0
for sc in (["desert", "amazon"] if a.scene == "both" else [a.scene]):
    out = proj / f"Logs/scenecollision_{sc}.txt"; out.unlink(missing_ok=True)
    rc = subprocess.run([unity, "-batchmode", "-nographics", "-quit", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools.SceneCollisionAudit." + ("RunDesert" if sc == "desert" else "RunAmazon"), "-logFile", str(proj / f"Logs/scenecollision_{sc}.log")], timeout=400).returncode
    if not out.exists(): print(f"collision_audit: no output for {sc} (rc {rc}); see Logs/scenecollision_{sc}.log"); rc_all = 2; continue
    print("\n".join(out.read_text().splitlines()[:a.head]))
sys.exit(rc_all)
