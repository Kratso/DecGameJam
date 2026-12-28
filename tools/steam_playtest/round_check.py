"""Exercise the isolated round, private errands or awning rotation with two local players."""
import argparse
from contextlib import ExitStack
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile

import awnings
import errands
from verify import PROJECT, RUNTIME, hidden, relay, stop, udp


def build(path):
    checkout = path.resolve()
    if checkout.exists():
        raise SystemExit("Supply a new directory for the detached test checkout.")
    subprocess.run(["git", "worktree", "add", "--detach", str(checkout), "HEAD"], cwd=PROJECT, check=True)
    for script in ("RoundCheck.cs", "ErrandCheck.cs", "AwningCheck.cs"):
        for name in (script, script + ".meta"):
            shutil.copyfile(checkout / "tools/steam_playtest" / name, checkout / RUNTIME / name)
    subprocess.run([sys.executable, "tools/unity_queue.py", "build", "--agent", "codex",
                    "--target", "windows64", "--json"], cwd=checkout, check=True)


# Verdict, elapsed ticks, mistakes, limit, recovery ticks. The human buys on tick 33
# except in the last draw, where the credit arrives exactly at the deadline.
CASES = (
    ("LastHumanDown", 33, 0, "1", 60),
    ("MistakeLimit", 33, 1, "1", 300),
    ("LivingFinisher", 5400, 1, "unlimited", 300),
    ("Draw", 5400, 0, "unlimited", 90),
)


def compare(logs):
    if len(logs) != 2:
        raise ValueError("Expected one host and one guest")
    expected = [[], []]
    start = 100 + 1 + 90
    results = []
    for draw, (reason, elapsed, mistakes, limit, recovery) in enumerate(CASES, 1):
        end = start + elapsed
        result = f"result {draw} {reason} {start} {end} {mistakes} {limit}"
        results.append(result)
        for side in (0, 1):
            bird = draw % 2 != side
            role = "bird" if bird else "human"
            if bird:
                recap = f"False False {int(draw == 1)} {mistakes} {int(draw == 4)} 1 {start + 33 + recovery}"
            else:
                recap = f"{draw == 3} {draw == 1} 0 0 0 0 0"
            expected[side].append(f"role {draw} {role}")
            if draw == 3 and bird:
                expected[side].append(f"roof {draw} 0 {start + 33} {start + 33 + recovery}")
            expected[side].extend((result, f"owner {draw} {role} {recap}", f"reset {draw}"))
        start = end + 1 + 1 + 90
    for side, log in enumerate(logs):
        if re.search(r"Exception:|Assertion failed|\[Error\]|ROUND FAIL", log):
            raise ValueError(f"Player {side} logged an error")
        seen = [line[6:] for line in log.splitlines() if line.startswith("ROUND ")]
        wanted = expected[side] + ["PASS"]
        if seen != wanted:
            for index, (actual, target) in enumerate(zip(seen, wanted)):
                if actual != target:
                    raise ValueError(f"Player {side} record {index} expected {target!r}, got {actual!r}")
            raise ValueError(f"Player {side} expected {len(wanted)} records, got {len(seen)}")
    return results


def run(player, private_errands=False, rotating=False, seed=52):
    player = player.resolve(strict=True)
    directory = Path(tempfile.mkdtemp(prefix="round-check-"))
    print(f"Reports in {directory}", flush=True)
    with udp("127.0.0.1") as port:
        host = port.getsockname()
    logs = [directory / "host.log", directory / "guest.log"]
    peers = []
    with ExitStack() as stack:
        routes = {}
        for log in logs:
            number = host[1]
            if rotating and log.stem == "guest":
                proxy = stack.enter_context(udp(host[0]))
                routes[proxy] = None
                number = proxy.getsockname()[1]
            args = ["-awnings"] if rotating else ["-errands"] if private_errands else []
            peer = subprocess.Popen([str(player), "-batchmode", "-nographics", "-job-worker-count", "2",
                                     "-logFile", str(log), "-roundCheck", log.stem, str(number)] + args,
                                    cwd=player.parent, startupinfo=hidden())
            peers.append(peer)
            stack.callback(stop, peer)
        dropped, reordered, _ = relay(peers, host, routes, directory, seed, timeout=90)
        if any(peer.poll() != 0 for peer in peers):
            raise SystemExit("Round check failed or timed out. Inspect host.log and guest.log.")
        if rotating and not (dropped and reordered):
            raise SystemExit("The awning check needs both packet loss and reordering.")
    try:
        check = awnings.compare if rotating else errands.compare if private_errands else compare
        results = check([log.read_text(encoding="utf-8", errors="replace") for log in logs])
    except ValueError as error:
        raise SystemExit(str(error)) from error
    print(*results, sep="\n")
    if rotating:
        print(f"Awning rotations and repairs passed on network seed {seed}.")
    elif private_errands:
        print("Both players matched all six routes, owner-only progress and results.")
    else:
        print("Both players matched all four results, role swaps, private recaps and resets. Roof lock passed.")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("command", choices=("build", "run"))
    cli.add_argument("path", type=Path, help="New checkout to build or queued Windows executable to run.")
    modes = cli.add_mutually_exclusive_group()
    modes.add_argument("--errands", action="store_true", help="Run the private errand route from #49.")
    modes.add_argument("--awnings", action="store_true", help="Compare two cover rotations under packet loss.")
    cli.add_argument("--seed", type=int, help="UDP impairment seed for --awnings (default 52).")
    args = cli.parse_args()
    if args.seed is not None and not args.awnings:
        cli.error("--seed requires --awnings")
    if args.command == "build":
        if args.errands or args.awnings:
            cli.error("Select the mode when running. The detached build includes all round checks.")
        build(args.path)
    else:
        run(args.path, args.errands, args.awnings, 52 if args.seed is None else args.seed)
