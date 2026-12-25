"""Assemble a new, isolated playtest project without changing any source branch."""
import argparse
from pathlib import Path
import shutil
import subprocess

TOOLS = Path(__file__).resolve().parent
PROJECT = TOOLS.parents[1]
WOOD = "552322b880e6476196dbc2c05ecf175c8e41eec7"
MAPS = "1b9b45aa5ebfd647236e866fcb5e5aaf03699082"
PLAYERS = "7eddca572d163b054ee44926a449b4297c45fac6"
GAME = "Assets/HumanosVsPalomas"


def git(root, *args, data=None):
    return subprocess.check_output(["git", *args], cwd=root, input=data)


def prepare(destination):
    if destination.exists():
        raise SystemExit(f"Use a new directory. {destination} already exists.")
    for ref in (WOOD, MAPS, PLAYERS):
        git(PROJECT, "cat-file", "-e", ref + "^{commit}")
    git(PROJECT, "worktree", "add", "--detach", str(destination), WOOD)
    # Copy only the assets contributed by each feature. Never restore an entire
    # asset directory from an older checkout over the finished woodwork.
    for ref in (MAPS, PLAYERS):
        paths = git(destination, "diff", "--name-only", "--diff-filter=AM",
                    WOOD + "..." + ref, "--", GAME).decode().splitlines()
        git(destination, "restore", "--source=" + ref, "--staged", "--worktree", "--", *paths)

    patch = (TOOLS / "tour.patch").read_bytes().replace(b"\r\n", b"\n")
    git(destination, "apply", "--cached", "--unidiff-zero", "-", data=patch)
    git(destination, "restore", "--worktree", "--", GAME + "/Runtime/TeamTest.cs",
        "ProjectSettings/EditorBuildSettings.asset")
    for filename, folder in (("TourCheck.cs", "Assets"), ("TourVerification.cs", GAME + "/Editor")):
        for suffix in ("", ".meta"):
            shutil.copyfile(TOOLS / (filename + suffix), destination / folder / (filename + suffix))
    git(destination, "add", "Assets")
    print(f"Prepared {destination}. Fit and save each of the three scenes before building.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    prepare(parser.parse_args().destination.resolve())
