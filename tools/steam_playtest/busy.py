"""Read the 12-player load with kills, outfit changes and speech. Every player must tell the same story."""
import ctypes
import math
import time

SPLITS = ((12, 1), (12, 4), (12, 11))
OUTCOMES = {"1": "Draw", "2": "LastHumanDown"}


def processor_times():
    """Idle and total processor time of this PC, in 100 ns units."""
    idle, kernel, user = (ctypes.c_ulonglong() for _ in range(3))
    ctypes.windll.kernel32.GetSystemTimes(*map(ctypes.byref, (idle, kernel, user)))
    return idle.value, kernel.value + user.value  # Kernel time includes idle.


def load_between(before, after):
    total = after[1] - before[1]
    return round(100 * (1 - (after[0] - before[0]) / total), 1) if total else 0


def machine():
    """Other work on the PC before any player starts. Timings mean little when it is already busy."""
    class Memory(ctypes.Structure):
        _fields_ = [("length", ctypes.c_ulong), ("load", ctypes.c_ulong)] + [
            (name, ctypes.c_ulonglong) for name in
            ("total", "free", "total_page", "free_page", "total_virtual", "free_virtual", "extended")]

    memory = Memory(length=ctypes.sizeof(Memory))
    ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(memory))
    before = processor_times()
    time.sleep(2)
    return dict(cpu_pct=load_between(before, processor_times()), free_gb=round(memory.free / 2 ** 30, 1))


def records(log):
    return [line.split()[1:] for line in log.splitlines() if line.startswith("BUSY ")]


def check_events(files, start):
    """Same public events in the same order on every screen, from the agreed tick on."""
    traces = [[line for line in text.splitlines() if int(line.split()[1]) >= start] for text in files]
    host = traces[0]
    if not host:
        raise ValueError("No street events")
    for peer, trace in enumerate(traces[1:], 1):
        if trace != host:
            at = next((i for i, pair in enumerate(zip(trace, host)) if pair[0] != pair[1]), min(len(trace), len(host)))
            raise ValueError(f"Player {peer} saw another street at event {at + 1} of {len(host)}: "
                             f"{trace[at:at + 1]} instead of {host[at:at + 1]}")
    if len(set(host)) != len(host):
        raise ValueError("Duplicate street event")
    return len(host)


def compare(logs, streets, events, starts, players, birds):
    if not len(logs) == len(streets) == players:
        raise ValueError("Missing player")
    peers = [records(log) for log in logs]
    draws = []
    for draw, outcome in OUTCOMES.items():
        def rows(peer, kind):
            return [fields for name, number, *fields in peers[peer] if (name, number) == (kind, draw)]

        waves = {w: (change, int(kills), int(during)) for w, change, kills, during in rows(0, "wave")}
        living = {w: ids for w, *ids in rows(0, "living")}
        if not waves or waves.keys() != living.keys():
            raise ValueError(f"Draw {draw} has incomplete waves")
        seats = {seat[0]: seat for seat in rows(0, "seat")}
        owners = []
        for peer in range(players):
            (own,), (result,) = rows(peer, "own"), rows(peer, "result")
            if seats.get(own[0]) != own:
                raise ValueError(f"Draw {draw} player {peer} has another private result: {own}")
            if result[0] != outcome or result != rows(0, "result")[0]:
                raise ValueError(f"Draw {draw} player {peer} saw {result}")
            owners.append(own[0])
            heard = {w: (me, ids) for w, me, *ids in rows(peer, "heard")}
            if heard.keys() != waves.keys():
                raise ValueError(f"Draw {draw} player {peer} missed a wave")
            for wave, (me, ids) in heard.items():
                expected = [i for i in living[wave] if i != me] if me in living[wave] else []
                if me != own[0] or ids != expected:
                    raise ValueError(f"Draw {draw} wave {wave} player {me} heard {ids}, expected {expected}")
        if len(set(owners)) != players or set(owners) != seats.keys():
            raise ValueError("Repeated seat")
        people = [s for s in seats.values() if s[1] == "human"]
        kills = sum(k for _, k, _ in waves.values())
        fallen = sum(s[5] == "False" for s in people)
        if (len(people) != players - birds or kills != fallen or sum(int(s[2]) for s in seats.values()) != kills or
                sum(int(s[3]) for s in seats.values()) != int(rows(0, "result")[0][1])):
            raise ValueError(f"Draw {draw} kills or mistakes do not add up")
        if outcome == "LastHumanDown" and fallen != len(people):
            raise ValueError("Somebody survived the last hunt")
        changes = [c for c, _, _ in waves.values()]
        if "changed" not in changes or draw == "2" and len(people) > 1 and "interrupted" not in changes:
            raise ValueError(f"Draw {draw} without the expected outfit changes")
        key = "busy-" + draw
        host = streets[0].get(key)
        if not host or any(peer.get(key, {}).keys() != host.keys() for peer in streets):
            raise ValueError(f"Draw {draw} divergent street")
        worst = max(math.dist(point, peer[key][name]) for peer in streets[1:] for name, point in host.items())
        (count, span, gap), = rows(0, "ticks")
        work = sorted(int(v) / 1000 for v in rows(0, "work")[0])
        screens = [list(map(float, rows(peer, "frames")[0][1:])) for peer in range(players)]
        draws.append(dict(
            draw=int(draw), outcome=outcome, kills=kills, kills_during_change=sum(d for _, _, d in waves.values()),
            changed=changes.count("changed"), interrupted=changes.count("interrupted"),
            mistakes=int(rows(0, "result")[0][1]), events=check_events(events[draw], starts[draw]),
            bodies=len(host), max_cm=round(worst, 2), seconds=round(float(span) / 1000, 1),
            hz=round(1000 * (int(count) - 1) / float(span), 2), longest_tick_gap_ms=float(gap),
            p95_ms=work[math.ceil(.95 * len(work)) - 1], max_ms=work[-1],
            within_16_pct=round(100 * sum(t <= 16 for t in work) / len(work), 2),
            host_frame_ms=dict(zip(("mean", "p99", "max"), screens[0])),
            worst_guest_frame_ms=dict(zip(("mean", "p99", "max"), map(max, zip(*screens[1:]))))))
    if sum(d["kills_during_change"] for d in draws) == 0 and players - birds > 1:
        raise ValueError("No kill landed during an outfit change")
    return draws


def read_events(directory, players):
    draws = {}, {}
    for draw in OUTCOMES:
        draws[0][draw] = [(directory / f"busy-{draw}-events-{i}").read_text(encoding="utf-8-sig") for i in range(players)]
        draws[1][draw] = int((directory / f"busy-{draw}-from-0").read_text(encoding="utf-8-sig"))
    return draws
