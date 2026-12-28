"""Compare detached scored load traces. Only numeric summaries go into load.json."""
from collections import Counter
import math

SPLITS = ((2, 1), (3, 1), (5, 2), (8, 2), (12, 1), (12, 11))


def traffic(counts, routes, seconds):
    """Offered UDP payload in relay-aligned buckets. Aggregate before taking host peaks."""
    def rate(buckets):
        return {"mean": round(sum(buckets.values()) / seconds / 1024, 3),
                "peak": round(max(buckets.values(), default=0) / 1024, 3)}

    host = {key: Counter() for key in ("up", "down")}
    guests = []
    for route in routes:
        guest = {}
        for down, label, opposite in ((False, "up", "down"), (True, "down", "up")):
            buckets = {t: n for (proxy, direction, t), n in counts.items() if proxy == route and direction == down}
            host[opposite].update(buckets)
            guest[label] = rate(buckets)
        guests.append(guest)
    return {"seconds": seconds, "guests": guests, "host": {k: rate(v) for k, v in host.items()}}


def compare(logs, streets, players, birds):
    if len(logs) != players or len(streets) != players:
        raise ValueError("Missing player")
    rows = [[line.split()[1:] for line in log.splitlines() if line.startswith("LOAD ")] for log in logs]
    roster = []
    for i, peer in enumerate(rows):
        expected = []
        for draw in ("1", "2"):
            expected.extend([(kind, draw) for kind in
                             (["timing", "clock"] + ["seat"] * players + ["result"] if i == 0
                              else ["clock", "result"])])
        if [(kind, number) for kind, number, *_ in peer] != expected:
            raise ValueError(f"Peer {i} missing, extra or out-of-order load records")
        if set(streets[i]) != {"load-1", "load-2"}:
            raise ValueError(f"Peer {i} street checkpoints")
    draws = []
    for draw, outcome in (("1", "LivingFinisher"), ("2", "Draw")):
        clocks, seats, owners = [], {}, []
        for peer in rows:
            for kind, number, *fields in peer:
                if number != draw:
                    continue
                if kind == "timing":
                    duration, *samples = map(int, fields)
                    if duration <= 0 or not samples or min(samples) < 0:
                        raise ValueError("Invalid host timing")
                elif kind == "clock":
                    stamp, = fields
                    clocks.append(int(stamp))
                elif kind == "seat":
                    client, bird, paper = fields
                    seats[client] = (bird, paper)
                else:
                    client, bird, paper, result, elapsed, mistakes = fields
                    if (result, elapsed, mistakes) != (outcome, "180", "0") or seats.get(client) != (bird, paper):
                        raise ValueError(f"Draw {draw} inconsistent public result or private recap")
                    owners.append(client)
        if len(set(owners)) != players or (roster and roster != owners) or owners[0] != "0":
            raise ValueError("Duplicate or changed owner")
        roster = owners
        buyer = max((int(c) for c, (b, _) in seats.items() if b == "False"), default=-1)
        if sum(b == "True" for b, _ in seats.values()) != birds or buyer <= 0 and draw == "1":
            raise ValueError("Incorrect split or guest buyer")
        for client, (bird, paper) in seats.items():
            if bird not in ("True", "False") or paper != str(draw == "1" and int(client) == buyer):
                raise ValueError("Unexpected private paper")
        key = "load-" + draw
        host = streets[0][key]
        if not host or any(peer[key].keys() != host.keys() for peer in streets):
            raise ValueError(f"Draw {draw} divergent street")
        worst = max(math.dist(point, peer[key][name]) for peer in streets[1:] for name, point in host.items())
        draws.append(dict(draw=int(draw), outcome=outcome, bodies=len(host), max_cm=round(worst, 2),
                          clock_ms=max(clocks) - min(clocks), steps=len(samples),
                          hz=round(len(samples) * 1e6 / duration, 2),
                          p95_ms=sorted(samples)[math.ceil(.95 * len(samples)) - 1] / 1000,
                          max_ms=max(samples) / 1000,
                          within_16_pct=round(100 * sum(t <= 16000 for t in samples) / len(samples), 2)))
    return draws
