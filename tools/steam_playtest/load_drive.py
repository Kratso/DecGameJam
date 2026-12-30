"""Instrument the detached diagnostic player only. Leave the host's two gates intact."""
from collections import Counter
import csv
from dataclasses import replace

import load_clocks


def install_connection(path):
    """Observe the transition in the detached session, after seeding the guest clock."""
    source = path.read_text(encoding="utf-8")
    seed = """State = Phase.Connected;
                if (!Manager.IsServer)
                    Clock = new GuestClock(Time.realtimeSinceStartupAsDouble, Manager.ServerTime.Time);"""
    hook = "PlazaCheck.LoadConnected?.Invoke();"
    if source.count(seed) != 1 or hook in source:
        raise SystemExit("Review the connection observer against PlazaSession.cs before building.")
    path.write_text(source.replace(seed, seed + "\n                " + hook), encoding="utf-8")


def install(path):
    source = path.read_text(encoding="utf-8")
    send = "DriveRpc(session.Street.Round, ++sent, session.MovementTick,"
    gate = """if (!Accept(round, received, sequence, tick, 15) ||
                !ValidInput(direction, climb, target))
                return;"""
    observed = """bool accepted = Accept(round, received, sequence, tick, 15) &&
                ValidInput(direction, climb, target);
            ObserveDrive(round, sequence, tick, accepted);
            if (!accepted)
                return;"""
    if source.count(send) != 2 or source.count(gate) != 1:
        raise SystemExit("Review DriveRpc instrumentation against PlazaAvatar.cs before building.")
    source = source.replace(send, "DriveRpc(session.Street.Round, ++sent, DriveStamp(sent, session.MovementTick),")
    path.write_text(source.replace(gate, observed), encoding="utf-8")


def read(path, host, fast=False):
    detail = "host,previous" if host else "raw,smooth,fast_us" if fast else "raw,smooth"
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = csv.DictReader(stream)
        if rows.fieldnames != f"wall_us,client,draw,seq,tick,{detail},result".split(","):
            raise ValueError(f"{path.name}: unexpected movement columns")
        for row in rows:
            if None in row or None in row.values():
                raise ValueError("Malformed movement row")
            yield {k: v if k == "result" else int(v) for k, v in row.items()}


def movement(directory, players, mode):
    pending = {}
    clients = set()
    totals = {1: Counter(), 2: Counter()}
    for peer in range(1, players):
        rows = list(read(directory / f"drive-{peer}", False, mode in ("fast", "production")))
        ids = {r["client"] for r in rows}
        if len(ids) != 1 or ids & clients or 0 in ids or {r["draw"] for r in rows} != {1, 2}:
            raise ValueError("Missing or repeated movement owner or draw")
        clients.update(ids)
        for row in rows:
            key = row["client"], row["draw"], row["seq"]
            # Fast time is rounded to microseconds after the game floors the actual tick.
            if mode in ("fast", "production"):
                fraction = row["fast_us"] * 30 - row["tick"] * 1000000
                valid_stamp = -15 <= fraction < 1000015
            else:
                valid_stamp = row["tick"] == row[mode]
            if key in pending or not valid_stamp or row["result"] != "send":
                raise ValueError("Duplicate or inconsistent DriveRpc send")
            pending[key] = row
            totals[row["draw"]]["sent"] += 1
    seen = set()
    for row in read(directory / "drive-0", True):
        key = row["client"], row["draw"], row["seq"]
        tx = pending.pop(key, None)
        if not tx or row["tick"] != tx["tick"] or row["wall_us"] < tx["wall_us"]:
            raise ValueError("Unmatched DriveRpc decision")
        seen.add(key[:2])
        age = row["host"] - row["tick"]
        delta = (row["seq"] - row["previous"]) % 65536
        reason = row["result"]
        if reason not in ("inactive", "round"):
            expected = ("sequence" if not 0 < delta < 32768 else "future" if age < -6 else
                        "stale" if age > 15 else "invalid" if reason == "invalid" else "accepted")
            if reason != expected:
                raise ValueError("Host decision disagrees with movement gates")
        counts = totals[row["draw"]]
        counts["handled"] += 1
        counts[reason] += 1
        counts["rejected"] += reason != "accepted"
        counts["max_age_ticks"] = max(counts["max_age_ticks"], age)
        # Alternate timestamps at the same observed handler tick are only a sensitivity check.
        for clock in ("raw", "smooth"):
            counts[clock + "_over_15"] += row["host"] - tx[clock] > 15
    if len(seen) != len(clients) * 2:
        raise ValueError("Missing movement decisions for a guest or draw")
    for counts in totals.values():
        counts["unobserved"] = counts["sent"] - counts["handled"]
    return list(totals.values())


