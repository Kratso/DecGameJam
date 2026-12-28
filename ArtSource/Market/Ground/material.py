"""Create an editable market tile or bake a saved .blend outside the Unity asset tree.

Run from the root, e.g. python ArtSource/Market/Ground/material.py B1
Requires Blender 5.1 and, for the map step, Node 20+. No Python or npm packages.
"""

import argparse
import subprocess
from pathlib import Path


def main():
    source = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tile", choices=["A1", "B1", "C1", "D1"])
    parser.add_argument("--out", type=Path, default=source.parents[2] / "Builds/MarketGround")
    parser.add_argument("--blender", default="blender")
    parser.add_argument("--node", default="node")
    parser.add_argument("--threads", type=int, default=8)
    parser.add_argument(
        "--bake",
        action="store_true",
        help="Bake an existing tile in --out. Does not rebuild the geometry.",
    )
    parser.add_argument(
        "--proof", action="store_true", help="Write a smaller preview of the maps when baking."
    )
    args = parser.parse_args()
    tile, out = args.tile, args.out.resolve()
    out.mkdir(exist_ok=True, parents=True)
    master = out / (tile + ".blend")
    cmd = [
        args.blender,
        "-b",
        "--factory-startup",
        "--disable-autoexec",
        "--python-exit-code",
        "1",
        "-t",
        str(args.threads),
        "--python",
    ]

    def run(script, *flags):
        subprocess.run([*cmd, str(source / script), "--", str(out), tile, *flags], check=True)

    if not args.bake:
        if master.exists():
            parser.error(
                f"{master} already exists. Use --out with a new folder to keep your edits."
            )
        run("limestone.py" if tile == "A1" else "brick_mosaic_grass.py")
        print(master)
        return
    if not master.is_file():
        parser.error(f"Generate or put {master.name} in {out} before baking.")
    size = "512" if args.proof else "4096"
    run("bake.py", size)
    subprocess.run([args.node, str(source / "maps.cjs"), str(out), tile, size], check=True)
    print(out / ("Proof" if args.proof else "Textures"))


if __name__ == "__main__":
    main()
