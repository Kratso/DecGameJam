#!/usr/bin/env python3
"""Share one PC's Unity between agent sessions. See docs/workflows/unity-queue.md."""

import argparse
import contextlib
import json
import os
import re
import secrets
import shlex
import shutil
import signal
import sqlite3
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ElementTree
from pathlib import Path

WINDOWS = os.name == "nt"
if WINDOWS:
    import ctypes
    import msvcrt
    from ctypes import wintypes
else:
    import fcntl

OK, FAILED, USAGE, BROKEN, WAITING, DROPPED = range(6)
EXIT_CODES = {
    "passed": OK, "failed": FAILED, "error": BROKEN,
    "cancelled": DROPPED, "superseded": DROPPED,
}
SNAPSHOT_PATHS = [
    "Assets", "Packages", "ProjectSettings", ".gitattributes", ".gitignore",
]
TARGETS = {
    "windows64": ("-buildWindows64Player", "DecGameJam.exe"),
    "linux64": ("-buildLinux64Player", "DecGameJam.x86_64"),
    "macos": ("-buildOSXUniversalPlayer", "DecGameJam.app"),
}
KEEP_RUNS = 20
IDLE_SECONDS = float(os.environ.get("UNITY_QUEUE_IDLE", "20"))
TICKET_STALE_SECONDS = 180

SCHEMA = """
CREATE TABLE IF NOT EXISTS requests (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    kind TEXT, params TEXT, tree TEXT, version TEXT, editor TEXT,
    project TEXT, objects TEXT, source TEXT, agent TEXT, fresh INTEGER,
    timeout REAL, state TEXT DEFAULT 'queued', attempts INTEGER DEFAULT 0,
    run INTEGER, created REAL, finished REAL, result TEXT
);
CREATE TABLE IF NOT EXISTS runs (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    kind TEXT, params TEXT, tree TEXT, version TEXT, state TEXT,
    pid INTEGER, identity TEXT, compiled TEXT, result TEXT,
    started REAL, finished REAL
);
CREATE TABLE IF NOT EXISTS turns (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    token TEXT UNIQUE, agent TEXT, project TEXT, state TEXT,
    ttl REAL, seen REAL, expires REAL
);
CREATE TABLE IF NOT EXISTS settings (name TEXT PRIMARY KEY, value TEXT);
"""


class QueueError(Exception):
    def __init__(self, message, code=BROKEN):
        super().__init__(message)
        self.code = code


def queue_home():
    # Python from the Microsoft Store redirects AppData, which would split the queue.
    home = Path(
        os.environ.get("UNITY_QUEUE_HOME") or Path.home() / ".decgamejam-queue"
    )
    # Bump the version when the schema changes: checkouts may hold different tools.
    home = home.resolve() / "v1"
    home.mkdir(parents=True, exist_ok=True)
    return home


def connect():
    db = sqlite3.connect(queue_home() / "queue.db", timeout=30, isolation_level=None)
    db.row_factory = sqlite3.Row
    db.executescript(SCHEMA)
    return db


@contextlib.contextmanager
def transaction(db):
    db.execute("BEGIN IMMEDIATE")
    try:
        yield
    except BaseException:
        db.execute("ROLLBACK")
        raise
    db.execute("COMMIT")


def is_paused(db):
    return db.execute("SELECT 1 FROM settings WHERE name = 'paused'").fetchone()


# Processes and locks


