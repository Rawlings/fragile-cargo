"""Shared helpers for Fragile Cargo tooling. Standard library only, Python 3.8+."""
import os
import platform
import re
import subprocess
import sys
import time
from pathlib import Path
from typing import Dict, List, Optional, Tuple

PROJECT_ROOT = Path(__file__).resolve().parent.parent

EXIT_OK = 0
EXIT_PROBLEMS = 1   # compile errors / test failures: the code is wrong
EXIT_TOOLING = 2    # Unity missing, license, timeout, crash: the environment is wrong
EXIT_LOCKED = 3     # project already open in an Editor


def project_version() -> str:
    text = (PROJECT_ROOT / "ProjectSettings" / "ProjectVersion.txt").read_text()
    m = re.search(r"m_EditorVersion:\s*(\S+)", text)
    if not m:
        raise RuntimeError("Cannot read m_EditorVersion from ProjectSettings/ProjectVersion.txt")
    return m.group(1)


def _hub_install_roots() -> List[Path]:
    roots = []  # type: List[Path]
    system = platform.system()
    if system == "Darwin":
        roots += [Path("/Applications/Unity/Hub/Editor")]
        sec = Path.home() / "Library/Application Support/UnityHub/secondaryInstallPath.json"
    elif system == "Windows":
        roots += [Path(os.environ.get("ProgramFiles", r"C:\Program Files")) / "Unity" / "Hub" / "Editor"]
        sec = Path(os.environ.get("APPDATA", "")) / "UnityHub" / "secondaryInstallPath.json"
    else:
        roots += [Path.home() / "Unity" / "Hub" / "Editor"]
        sec = Path.home() / ".config/UnityHub/secondaryInstallPath.json"
    try:
        custom = sec.read_text().strip().strip('"')
        if custom:
            roots.insert(0, Path(custom))
    except OSError:
        pass
    return roots


def find_editor(version: Optional[str] = None) -> Optional[Path]:
    """Locate the Unity executable for the project's pinned version. UNITY_EDITOR overrides."""
    override = os.environ.get("UNITY_EDITOR")
    if override:
        return Path(override) if Path(override).exists() else None
    version = version or project_version()
    system = platform.system()
    for root in _hub_install_roots():
        if system == "Darwin":
            exe = root / version / "Unity.app" / "Contents" / "MacOS" / "Unity"
        elif system == "Windows":
            exe = root / version / "Editor" / "Unity.exe"
        else:
            exe = root / version / "Editor" / "Unity"
        if exe.exists():
            return exe
    return None


def editor_holds_project() -> bool:
    """True when another Unity process has this project open (POSIX best effort)."""
    if not (PROJECT_ROOT / "Temp" / "UnityLockfile").exists():
        return False
    if platform.system() == "Windows":
        return True  # lockfile present; let Unity confirm
    try:
        out = subprocess.run(["ps", "-ax", "-o", "command="], stdout=subprocess.PIPE,
                             universal_newlines=True, timeout=10).stdout
    except (OSError, subprocess.SubprocessError):
        return True
    needle = str(PROJECT_ROOT).lower()
    for line in out.splitlines():
        low = line.lower()
        if "unity" in low and "-projectpath" in low and needle in low and "-batchmode" not in low:
            return True
    return False  # stale lockfile


def run_unity(unity_args: List[str], log_path: Path, timeout: int) -> Tuple[int, str, bool]:
    """Run Unity in batchmode, streaming its log to log_path. Returns (exit_code, log_text, timed_out)."""
    editor = find_editor()
    if editor is None:
        raise FileNotFoundError(
            "Unity %s not found. Install it with Unity Hub, or set UNITY_EDITOR=/path/to/Unity." % project_version())
    log_path.parent.mkdir(parents=True, exist_ok=True)
    # Log to a FILE, not a pipe: Unity's package-manager / ILPP helpers outlive the editor for a few seconds and
    # keep a pipe open, which made every run wait 5 s in a reader-thread join (measured: 5.7 s process, 11 s wrapper).
    cmd = [str(editor), "-batchmode", "-nographics", "-projectPath", str(PROJECT_ROOT),
           "-logFile", str(log_path)] + unity_args
    started = time.time()
    timed_out = False
    import buildcache
    buildcache.keep_awake()
    proc = subprocess.Popen(cmd, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    try:
        proc.wait(timeout=timeout)
    except subprocess.TimeoutExpired:
        timed_out = True
        proc.kill()
        proc.wait()
    text = log_path.read_text(encoding="utf-8", errors="replace")
    sys.stderr.write("[unity] finished in %.0fs (exit %s), log: %s\n" % (
        time.time() - started, proc.returncode, log_path.relative_to(PROJECT_ROOT)))
    return proc.returncode, text, timed_out


CS_ERROR = re.compile(r"^(?P<loc>[^\n]*?\(\d+,\d+\)): error (?P<code>CS\d+): (?P<msg>.*)$", re.M)
CS_WARN = re.compile(r"^(?P<loc>[^\n]*?\(\d+,\d+\)): warning (?P<code>CS\d+): (?P<msg>.*)$", re.M)

TOOLING_MARKERS = [
    ("No valid Unity Editor license found", "No valid Unity license. Open Unity Hub and sign in / activate a license."),
    ("Failed to activate", "Unity license activation failed."),
    ("Licensing::Module", None),  # informational unless paired with a failure above
    ("another Unity instance is running with this project open",
     "Project is open in another Unity instance. Close it first."),
]

PACKAGE_ERRORS = [
    re.compile(r"^\[Package Manager\].*(?:error|Error|Cannot|Unable).*$", re.M),
    re.compile(r"^An error occurred while resolving packages:.*(?:\n.*){0,6}", re.M),
    re.compile(r"^.*Error adding package:.*$", re.M),
    re.compile(r"^.*Assembly has reference to non-existent assembly.*$", re.M),
    re.compile(r"^.*Assembly '[^']+' will not be loaded due to errors:.*(?:\n.*){0,3}", re.M),
]


def dedupe(items: List[str]) -> List[str]:
    seen = set()
    out = []
    for i in items:
        if i not in seen:
            seen.add(i)
            out.append(i)
    return out


def own_code(loc: str) -> bool:
    return loc.startswith("Assets/_Project") or loc.startswith("Assets\\_Project")


def tooling_problem(log_text: str) -> Optional[str]:
    for marker, message in TOOLING_MARKERS:
        if message and marker in log_text:
            return message
    return None


# ---- resident dev server client (Assets/_Project/Scripts/Editor/Dev/DevServer.cs; started by `python3 Tools/dev.py --serve`) ----
DEV_DIR = PROJECT_ROOT / "Logs" / "lookserver"


def dev_alive() -> bool:
    """True when a resident dev-server Editor for THIS project is running (pid file + live process)."""
    pid = DEV_DIR / "pid"
    if not pid.exists() or not (DEV_DIR / "ready").exists():
        return False
    try:
        return subprocess.run(["kill", "-0", pid.read_text().strip()], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL).returncode == 0
    except OSError:
        return False


def dev_ask(text: str, timeout: float = 240) -> str:
    """Send one command to the resident Editor and wait for its answer (the command file survives domain reloads)."""
    done = DEV_DIR / "done.txt"
    if done.exists():
        done.unlink()
    (DEV_DIR / "cmd.txt").write_text(text)
    t = time.time()
    while not done.exists():
        if time.time() - t > timeout:
            raise TimeoutError("dev server did not answer '%s' within %ss" % (text.split("|")[0], timeout))
        time.sleep(0.05)
    time.sleep(0.02)
    return done.read_text()
