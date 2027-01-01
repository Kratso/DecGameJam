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
import struct
import subprocess
import sys
import tempfile
import time
import zlib

import baseline
import busy
import disguises
import joins
import kiosk
import kiosk_dive
import load_clocks
import load_delivery
import load_drive
import load_sync
import speech
import marks
import matches
import scored_load
import reactions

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
    checks = ["SteamCheck.cs"] if args.steam else [
        "DisguiseCheck.cs", "BusyCheck.cs", "JoinCheck.cs",
        "PlazaCheck.cs", "MarketTrace.cs", "StreetCheck.cs", "KioskCheck.cs", "KioskDiveCheck.cs",
        "MarkCheck.cs", "ReactionCheck.cs", "MatchCheck.cs", "LoadCheck.cs"]
    for check in checks:
        for name in (check, check + ".meta"):
            shutil.copyfile(checkout / "tools" / "steam_playtest" / name, checkout / RUNTIME / name)
    if not args.steam:
        probes = checkout / "tools" / "steam_playtest"
        load_drive.install_connection(checkout / RUNTIME / "Multiplayer" / "PlazaSession.cs")
        load_drive.install(checkout / RUNTIME / "Multiplayer" / "PlazaAvatar.cs")
        shutil.copytree(probes / "SyncTrace", checkout / "Assets/SyncTrace")
        shutil.copyfile(probes / "SyncTrace.meta", checkout / "Assets/SyncTrace.meta")
        speech.install(checkout, RUNTIME)
    command = [sys.executable, "tools/unity_queue.py", "build", "--agent", args.agent, "--timeout", "1500"]
    if args.steam:
        subprocess.run(command, cwd=checkout, check=True)
        return
    request = json.loads(subprocess.check_output(command + ["--json"], cwd=checkout))
    print(f"Request {request['request']} {request['state']}: {request['work']} at {request['source']}")
    print(f"Snapshot {request['snapshot']}\nNext: python tools/unity_queue.py wait {request['request']} --json")
    baseline.remember(checkout, request)


def png(source):
    """Turn a player's raw picture into a PNG without another package."""
    header, size, _, pixels = source.read_bytes().split(b"\n", 3)
    if header != b"P6":
        raise SystemExit(f"Not a picture: {source.name}")
    width, height = map(int, size.split())
    rows = b"".join(b"\0" + pixels[at:at + width * 3] for at in range(0, width * height * 3, width * 3))
    data = b"\x89PNG\r\n\x1a\n"
    for kind, body in ((b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)),
                       (b"IDAT", zlib.compress(rows)), (b"IEND", b"")):
        data += struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body))
    source.with_suffix(".png").write_bytes(data)
    source.unlink()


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


def relay(peers, host, routes, directory, seed, partition=False, timeout=400, *, impaired=True, rates=None,
          loss=.05, delivery=None):
    """Run the same two-way impairment and timeout for both detached checks."""
    randomizer = random.Random(seed)
    traffic = Counter()
    pending = []
    observers = dict(zip(routes, delivery)) if delivery else {}
    sent = dropped = reordered = 0
    latest = {}
    cut = False
    late = 0
    next_check = 0
    started = time.monotonic()
    deadline = started + timeout
    while any(p.poll() is None for p in peers):
        if time.monotonic() > deadline or any(p.poll() not in (0, None) for p in peers):
            break
        if routes:
            if partition and not cut and time.monotonic() >= next_check:
                next_check = time.monotonic() + .025
                if all((directory / f"partition-{i}").exists() for i in range(len(peers))):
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
                if cut or source[0] != host[0]:
                    continue
                # Count offered UDP payload bytes per guest in one-second
                # intervals, before simulated loss. Log only the totals.
                second = int(time.monotonic() - started)
                traffic[proxy, source == host, second] += len(packet)
                if source != host:
                    routes[proxy] = source
                target = routes[proxy] if source == host else host
                drop = target is None or (impaired and randomizer.random() < loss)
                attempt = observers[proxy].observe(packet, source == host, drop) if observers else None
                if drop:
                    dropped += 1
                    continue
                due = time.monotonic() + (randomizer.uniform(.035, .085) if impaired else 0)
                heapq.heappush(pending, (due, sent, proxy, packet, target, attempt))
                sent += 1
            while pending and pending[0][0] <= time.monotonic():
                due, order, proxy, packet, target, attempt = heapq.heappop(pending)
                late = max(late, time.monotonic() - due)
                route = (proxy, target)
                if order < latest.get(route, -1):
                    reordered += 1
                else:
                    latest[route] = order
                if attempt:
                    attempt.forwarded = load_delivery.now_us()
                proxy.sendto(packet, target)
        else:
            time.sleep(.05)
    if routes:
        if rates is not None:
            rates.update(scored_load.traffic(traffic, routes, time.monotonic() - started), queued=sent,
                         relay_late_ms=round(1000 * late, 1))
        delay = "35-85" if impaired else "0"
        print(f"UDP delay {delay} ms per direction. Queued {sent}, dropped {dropped}, reordered {reordered}.")
        for direction in (False, True):
            peak = max((value for (_, down, _), value in traffic.items() if down == direction), default=0)
            label = "down" if direction else "up"
            print(f"UDP peak per guest {label} {peak / 1024:.1f} KiB/s before loss")
    return dropped, reordered, cut


