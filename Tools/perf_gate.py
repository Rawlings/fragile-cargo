#!/usr/bin/env python3
"""Perf regression gate over desert_perf.py output (engine-free; the probe itself is the only 'run' step).
  python3 Tools/perf_gate.py --level amazon|desert [--log FILE ...] [--same-session-control LOG] [--record [--session LABEL]]
  - --log FILE (repeatable): desert_perf.py logs: '<pose> full <avg ms> <p95> <min> <cpuSubmit>' rows and
    '[PERF] <pose> counters: tris=.. draws=.. batches=.. setPass=..' lines. Without --log, runs desert_perf.py once against the
    level's player (Builds/GameAmazon | Builds/GameDesert) if it exists (the ~60 s probe, no soak).
  HARD GATE = exact counters (identical for identical content, immune to machine state), vs Tools/perf_baseline_<level>.json:
    FAIL when median tris delta > +2 %, median draws delta > +5 %, any pose tris > +10 %, or any pose tris < -30 % (half the scene
    missing / streaming unfinished at capture; also trips when the STORED baseline pose was inflated by an extra render in its frame).
    Probe lines marked 'unstable=1' (the recorder could not get two agreeing single-render frames) FAIL too.
  ms are ADVISORY: GPU ms drift > 2 ms between sessions (a stored baseline is another machine state). They FAIL only when you pass
    --same-session-control LOG (a probe log of the unchanged build taken in the SAME session as --log); that control's ms then
    replace the stored ms: FAIL when median delta > +0.7 ms or any pose > +1.5 ms. Without it the ms deltas are printed as ADVISORY.
  The FIRST pose of a log is the warm-up frame after launch (30 ms outliers): excluded from every ms median/cap (counters still count).
  No per-pose ms cap (the old t01_basecamp 22 ms cap was that warm-up pose): dropped, documented in DECISIONS.
  --record [--session LABEL]: writes counters + ms (per-pose median of up to 3 logs) and the session (label, host, git sha, time)."""
import argparse, json, re, socket, statistics, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
MAX_MEDIAN, MAX_POSE = 0.7, 1.5            # ms (same-session only)
MAX_TRIS_MED, MAX_DRAWS_MED, MAX_TRIS_POSE = 2.0, 5.0, 10.0   # percent (hard)
MIN_TRIS_POSE = -30.0   # percent (hard): a pose far BELOW the baseline = 'half the scene missing' (or a baseline inflated by a stray extra render)
PLAYERS = {"amazon": "Builds/GameAmazon", "desert": "Builds/GameDesert"}
POSES = {"amazon": "Tools/poses/look_poses_amazon.txt", "desert": "Tools/poses/look_poses_desert_lod.txt"}
LINE = re.compile(r"^(\S+) full ([\d.]+) ([\d.]+) ([\d.]+) ([\d.]+)\s*$", re.M)
CTR = re.compile(r"\[PERF\] (\S+) counters: tris=(\d+) draws=(\d+) batches=(\d+) setPass=(\d+)")
FIELDS = ("tris", "draws", "batches", "setPass")


def parse(text):
    """{pose: avg ms} from the 'full' rows (last row wins; dict order = probe order, first = warm-up pose)."""
    return {m.group(1): float(m.group(2)) for m in LINE.finditer(text)}


def parse_counters(text):
    """{pose: {tris,draws,batches,setPass}} from '[PERF] pose counters:' lines (last wins)."""
    return {m.group(1): dict(zip(FIELDS, map(int, m.groups()[1:]))) for m in CTR.finditer(text)}


def parse_unstable(text):
    """Poses whose '[PERF] <pose> counters:' line says unstable=1 (no two agreeing single-render frames)."""
    return sorted(set(re.findall(r"\[PERF\] (\S+) counters:[^\n]*unstable=1", text)))


def _poses(runs):
    out = []
    for r in runs: out += [p for p in r if p not in out]
    return out


