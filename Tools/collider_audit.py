#!/usr/bin/env python3
"""Invisible-collider audit: solid colliders within 6 m of the route, flagged NOREND/THIN/DARK/VEGCOL. ~20 s.
  python3 Tools/collider_audit.py [--project .] [--build]   -> prints Logs/colliderscan.txt summary (worst offenders in the file; csv alongside)
--build first regenerates the scene via look.py (use after changing placement code)."""
import argparse, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser(); ap.add_argument("--project", default="."); ap.add_argument("--build", action="store_true"); ap.add_argument("--walk", action="store_true", help="static route walk (fall-through / step / block), Logs/routewalk.txt"); ap.add_argument("--head", type=int, default=130)
a = ap.parse_args(); proj = Path(a.project).resolve()
if a.build: subprocess.run([sys.executable, str(proj / "Tools/look.py"), "--project", str(proj), "--build"], check=False)
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
rc = subprocess.run([unity, "-batchmode", "-nographics", "-quit", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools.ColliderAudit." + ("RunWalk" if a.walk else "Run"), "-logFile", str(proj / "Logs/colliderscan.log")], timeout=170).returncode
out = proj / ("Logs/routewalk.txt" if a.walk else "Logs/colliderscan.txt")
if not out.exists(): sys.exit(f"collider_audit: no output (rc {rc}); see Logs/colliderscan.log")
print("\n".join(out.read_text().splitlines()[:a.head]))