@contextlib.contextmanager
def worker_lock():
    """Yield whether this process holds the worker lock. The OS frees it on a crash."""
    with open(queue_home() / "worker.lock", "a+b") as handle:
        try:
            if WINDOWS:
                handle.seek(0)
                msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            yield False
            return
        try:
            yield True
        finally:
            if WINDOWS:
                handle.seek(0)
                msvcrt.locking(handle.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(handle, fcntl.LOCK_UN)


def process_identity(pid):
    """Return the start time of a live process, so a reused pid is not mistaken for it."""
    if WINDOWS:
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel.OpenProcess.restype = wintypes.HANDLE
        kernel.OpenProcess.argtypes = [wintypes.DWORD, wintypes.BOOL, wintypes.DWORD]
        kernel.GetProcessTimes.argtypes = (
            [wintypes.HANDLE] + [ctypes.POINTER(wintypes.FILETIME)] * 4
        )
        kernel.GetExitCodeProcess.argtypes = [
            wintypes.HANDLE, ctypes.POINTER(wintypes.DWORD)
        ]
        kernel.CloseHandle.argtypes = [wintypes.HANDLE]
        handle = kernel.OpenProcess(0x1000, False, pid)
        if not handle:
            return None
        try:
            code = wintypes.DWORD()
            times = [wintypes.FILETIME() for _ in range(4)]
            if not kernel.GetExitCodeProcess(handle, ctypes.byref(code)):
                return None
            if code.value != 259:  # STILL_ACTIVE
                return None
            if not kernel.GetProcessTimes(handle, *map(ctypes.byref, times)):
                return None
            return f"{times[0].dwHighDateTime}:{times[0].dwLowDateTime}"
        finally:
            kernel.CloseHandle(handle)
    found = subprocess.run(
        ["ps", "-o", "stat=,lstart=", "-p", str(pid)],
        capture_output=True, text=True, env={**os.environ, "LC_ALL": "C"},
    ).stdout.split(None, 1)
    if len(found) < 2 or found[0].startswith("Z"):
        return None
    return found[1].strip()


def kill_tree(pid):
    if WINDOWS:
        subprocess.run(
            ["taskkill", "/F", "/T", "/PID", str(pid)],
            capture_output=True, creationflags=subprocess.CREATE_NO_WINDOW,
        )
    else:
        with contextlib.suppress(ProcessLookupError):
            os.killpg(pid, signal.SIGKILL)


def spawn_worker():
    with open(queue_home() / "worker.log", "ab") as log:
        options = {
            "stdin": subprocess.DEVNULL, "stdout": log, "stderr": log,
            "cwd": queue_home(),
        }
        command = [sys.executable, str(Path(__file__).resolve()), "worker"]
        if not WINDOWS:
            subprocess.Popen(command, start_new_session=True, **options)
            return
        flags = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
        try:
            # Outlive agent tools that kill their whole job when a command ends.
            subprocess.Popen(
                command, creationflags=flags | subprocess.CREATE_BREAKAWAY_FROM_JOB,
                **options,
            )
        except OSError:
            subprocess.Popen(command, creationflags=flags, **options)


def ensure_worker(db):
    pending = db.execute(
        "SELECT 1 FROM requests WHERE state IN ('queued', 'running')"
    ).fetchone()
    if not pending or is_paused(db):
        return
    with worker_lock() as free:
        pass
    if free:
        spawn_worker()


# Snapshots


def git(*args, cwd=None, env=None, data=None):
    clean = {k: v for k, v in os.environ.items() if not k.startswith("GIT_")}
    done = subprocess.run(
        ["git", *map(str, args)], cwd=cwd, input=data, capture_output=True,
        env={**clean, **(env or {})},
        creationflags=subprocess.CREATE_NO_WINDOW if WINDOWS else 0,
    )
    if done.returncode:
        raise QueueError(
            f"git {args[0]} failed: {done.stderr.decode(errors='replace').strip()}"
        )
    return done.stdout


def git_text(*args, **options):
    return git(*args, **options).decode("utf-8").strip()


def snapshot_store():
    store = queue_home() / "snapshots"
    if not store.exists():
        # Two first requests can race, so only a finished store gets the real name.
        with tempfile.TemporaryDirectory(dir=queue_home()) as scratch:
            draft = Path(scratch) / "store"
            git("init", "-q", draft)
            git("config", "gc.auto", "0", cwd=draft)
            git("config", "core.longpaths", "true", cwd=draft)
            try:
                draft.rename(store)
            except OSError:
                if not store.exists():
                    raise
    return store / ".git"


def find_project(path):
    try:
        root = Path(git_text("rev-parse", "--show-toplevel", cwd=path)).resolve()
    except (OSError, QueueError) as error:
        raise QueueError(f"{path} is not in a Git checkout: {error}", USAGE)
    version_file = root / "ProjectSettings/ProjectVersion.txt"
    if not version_file.exists():
        raise QueueError(f"{root} is not a Unity project", USAGE)
    version = re.search(
        r"^m_EditorVersion: (\S+)", version_file.read_text(encoding="utf-8"), re.M
    )
    if not version:
        raise QueueError(f"No Unity version in {version_file}", USAGE)
    return root, version.group(1)


def take_snapshot(root):
    """Store the Unity files as they are now, without touching the user's index."""
    if git("ls-files", "-u", cwd=root):
        raise QueueError("Resolve the merge conflicts in this checkout first", USAGE)
    objects = (root / git_text("rev-parse", "--git-path", "objects", cwd=root)).resolve()
    index = root / git_text("rev-parse", "--git-path", "index", cwd=root)
    with tempfile.TemporaryDirectory(dir=queue_home()) as scratch:
        env = {
            "GIT_OBJECT_DIRECTORY": str(snapshot_store() / "objects"),
            "GIT_ALTERNATE_OBJECT_DIRECTORIES": str(objects),
            "GIT_INDEX_FILE": str(Path(scratch) / "full"),
        }
        if index.exists():
            shutil.copy2(index, env["GIT_INDEX_FILE"])
        paths = [
            path for path in SNAPSHOT_PATHS
            if (root / path).exists() or git("ls-files", "--", path, cwd=root)
        ]
        git("add", "-A", "--", *paths, cwd=root, env=env)
        entries = git("ls-files", "-s", "-z", "--", *paths, cwd=root, env=env)
        # A second index holds only these paths, so other files never split a bundle.
        env["GIT_INDEX_FILE"] = str(Path(scratch) / "unity")
        git("update-index", "-z", "--index-info", cwd=root, env=env, data=entries)
        return git_text("write-tree", cwd=root, env=env), str(objects)


def describe_source(root):
    branch = git_text("branch", "--show-current", cwd=root) or "detached HEAD"
    head = git_text("rev-parse", "--short", "HEAD", cwd=root)
    dirty = git("status", "--porcelain", "--", *SNAPSHOT_PATHS, cwd=root)
    return f"{branch} at {head}" + (" with uncommitted changes" if dirty else "")


def checkout_snapshot(request):
    """Put the snapshot in the queue's own checkout and keep its Library warm."""
    runner = queue_home() / f"runner-{request['version']}"
    runner.mkdir(exist_ok=True)
    env = {
        "GIT_DIR": str(snapshot_store()),
        "GIT_WORK_TREE": str(runner),
        "GIT_INDEX_FILE": str(snapshot_store() / f"index-{request['version']}"),
        "GIT_ALTERNATE_OBJECT_DIRECTORIES": request["objects"],
    }
    # A killed Git leaves this behind, and only the worker uses this index.
    Path(env["GIT_INDEX_FILE"] + ".lock").unlink(missing_ok=True)
    git("read-tree", "--reset", "-u", request["tree"], cwd=runner, env=env)
    git("clean", "-ffdq", cwd=runner, env=env)
    return runner


# Unity


def find_editor(version):
    configured = os.environ.get("UNITY_EDITOR_PATH")
    if configured:
        if Path(configured).is_file():
            return configured
        raise QueueError(f"UNITY_EDITOR_PATH does not exist: {configured}")
    if WINDOWS:
        roots = [Path(os.environ["ProgramFiles"]) / "Unity/Hub/Editor"]
        hub, binary = Path(os.environ["APPDATA"]) / "UnityHub", "Editor/Unity.exe"
    elif sys.platform == "darwin":
        roots = [Path("/Applications/Unity/Hub/Editor")]
        hub = Path.home() / "Library/Application Support/UnityHub"
        binary = "Unity.app/Contents/MacOS/Unity"
    else:
        roots = [Path.home() / "Unity/Hub/Editor"]
        hub, binary = Path.home() / ".config/UnityHub", "Editor/Unity"
    with contextlib.suppress(OSError, ValueError):
        custom = json.loads(
            (hub / "secondaryInstallPath.json").read_text(encoding="utf-8")
        )
        if custom:
            roots.insert(0, Path(custom))
    for root in roots:
        if (root / version / binary).is_file():
            return str(root / version / binary)
    raise QueueError(
        f"Unity {version} was not found. Install it with Unity Hub, or set "
        "UNITY_EDITOR_PATH to its executable."
    )


def unity_arguments(kind, params, directory):
    if kind == "compile":
        return ["-quit"]
    if kind == "test":
        # -runTests quits by itself. Adding -quit would stop it before the report.
        arguments = [
            "-runTests", "-testPlatform", params["mode"],
            "-testResults", str(directory / "results.xml"),
        ]
        return arguments + (
            ["-testFilter", params["filter"]] if params["filter"] else []
        )
    flag, name = TARGETS[params["target"]]
    output = directory / "build" / name
    output.parent.mkdir()
    if params["profile"]:
        return ["-quit", "-activeBuildProfile", params["profile"], "-build", str(output)]
    return ["-quit", flag, str(output)]


def split_filter(text):
    return {part.strip() for part in text.split(";") if part.strip()}


def matches(text, name):
    parts = split_filter(text)
    wanted = [part for part in parts if not part.startswith("!")]
    unwanted = [part[1:] for part in parts if part.startswith("!")]

    def hit(pattern):
        return pattern == name or re.search(pattern, name)

    return (not wanted or any(map(hit, wanted))) and not any(map(hit, unwanted))


def can_split(text):
    """Whether results of a wider run can be narrowed to this filter here."""
    try:
        for part in split_filter(text):
            re.compile(part.lstrip("!"))
    except re.error:
        return False
    return True


def filter_covers(wide, narrow):
    if wide == narrow:
        return True
    if not can_split(narrow):
        return False
    if not wide:
        return True
    return "!" not in wide + narrow and bool(split_filter(narrow)) and (
        split_filter(narrow) <= split_filter(wide)
    )


def judge_tests(report, wide, narrow):
    cases = list(ElementTree.parse(report).iter("test-case"))
    if wide != narrow:
        cases = [case for case in cases if matches(narrow, case.get("fullname", ""))]
    failures = []
    for case in cases:
        if case.get("result") == "Failed":
            message = (case.findtext("failure/message") or "").strip()
            failures.append(f"{case.get('fullname')}: {message}".rstrip(": "))
    passed = sum(case.get("result") == "Passed" for case in cases)
    if not cases:
        failures = ["No tests matched this request"]
    return {
        "state": "failed" if failures else "passed",
        "message": f"{passed} of {len(cases)} tests passed",
        "errors": failures,
    }


def inspect_run(kind, params, directory, code):
    """Turn Unity's exit code, log and files into a verdict."""
    log = directory / "editor.log"
    text = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
    errors = list(dict.fromkeys(re.findall(r"^.*\berror CS\d+:.*$", text, re.M)))
    report = directory / "results.xml"
    if kind == "test" and report.exists():
        with contextlib.suppress(ElementTree.ParseError):
            verdict = judge_tests(report, params["filter"], params["filter"])
            return "ok", verdict
    if kind == "compile" and code == 0:
        return "ok", {"state": "passed", "message": "Scripts compile", "errors": []}
    if kind == "build":
        output = directory / "build" / TARGETS[params["target"]][1]
        if code == 0 and output.exists():
            return "ok", {
                "state": "passed", "message": "Build finished", "errors": [],
                "build": str(output),
            }
    if errors:
        # A player build can fail on code that the Editor itself compiles.
        compiled = None if kind == "build" else "failed"
        return compiled, {
            "state": "failed", "message": "Scripts do not compile", "errors": errors,
        }
    tail = [line for line in text.splitlines() if line.strip()][-15:]
    if kind == "build" and re.search(
        r"Build Finished, Result: Fail|BuildFailedException|Error building Player", text
    ):
        return None, {"state": "failed", "message": "Build failed", "errors": tail}
    return None, {
        "state": "error",
        "message": f"Unity stopped without a result (exit code {code})",
        "errors": tail,
    }


# Worker


def run_directory(run):
    return queue_home() / "runs" / str(run)


def answer(request, run):
    """Return this run's result for the request, or None if it does not answer it."""
    if (request["tree"], request["version"]) != (run["tree"], run["version"]):
        return None
    result = json.loads(run["result"])
    if run["compiled"] == "failed":
        return result
    if request["kind"] == "compile":
        if run["compiled"] == "ok":
            return {"state": "passed", "message": "Scripts compile", "errors": []}
        return result if run["kind"] == "compile" else None
    if request["kind"] != run["kind"]:
        return None
    wanted, ran = json.loads(request["params"]), json.loads(run["params"])
    if request["kind"] == "build":
        return result if wanted == ran else None
    if wanted["mode"] != ran["mode"]:
        return None
    if not filter_covers(ran["filter"], wanted["filter"]):
        return None
    if result["state"] == "error":
        return result
    return judge_tests(
        run_directory(run["id"]) / "results.xml", ran["filter"], wanted["filter"]
    )


def settle(db, request, run, result):
    db.execute(
        "UPDATE requests SET state = ?, run = ?, result = ?, finished = ? "
        "WHERE id = ? AND state IN ('queued', 'running')",
        (result["state"], run, json.dumps(result), time.time(), request["id"]),
    )


def settle_from_history(db, request):
    runs = db.execute(
        "SELECT * FROM runs WHERE tree = ? AND version = ? AND state = 'done' "
        "ORDER BY id DESC", (request["tree"], request["version"]),
    ).fetchall()
    for run in runs:
        if not run_directory(run["id"]).exists():
            continue
        result = answer(request, run)
        if result and result["state"] != "error":
            settle(db, request, run["id"], result)
            return True
    return False


def next_launch(requests):
    """Choose one Unity launch that answers as many of these requests as possible."""
    tests = [request for request in requests if request["kind"] == "test"]
    if tests:
        params = json.loads(tests[0]["params"])
        filters = [
            other["filter"] for other in (json.loads(test["params"]) for test in tests)
            if other["mode"] == params["mode"]
        ]
        if "" in filters:
            params["filter"] = ""
        elif "!" not in params["filter"] and can_split(params["filter"]):
            parts = [
                part for text in filters if "!" not in text and can_split(text)
                for part in sorted(split_filter(text))
            ]
            params["filter"] = ";".join(dict.fromkeys(parts))
        return "test", params
    for kind in ("build", "compile"):
        for request in requests:
            if request["kind"] == kind:
                return kind, json.loads(request["params"])


def launch_unity(db, run, command, directory, timeout):
    options = {
        "cwd": directory, "stdin": subprocess.DEVNULL,
        "stdout": subprocess.DEVNULL, "stderr": subprocess.DEVNULL,
    }
    # Lower priority keeps the PC usable while Unity works.
    if WINDOWS:
        options["creationflags"] = (
            subprocess.CREATE_NO_WINDOW | subprocess.BELOW_NORMAL_PRIORITY_CLASS
        )
    else:
        command = ["nice", "-n", "10", *command]
        options["start_new_session"] = True
    process = subprocess.Popen(command, **options)
    try:
        db.execute(
            "UPDATE runs SET pid = ?, identity = ? WHERE id = ?",
            (process.pid, process_identity(process.pid), run),
        )
        deadline = time.time() + timeout
        while process.poll() is None:
            wanted = db.execute(
                "SELECT 1 FROM requests WHERE run = ? AND state = 'running'", (run,)
            ).fetchone()
            if not wanted:
                return None, "Every request for this run was cancelled"
            if time.time() > deadline:
                return None, f"Unity was stopped after {timeout:.0f} seconds"
            time.sleep(0.5)
        return process.returncode, None
    finally:
        if process.poll() is None:
            kill_tree(process.pid)
            process.wait()


def start_run(db, requests, kind, params):
    first = requests[0]
    with transaction(db):
        run = db.execute(
            "INSERT INTO runs (kind, params, tree, version, state, started) "
            "VALUES (?, ?, ?, ?, 'running', ?)",
            (kind, json.dumps(params), first["tree"], first["version"], time.time()),
        ).lastrowid
        joined = []
        for request in requests:
            wanted = json.loads(request["params"])
            if request["kind"] == "compile" or (
                request["kind"] == kind and (
                    wanted == params if kind == "build"
                    else wanted["mode"] == params["mode"]
                    and filter_covers(params["filter"], wanted["filter"])
                )
            ):
                changed = db.execute(
                    "UPDATE requests SET state = 'running', run = ?, "
                    "attempts = attempts + 1 WHERE id = ? AND state = 'queued'",
                    (run, request["id"]),
                )
                if changed.rowcount:
                    joined.append(request)
    return run, joined


def perform(db, requests):
    """Do one launch for requests that share a snapshot."""
    kind, params = next_launch(requests)
    run, joined = start_run(db, requests, kind, params)
    directory = run_directory(run)
    compiled = None
    try:
        directory.mkdir(parents=True)
        if joined:
            runner = checkout_snapshot(joined[0])
            command = [
                joined[0]["editor"], "-batchmode", "-projectPath", str(runner),
                "-logFile", str(directory / "editor.log"),
                *unity_arguments(kind, params, directory),
            ]
            timeout = max(request["timeout"] for request in joined)
            code, stopped = launch_unity(db, run, command, directory, timeout)
            if stopped:
                result = {"state": "error", "message": stopped, "errors": []}
            else:
                compiled, result = inspect_run(kind, params, directory, code)
        else:
            result = {"state": "error", "message": "Nothing left to run", "errors": []}
    except (OSError, QueueError) as error:
        result = {"state": "error", "message": str(error), "errors": []}
    with transaction(db):
        db.execute(
            "UPDATE runs SET state = 'done', compiled = ?, result = ?, finished = ? "
            "WHERE id = ?", (compiled, json.dumps(result), time.time(), run),
        )
        finished = db.execute("SELECT * FROM runs WHERE id = ?", (run,)).fetchone()
        for request in joined:
            reply = answer(request, finished)
            if reply:
                settle(db, request, run, reply)
            else:
                # A failed build says nothing about the Editor's own compile.
                db.execute(
                    "UPDATE requests SET state = 'queued', run = NULL, "
                    "attempts = attempts - 1 WHERE id = ? AND state = 'running'",
                    (request["id"],),
                )


def next_bundle(db):
    oldest = db.execute(
        "SELECT * FROM requests WHERE state = 'queued' ORDER BY id LIMIT 1"
    ).fetchone()
    if not oldest:
        return []
    return [row["id"] for row in db.execute(
        "SELECT id FROM requests WHERE state = 'queued' AND tree = ? AND version = ? "
        "ORDER BY id", (oldest["tree"], oldest["version"]),
    )]


def work_on_bundle(db, ids):
    """Finish these requests before another snapshot changes the checkout."""
    marks = ",".join("?" * len(ids))
    while not is_paused(db):
        requests = []
        for request in db.execute(
            f"SELECT * FROM requests WHERE state = 'queued' AND id IN ({marks}) "
            "ORDER BY id", ids,
        ).fetchall():
            # A fresh request can still use a run that started after it was made.
            if request["fresh"] or not settle_from_history(db, request):
                requests.append(request)
        if not requests:
            return
        perform(db, requests)


def recover(db):
    """Clean up after a worker that died: stop its Unity and queue the work again."""
    for run in db.execute("SELECT * FROM runs WHERE state = 'running'").fetchall():
        if run["pid"] and run["identity"]:
            if process_identity(run["pid"]) == run["identity"]:
                kill_tree(run["pid"])
        db.execute("DELETE FROM runs WHERE id = ?", (run["id"],))
        for request in db.execute(
            "SELECT * FROM requests WHERE run = ? AND state = 'running'", (run["id"],)
        ).fetchall():
            if request["attempts"] >= 2:
                settle(db, request, None, {
                    "state": "error", "errors": [],
                    "message": "The queue worker stopped twice during this request",
                })
            else:
                db.execute(
                    "UPDATE requests SET state = 'queued', run = NULL WHERE id = ?",
                    (request["id"],),
                )


def prune(db):
    for run in db.execute(
        "SELECT id FROM runs WHERE state = 'done' ORDER BY id DESC LIMIT -1 OFFSET ?",
        (KEEP_RUNS,),
    ).fetchall():
        shutil.rmtree(run_directory(run["id"]), ignore_errors=True)
        db.execute("DELETE FROM runs WHERE id = ?", (run["id"],))
    # Source checkouts can move or disappear, and then Git refuses to prune.
    with contextlib.suppress(QueueError):
        git("--git-dir", snapshot_store(), "prune", "--expire=2.days.ago")


def drain(db, idle=IDLE_SECONDS):
    recover(db)
    quiet_since = time.time()
    while not is_paused(db):
        ids = next_bundle(db)
        if ids:
            work_on_bundle(db, ids)
            quiet_since = time.time()
        elif time.time() - quiet_since >= idle:
            break
        else:
            time.sleep(0.5)
    if not next_bundle(db):
        prune(db)


def command_worker(args, db):
    while True:
        with worker_lock() as mine:
            if not mine:
                return OK
            drain(db)
        # A request may arrive after the last look but before the lock is free.
        if is_paused(db) or not next_bundle(db):
            return OK


# Requests


def submit(db, args, kind, params):
    root, version = find_project(args.project)
    editor = find_editor(version)
    if kind == "test":
        packages = "".join(
            path.read_text(encoding="utf-8")
            for path in (
                root / "Packages/manifest.json", root / "Packages/packages-lock.json"
            ) if path.exists()
        )
        if '"com.unity.test-framework"' not in packages:
            raise QueueError(
                "This project does not have the com.unity.test-framework package, "
                "so Unity cannot run tests", USAGE,
            )
    if kind == "build" and params["profile"]:
        if not (root / params["profile"]).is_file():
            raise QueueError(f"No build profile at {params['profile']}", USAGE)
    tree, objects = take_snapshot(root)
    with transaction(db):
        request = db.execute(
            "INSERT INTO requests (kind, params, tree, version, editor, project, "
            "objects, source, agent, fresh, timeout, created) "
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (
                kind, json.dumps(params, sort_keys=True), tree, version, editor,
                str(root), objects, describe_source(root), args.agent, args.fresh,
                args.timeout, time.time(),
            ),
        ).lastrowid
        db.execute(
            "UPDATE requests SET state = 'superseded', finished = ?, result = ? "
            "WHERE state = 'queued' AND project = ? AND kind = ? AND params = ? "
            "AND tree != ?",
            (
                time.time(), json.dumps({
                    "state": "superseded", "errors": [],
                    "message": f"Replaced by request {request} from the same checkout",
                }), str(root), kind, json.dumps(params, sort_keys=True), tree,
            ),
        )
    ensure_worker(db)
    return wait_for(db, request, args.wait, args.json)


def get_request(db, number):
    request = db.execute("SELECT * FROM requests WHERE id = ?", (number,)).fetchone()
    if not request:
        raise QueueError(f"There is no request {number}", USAGE)
    return request


def title(row):
    params = json.loads(row["params"])
    if row["kind"] == "test":
        name = f"{params['mode']} tests"
        return name + (f" matching {params['filter']}" if params["filter"] else "")
    if row["kind"] == "build":
        return f"{params['target']} build" + (
            f" with {params['profile']}" if params["profile"] else ""
        )
    return "compile check"


def report_request(db, request, as_json):
    result = json.loads(request["result"]) if request["result"] else {}
    data = {
        "request": request["id"], "state": request["state"], "work": title(request),
        "source": request["source"], "snapshot": request["tree"],
        "agent": request["agent"], **{
            key: result[key] for key in ("message", "errors", "build") if key in result
        },
    }
    if request["run"]:
        data["log"] = str(run_directory(request["run"]) / "editor.log")
        data["shared_with"] = [row["id"] for row in db.execute(
            "SELECT id FROM requests WHERE run = ? AND id != ? ORDER BY id",
            (request["run"], request["id"]),
        )]
    if request["state"] == "queued":
        data["ahead"] = db.execute(
            "SELECT COUNT(*) FROM requests WHERE state IN ('queued', 'running') "
            "AND id < ?", (request["id"],),
        ).fetchone()[0]
        data["paused"] = bool(is_paused(db))
    if as_json:
        print(json.dumps(data, indent=2))
        return
    print(f"Request {data['request']} {data['state']}: {data['work']}")
    print(f"Source: {data['source']} (snapshot {data['snapshot'][:10]})")
    if "ahead" in data:
        print(f"Requests ahead: {data['ahead']}")
        if data["paused"]:
            print("The queue is paused. Only the person at this PC should resume it.")
    if "message" in data:
        print(data["message"])
    for line in data.get("errors", [])[:30]:
        print(f"  {line}")
    if len(data.get("errors", [])) > 30:
        print(f"  and {len(data['errors']) - 30} more in the log")
    if data.get("build"):
        print(f"Build: {data['build']}")
    if data.get("shared_with"):
        print(f"Same Unity run as requests: {', '.join(map(str, data['shared_with']))}")
    if data.get("log"):
        print(f"Log: {data['log']}")
    if request["state"] in ("queued", "running"):
        print(f"Next: python tools/unity_queue.py wait {request['id']}")


def wait_for(db, number, seconds, as_json):
    deadline = time.time() + seconds
    checked = time.time()
    while True:
        request = get_request(db, number)
        if request["state"] in EXIT_CODES or time.time() >= deadline:
            report_request(db, request, as_json)
            if request["state"] in EXIT_CODES:
                return EXIT_CODES[request["state"]]
            return WAITING if seconds else OK
        if time.time() - checked > 5:
            ensure_worker(db)
            checked = time.time()
        time.sleep(0.5)


def command_compile(args, db):
    return submit(db, args, "compile", {})


def command_test(args, db):
    mode = {"editmode": "EditMode", "playmode": "PlayMode"}[args.mode.lower()]
    return submit(db, args, "test", {"mode": mode, "filter": args.filter.strip()})


def command_build(args, db):
    return submit(
        db, args, "build", {"target": args.target, "profile": args.profile}
    )


def command_wait(args, db):
    get_request(db, args.request)
    ensure_worker(db)
    return wait_for(db, args.request, args.seconds, args.json)


def command_cancel(args, db):
    get_request(db, args.request)
    result = {"state": "cancelled", "message": "Cancelled", "errors": []}
    changed = db.execute(
        "UPDATE requests SET state = 'cancelled', finished = ?, result = ? "
        "WHERE id = ? AND state IN ('queued', 'running')",
        (time.time(), json.dumps(result), args.request),
    )
    if not changed.rowcount:
        raise QueueError(f"Request {args.request} has already ended", USAGE)
    print(f"Request {args.request} cancelled")
    return OK


def command_pause(args, db):
    db.execute("INSERT OR REPLACE INTO settings VALUES ('paused', '1')")
    print("Paused. The current Unity run finishes, and nothing new starts.")
    return OK


def command_resume(args, db):
    db.execute("DELETE FROM settings WHERE name = 'paused'")
    ensure_worker(db)
    print("Resumed.")
    return OK


def command_status(args, db):
    ensure_worker(db)
    expire_turns(db)
    requests = db.execute(
        "SELECT * FROM requests WHERE state IN ('queued', 'running') "
        "OR id > (SELECT COALESCE(MAX(id), 0) - 10 FROM requests) ORDER BY id"
    ).fetchall()
    turns = db.execute(
        "SELECT * FROM turns WHERE state IN ('held', 'waiting') ORDER BY id"
    ).fetchall()
    if args.json:
        print(json.dumps({
            "paused": bool(is_paused(db)),
            "requests": [{
                "request": row["id"], "state": row["state"], "work": title(row),
                "agent": row["agent"], "source": row["source"], "run": row["run"],
            } for row in requests],
            "editor": [{
                "agent": row["agent"], "project": row["project"],
                "state": row["state"], "expires": row["expires"],
            } for row in turns],
        }, indent=2))
        return OK
    if is_paused(db):
        print("PAUSED")
    print("Requests" if requests else "No requests yet")
    for row in requests:
        print(
            f"  {row['id']:>4} {row['state']:<10} {title(row)}, "
            f"{row['agent']}, {row['source']}"
        )
    print("Editor turns" if turns else "Nobody holds the Editor")
    for row in turns:
        left = f", {row['expires'] - time.time():.0f}s left" if row["expires"] else ""
        print(f"  {row['state']:<10} {row['agent']}, {row['project']}{left}")
    return OK


# Editor turns


def expire_turns(db):
    now = time.time()
    db.execute(
        "UPDATE turns SET state = 'expired' WHERE (state = 'held' AND expires < ?) "
        "OR (state = 'waiting' AND seen < ?)", (now, now - TICKET_STALE_SECONDS),
    )


def try_turn(db, token):
    """Take the Editor if it is free and this token is first in line."""
    with transaction(db):
        expire_turns(db)
        turn = db.execute("SELECT * FROM turns WHERE token = ?", (token,)).fetchone()
        if not turn or turn["state"] not in ("waiting", "held"):
            raise QueueError("This Editor turn has ended. Acquire a new one", DROPPED)
        now = time.time()
        if turn["state"] == "waiting":
            db.execute("UPDATE turns SET seen = ? WHERE token = ?", (now, token))
            blocked = is_paused(db) or db.execute(
                "SELECT 1 FROM turns WHERE state = 'held' "
                "OR (state = 'waiting' AND id < ?)", (turn["id"],),
            ).fetchone()
            if blocked:
                return False
        db.execute(
            "UPDATE turns SET state = 'held', expires = MAX(COALESCE(expires, 0), ?) "
            "WHERE token = ?", (now + turn["ttl"], token),
        )
        return True


def acquire_turn(db, args, token=None):
    if not token:
        root, _ = find_project(args.project)
        token = secrets.token_hex(4)
        db.execute(
            "INSERT INTO turns (token, agent, project, state, ttl, seen) "
            "VALUES (?, ?, ?, 'waiting', ?, ?)",
            (token, args.agent, str(root), args.ttl, time.time()),
        )
    deadline = time.time() + args.wait
    while not try_turn(db, token):
        if time.time() >= deadline:
            return token, False
        time.sleep(0.5)
    return token, True


def release_turn(db, token):
    return db.execute(
        "UPDATE turns SET state = 'released' WHERE token = ? "
        "AND state IN ('held', 'waiting')", (token,),
    ).rowcount


def command_acquire(args, db):
    token, held = acquire_turn(db, args, args.token)
    if held:
        print(f"You have the Editor for {args.ttl:.0f} seconds after each command.")
        print(f"Token: {token}")
        return OK
    print("Another session has the Editor. You keep your place in line for "
          f"{TICKET_STALE_SECONDS} seconds.")
    print(f"Next: python tools/unity_queue.py editor acquire --token {token}")
    return WAITING


def command_release(args, db):
    if not release_turn(db, args.token):
        raise QueueError("This Editor turn had already ended", DROPPED)
    print("Released the Editor.")
    return OK


def command_run(args, db):
    steps = [args.command] if args.command else []
    if args.file:
        lines = Path(args.file).read_text(encoding="utf-8").splitlines()
        steps += [
            shlex.split(line) for line in lines
            if line.strip() and not line.strip().startswith("#")
        ]
    if not steps:
        raise QueueError("Give an Editor command after --, or a --file", USAGE)
    cli = shutil.which("unity")
    if not cli:
        raise QueueError(
            "The Unity CLI is not installed. See docs/workflows/unity-queue.md"
        )
    token, held = acquire_turn(db, args, args.token)
    if not held:
        if not args.token:
            release_turn(db, token)
        print("Another session has the Editor. Nothing ran.")
        return WAITING
    try:
        project = db.execute(
            "SELECT project FROM turns WHERE token = ?", (token,)
        ).fetchone()["project"]
        for step in steps:
            try_turn(db, token)
            db.execute(
                "UPDATE turns SET expires = MAX(expires, ?) WHERE token = ?",
                (time.time() + args.timeout + 30, token),
            )
            print(f"> {shlex.join(step)}", flush=True)
            try:
                code = subprocess.run(
                    [cli, "command", "--project-path", project, *step],
                    timeout=args.timeout, stdin=subprocess.DEVNULL,
                ).returncode
            except subprocess.TimeoutExpired:
                raise QueueError(
                    "The Editor did not answer in time and may still be working"
                )
            if code:
                print(f"The Unity CLI stopped with exit code {code}", file=sys.stderr)
                return FAILED
        return OK
    finally:
        if args.token:
            db.execute(
                "UPDATE turns SET expires = ? + ttl WHERE token = ? AND state = 'held'",
                (time.time(), token),
            )
        else:
            release_turn(db, token)


def parse_arguments(argv):
    shared = argparse.ArgumentParser(add_help=False)
    shared.add_argument("--project", default=".", help="a folder in your checkout")
    shared.add_argument(
        "--agent", default=os.environ.get("UNITY_QUEUE_AGENT", "unnamed"),
        help="who is asking, such as claude or codex",
    )
    request = argparse.ArgumentParser(add_help=False, parents=[shared])
    request.add_argument(
        "--wait", type=float, default=0, metavar="SECONDS",
        help="wait this long for the result",
    )
    request.add_argument(
        "--timeout", type=float, default=2700, metavar="SECONDS",
        help="stop Unity after this long (default 2700)",
    )
    request.add_argument(
        "--fresh", action="store_true", help="do not reuse an earlier result"
    )
    request.add_argument("--json", action="store_true")

    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(required=True, metavar="COMMAND")

    def add(name, function, about, parents=(), group=commands):
        command = group.add_parser(name, help=about, parents=list(parents))
        command.set_defaults(function=function)
        return command

    add("compile", command_compile, "check that scripts compile", [request])
    test = add("test", command_test, "run Unity tests", [request])
    test.add_argument(
        "--mode", default="EditMode", type=str.lower, choices=["editmode", "playmode"]
    )
    test.add_argument("--filter", default="", help="test names or patterns, split by ;")
    build = add("build", command_build, "build the game", [request])
    build.add_argument("--target", default="windows64", choices=sorted(TARGETS))
    build.add_argument("--profile", default="", help="path of a build profile asset")

    wait = add("wait", command_wait, "wait for a request and show its result")
    wait.add_argument("request", type=int)
    wait.add_argument("--seconds", type=float, default=90)
    wait.add_argument("--json", action="store_true")
    cancel = add("cancel", command_cancel, "cancel your request")
    cancel.add_argument("request", type=int)
    status = add("status", command_status, "show the queue")
    status.add_argument("--json", action="store_true")
    add("pause", command_pause, "start nothing new until resumed")
    add("resume", command_resume, "continue after a pause")
    add("worker", command_worker, "used by the queue itself")

    editor = commands.add_parser("editor", help="take turns with the open Editor")
    turns = editor.add_subparsers(required=True, metavar="COMMAND")
    turn = argparse.ArgumentParser(add_help=False, parents=[shared])
    turn.add_argument("--token", help="your turn, from editor acquire")
    turn.add_argument("--wait", type=float, default=90, metavar="SECONDS")
    turn.add_argument(
        "--ttl", type=float, default=300, metavar="SECONDS",
        help="lose the turn after this long without a command (default 300)",
    )
    add("acquire", command_acquire, "wait for the Editor", [turn], turns)
    run = add("run", command_run, "send commands to the Editor", [turn], turns)
    run.add_argument("--file", help="a file with one Editor command per line")
    run.add_argument("--timeout", type=float, default=600, metavar="SECONDS")
    release = add("release", command_release, "let the next session in", group=turns)
    release.add_argument("--token", required=True)

    # Everything after -- belongs to the Editor command, whatever it looks like.
    extra = []
    if "--" in argv:
        split = argv.index("--")
        argv, extra = argv[:split], argv[split + 1:]
    args = parser.parse_args(argv)
    if extra and args.function is not command_run:
        parser.error("only editor run takes a command after --")
    args.command = extra
    return args


def main(argv=None):
    args = parse_arguments(sys.argv[1:] if argv is None else argv)
    for stream in (sys.stdout, sys.stderr):
        if hasattr(stream, "reconfigure"):
            stream.reconfigure(encoding="utf-8", errors="replace")
    try:
        with contextlib.closing(connect()) as db:
            return args.function(args, db)
    except QueueError as error:
        print(error, file=sys.stderr)
        return error.code
    except (OSError, sqlite3.OperationalError) as error:
        print(f"The queue could not run: {error}", file=sys.stderr)
        print("A sandboxed agent needs permission to run this command outside its "
              "sandbox.", file=sys.stderr)
        return BROKEN


if __name__ == "__main__":
    sys.exit(main())
