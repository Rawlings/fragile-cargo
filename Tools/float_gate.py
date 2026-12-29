#!/usr/bin/env python3
"""Float/sunk + route-corridor-collider gate (~40 s headless, one Unity launch, reads the BUILT scene; rebuild it first with look.py --build after changing placement).
  python3 Tools/float_gate.py [--project .] [--head 40]
Exit 0 = no prop's lowest point is >0.15 m above ground/deck/water/another renderer (except Tools/float_allowlist.txt, each entry with a reason) AND every solid renderer within 6 m of the route has a collider. Exit 1 = offenders (listed). Details: Logs/floataudit.txt."""
import argparse, subprocess, sys
from pathlib import Path
ap = argparse.ArgumentParser(); ap.add_argument("--project", default="."); ap.add_argument("--head", type=int, default=40)
a = ap.parse_args(); proj = Path(a.project).resolve()
ver = (proj / "ProjectSettings/ProjectVersion.txt").read_text().split("m_EditorVersion:")[1].split()[0]
unity = f"/Applications/Unity/Hub/Editor/{ver}/Unity.app/Contents/MacOS/Unity"
out = proj / "Logs/floataudit.txt"; out.unlink(missing_ok=True)
rc = subprocess.run([unity, "-batchmode", "-nographics", "-quit", "-projectPath", str(proj), "-executeMethod", "FragileCargo.EditorTools.FloatAudit.Gate", "-logFile", str(proj / "Logs/floatgate.log")], timeout=170, cwd=proj).returncode
if not out.exists(): sys.exit(f"float_gate: no output (rc {rc}); see Logs/floatgate.log")
lines = out.read_text().splitlines(); print("\n".join(lines[:a.head]))
print("float_gate:", "PASS" if rc == 0 else "FAIL (rc %d)" % rc); sys.exit(rc)
