#!/usr/bin/env python3
"""List and remove leftover test checkouts, builds and reports. See docs/workflows/clean-up.md."""

import argparse
import contextlib
import os
import shutil
import sqlite3
import stat
import subprocess
import sys
import tempfile
import time
from dataclasses import dataclass, field
from pathlib import Path

from unity_queue import QueueError, git, git_text, queue_home

# Folders that the tools in this repository leave in the system's temporary folder.
REPORTS = ("round-check-", "plaza-steam-", "plaza-check-", "plaza-copy-", "speech-no-codec-")
# Ignored by Git, but a build, recording or picture in them can be evidence.
OUTPUTS = ("Builds", "Recordings", "MemoryCaptures")
READY, REVIEW, KEEP = "ready", "review", "keep"
MEANING = {
    READY: "merged into main and unchanged",
    REVIEW: "look first, then remove with --reviewed",
    KEEP: "still needed, or not safe to remove here",
}


@dataclass
class Leftover:
    path: Path
    kind: str
    verdict: str = READY
    notes: list = field(default_factory=list)

    def mark(self, verdict, note):
        order = (READY, REVIEW, KEEP)
        self.verdict = max(self.verdict, verdict, key=order.index)
        self.notes.append(note)


def same(one, other):
    return os.path.normcase(one) == os.path.normcase(other)


def inside(path, folder):
    path, folder = (Path(os.path.normcase(item)) for item in (path, folder))
    return path != folder and path.is_relative_to(folder)


def is_link(path):
    """Report links and Windows junctions, which can lead to files that are not leftovers."""
    info = os.lstat(path)
    reparse = getattr(info, "st_file_attributes", 0) & 0x400
    return stat.S_ISLNK(info.st_mode) or bool(reparse)


def list_worktrees(root):
    worktrees = []
    for block in git_text("worktree", "list", "--porcelain", cwd=root).split("\n\n"):
        entry = dict(line.partition(" ")[::2] for line in block.splitlines())
        entry["path"] = Path(entry["worktree"]).resolve()
        worktrees.append(entry)
    return worktrees  # Git lists the main checkout first.


def busy_projects():
    """Return the checkouts that a queued or running Unity request came from."""
    database = queue_home() / "queue.db"
    if not database.exists():
        return []
    with contextlib.closing(sqlite3.connect(database, timeout=30)) as db:
        return [Path(row[0]) for row in db.execute(
            "SELECT project FROM requests WHERE state IN ('queued', 'running')"
        )]


def in_main(root, commit):
    """Whether main has this commit's work, also after a squash merge."""
    if not git("rev-list", "-1", commit, "^origin/main", cwd=root).strip():
        return True
    def names(*revisions):
        return set(git("diff", "--name-only", "--no-renames", "-z", *revisions, cwd=root)
                   .split(b"\0")[:-1])

    try:
        touched = names(f"origin/main...{commit}")
    except QueueError:  # No history in common.
        return False
    return not touched & names(commit, "origin/main")


def changed_files(path):
    """Return uncommitted files, without copies of files that the commit already has."""
    entries = os.fsdecode(git(
        "--no-optional-locks", "status", "--porcelain", "-z", "--no-renames",
        "--untracked-files=all", cwd=path,
    )).split("\0")[:-1]
    changed = [entry[3:] for entry in entries if entry[:2] != "??"]
    new = [entry[3:] for entry in entries if entry[:2] == "??"]
    if new:
        known = {
            line.split()[2] for line in git("ls-tree", "-r", "HEAD", cwd=path).splitlines()
        }
        hashes = git(
            "hash-object", "--stdin-paths", cwd=path, data=os.fsencode("\n".join(new) + "\n")
        ).split()
        changed += [name for name, value in zip(new, hashes) if value not in known]
    return changed


def check_worktree(root, entry, worktrees, busy):
    path = entry["path"]
    item = Leftover(path, "checkout")
    if not path.is_dir():
        item.mark(KEEP, "folder not found, it may be on another drive")
        return item
    if same(path, worktrees[0]["path"]):
        item.mark(KEEP, "main checkout")
        return item
    if same(path, root) or inside(Path.cwd().resolve(), path):
        item.mark(KEEP, "you are working in it")
    if "locked" in entry:
        item.mark(KEEP, "locked in Git")
    if (Path(git_text("rev-parse", "--absolute-git-dir", cwd=path)) / "codex-thread.json").exists():
        item.mark(KEEP, "belongs to a Codex thread, remove it in Codex")
    if any(same(path, project) for project in busy):
        item.mark(KEEP, "has a Unity request in the queue")
    if (path / "Temp/UnityLockfile").exists():
        item.mark(KEEP, "open in Unity, or Unity crashed there")
    nested = [other["path"].name for other in worktrees if inside(other["path"], path)]
    if nested:
        item.mark(KEEP, "remove the checkouts inside it first: " + ", ".join(nested))
    commit, branch = entry["HEAD"], entry.get("branch", "").removeprefix("refs/heads/")
    if not in_main(root, commit):
        if git("for-each-ref", "--contains", commit, "refs/remotes/origin", cwd=root):
            item.mark(REVIEW, f"{branch or commit[:7]} is on GitHub but not in main")
        else:
            item.mark(KEEP, f"{branch or commit[:7]} has commits that are only on this PC")
    changed = changed_files(path)
    if changed:
        more = f" and {len(changed) - 5} more" if len(changed) > 5 else ""
        item.mark(REVIEW, "uncommitted: " + ", ".join(changed[:5]) + more)
    outputs = [
        f"{folder}/{child.name}" for folder in OUTPUTS if (path / folder).is_dir()
        for child in (path / folder).iterdir()
        if not any(same(child, other["path"]) for other in worktrees)
    ]
    if outputs:
        item.mark(REVIEW, "also holds " + ", ".join(sorted(outputs)))
    return item


