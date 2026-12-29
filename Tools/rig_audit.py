#!/usr/bin/env python3
"""Rig collision-fidelity audit (bus / trailer / crate prefabs vs their drawn models, on-foot capsule sweeps from 4 sides). ~30 s batch, no window.
  python3 Tools/rig_audit.py [--project .] [--shots]   -> Logs/rigcollision.txt (header line 'RIGCOLLISION gapSamples N wideRuns M'); --shots also writes Logs/rigshots/*.png (collider wireframes; hidden render)
Exit 0 when wideRuns == 0 (no gap wider than the player capsule), 1 otherwise, 2 tooling failure."""
import argparse, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser(); ap.add_argument("--project", default="."); ap.add_argument("--shots", action="store_true"); ap.add_argument("--head", type=int, default=120)
a = ap.parse_args(); proj = Path(a.project).resolve()
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
(proj / "Logs").mkdir(exist_ok=True)
args = [unity, "-batchmode", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools.RigCollisionAudit." + ("RunShots" if a.shots else "Run"), "-logFile", str(proj / "Logs/rigaudit.log")]
if not a.shots: args.insert(2, "-nographics")
rc = subprocess.run(args, timeout=300).returncode
out = proj / "Logs/rigcollision.txt"
if a.shots: sys.exit(rc)
if not out.exists(): sys.exit(f"rig_audit: no output (rc {rc}); see Logs/rigaudit.log")
txt = out.read_text(); print("\n".join(txt.splitlines()[:a.head]))
sys.exit(0 if " wideRuns(>0.60m) 0" in txt.splitlines()[0] else 1)