def fast_trace(path, frames, lag_us):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.reader(stream)
        if next(reader, None) != ["mono_us", "server_us", "acquiring"]:
            raise ValueError("Unexpected fast clock columns")
        rows = [tuple(map(int, row)) for row in reader]
    if len(rows) != len(frames) or not rows or any(len(row) != 3 for row in rows):
        raise ValueError("Incomplete fast clock")
    # Production starts as soon as the room connects, before the all-peer barrier.
    if lag_us is not None and abs(frames[0].server_us - rows[0][1] - lag_us) > 1:
        raise ValueError("Incorrect initial clock offset")
    first = next((i for i, f in enumerate(frames) if f.stage == "Countdown"), None)
    if first is None:
        raise ValueError("Missing initial countdown")
    cutoff = rows[first][0] + 1000000
    for i, (stamp, value, acquiring) in enumerate(rows):
        if acquiring not in (0, 1) or (abs(stamp - cutoff) > 1 and acquiring != (stamp < cutoff)):
            raise ValueError("Unexpected acquisition window or restart")
        if i:
            previous, old, _ = rows[i-1]
            dt = stamp - previous
            early = max(0, min(stamp, cutoff) - previous)
            # Allow for rounding of timestamps and estimates at both ends.
            if dt < 0 or value < old or not .99 * dt - 4 <= value - old <= 1.10 * dt + .90 * early + 4:
                raise ValueError("Fast clock outside rate bounds")
    return [replace(f, server_us=value) for f, (_, value, _) in zip(frames, rows)]


def after_join(traces, marker="connected"):
    # Older builds only recorded "joined" after the lobby wait and barrier.
    # Never promote those measurements to evidence about connection time.
    starts = []
    for frames in traces:
        matches = [f.wall_us for f in frames if f.marker == marker]
        if len(matches) != 1:
            raise ValueError(f"Expected one {marker} marker per peer. Rebuild the diagnostic player.")
        starts.append(matches[0])
    start = max(starts)
    target = start + 1000000
    guests = [(rows, [f.wall_us for f in rows]) for rows in traces[1:]]
    for host in traces[0]:
        if host.wall_us < target:
            continue
        if host.wall_us > target + 30000:
            break
        group = [host] + [load_clocks.nearest(rows, times, host.wall_us) for rows, times in guests]
        if None not in group:
            return dict(at_ms=(host.wall_us - start) / 1000,
                        spread_ms=load_clocks.span_ms(f.lag for f in group))
    return None


def check_production_join(drive):
    sample = drive["after_join"]["fast"]
    if sample is None:
        raise ValueError("No aligned production clock sample at connection + 1 s")
    if sample["spread_ms"] > 250:
        raise ValueError(f"Production clock spread {sample['spread_ms']} ms exceeds 250 ms at connection + 1 s")


def report(directory, traces, mode, late_start=False):
    smooth = [traces[0]]
    fast = [traces[0]]
    for peer, frames in enumerate(traces[1:], 1):
        values = list(map(int, (directory / f"smooth-{peer}").read_text(encoding="utf-8-sig").splitlines()))
        if len(values) != len(frames) or any(b < a for a, b in zip(values, values[1:])):
            raise ValueError("Incomplete or backward smoothed clock")
        smooth.append([replace(f, server_us=v) for f, v in zip(frames, values)])
        if mode in ("fast", "production"):
            lag = None if mode == "production" else (350000 if late_start and peer == 1 else 0)
            fast.append(fast_trace(directory / f"fast-{peer}", frames, lag))
            if mode == "fast" and values[0] != fast[-1][0].server_us:
                raise ValueError("Different initial estimates")
    result = dict(mode=mode, movement=movement(directory, len(traces), mode),
                  smooth=[load_clocks.analyze(smooth, draw) for draw in (1, 2)])
    if mode in ("fast", "production"):
        result.update(late_start=late_start, fast=[load_clocks.analyze(fast, draw) for draw in (1, 2)])
        for marker, key in (("connected", "after_join"), ("barrier", "after_barrier")):
            result[key] = dict(raw=after_join(traces, marker), smooth=after_join(smooth, marker),
                               fast=after_join(fast, marker))
    return result