def list_files(root, worktrees):
    """Find builds and reports that are not checkouts. Only a person knows their use."""
    folders = [entry["path"] / "Builds" for entry in worktrees[:1]]
    if not same(root, worktrees[0]["path"]):
        folders.append(root / "Builds")
    found = [
        Leftover(child, "build") for folder in folders if folder.is_dir()
        for child in folder.iterdir()
    ] + [
        Leftover(child, "report") for child in Path(tempfile.gettempdir()).resolve().iterdir()
        if child.name.startswith(REPORTS)
    ]
    items = []
    for item in found:
        if any(same(item.path, entry["path"]) for entry in worktrees):
            continue
        item.mark(REVIEW, "not in Git")
        if is_link(item.path):
            item.mark(KEEP, "is a link")
        if any(inside(entry["path"], item.path) for entry in worktrees):
            item.mark(KEEP, "has a checkout inside it")
        items.append(item)
    return items


def find_leftovers(root):
    worktrees = list_worktrees(root)
    busy = busy_projects()
    return [
        check_worktree(root, entry, worktrees, busy) for entry in worktrees
    ] + list_files(root, worktrees)


def measure(path, skip):
    """Return the size in bytes without counting other checkouts inside the folder."""
    if not path.is_dir():
        return path.lstat().st_size if path.exists() else 0
    total, folders = 0, [path]
    while folders:
        with contextlib.suppress(OSError), os.scandir(folders.pop()) as entries:
            for entry in entries:
                if entry.is_dir(follow_symlinks=False) and not is_link(entry.path):
                    if not any(same(entry.path, other) for other in skip):
                        folders.append(Path(entry.path))
                else:
                    total += entry.stat(follow_symlinks=False).st_size
    return total


def command_list(root):
    items = find_leftovers(root)
    checkouts = [item.path for item in items if item.kind == "checkout"]
    for verdict in (READY, REVIEW, KEEP):
        group = [item for item in items if item.verdict == verdict]
        if not group:
            continue
        sizes = [measure(item.path, checkouts) for item in group]
        print(f"\n{verdict.upper()}: {MEANING[verdict]} ({sum(sizes) / 1e9:.1f} GB)")
        for item, size in sorted(zip(group, sizes), key=lambda pair: -pair[1]):
            age = (
                f"{(time.time() - item.path.stat().st_mtime) / 86400:.0f} days"
                if item.path.exists() else "missing"
            )
            print(f"  {item.path}  [{item.kind}, {size / 1e6:.0f} MB, {age}]")
            for note in item.notes:
                print(f"      {note}")
    return 0


def delete(path):
    def allow_write(function, name, _):
        # Git marks its object files read-only, and Windows refuses to delete those.
        os.chmod(name, stat.S_IWRITE)
        function(name)

    if path.is_dir():
        # Python 3.12 renamed this option.
        option = "onexc" if sys.version_info >= (3, 12) else "onerror"
        shutil.rmtree(path, **{option: allow_write})
    else:
        path.unlink()


def command_remove(root, paths, reviewed):
    wanted = [Path(path).resolve() for path in paths]
    # Inner checkouts go first, so that the outer one no longer holds them.
    wanted.sort(key=lambda path: -len(path.parts))
    refused = 0
    for path in wanted:
        # Look again each time, because things change after the list was made.
        item = next((item for item in find_leftovers(root) if same(item.path, path)), None)
        if not item:
            reason = "not a leftover that this tool knows"
        elif item.verdict == KEEP or (item.verdict == REVIEW and not reviewed):
            reason = "; ".join(item.notes)
        else:
            try:
                if item.kind == "checkout":
                    git("-c", "core.longpaths=true", "worktree", "remove", "--force",
                        path, cwd=root)
                else:
                    delete(path)
                print(f"Removed {path}")
                continue
            except (OSError, QueueError) as error:
                reason = f"could not finish: {error}"
        refused += 1
        print(f"Kept {path}: {reason}", file=sys.stderr)
    return 1 if refused else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("list", help="Show leftovers. Deletes nothing.")
    remove = commands.add_parser("remove", help="Delete the leftovers you name.")
    remove.add_argument("paths", nargs="+", metavar="PATH")
    remove.add_argument(
        "--reviewed", action="store_true",
        help="a person agreed to delete these items from the REVIEW group",
    )
    args = parser.parse_args()
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(errors="replace")
    try:
        root = Path(git_text("rev-parse", "--show-toplevel", cwd=Path(__file__).parent)).resolve()
        try:
            git("fetch", "--quiet", "origin", cwd=root)
        except QueueError as error:
            print(f"Using the last known state of GitHub. {error}", file=sys.stderr)
        if args.command == "list":
            return command_list(root)
        return command_remove(root, args.paths, args.reviewed)
    except QueueError as error:
        print(error, file=sys.stderr)
        return 2


if __name__ == "__main__":
    sys.exit(main())