def median_logs(runs):
    return {p: round(statistics.median([r[p] for r in runs if p in r]), 2) for p in _poses(runs)}


def median_counters(runs):
    return {p: {f: int(statistics.median([r[p][f] for r in runs if p in r])) for f in FIELDS} for p in _poses(runs)}


def pct(b, c): return 100.0 * (c - b) / b if b else 0.0


def compare_counters(base, cur):
    """HARD gate. Returns (ok, rows, notes); rows = (pose, base tris, cur tris, tris %, draws %)."""
    rows = [(p, base[p]["tris"], cur[p]["tris"], pct(base[p]["tris"], cur[p]["tris"]), pct(base[p]["draws"], cur[p]["draws"]))
            for p in base if p in cur]
    if not rows: return False, rows, ["FAIL no counter poses in common with the baseline"]
    ok, notes = True, []
    mt, md = statistics.median(r[3] for r in rows), statistics.median(r[4] for r in rows)
    notes.append("counters: median tris %+.2f %% (limit +%.0f), median draws %+.2f %% (limit +%.0f), %d poses" % (mt, MAX_TRIS_MED, md, MAX_DRAWS_MED, len(rows)))
    if mt > MAX_TRIS_MED: ok = False; notes.append("FAIL median tris delta over limit")
    if md > MAX_DRAWS_MED: ok = False; notes.append("FAIL median draws delta over limit")
    for p, b, c, t, d in rows:
        if t > MAX_TRIS_POSE: ok = False; notes.append("FAIL pose %s tris %+.1f %% (limit +%.0f)" % (p, t, MAX_TRIS_POSE))
        if t < MIN_TRIS_POSE: ok = False; notes.append("FAIL pose %s tris %+.1f %% (limit %.0f): about half the geometry missing (or the baseline pose is inflated)" % (p, t, MIN_TRIS_POSE))
    gone = sorted(set(base) - set(cur))
    if gone: notes.append("counters missing from run (not compared): " + ", ".join(gone))
    return ok, rows, notes


def compare(base, cur, enforce=True):
    """ms comparison, warm-up (first pose of either side) excluded. Returns (ok, rows, notes); with enforce=False ok is always True
    and the notes say ADVISORY. rows = (pose, base, cur, delta)."""
    skip = {next(iter(base), None), next(iter(cur), None)}
    rows = [(p, base[p], cur[p], cur[p] - base[p]) for p in base if p in cur and p not in skip]
    if not rows: return not enforce, rows, ["no ms poses in common with the baseline (warm-up pose excluded)"]
    tag = "" if enforce else "ADVISORY (different session, never fails) "
    word = "FAIL" if enforce else "advisory:"
    notes, ok = [], True
    med = statistics.median(r[3] for r in rows)
    notes.append("%sms median delta %+.2f ms (limit +%.1f), warm-up pose excluded" % (tag, med, MAX_MEDIAN))
    if med > MAX_MEDIAN: ok = False; notes.append("%s median ms delta over limit" % word)
    for p, b, c, d in rows:
        if d > MAX_POSE: ok = False; notes.append("%s pose %s %+.2f ms (limit +%.1f)" % (word, p, d, MAX_POSE))
    return (ok or not enforce), rows, notes


def baseline_path(level): return ROOT / "Tools" / ("perf_baseline_%s.json" % level)


