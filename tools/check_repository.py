import json
from pathlib import Path, PurePosixPath
import re
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
paths = set(subprocess.check_output(
    ["git", "ls-files", "-z"], cwd=ROOT
).decode().rstrip("\0").split("\0"))
errors = []
for required in (
    "AGENTS.md", "CLAUDE.md", "Packages/manifest.json",
    "Packages/packages-lock.json", "ProjectSettings/ProjectVersion.txt",
):
    if required not in paths:
        errors.append(f"Untracked required file: {required}")

if (ROOT / "CLAUDE.md").read_text(encoding="utf-8").strip() != "@AGENTS.md":
    errors.append("CLAUDE.md must import the shared rules.")

manifest = json.loads((ROOT / "Packages/manifest.json").read_text(encoding="utf-8"))
lock = json.loads((ROOT / "Packages/packages-lock.json").read_text(encoding="utf-8"))
for package in manifest["dependencies"]:
    if package not in lock["dependencies"]:
        errors.append(f"Direct package missing from lockfile: {package}")

guids = {}
directories = {
    parent.as_posix()
    for path in paths if path.startswith("Assets/")
    for parent in PurePosixPath(path).parents
}
for path in sorted(paths):
    if path.split("/")[0].lower() in {
        "library", "temp", "logs", "usersettings", "build", "builds", "obj",
    }:
        errors.append(f"Generated file tracked: {path}")
    if not path.startswith("Assets/"):
        continue
    if not path.endswith(".meta"):
        if path + ".meta" not in paths:
            errors.append(f"Asset missing tracked meta: {path}")
        for parent in PurePosixPath(path).parents:
            if parent.as_posix().startswith("Assets/"):
                if parent.as_posix() + ".meta" not in paths:
                    errors.append(f"Folder missing tracked meta: {parent}")
        continue

    target = path.removesuffix(".meta")
    if target not in paths and target not in directories:
        errors.append(f"Orphan meta: {path}")
    match = re.search(r"^guid: ([0-9a-f]{32})$", (ROOT / path).read_text(
        encoding="utf-8-sig"
    ), re.MULTILINE)
    if not match:
        errors.append(f"Invalid GUID: {path}")
        continue
    guid = match.group(1)
    if guid in guids:
        errors.append(f"Duplicate GUID: {path} and {guids[guid]}")
    guids[guid] = path

for error in sorted(set(errors)):
    print(error, file=sys.stderr)
if errors:
    sys.exit(1)
print("Repository checks passed.")