def exercise(args):
    player = args.player.resolve(strict=True)
    metadata = baseline.identify(player, 58 if args.load or args.busy else args.crowd_seed) if (
        args.baseline or args.load or args.busy) else None
    directory = Path(tempfile.mkdtemp(prefix="plaza-check-"))
    if metadata:
        (directory / "pair.json").write_text(json.dumps(metadata, indent=2) + "\n", encoding="utf-8")
    print(f"Reports in {directory}", flush=True)
    if args.busy:
        metadata["before"] = busy.machine()
        print("Other work on this PC", metadata["before"], flush=True)
        clock = busy.processor_times()
    with udp(args.address) as probe:
        host = probe.getsockname()
    peers = []
    with ExitStack() as stack:
        # One UDP endpoint per guest. Delays affect both directions, including
        # acknowledgements. A reconnect replaces only that guest's endpoint.
        routes = {}
        for i in range(args.players + args.joins):
            port = host[1]
            if i and (args.impaired or args.partition or args.load or args.busy):
                proxy = stack.enter_context(udp(args.address))
                port = proxy.getsockname()[1]
                routes[proxy] = None
            view = (["-screen-width", "1280", "-screen-height", "720", "-screen-fullscreen", "0", "-pictures"]
                    if args.pictures else ["-batchmode", "-nographics"])
            cmd = [str(player), *view, "-job-worker-count", "2",
                   "-logFile", str(directory / f"{i}.log"),
                   "-plazaCheck", str(directory), str(i), str(args.players), str(port), args.address]
            if args.partition:
                cmd.append("-partition")
            if args.busy:
                cmd.extend(["-busy", str(args.busy)])
            if args.joins:
                cmd.append("-joins")
            if args.disguises:
                cmd.append("-disguises")
            if args.street:
                cmd.append("-street")
            if args.mixed:
                cmd.append("-mixed")
            if args.marks:
                cmd.append("-marks")
            if args.reactions:
                cmd.append("-reactions")
            if args.match:
                cmd.append("-match")
            if args.load:
                cmd.extend(["-scoredLoad", str(args.load)])
                if args.drive_clock:
                    cmd.extend(["-driveClock", args.drive_clock])
                    if args.late_start:
                        cmd.append("-lateStart")
            if args.kiosk or args.kiosk_dive:
                cmd.append("-kioskDive" if args.kiosk_dive else "-kiosk")
            if args.speech:
                cmd.append("-speech")
            if args.baseline:
                cmd.append("-baseline")
                if args.crowd_seed is not None:
                    cmd.extend(["-crowdSeed", str(args.crowd_seed)])
            process = subprocess.Popen(cmd, cwd=player.parent, startupinfo=None if args.pictures else hidden())
            peers.append(process)
            stack.callback(stop, process)

        rates = {} if args.load or args.busy else None
        delivery = [load_delivery.Route() for _ in routes] if args.trace_delivery else None
        dropped, reordered, cut = relay(peers, host, routes, directory, args.seed, args.partition,
                                        impaired=args.impaired or args.partition or args.delay_only, rates=rates,
                                        loss=0 if args.delay_only else .05, delivery=delivery)
        # A partial report is useful after a timeout. Never read a live peer's trace.
        if args.busy:
            metadata["cpu_during_pct"] = busy.load_between(clock, busy.processor_times())
        if args.baseline or args.load or args.busy or args.joins:
            for peer in peers:
                stop(peer)
        failed = False
        draws = []
        positions = []
        shown = []
        logs = []
        retries = 0
        for i, peer in enumerate(peers):
            report = directory / f"{i}.log"
            log = report.read_text(encoding="utf-8", errors="replace") if report.exists() else ""
            logs.append(log)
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
        if args.busy or args.joins:
            name = "busy" if args.busy else "joins"
            report = dict(metadata or {}, players=args.players, birds=args.busy, impaired=args.impaired,
                          relay_seed=args.seed, dropped=dropped, reordered=reordered, retries=retries, udp=rates)
            try:
                if failed or (args.impaired and not (dropped and reordered)):
                    raise ValueError("Check process exits and impairment evidence")
                if args.busy:
                    report["draws"] = busy.compare(logs, shown, *busy.read_events(directory, args.players),
                                                   args.players, args.busy)
                else:
                    report["joins"] = joins.compare(logs, args.players, args.impaired)
            except (OSError, ValueError) as error:
                report["error"] = str(error)
                raise SystemExit(f"The {name} check failed: {error}") from error
            finally:
                (directory / f"{name}.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
            print(f"The {name} check passed", json.dumps(report.get("draws") or report["joins"], indent=1))
            return
        if args.load:
            report = dict(metadata, players=args.players, birds=args.load, impaired=args.impaired,
                          delay_only=args.delay_only, relay_seed=args.seed, dropped=dropped, reordered=reordered,
                          retries=retries, udp=rates)
            try:
                if failed or (args.impaired and not (dropped and reordered)):
                    raise ValueError("Check process exits and impairment evidence")
                if args.delay_only and (dropped or not reordered):
                    raise ValueError("Delay control needs reordering and zero loss")
                report["draws"] = scored_load.compare(logs, shown, args.players, args.load)
                traces = [load_clocks.read_trace(directory / f"clock-{i}") for i in range(args.players)]
                report["sync"] = load_sync.report(directory, traces)
                print("Sync trace", report["sync"])
                if delivery:
                    report["delivery"] = load_delivery.report(directory, delivery)
                    print("Delivery trace", report["delivery"])
                report["clocks"] = [load_clocks.analyze(traces, draw) for draw in (1, 2)]
                if args.drive_clock:
                    report["drive"] = load_drive.report(directory, traces, args.drive_clock, args.late_start)
                    print("Drive decisions", report["drive"]["movement"])
                    if args.drive_clock == "production":
                        print("Connection + 1 s", report["drive"]["after_join"]["fast"])
                        load_drive.check_production_join(report["drive"])
                for draw, clocks in zip(report["draws"], report["clocks"]):
                    if abs(draw["clock_ms"] - clocks["sample"]["spread_ms"]) > 1:
                        raise ValueError("Clock checkpoint disagrees with trace")
                    print(f"Draw {draw['draw']} clock checkpoint", clocks["sample"])
                    if clocks["sample"]["pause_margin_ms"] < 0:
                        raise ValueError("Host paused before all clock checkpoints")
            except (OSError, ValueError) as error:
                report["error"] = str(error)
                raise SystemExit(f"Scored load failed: {error}") from error
            finally:
                (directory / "load.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
            print("Scored load passed", report["draws"])
            return
        if args.reactions:
            if failed or not dropped or not reordered:
                raise SystemExit("Reactions need two successful processes, packet loss and reordering.")
            _, _, worst = compare_streets(shown)
            if worst > 2:
                raise SystemExit(f"Reaction snapshots differ by {worst:.1f} cm.")
            metrics = reactions.compare(logs, shown[0])
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered, max_cm=worst)
            (directory / "reactions.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Crowd reactions passed", metrics)
            return
        if args.match:
            if failed or not dropped or not reordered:
                raise SystemExit("Matches need two successful processes, packet loss and reordering.")
            metrics = matches.compare(logs)
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / "match.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Scored matches passed", metrics)
            for picture in sorted(directory.glob("*.ppm")):
                png(picture)
            return
        if args.marks:
            if failed or not dropped or not reordered:
                raise SystemExit("Marks need three successful processes, packet loss and reordering.")
            metrics = marks.compare(logs)
            metrics["scored"] = marks.compare_scored(logs, metrics["roles"])
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / "marks.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Shared marks passed", metrics)
            return
        if args.mixed:
            if failed or not dropped or not reordered:
                raise SystemExit("Mixed queues need two successful processes, packet loss and reordering.")
            metrics = check_mixed(logs)
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / "mixed.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Mixed queues passed", metrics)
            return
        if args.kiosk or args.kiosk_dive:
            name, check = ("kiosk_dive", kiosk_dive) if args.kiosk_dive else ("kiosk", kiosk)
            if failed or not dropped or not reordered:
                raise SystemExit(f"{name} needs two successful processes, packet loss and reordering.")
            metrics = check.compare(logs)
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / f"{name}.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Kiosk dives passed" if args.kiosk_dive else "T3 passed", metrics)
            return
        if args.disguises:
            if failed or not dropped or not reordered:
                raise SystemExit("Disguises need three successful processes, packet loss and reordering.")
            metrics = disguises.compare(logs)
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / "disguises.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Rack disguises passed", metrics)
            return
        if args.street:
            if failed or not dropped or not reordered:
                raise SystemExit("T6 needs two successful processes, packet loss and reordering.")
            metrics = check_street(logs, shown)
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered)
            (directory / "street.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("T6 passed", metrics)
            return
        if args.speech:
            if failed or not dropped or not reordered:
                raise SystemExit("Speech needs three successful players, packet loss and reordering.")
            metrics = speech.compare(logs)
            speech.without_codec(player, hidden())
            metrics.update(seed=args.seed, dropped=dropped, reordered=reordered, without_codec=True)
            (directory / "speech.json").write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
            print("Synthetic speech passed", metrics)
            return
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


def check_mixed(logs):
    """Both roles must see each of the two service starts on the same host ticks."""
    stops = ("Paper", "Post", "Bench", "Window", "Post")
    credits = ((0, 4, 12, 28, 28), (2, 2, 10, 26, 26))
    expected = [f"STATIONS card {draw} {i} {done}" for draw, cards in enumerate(credits, 1)
                for i, done in enumerate(cards, 1)]
    if len(logs) != 2:
        raise SystemExit("Expected a shopper and an observer.")
    sequences = []
    for peer, log in enumerate(logs):
        records = [line for line in log.splitlines() if line.startswith("STATIONS ")]
        cards = [line for line in records if line.startswith("STATIONS card ")]
        views = [line for line in records if line.startswith("STATIONS view ")]
        if cards != (expected if peer == 0 else []) or len(views) != 10 or len(views) + len(cards) != len(records):
            raise SystemExit("Incorrect, duplicate or exposed private card, or missing station evidence.")
        ticks = []
        for i, line in enumerate(views):
            draw, index = divmod(i, len(stops))
            role = "owner" if peer == draw else "observer"
            prefix = f"STATIONS view {draw + 1} {index + 1} {stops[index]} {role} "
            event = re.fullmatch(prefix + r"(\d+) (\d+)", line)
            if not event:
                raise SystemExit(f"Wrong order or role at {prefix}")
            before, after = map(int, event.groups())
            if not 0 < before < after or (ticks and before <= ticks[-1]):
                raise SystemExit(f"Service order or tick invalid at {prefix}")
            ticks.extend((before, after))
        sequences.append(ticks)
    if sequences[0] != sequences[1]:
        raise SystemExit("Players disagree about service ticks.")
    return {"draws": 2, "visits": len(expected), "gestures": len(sequences[0])}


def check_street(logs, shown):
    """Compare only public records and events. Neither process reads its peer's trace."""
    events = [[line for line in log.splitlines() if line.startswith("T6 event ")] for log in logs]
    if events[0] != events[1] or not events[0]:
        raise SystemExit("T6 event traces disagree.")
    ids = [tuple(line.split()[2:6]) for line in events[0]]
    if len(set(ids)) != len(ids) or not any(kind == "Change" for _, _, kind, _ in ids):
        raise SystemExit("T6 duplicate event or no pose change.")
    visits = [(kind, actor) for _, _, kind, actor in ids if kind in ("Show", "Hide")]
    if len(visits) != 4:
        raise SystemExit("T6 expected two exits and entrances.")
    reused = visits[0][1].split(".")[0]
    if visits != [(kind, f"{reused}.{generation}") for kind, generation in
                  (("Hide", 1), ("Show", 2), ("Hide", 2), ("Show", 3))]:
        raise SystemExit("T6 did not reuse one ID across three generations.")
    stages, people, worst = compare_streets(shown)
    if (set(shown[0]) != {"opening", "actions", "gone-1", "restored-1", "gone-2", "restored-2"} or
            any(len(bodies) != (8 if name.startswith("gone") else 9) for name, bodies in shown[0].items())):
        raise SystemExit("T6 missing a complete street checkpoint.")
    headings = []
    for role, log in zip(("street", "perch"), logs):
        fields = "ActionTick,Clip,ClipTime,Generation,Gesture,Gestures,Hold,Id,KioskPlace,Look,Position,Yaw"
        required = {f"T6 view {role} fields={fields}", "T6 abort 1 clear", "T6 abort 2 clear", "T6 solo clear",
                    "T6 all entrances watched for six seconds, vacancy preserved", "T6 death and redraw clear"}
        if not required.issubset(log.splitlines()):
            raise SystemExit(f"T6 {role} privacy or cleanup evidence missing.")
        values = {}
        for line in log.splitlines():
            if line.startswith("T6 headings "):
                _, _, stage, *items = line.split()
                for item in items:
                    actor, angle = item.split(":")
                    values[stage, actor] = int(angle)
        headings.append(values)
    required = {(stage, actor.split(".")[0]) for stage, bodies in shown[0].items() for actor in bodies}
    if any(values.keys() != required for values in headings):
        raise SystemExit("T6 missing a heading.")
    angle = max(abs((headings[0][k] - headings[1][k] + 18000) % 36000 - 18000) for k in required) / 100
    gaps = re.search(r"T6 motion gaps=(\d+)", logs[1])
    clock = re.search(r"T6 clock steps=(\d+) ticks=(\d+)", logs[0])
    if (not gaps or int(gaps[1]) < 1 or not clock or clock[1] != clock[2] or int(clock[1]) < 50 or
            angle > .1 or worst > 2):
        raise SystemExit(f"T6 clock, packet loss or recovery evidence failed ({angle} degrees, {worst} cm).")
    return dict(events=len(ids), checkpoints=stages, people=people, reused_id=reused, missing_ticks=int(gaps[1]),
                host_steps=int(clock[1]), max_cm=worst, max_degrees=angle)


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
    run.add_argument("--delay-only", action="store_true", help="Load control with delay and reordering but no loss.")
    run.add_argument("--trace-delivery", action="store_true", help="Trace reliable sequences for local scored loads.")
    run.add_argument("--drive-clock", choices=("raw", "smooth", "fast", "production"),
                     help="Observe production movement or stamp with a comparison clock in a scored load.")
    run.add_argument("--late-start", action="store_true", help="Seed both guest 1 estimates 350 ms late with --drive-clock fast.")
    run.add_argument("--street", action="store_true", help="T6 with eight neighbours and two impaired loopback peers.")
    counter = run.add_mutually_exclusive_group()
    counter.add_argument("--mixed", action="store_true", help="Swap owners at all four mixed queues.")
    counter.add_argument("--match", action="store_true", help="Play two scored matches and cancel a third.")
    counter.add_argument("--load", type=int, metavar="BIRDS", help="Two local scored draws at fixed load.")
    counter.add_argument("--busy", type=int, metavar="BIRDS",
                         help="Kills, outfit changes and speech together with 12 local players.")
    counter.add_argument("--joins", action="store_true",
                         help="Refused and cancelled joins by one extra process. Default 12 players.")
    run.add_argument("--pictures", action="store_true", help="With --match, open windows and save each screen.")
    counter.add_argument("--marks", action="store_true", help="Compare three synthetic and three scored pursuit draws.")
    counter.add_argument("--reactions", action="store_true", help="Watch a neighbour hit and recovery from both roles.")
    counter.add_argument("--kiosk", action="store_true", help="T3 with NPC-only service and both owner assignments.")
    counter.add_argument("--speech", action="store_true", help="Check three voice seats and startup without Opus.")
    counter.add_argument("--kiosk-dive", action="store_true", help="Score six dives around the real paper transfer.")
    counter.add_argument("--disguises", action="store_true", help="Check shared wardrobe poses and private rack use.")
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
    if options.action == exercise and options.mixed:
        if (options.players not in (None, 2) or options.street or options.baseline or options.partition or
                options.address != "127.0.0.1"):
            cli.error("--mixed requires two loopback players without --street, --baseline or --partition")
        options.players = 2
        options.impaired = True
    if options.action == exercise and options.pictures and not options.match:
        cli.error("--pictures requires --match")
    if options.action == exercise:
        if options.trace_delivery and not options.load:
            cli.error("--trace-delivery requires --load")
        if options.drive_clock and not options.load:
            cli.error("--drive-clock requires --load")
        if options.late_start and options.drive_clock != "fast":
            cli.error("--late-start requires --drive-clock fast")
        if options.delay_only and (not options.load or options.impaired):
            cli.error("--delay-only requires --load without --impaired")
        if options.load is not None and (
                (options.players, options.load) not in scored_load.SPLITS or options.street or
                options.baseline or options.partition or options.address != "127.0.0.1"):
            cli.error(f"--load needs loopback --players and bird counts {scored_load.SPLITS} alone or with --impaired")
        if options.busy is not None or options.joins:
            options.players = options.players or 12
            if (options.street or options.baseline or options.partition or options.address != "127.0.0.1" or
                    options.busy is not None and (options.players, options.busy) not in busy.SPLITS or
                    options.joins and options.players != 12):
                cli.error(f"--busy needs these loopback players and birds: {busy.SPLITS}. --joins needs 12 players.")
        counter_pair = options.kiosk or options.kiosk_dive or options.reactions or options.match
        options.players = options.players or (2 if options.baseline or options.street or counter_pair else 3)
        if options.marks:
            if (options.players != 3 or options.baseline or options.street or options.partition or
                    options.address != "127.0.0.1"):
                cli.error("--marks requires three loopback players without --street, --baseline or --partition")
            options.impaired = True
        if counter_pair:
            if options.players != 2 or options.baseline or options.street or options.partition or options.address != "127.0.0.1":
                cli.error("counter and match checks require two loopback players without --street, --baseline or --partition")
            options.impaired = True
        if options.street:
            if options.players != 2 or options.baseline or options.partition or options.address != "127.0.0.1":
                cli.error("--street requires two loopback players without --baseline or --partition")
            options.impaired = True
        if options.disguises:
            if (options.players != 3 or options.baseline or options.street or options.partition or
                    options.address != "127.0.0.1"):
                cli.error("--disguises requires three loopback players without --street, --baseline or --partition")
            options.impaired = True
        if options.baseline and (options.players != 2 or options.impaired or options.partition
                                 or options.address != "127.0.0.1" or options.seed is not None):
            cli.error("--baseline requires two loopback players without --impaired, --partition or --seed")
        if options.crowd_seed is not None and (not options.baseline or not 1 <= options.crowd_seed < 2**31):
            cli.error("--crowd-seed requires --baseline and a value from 1 to 2147483647")
        if options.speech:
            if (options.players != 3 or options.baseline or options.street or options.partition or
                    options.address != "127.0.0.1"):
                cli.error("--speech requires three loopback players without --street, --baseline or --partition")
            options.impaired = True
        if options.seed is None:
            options.seed = 31
    options.action(options)
