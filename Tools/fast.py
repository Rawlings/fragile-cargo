#!/usr/bin/env python3
"""The fast test lane: compiles FragileCargo.* assemblies with Unity's own Roslyn and runs the EditMode tests on Unity's Mono,
without starting the Editor. Works while the Editor has the project open. About 1-4 s, instant when nothing changed.

  fast.py                 compile everything, run every engine-free test (the inner loop)
  fast.py <name|name>     only tests whose full name contains one of the names (never cached)
  fast.py --compile-only  compile all runtime + editor + test assemblies, run nothing
  fast.py --force         ignore the cache
  fast.py --learn         add tests that turned out to need the engine to Tools/fast/editor-only.txt (check the diff!)
  fast.py --editor-only   print the classes listed in editor-only.txt
  fast.py --serve         start the warm daemon; later runs use it by itself (--stop ends it, --no-daemon or FC_FAST_DAEMON=0 skips it)

Needs Library/Bee/artifacts/*/FragileCargo.*.rsp (written by Unity on import; open the project once). Third-party assemblies
(FishNet, Facepunch, UnityEngine.UI...) are referenced as Unity built them, never recompiled. Not covered: anything touching the
native engine (editor-only.txt), FishNet IL post-processing (codegen), PlayMode tests (compiled but not run).
"""
import json, os, socket, sys, time

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
HERE = os.path.join(ROOT, "Tools", "fast")
OUT = os.path.join(ROOT, ".local", "fast")
SOCK = os.path.join(OUT, "fast.sock")
IDLE_EXIT = 1200   # the daemon exits after this many idle seconds


def code_sig():
    """Changes whenever this script or the runner changes: a daemon started from older code must not answer."""
    return ["%d:%d" % (os.stat(p).st_mtime_ns, os.stat(p).st_size) for p in (os.path.abspath(__file__), os.path.join(HERE, "Runner.cs"))]


def ask_daemon(args):
    """Runs the request on the warm daemon. Returns the exit code, or None when there is no (usable) daemon: the caller then runs in-process."""
    if not os.path.exists(SOCK):
        return None
    client = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM)
    try:
        client.settimeout(1.0)
        client.connect(SOCK)
        client.settimeout(600)
        client.sendall((json.dumps({"args": args, "sig": code_sig()}) + "\n").encode())
        data = b""
        while True:
            chunk = client.recv(65536)
            if not chunk:
                break
            data += chunk
        reply = json.loads(data.decode())
    except (OSError, ValueError):
        return None
    finally:
        client.close()
    if reply.get("restart"):
        return None
    sys.stdout.write(reply["out"])
    sys.stdout.flush()
    return reply["code"]


if __name__ == "__main__" and not {"--serve", "--serve-foreground", "--stop", "--no-daemon"} & set(sys.argv[1:]) and os.environ.get("FC_FAST_DAEMON") != "0":
    _code = ask_daemon(sys.argv[1:])
    if _code is not None:
        sys.exit(_code)

