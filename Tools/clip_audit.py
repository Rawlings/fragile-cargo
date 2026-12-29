#!/usr/bin/env python3
"""Placement audit: sink / float vs terrain, objects in the track corridor, overlapping props. ~20 s headless, reads the built scene.
  python3 Tools/clip_audit.py [--project .] [--build]   -> prints Logs/clipaudit.txt summary (worst offenders in the file; csv alongside)
--build first regenerates the scene via look.py (use after changing placement code)."""
import argparse, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser(); ap.add_argument("--project", default="."); ap.add_argument("--build", action="store_true"); ap.add_argument("--head", type=int, default=130); ap.add_argument("--floating", action="store_true", help="floating-prop audit (any renderer >0.15 m above terrain/deck/road and not resting on another renderer) -> Logs/floataudit.txt"); ap.add_argument("--clearance", action="store_true", help="route clearance audit (bridge/gate/tunnel width + height vs the bus envelope) -> Logs/clearance.txt")
a = ap.parse_args(); proj = Path(a.project).resolve()
if a.build: subprocess.run([sys.executable, str(proj / "Tools/look.py"), "--project", str(proj), "--build"], check=False)
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
m = "ClearanceAudit" if a.clearance else "FloatAudit" if a.floating else "ClipAudit"
rc = subprocess.run([unity, "-batchmode", "-nographics", "-quit", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools." + m + ".Run", "-logFile", str(proj / "Logs/clipaudit.log")], timeout=290).returncode
out = proj / ("Logs/clearance.txt" if a.clearance else "Logs/floataudit.txt" if a.floating else "Logs/clipaudit.txt")
if not out.exists(): sys.exit(f"clip_audit: no output (rc {rc}); see Logs/clipaudit.log")
print("\n".join(out.read_text().splitlines()[:a.head]))
