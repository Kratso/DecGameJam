"""Build the isolated verification player or exercise its real NGO connections."""
import argparse
from collections import Counter
from contextlib import ExitStack
import heapq
import json
import math
from pathlib import Path
import random
import re
import select
import shutil
import socket
import subprocess
import sys
import tempfile
import time

import baseline

TOOLS = Path(__file__).resolve().parent
PROJECT = TOOLS.parents[1]
RUNTIME = Path("Assets/HumanosVsPalomas/Runtime")


def build(args):
    checkout = args.destination.resolve()
    if checkout.exists():
        raise SystemExit("Supply a new directory for the detached test checkout.")
    subprocess.run(["git", "worktree", "add", "--detach", str(checkout), "HEAD"],
                   cwd=PROJECT, check=True)
    if args.steam:
        # Only the detached diagnostic player can connect to itself. Do not
        # allow anyone else in. Fail before requesting the build on any drift.
        changes = [
            ("SteamLobby.cs", "ELobbyType.k_ELobbyTypeFriendsOnly", "ELobbyType.k_ELobbyTypePrivate"),
            ("SteamTransport.cs", "remote == Lobby.Owner", "remote != Lobby.Owner"),
        ]
        for file, before, after in changes:
            path = checkout / RUNTIME / "Multiplayer" / file
            source = path.read_text(encoding="utf-8")
            if source.count(before) != 1:
                raise SystemExit(f"Review the one-account fixture against {file} before building.")
            path.write_text(source.replace(before, after), encoding="utf-8")
    checks = ["SteamCheck.cs"] if args.steam else ["PlazaCheck.cs", "MarketTrace.cs"]
    for check in checks:
        for name in (check, check + ".meta"):
            shutil.copyfile(checkout / "tools" / "steam_playtest" / name, checkout / RUNTIME / name)
    command = [sys.executable, "tools/unity_queue.py", "build", "--agent", args.agent, "--timeout", "1500"]
    if args.steam:
        subprocess.run(command, cwd=checkout, check=True)
        return
    request = json.loads(subprocess.check_output(command + ["--json"], cwd=checkout))
    print(f"Request {request['request']} {request['state']}: {request['work']} at {request['source']}")
    print(f"Snapshot {request['snapshot']}\nNext: python tools/unity_queue.py wait {request['request']} --json")
    baseline.remember(checkout, request)


def hidden():
    info = subprocess.STARTUPINFO()
    info.dwFlags |= subprocess.STARTF_USESHOWWINDOW
    info.wShowWindow = subprocess.SW_HIDE
    return info


def steam(args):
    player = args.player.resolve(strict=True)
    if not 0 < args.app_id < 2 ** 32:
        raise SystemExit("Supply your numeric development App ID.")
    report = Path(tempfile.mkdtemp(prefix="plaza-steam-")) / "steam.log"
    print(f"Report in {report}", flush=True)
    with tempfile.TemporaryDirectory(prefix="plaza-copy-") as directory:
        copy = Path(directory) / "player"
        shutil.copytree(player.parent, copy)
        (copy / "steam_appid.txt").write_text(str(args.app_id), encoding="ascii")
        cmd = [str(copy / player.name), "-batchmode", "-nographics", "-privateSteamCheck",
               "-logFile", str(report)]
        result = subprocess.run(cmd, cwd=copy, startupinfo=hidden(), timeout=120)
    log = report.read_text(encoding="utf-8", errors="replace")
    print(*(line for line in log.splitlines() if line.startswith(("STEAM ", "FAIL "))), sep="\n")
    if result.returncode or "STEAM PASS" not in log or re.search(r"Exception:|FAIL |Assertion failed", log):
        raise SystemExit("Private Steam verification failed.")


def udp(address):
    handle = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    handle.bind((address, 0))
    return handle


