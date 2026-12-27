"""Run #47 with two local players, host-supplied events and an independent trace comparison."""
import argparse
from contextlib import ExitStack
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time

from verify import PROJECT, RUNTIME, hidden, stop, udp


def build(path):
    checkout = path.resolve()
    if checkout.exists():
        raise SystemExit("Supply a new directory for the detached test checkout.")
    subprocess.run(["git", "worktree", "add", "--detach", str(checkout), "HEAD"], cwd=PROJECT, check=True)
    for name in ("RoundCheck.cs", "RoundCheck.cs.meta"):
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


def run(player):
    player = player.resolve(strict=True)
    directory = Path(tempfile.mkdtemp(prefix="round-check-"))
    print(f"Reports in {directory}", flush=True)
    with udp("127.0.0.1") as port:
        number = str(port.getsockname()[1])
    logs = [directory / "host.log", directory / "guest.log"]
    peers = []
    with ExitStack() as stack:
        for log in logs:
            peer = subprocess.Popen([str(player), "-batchmode", "-nographics", "-job-worker-count", "2",
                                     "-logFile", str(log), "-roundCheck", log.stem, number],
                                    cwd=player.parent, startupinfo=hidden())
            peers.append(peer)
            stack.callback(stop, peer)
        deadline = time.monotonic() + 90
        while any(peer.poll() is None for peer in peers):
            if time.monotonic() > deadline or any(peer.poll() not in (0, None) for peer in peers):
                raise SystemExit("Round check failed or timed out. Inspect host.log and guest.log.")
            time.sleep(.1)
        if any(peer.returncode != 0 for peer in peers):
            raise SystemExit("Round player failed. Inspect host.log and guest.log.")
    try:
        results = compare([log.read_text(encoding="utf-8", errors="replace") for log in logs])
    except ValueError as error:
        raise SystemExit(str(error)) from error
    print(*results, sep="\n")
    print("Both players matched all four results, role swaps, private recaps and resets. Roof lock passed.")


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("command", choices=("build", "run"))
    cli.add_argument("path", type=Path, help="New checkout to build or queued Windows executable to run.")
    args = cli.parse_args()
    (build if args.command == "build" else run)(args.path)
