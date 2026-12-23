"""Stand in for the Unity Editor: read project files, then act on the arguments."""

import json
import os
import re
import sys
import time
from pathlib import Path

args = sys.argv[1:]


def value(flag):
    return args[args.index(flag) + 1] if flag in args else None


project = Path(value("-projectPath"))
script = (project / "Assets/Game.cs").read_text(encoding="utf-8")
journal = Path(os.environ["FAKE_UNITY_JOURNAL"])


def note(event):
    with journal.open("a", encoding="utf-8") as handle:
        handle.write(json.dumps({"event": event, "script": script, "args": args}) + "\n")


note("start")
(project / "Library").mkdir(exist_ok=True)
(project / "Library/warm").touch()
(project / "Assets/Generated.txt").touch()
(project / "Packages/manifest.json").write_text("changed by Unity", encoding="utf-8")
time.sleep(float(os.environ.get("FAKE_UNITY_SECONDS", "0")))
log = Path(value("-logFile"))
if "BROKEN" in script:
    log.write_text("Assets/Game.cs(1,1): error CS1002: ; expected\n", encoding="utf-8")
    note("end")
    sys.exit(1)
if "UNLICENSED" in script:
    log.write_text("No valid Unity Editor license found\n", encoding="utf-8")
    note("end")
    sys.exit(1)
log.write_text("fine\n", encoding="utf-8")
if "-runTests" in args:
    wanted = value("-testFilter")
    cases = []
    for name in ("Birds.Fly", "Birds.Land", "Humans.Walk"):
        if wanted and not any(re.search(part, name) for part in wanted.split(";")):
            continue
        result = "Failed" if name == "Birds.Land" else "Passed"
        cases.append(f'<test-case fullname="{name}" result="{result}"/>')
    Path(value("-testResults")).write_text(
        f"<test-run>{''.join(cases)}</test-run>", encoding="utf-8"
    )
for flag in ("-buildWindows64Player", "-build"):
    if flag in args:
        if "PLAYER_ONLY" in script:
            log.write_text("Assets/Game.cs(2,1): error CS0103: UnityEditor\n")
            note("end")
            sys.exit(1)
        Path(value(flag)).write_text(script, encoding="utf-8")
note("end")
