"""Create a detached copy of the three-map wooden playtest with animated crowds."""
import argparse
from pathlib import Path
import shutil
import sys

TOOLS = Path(__file__).resolve().parent
PROJECT = TOOLS.parents[1]
sys.path.insert(0, str(TOOLS.parent))

from wooden_playtest.prepare import GAME, git, prepare as prepare_wood

ASSETS = (
    "Assets/Characters/Neighbours",
    "Assets/Characters/Editor/MarketNeighbourChecks.cs",
    GAME + "/Runtime/Crowds",
)


def prepare(destination, fitted):
    if destination.exists():
        raise SystemExit(f"Use a new directory. {destination} already exists.")
    if fitted:
        # Reuse a locally fitted snapshot from the wooden playtest, never that working copy.
        commit = git(PROJECT, "rev-parse", "--verify", fitted + "^{commit}").decode().strip()
        for asset in ("Assets/TourCheck.cs", GAME + "/Runtime/TeamTest.cs",
                      GAME + "/Scenes/LaRotonda.unity", GAME + "/Scenes/LasGemelas.unity"):
            git(PROJECT, "cat-file", "-e", commit + ":" + asset)
        git(PROJECT, "worktree", "add", "--detach", str(destination), commit)
    else:
        prepare_wood(destination)

    for name in ASSETS:
        src = PROJECT / name
        dst = destination / name
        if dst.exists():
            raise SystemExit(f"Unexpected existing {name}. Use a base without crowds.")
        if src.is_dir():
            shutil.copytree(src, dst)
        else:
            shutil.copyfile(src, dst)
        shutil.copyfile(PROJECT / (name + ".meta"), destination / (name + ".meta"))

    for file, folder in (("CrowdCheck.cs", "Assets"), ("CrowdAssets.cs", GAME + "/Editor")):
        for suffix in ("", ".meta"):
            shutil.copyfile(TOOLS / (file + suffix), destination / folder / (file + suffix))
    git(destination, "add", "--", "Assets")
    print(f"Added the cast, routines and player check to {destination}.")
    if not fitted:
        print("Fit the three copies as in docs/features/wooden-playtest.md before building.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    parser.add_argument("--fitted", help="local commit with all three wooden plazas fitted and saved")
    args = parser.parse_args()
    prepare(args.destination.resolve(), args.fitted)
