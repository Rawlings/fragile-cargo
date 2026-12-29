#!/usr/bin/env python3
"""Audit: every beat row in Docs/design/CHALLENGES.md ("Active beats" table) must (1) exist in ChallengeZones, (2) have its arc within 15 m of that zone,
(3) have a builder Spec in AmazonChallenges*.cs whose function creates solid pieces. Exit 1 on any miss. Pure text, <1 s."""
import re, sys
from pathlib import Path
R = Path(__file__).resolve().parent.parent
doc = (R / "Docs/design/CHALLENGES.md").read_text()
zones = {n: (float(s), float(l)) for n, s, l in re.findall(r'new Piece\("([^"]+)",\s*([\d.]+)f,\s*([\d.]+)f', (R / "Assets/_Project/Scripts/Core/Level/ChallengeZones.cs").read_text())}
src = "".join(p.read_text() for p in sorted((R / "Assets/_Project/Scripts/Editor/Levels/Amazon").glob("AmazonChallenges*.cs")))
specs = dict(re.findall(r'Name = "([^"]+)".*?Build = \(s, l\) => (\w+)\(', src))
SOLID = re.compile(r'\b(Block|Slab|SlabCollider|VisualSlab|Boulder|LogAlong|Post|Cube|Capsulify|AddLooseLog|AddLooseBarrel|Ramp|Deck|Pit|RailPost|Decal)\(')
sec = doc.split("## Active beats", 1)[1].split("\n## ", 1)[0]
bad = 0
for m in re.finditer(r'^\| ([^|]+?) \| (\d+) \|', sec, re.M):
    name, arc = m.group(1), float(m.group(2))
    if name == "Beat": continue
    z = zones.get(name); fn = specs.get(name); why = None
    if z is None: why = "no ChallengeZones piece"
    elif not (z[0] - 15 <= arc <= z[0] + z[1] + 15): why = f"arc {arc} not within 15 m of zone {z}"
    elif fn is None: why = "no builder Spec"
    else:
        body = re.search(r'static void ' + fn + r'\(.*?\n        \}\n', src, re.S)
        if not body or len(SOLID.findall(body.group(0))) < 3: why = f"builder {fn} makes < 3 solid pieces"
    print(("FAIL " if why else "ok   ") + name + (" - " + why if why else "")); bad += bool(why)
sys.exit(1 if bad else 0)