import concurrent.futures, contextlib, fcntl, glob, hashlib, io, re, subprocess, threading, traceback
EDITOR_ONLY = os.path.join(HERE, "editor-only.txt")
SCRIPTS = "Assets/_Project/Scripts"
PREFIX = "FragileCargo."
SHARDS = max(1, min(4, (os.cpu_count() or 4) // 2))


def library():
    own = os.path.join(ROOT, "Library")
    if glob.glob(os.path.join(own, "Bee", "artifacts", "*", PREFIX + "Core.rsp")):
        return own
    common = os.path.join(ROOT, subprocess.check_output(["git", "-C", ROOT, "rev-parse", "--git-common-dir"], text=True).strip())
    return os.path.join(os.path.dirname(common), "Library")


LIBRARY = library()


def unity():
    version = re.search(r"m_EditorVersion: (\S+)", open(os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt")).read()).group(1)
    base = os.environ.get("UNITY_CONTENTS") or "/Applications/Unity/Hub/Editor/%s/Unity.app/Contents" % version
    scripting = os.path.join(base, "Resources", "Scripting")
    if not os.path.isdir(scripting):
        sys.exit("fast: Unity %s not found at %s (set UNITY_CONTENTS)" % (version, base))
    return scripting


FILE_HASHES = {}   # path -> [mtime_ns, size, sha1 of contents]; a file is re-read only when its mtime or size changed


def file_hash(path):
    stat = os.stat(path)
    entry = FILE_HASHES.get(path)
    if entry and entry[0] == stat.st_mtime_ns and entry[1] == stat.st_size:
        return entry[2]
    with open(path, "rb") as handle:
        digest = hashlib.sha1(handle.read()).hexdigest()
    FILE_HASHES[path] = [stat.st_mtime_ns, stat.st_size, digest]
    return digest


def fingerprint(paths):
    digest = hashlib.sha1()
    for path in sorted(paths):
        digest.update(path.encode())
        digest.update(file_hash(path).encode())
    return digest.hexdigest()


def tree_stamp():
    """Everything a test may read: path, size and mtime. The cached verdict is only valid for this exact tree.
    Returns (everything, everything except the scripts): the scripts' effect on a test assembly is carried by its compile keys."""
    digest, data = hashlib.sha1(), hashlib.sha1()
    for top in ("Assets/_Project", "ProjectSettings", "Docs", "Tools/fast", "Packages/manifest.json"):
        full = os.path.join(ROOT, top)
        if os.path.isfile(full):
            walk = [(os.path.dirname(full), [], [os.path.basename(full)])]
        else:
            walk = os.walk(full)
        for folder, dirs, files in walk:
            dirs.sort()
            for name in sorted(files):
                stat = os.stat(os.path.join(folder, name))
                line = ("%s/%s %d %d\n" % (folder, name, stat.st_size, stat.st_mtime_ns)).encode()
                digest.update(line)
                if not (name.endswith(".cs") and "/Scripts/" in folder):
                    data.update(line)
    return digest.hexdigest(), data.hexdigest()


def discover():
    """name -> {dir, rsp lines, deps}. Newest rsp per assembly wins; the *.dag with tests (the Editor's) is preferred by mtime."""
    asmdefs = {}
    for path in glob.glob(os.path.join(ROOT, SCRIPTS, "**", "*.asmdef"), recursive=True):
        asmdefs[os.path.splitext(os.path.basename(path))[0]] = os.path.dirname(path)
    found = {}
    for path in glob.glob(os.path.join(LIBRARY, "Bee", "artifacts", "*", PREFIX + "*.rsp")):
        base = os.path.basename(path)
        if base.endswith(".dll.mvfrm.rsp") or base.endswith(".rsp2"):
            continue
        name = base[:-4]
        if name in asmdefs and (name not in found or os.path.getmtime(path) > os.path.getmtime(found[name])):
            found[name] = path
    if not found:
        sys.exit("fast: no compiler settings (Library/Bee/artifacts/*/%s*.rsp); open the project in Unity once" % PREFIX)
    result = {}
    for name, path in found.items():
        lines, deps = [], []
        for line in open(path, encoding="utf-8-sig").read().split("\n"):
            if line.startswith(("-out:", "-refout:", "/additionalfile", "/debug", "/optimize", "-analyzer", "/analyzer", '"Assets', "Assets")):
                continue
            ref = re.match(r'^-r:"?(?:.*/)?(FragileCargo\.[\w.]+?)\.ref\.dll"?$', line)
            if ref:
                deps.append(ref.group(1))
                line = '-r:"%s/%s.ref.dll"' % (OUT, ref.group(1))
            else:
                line = re.sub(r'^(-r:"?)Library/', lambda m: m.group(1) + LIBRARY + "/", line)
            lines.append(line)
        result[name] = {"dir": asmdefs[name], "lines": lines, "deps": deps, "tests": name.endswith(".Tests") or name.endswith("Tests")}
    return result


def sources_of(info, others):
    """All .cs under the asmdef folder, minus folders owned by another asmdef."""
    nested = [i["dir"] for i in others if i["dir"] != info["dir"] and i["dir"].startswith(info["dir"] + os.sep)]
    out = []
    for path in glob.glob(os.path.join(info["dir"], "**", "*.cs"), recursive=True):
        if not any(path.startswith(n + os.sep) for n in nested):
            out.append(os.path.relpath(path, ROOT))
    return sorted(out)


_warm, _gate = False, threading.Lock()


def csc(scripting, rsp):
    """The first call of a process goes alone, under a machine-wide lock: parallel first calls each start their own VBCSCompiler
    (hundreds of MB each, idle for 10 minutes), which is where the leaked compiler servers came from."""
    global _warm
    if not _warm:
        with _gate:
            if not _warm:
                with open("/tmp/fc-csc-start.lock", "w") as machine:
                    fcntl.flock(machine, fcntl.LOCK_EX)
                    result = csc_run(scripting, rsp)
                _warm = True
                return result
    return csc_run(scripting, rsp)


def csc_run(scripting, rsp):
    return subprocess.run([os.path.join(scripting, "NetCoreRuntime", "dotnet"), os.path.join(scripting, "DotNetSdkRoslyn", "csc.dll"),
                           "/noconfig", "/shared", "@" + rsp], cwd=ROOT, capture_output=True, text=True)


def levels(asms):
    done, order = set(), []
    remaining = dict(asms)
    while remaining:
        ready = [n for n, a in remaining.items() if all(d in done or d not in asms for d in a["deps"])]
        if not ready:
            sys.exit("fast: dependency cycle among " + ", ".join(remaining))
        order.append(sorted(ready))
        done.update(ready)
        for n in ready:
            del remaining[n]
    return order


def build(scripting, state, asms, compile_only):
    """Compiles only what changed; a body-only edit leaves the reference assembly identical so dependents are not rebuilt."""
    built, failed = [], []
    hashes = {}
    keys = state.setdefault("keys", {})
    for level in levels(asms):
        def one(name):
            info = asms[name]
            sources = sources_of(info, list(asms.values()))
            lines = info["lines"] + ['-out:"%s/%s.dll"' % (OUT, name), '-refout:"%s/%s.ref.dll"' % (OUT, name), "/debug-", "/optimize-"]
            key = fingerprint(sources) + hashlib.sha1("\n".join(lines).encode()).hexdigest() + "".join(hashes.get(d, "") for d in info["deps"])
            if keys.get(name) == key and os.path.exists(os.path.join(OUT, name + ".dll")):
                return name, False, None
            rsp = os.path.join(OUT, name + ".rsp")
            open(rsp, "w").write("\n".join(lines + ['"%s"' % s for s in sources]))
            result = csc(scripting, rsp)
            if result.returncode:
                errors = [l for l in (result.stdout + result.stderr).split("\n") if " error " in l]
                keys.pop(name, None)
                return name, True, errors[:15] or [(result.stdout + result.stderr)[-1500:]]
            keys[name] = key
            return name, True, None
        with concurrent.futures.ThreadPoolExecutor(4) as pool:
            for name, did, errors in pool.map(one, [n for n in level if not any(d in failed for d in asms[n]["deps"])]):
                if errors:
                    failed.append(name)
                    print("\n".join(errors))
                    print("fast: FAILED, %s does not compile" % name)
                elif did:
                    built.append(name.replace(PREFIX, ""))
        for n in level:
            ref = os.path.join(OUT, n + ".ref.dll")
            hashes[n] = fingerprint([ref]) if os.path.exists(ref) else ""
        for n in level:   # dependents of a failed assembly cannot be checked
            if any(d in failed for d in asms[n]["deps"]) and n not in failed:
                failed.append(n)
                print("fast: skipped %s (a dependency does not compile)" % n)
    return built, failed


def build_runner(scripting, state):
    source = os.path.join(HERE, "Runner.cs")
    key = fingerprint([source])
    exe = os.path.join(OUT, "Runner.exe")
    if state.get("runner") == key and os.path.exists(exe):
        return
    nunit = glob.glob(os.path.join(LIBRARY, "PackageCache", "com.unity.ext.nunit*", "net40", "unity-custom", "nunit.framework.dll"))[0]
    api = os.path.join(scripting, "UnityReferenceAssemblies", "unity-4.8-api")
    rsp = os.path.join(OUT, "runner.rsp")
    open(rsp, "w").write("\n".join(["-target:exe", "-nostdlib+", "/nologo", '-out:"%s"' % exe, '-r:"%s"' % nunit]
                                   + ['-r:"%s/%s.dll"' % (api, a) for a in ("mscorlib", "System", "System.Core")] + ['"%s"' % source]))
    result = csc(scripting, rsp)
    if result.returncode:
        sys.exit("fast: the test runner does not compile\n" + result.stdout)
    with open(os.path.join(OUT, "nunit.framework.dll"), "wb") as handle:
        handle.write(open(nunit, "rb").read())
    state["runner"] = key


class WarmRunners:
    """Daemon only: long-lived `Runner.exe --serve` processes, one per shard. Saves Mono start-up and the runtime's JIT; each request
    still gets a fresh AppDomain, so tests see no state from earlier runs. Any trouble -> None, and the caller spawns a process."""

    def __init__(self):
        self.procs, self.stamp = {}, None

    def ask(self, mono, shards, index, fields):
        exe = os.path.join(OUT, "Runner.exe")
        stamp = (os.stat(exe).st_mtime_ns, shards)
        if stamp != self.stamp:
            self.close()
            self.stamp = stamp
        proc = self.procs.get(index)
        try:
            if proc is None or proc.poll() is not None:
                proc = self.procs[index] = subprocess.Popen([mono, exe, "--serve"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                                            stderr=subprocess.DEVNULL, cwd=ROOT, text=True)
            proc.stdin.write("\t".join(fields) + "\n")
            proc.stdin.flush()
            lines = []
            while True:
                line = proc.stdout.readline()
                if line == "":
                    raise OSError("runner died")
                if line.rstrip("\n") == "END":
                    break
                lines.append(line)
        except (OSError, ValueError):
            self.procs.pop(index, None)
            if proc is not None and proc.poll() is None:
                proc.kill()
            return None
        reply = "".join(lines)
        return None if reply.startswith("CRASH ") else reply

    def close(self):
        for proc in self.procs.values():
            proc.kill()
        self.procs = {}


WARM = None


def search_dirs(scripting, test_names):
    dirs = [OUT]
    for name in test_names:
        for line in open(os.path.join(OUT, name + ".rsp")):
            match = re.match(r'-r:"?(.*?)"?\s*$', line)
            if match and "NetStandard" not in line and "/ref/" not in line:
                dirs.append(os.path.dirname(os.path.join(ROOT, match.group(1))))
    dirs += glob.glob(os.path.join(LIBRARY, "Bee", "artifacts", "*", "")) + [os.path.join(LIBRARY, "ScriptAssemblies")]
    dirs += [os.path.join(scripting, "Managed", "UnityEngine"), os.path.join(scripting, "Managed")]
    path = os.path.join(OUT, "dirs.txt")
    open(path, "w").write("\n".join(dict.fromkeys(dirs)))
    return path


def run_tests(scripting, state, only, test_names, to_run):
    mono = os.path.join(scripting, "MonoBleedingEdge", "bin", "mono")
    dirs = search_dirs(scripting, test_names)
    shards = 1 if only else SHARDS
    plan, load = {}, [0.0] * shards
    for name, seconds in sorted(state.get("times", {}).items(), key=lambda kv: -kv[1]):
        index = load.index(min(load))
        plan[name] = index
        load[index] += seconds + 0.01
    plan_file = os.path.join(OUT, "plan.txt")
    open(plan_file, "w").write("".join("%s %d\n" % kv for kv in plan.items()))
    dlls = ";".join(os.path.join(OUT, n + ".dll") for n in to_run)

    def shard(index):
        fields = [dlls, dirs, EDITOR_ONLY, plan_file, str(index), str(shards), only]
        if WARM is not None:
            reply = WARM.ask(mono, shards, index, fields)
            if reply is not None:
                return subprocess.CompletedProcess([], 0, reply, "")
        return subprocess.run([mono, os.path.join(OUT, "Runner.exe")] + fields, cwd=ROOT, capture_output=True, text=True, timeout=300)

    with concurrent.futures.ThreadPoolExecutor(shards) as pool:
        results = list(pool.map(shard, range(shards)))
    failures, engine, totals, per_asm = [], [], {"passed": 0, "failed": 0, "engine": 0}, {}
    for result in results:
        lines = result.stdout.split("\n")
        summary = next((l for l in reversed(lines) if l.startswith("RESULT ")), None)
        if summary is None:
            print(result.stdout[-3000:], result.stderr[-3000:])
            sys.exit("fast: FAILED, a test process died before finishing")
        for key, value in re.findall(r"(\w+)=(\d+)", summary):
            totals[key] += int(value)
        for line in lines:
            if line.startswith("ASM "):
                _, name, *counts = line.split()
                total = per_asm.setdefault(name, [0, 0, 0])
                for i, value in enumerate(counts):
                    total[i] += int(value)
        failures += [l[5:] for l in lines if l.startswith("FAIL ")]
        engine += [l.split()[1:3] for l in lines if l.startswith("ENGINE ")]
        if not only:
            state.setdefault("times", {}).update({l.split()[1]: float(l.split()[2]) for l in lines if l.startswith("TIME ")})
    return totals, failures, engine, per_asm


def listed():
    if not os.path.exists(EDITOR_ONLY):
        return []
    return [l.split("#")[0].strip() for l in open(EDITOR_ONLY) if l.split("#")[0].strip()]


def learn(engine):
    entries = set(listed()) | {"%s.%s" % (c, m.rstrip(":").split("(")[0]) for c, m in engine}
    header = ("# Tests that need the Unity engine (scenes, GameObjects, physics, assets), so the fast lane skips them and the Editor\n"
              "# runs them (Tools/unity_test.py). Written by `fast.py --learn`; review the diff. Prefer making a rule testable\n"
              "# without the engine over adding to this.\n")
    open(EDITOR_ONLY, "w").write(header + "".join(e + "\n" for e in sorted(entries)))


def impl_keys(asms):
    """Per assembly: the contents of its compiled dll plus those of everything it depends on (a body-only edit deep down shows up;
    csc output is deterministic, so a comment-only edit does not)."""
    out = {}
    for level in levels(asms):
        for name in level:
            dll = os.path.join(OUT, name + ".dll")
            out[name] = hashlib.sha1((file_hash(dll) + "".join(out.get(d, "") for d in asms[name]["deps"])).encode()).hexdigest()
    return out


def main(args):
    if "--editor-only" in args:
        print("\n".join(sorted({e.split("(")[0].rsplit(".", 1)[0] for e in listed()})))
        return
    start = time.time()
    os.chdir(ROOT)
    os.makedirs(OUT, exist_ok=True)
    state_file = os.path.join(OUT, "state.json")
    lock = open(os.path.join(OUT, "lock"), "w")
    fcntl.flock(lock, fcntl.LOCK_EX)
    state = json.load(open(state_file)) if os.path.exists(state_file) else {}
    FILE_HASHES.clear()
    FILE_HASHES.update(state.get("hashes", {}))
    compile_only = "--compile-only" in args
    force = "--force" in args or "--learn" in args
    only = next((a for a in args if not a.startswith("--")), "")
    stamp, data_stamp = tree_stamp()
    if not only and not compile_only and not force and state.get("green", {}).get("stamp") == stamp:
        print("fast: ok | %d passed, %d editor-only | cached (nothing changed since the last green run) %.2f s"
              % (state["green"]["passed"], len(listed()), time.time() - start))
        return
    scripting = unity()
    try:
        asms = discover()
        build_runner(scripting, state)
        built, failed = build(scripting, state, asms, compile_only)
        compiled = time.time()
        if failed:
            print("fast: FAILED | compile errors in %s" % ", ".join(failed))
            state["green"] = {}
            sys.exit(1)
        if compile_only:
            print("fast: ok | compiled %d assemblies (%s) | compile %.1f s" % (len(asms), "+".join(built) or "all cached", compiled - start))
            return
        test_names = sorted(n for n, a in asms.items() if a["tests"] and "PlayMode" not in n)
        # A test assembly whose own code, dependencies and data files are unchanged since it last passed is not run again.
        implementation = impl_keys(asms)
        green = state.setdefault("asm_green", {})
        wanted = {n: hashlib.sha1((implementation[n] + data_stamp).encode()).hexdigest() for n in test_names}
        cached = [n for n in test_names if not only and not force and green.get(n, {}).get("key") == wanted[n]]
        to_run = [n for n in test_names if n not in cached]
        totals, failures, engine = {"passed": sum(green[n]["passed"] for n in cached), "failed": 0, "engine": 0}, [], []
        if to_run:
            ran, failures, engine, per_asm = run_tests(scripting, state, only, test_names, to_run)
            for key, value in ran.items():
                totals[key] += value
            if not only:
                for name in to_run:
                    counts = per_asm.get(name)
                    if counts and counts[1] == 0 and counts[2] == 0 and "--learn" not in args:
                        green[name] = {"key": wanted[name], "passed": counts[0]}
                    else:
                        green.pop(name, None)
        if "--learn" in args and engine:
            learn(engine)
            print("fast: added %d engine tests to editor-only.txt" % len(engine))
            engine = []
        for name, seconds in state.get("times", {}).items():
            if not only and seconds > 2.0:
                print("SLOW %s %.1f s" % (name.rsplit(".", 1)[-1], seconds))
        for line in failures[:20]:
            print("FAIL " + line)
        for cls, method in engine[:10]:
            print("NEEDS ENGINE %s %s (run `fast.py --learn` if that is intended)" % (cls, method.rstrip(":")))
        bad = totals["failed"] + len(engine)
        print("fast: %s | %d passed, %d editor-only | compile %.1f s (%s) tests %.1f s%s" % (
            "FAILED, %d" % bad if bad else "ok", totals["passed"], len(listed()), compiled - start,
            "+".join(built) or "cached", time.time() - compiled,
            " (%d of %d test assemblies unchanged)" % (len(cached), len(test_names)) if cached else ""))
        if not only:
            state["green"] = {"stamp": stamp, "passed": totals["passed"]} if not bad else {}
        if bad or totals["passed"] == 0:
            sys.exit(1)
    finally:
        state["hashes"] = FILE_HASHES
        json.dump(state, open(state_file, "w"))


def run_captured(args):
    """main() with its output captured: what the daemon returns to the client. Same exit codes as a direct run."""
    buffer = io.StringIO()
    code = 0
    with contextlib.redirect_stdout(buffer), contextlib.redirect_stderr(buffer):
        try:
            main(args)
        except SystemExit as exit_:
            if isinstance(exit_.code, str):
                print(exit_.code)
                code = 1
            else:
                code = exit_.code or 0
        except Exception:
            traceback.print_exc()
            code = 1
    return code, buffer.getvalue()


def serve():
    """The warm daemon: one process that answers fast.py requests over a unix socket. Keeps the file-hash cache, the thread pool and
    the compiler-server connection warm. Exits when this script or the runner changes, when idle, or on `fast.py --stop`."""
    os.makedirs(OUT, exist_ok=True)
    os.chdir(ROOT)
    global WARM
    WARM = WarmRunners()
    signature = code_sig()
    if os.path.exists(SOCK):
        os.unlink(SOCK)
    listener = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM)
    listener.bind(SOCK)
    listener.listen(4)
    with open(os.path.join(OUT, "daemon.pid"), "w") as handle:
        handle.write(str(os.getpid()))
    try:
        while True:
            listener.settimeout(IDLE_EXIT)
            try:
                conn, _ = listener.accept()
            except socket.timeout:
                return
            with conn:
                data = b""
                while not data.endswith(b"\n"):
                    chunk = conn.recv(65536)
                    if not chunk:
                        break
                    data += chunk
                try:
                    request = json.loads(data.decode())
                except ValueError:
                    continue
                if request.get("args") == ["--stop"]:
                    return
                if request.get("sig") != signature:
                    conn.sendall(json.dumps({"restart": True}).encode())
                    return
                code, out = run_captured(request["args"])
                conn.sendall(json.dumps({"code": code, "out": out}).encode())
    finally:
        WARM.close()
        listener.close()
        for path in (SOCK, os.path.join(OUT, "daemon.pid")):
            if os.path.exists(path):
                os.unlink(path)


def start_daemon():
    if os.path.exists(SOCK) and ask_daemon(["--editor-only"]) is not None:
        print("fast: daemon already running")
        return
    os.makedirs(OUT, exist_ok=True)
    log = open(os.path.join(OUT, "daemon.log"), "w")
    subprocess.Popen([sys.executable, os.path.abspath(__file__), "--serve-foreground"], stdin=subprocess.DEVNULL, stdout=log, stderr=log,
                     start_new_session=True, cwd=ROOT)
    for _ in range(50):
        time.sleep(0.05)
        if os.path.exists(SOCK):
            break
    print("fast: daemon started (exits after %d min idle, `fast.py --stop` ends it)" % (IDLE_EXIT // 60))


def stop_daemon():
    if not os.path.exists(SOCK):
        print("fast: no daemon")
        return
    client = socket.socket(socket.AF_UNIX, socket.SOCK_STREAM)
    try:
        client.settimeout(2)
        client.connect(SOCK)
        client.sendall((json.dumps({"args": ["--stop"]}) + "\n").encode())
        client.recv(1)
    except OSError:
        pass
    client.close()
    time.sleep(0.1)
    if os.path.exists(SOCK):
        os.unlink(SOCK)
    print("fast: daemon stopped")


if __name__ == "__main__":
    argv = [a for a in sys.argv[1:] if a != "--no-daemon"]
    if "--serve" in argv:
        start_daemon()
    elif "--serve-foreground" in argv:
        serve()
    elif "--stop" in argv:
        stop_daemon()
    else:
        main(argv)