def exercise(args):
    player = args.player.resolve(strict=True)
    metadata = baseline.identify(player, args.crowd_seed) if args.baseline else None
    directory = Path(tempfile.mkdtemp(prefix="plaza-check-"))
    if metadata:
        (directory / "pair.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")
    print(f"Reports in {directory}", flush=True)
    with udp(args.address) as probe:
        host = probe.getsockname()
    peers = []
    randomizer = random.Random(args.seed)
    traffic = Counter()
    pending = []
    with ExitStack() as stack:
        # One UDP endpoint per guest. Delays affect both directions, including
        # acknowledgements. A reconnect replaces only that guest's endpoint.
        routes = {}
        for i in range(args.players):
            port = host[1]
            if i and (args.impaired or args.partition):
                proxy = stack.enter_context(udp(args.address))
                port = proxy.getsockname()[1]
                routes[proxy] = None
            cmd = [str(player), "-batchmode", "-nographics", "-job-worker-count", "2",
                   "-logFile", str(directory / f"{i}.log"),
                   "-plazaCheck", str(directory), str(i), str(args.players), str(port), args.address]
            if args.partition:
                cmd.append("-partition")
            if args.baseline:
                cmd.append("-baseline")
                if args.crowd_seed is not None:
                    cmd.extend(["-crowdSeed", str(args.crowd_seed)])
            process = subprocess.Popen(cmd, cwd=player.parent, startupinfo=hidden())
            peers.append(process)
            stack.callback(stop, process)

        sent = dropped = 0
        cut = False
        next_check = 0
        started = time.monotonic()
        deadline = started + 260
        while any(p.poll() is None for p in peers):
            if time.monotonic() > deadline or any(p.poll() not in (0, None) for p in peers):
                break
            if routes:
                if args.partition and not cut and time.monotonic() >= next_check:
                    next_check = time.monotonic() + .025
                    if all((directory / f"partition-{i}").exists() for i in range(args.players)):
                        cut = True
                        pending.clear()
                        print("UDP partition started with active voice", flush=True)
                ready, _, _ = select.select(list(routes), [], [], .002)
                for proxy in ready:
                    try:
                        packet, source = proxy.recvfrom(65535)
                    except ConnectionResetError:
                        # Windows reports ICMP errors here for datagrams still in
                        # flight after the departing guest closes its old socket.
                        continue
                    if cut or source[0] != args.address:
                        continue
                    # Count offered UDP payload bytes per guest in one-second
                    # intervals, before simulated loss. Log only the totals.
                    second = int(time.monotonic() - started)
                    traffic[proxy, source == host, second] += len(packet)
                    if source != host:
                        routes[proxy] = source
                    target = routes[proxy] if source == host else host
                    if randomizer.random() < .05 or target is None:
                        dropped += 1
                        continue
                    due = time.monotonic() + randomizer.uniform(.035, .085)
                    heapq.heappush(pending, (due, sent, proxy, packet, target))
                    sent += 1
                while pending and pending[0][0] <= time.monotonic():
                    _, _, proxy, packet, target = heapq.heappop(pending)
                    proxy.sendto(packet, target)
            else:
                time.sleep(.05)
        if routes:
            print(f"UDP delay 35-85 ms per direction. Forwarded {sent}, dropped {dropped}.")
            for direction in (False, True):
                peak = max((value for (_, down, _), value in traffic.items() if down == direction), default=0)
                label = "down" if direction else "up"
                print(f"UDP peak per guest {label} {peak / 1024:.1f} KiB/s before loss")
        # A partial report is useful after a timeout. Never read a live peer's trace.
        if args.baseline:
            for peer in peers:
                stop(peer)
        failed = False
        draws = []
        positions = []
        shown = []
        retries = 0
        for i, peer in enumerate(peers):
            report = directory / f"{i}.log"
            log = report.read_text(encoding="utf-8", errors="replace") if report.exists() else ""
            records = [line for line in log.splitlines() if line.startswith("PLAZA ")]
            print(f"Process {i} (exit {peer.poll()})")
            if not args.baseline:
                print(*(line for line in records if ":" not in line or not line.startswith("PLAZA street ")), sep="\n")
            retries += sum(line.startswith("PLAZA retry ") for line in records)
            shown.append(streets(log))
            draws.append([line for line in records if line.startswith("PLAZA draw")])
            for line in records:
                if line.startswith("PLAZA settled "):
                    positions.append([tuple(map(int, point.split(","))) for point in line.split()[2:]])
            if (peer.poll() != 0 or f"PLAZA PASS {i}" not in records or
                    re.search(r"Exception:|\[Error\]|FAIL |Assertion failed", log)):
                if not args.baseline:
                    print(log[-2200:])
                failed = True
        print(f"Connection retries {retries}")
        if args.baseline:
            try:
                summary = baseline.check_pair(directory, metadata)
            except (OSError, KeyError, ValueError, TypeError) as error:
                raise SystemExit(f"Baseline comparison failed: {error}") from error
        rounds = 3 if args.partition or args.baseline else 2
        if (failed or args.partition != cut or len(draws[0]) != rounds or any(d != draws[0] for d in draws[1:]) or
                len(positions) != args.players or any(len(p) != args.players - 1 for p in positions)):
            raise SystemExit("Plaza verification failed.")
        drift = max(math.dist(a, b) for client in positions[1:] for a, b in zip(positions[0], client))
        print(f"Maximum settled human position difference {drift:.1f} cm")
        if drift > 25:
            raise SystemExit("Human replicas diverged after stopping.")
        stages, people, worst = compare_streets(shown)
        print(f"Same street on {args.players} players at {stages} checkpoints. "
              f"Up to {people} pedestrians, largest difference {worst:.1f} cm")
        if args.baseline:
            baseline.record_success(directory, metadata, summary, retries)


