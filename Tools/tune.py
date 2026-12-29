#!/usr/bin/env python3
"""Edit one field of a Unity text .asset in place (live tuning).
  tune.py <asset-name-or-path> <field> <value>     e.g.  tune.py VehicleConfig_Junker TopSpeed 30
Then the running Editor (Play Mode polls 0.2 s) / a `-livecfg` player picks it up; the resident dev server can exec
FragileCargo.EditorTools.LiveTune.Refresh to apply at once. Top-level scalar fields only (floats, ints, bools). Prints old -> new."""
import os, re, sys, glob

def main():
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    name, field, value = sys.argv[1:]
    if os.path.isfile(name): path = name
    else:
        hits = [p for p in glob.glob(os.path.join(root, "Assets/_Project/**/*.asset"), recursive=True)
                if os.path.splitext(os.path.basename(p))[0] == (name[:-6] if name.endswith(".asset") else name)]
        if len(hits) != 1: sys.exit(f"asset '{name}': {len(hits)} matches")
        path = hits[0]
    lines = open(path).read().split("\n")
    pat = re.compile(r"^(  " + re.escape(field) + r": )(.*)$")
    for i, l in enumerate(lines):
        m = pat.match(l)
        if m:
            lines[i] = m.group(1) + value
            open(path, "w").write("\n".join(lines))
            print(f"{os.path.relpath(path, root)}: {field} {m.group(2)} -> {value}")
            return
    sys.exit(f"field '{field}' not found at top level of {path}")

main()
