"""Instrument the detached diagnostic player only. Leave the host's two gates intact."""
from collections import Counter
import csv
from dataclasses import replace

import load_clocks


def install(path):
    source = path.read_text(encoding="utf-8")
    send = "DriveRpc(session.Street.Round, ++sent, NetworkManager.ServerTime.Tick,"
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
    source = source.replace(send, "DriveRpc(session.Street.Round, ++sent, DriveStamp(sent),")
    path.write_text(source.replace(gate, observed), encoding="utf-8")


def read(path, host):
    detail = "host,previous" if host else "raw,smooth"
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
        rows = list(read(directory / f"drive-{peer}", False))
        ids = {r["client"] for r in rows}
        if len(ids) != 1 or ids & clients or 0 in ids or {r["draw"] for r in rows} != {1, 2}:
            raise ValueError("Missing or repeated movement owner or draw")
        clients.update(ids)
        for row in rows:
            key = row["client"], row["draw"], row["seq"]
            if key in pending or row["tick"] != row[mode] or row["result"] != "send":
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


def report(directory, traces, mode):
    smooth = [traces[0]]
    for peer, frames in enumerate(traces[1:], 1):
        values = list(map(int, (directory / f"smooth-{peer}").read_text(encoding="utf-8-sig").splitlines()))
        if len(values) != len(frames) or any(b < a for a, b in zip(values, values[1:])):
            raise ValueError("Incomplete or backward smoothed clock")
        smooth.append([replace(f, server_us=v) for f, v in zip(frames, values)])
    return dict(mode=mode, movement=movement(directory, len(traces), mode),
                smooth=[load_clocks.analyze(smooth, draw) for draw in (1, 2)])