def streets(log):
    """Map each checkpoint to the published pedestrians: identity, look and pose, then position in cm."""
    result = {}
    for line in log.splitlines():
        if line.startswith("PLAZA street ") and ":" in line:
            _, _, stage, *people = line.split()
            result[stage] = {name: tuple(map(int, at.split(","))) for name, at in (p.split(":") for p in people)}
    return result


def compare_streets(peers):
    """Every peer must show the host's street. Return the number of checkpoints, people and the largest error."""
    host = peers[0]
    if not host or any(set(p) != set(host) for p in peers):
        raise SystemExit("A player missed a street checkpoint.")
    worst = 0
    for i, peer in enumerate(peers[1:], 1):
        for stage, people in host.items():
            if people.keys() != peer[stage].keys():
                raise SystemExit(f"Player {i} shows a different street at {stage}: "
                                 f"host only {sorted(people.keys() - peer[stage].keys())}, "
                                 f"guest only {sorted(peer[stage].keys() - people.keys())}")
            worst = max([worst, *(math.dist(at, peer[stage][name]) for name, at in people.items())])
    if worst > baseline.STREET_CM:
        raise SystemExit(f"Pedestrians differ by up to {worst:.1f} cm.")
    return len(host), max(map(len, host.values())), worst


def stop(process):
    if process.poll() is None:
        process.kill()
    process.wait()


def compare_runs(args):
    try:
        baseline.repeat(args.first, args.second)
    except (OSError, KeyError, ValueError, TypeError) as error:
        raise SystemExit(f"Baseline comparison failed: {error}") from error


if __name__ == "__main__":
    sys.stdout.reconfigure(errors="replace")
    cli = argparse.ArgumentParser(description=__doc__)
    commands = cli.add_subparsers(required=True)
    prepare = commands.add_parser("build")
    prepare.add_argument("destination", type=Path)
    prepare.add_argument("--agent", default="codex")
    prepare.add_argument("--steam", action="store_true", help="Build a private one-account Steam check instead.")
    prepare.set_defaults(action=build)
    private = commands.add_parser("steam")
    private.add_argument("player", type=Path)
    private.add_argument("--app-id", type=int, required=True)
    private.set_defaults(action=steam)
    run = commands.add_parser("run")
    run.add_argument("player", type=Path)
    run.add_argument("--players", type=int, choices=range(2, 13), help="Default 3, or 2 for --baseline.")
    run.add_argument("--address", default="127.0.0.1")
    run.add_argument("--impaired", action="store_true")
    run.add_argument("--partition", action="store_true",
                     help="Add a third round and cut all UDP traffic after voice starts. Includes --impaired.")
    run.add_argument("--seed", type=int, help="Random seed for simulated UDP loss and latency (default 31).")
    run.add_argument("--baseline", action="store_true", help="Trace two local players through a full rehost.")
    run.add_argument("--crowd-seed", type=int, help="Override the local crowd preset for --baseline only.")
    run.set_defaults(action=exercise)
    compare = commands.add_parser("compare", help="Compare two distinct seeded baseline report directories.")
    compare.add_argument("first", type=Path)
    compare.add_argument("second", type=Path)
    compare.set_defaults(action=compare_runs)
    options = cli.parse_args()
    if options.action == exercise:
        options.players = options.players or (2 if options.baseline else 3)
        if options.baseline and (options.players != 2 or options.impaired or options.partition
                                 or options.address != "127.0.0.1" or options.seed is not None):
            cli.error("--baseline requires two loopback players without --impaired, --partition or --seed")
        if options.crowd_seed is not None and (not options.baseline or not 1 <= options.crowd_seed < 2**31):
            cli.error("--crowd-seed requires --baseline and a value from 1 to 2147483647")
        if options.seed is None:
            options.seed = 31
    options.action(options)