def session_info(label):
    try: sha = subprocess.run(["git", "rev-parse", "--short", "HEAD"], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    except Exception: sha = ""
    return {"label": label or "", "host": socket.gethostname(), "git": sha, "time": time.strftime("%Y-%m-%d %H:%M")}


def run_probe(level):
    player = ROOT / PLAYERS[level]
    if not player.exists(): print("perf_gate: no --log and no player at %s (build it first)" % player); return None
    out = "Logs/perf_gate_" + level
    r = subprocess.run([sys.executable, "Tools/desert_perf.py", "--player", PLAYERS[level], "--poses", POSES[level], "--out", out], cwd=ROOT, capture_output=True, text=True, timeout=400)
    return r.stdout


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--level", required=True, choices=sorted(PLAYERS)); ap.add_argument("--log", action="append", default=[])
    ap.add_argument("--record", action="store_true"); ap.add_argument("--session", default="")
    ap.add_argument("--same-session-control", default=None, help="probe log of the unchanged build from the SAME session: enables the ms gate")
    a = ap.parse_args(argv)
    texts = [Path(f).read_text(errors="ignore") for f in a.log]
    if not texts:
        t = run_probe(a.level)
        if t is None: return 2
        texts = [t]
    runs = [(parse(t), parse_counters(t)) for t in texts]
    runs = [r for r in runs if r[0] or r[1]]
    if not runs: print("perf_gate: FAIL no 'full'/counters rows parsed"); return 1
    unst = sorted({p for t in texts for p in parse_unstable(t)})
    if unst and not a.record: print("perf_gate: FAIL unstable counters (probe could not get two agreeing frames): " + ", ".join(unst)); return 1
    ms_runs, ctr_runs = [r[0] for r in runs[:3] if r[0]], [r[1] for r in runs[:3] if r[1]]
    bp = baseline_path(a.level)
    if a.record:
        old = json.loads(bp.read_text()) if bp.exists() else {}
        med, ctr = median_logs(ms_runs), median_counters(ctr_runs)
        data = {"note": old.get("note", "recorded by perf_gate.py --record"), "level": a.level, "runs": len(runs[:3]),
                "session": session_info(a.session), "counters": ctr, "poses": med}
        bp.write_text(json.dumps(data, indent=1) + "\n")
        print("perf_gate: recorded %d ms poses + %d counter poses (median of %d logs) -> %s" % (len(med), len(ctr), len(runs[:3]), bp)); return 0
    if not bp.exists(): print("perf_gate: no baseline %s (record one with --record)" % bp); return 2
    bl = json.loads(bp.read_text())
    if not bl.get("counters"): print("perf_gate: baseline %s has no counters (re-record it)" % bp); return 2
    cur_ms, cur_ctr = median_logs(ms_runs), median_counters(ctr_runs)
    ok_c, rows, notes = compare_counters(bl["counters"], cur_ctr)
    print("%-34s %10s %10s %8s %8s" % ("pose", "base tris", "now tris", "tris %", "draws %"))
    for p, b, c, t, d in rows: print("%-34s %10d %10d %+8.2f %+8.2f" % (p, b, c, t, d))
    for n in notes: print(n)
    base_ms, enforce = bl.get("poses", {}), False
    if a.same_session_control:
        ctl = parse(Path(a.same_session_control).read_text(errors="ignore"))
        if not ctl: print("perf_gate: FAIL control log has no 'full' rows"); return 1
        base_ms, enforce = ctl, True
        print("ms baseline = same-session control %s" % a.same_session_control)
    else:
        s = bl.get("session", {})
        print("ms baseline = stored (session %s @ %s): different machine state, ms are ADVISORY" % (s.get("label") or s.get("git") or "unknown", s.get("time", "?")))
    ok_m, mrows, mnotes = compare(base_ms, cur_ms, enforce) if cur_ms else (True, [], ["no ms rows in the log"])
    print("%-34s %7s %7s %7s" % ("pose", "base ms", "now", "delta"))
    for p, b, c, d in mrows: print("%-34s %7.1f %7.1f %+7.2f" % (p, b, c, d))
    for n in mnotes: print(n)
    ok = ok_c and ok_m
    print("perf_gate %s: %s (counters %s, ms %s)" % (a.level, "PASS" if ok else "FAIL", "ok" if ok_c else "FAIL", ("ok" if ok_m else "FAIL") if enforce else "advisory"))
    return 0 if ok else 1


if __name__ == "__main__": sys.exit(main())
