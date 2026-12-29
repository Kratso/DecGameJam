"""Check both pigeon views and the human's empty view in synthetic and scored draws."""

import math
import re

# Time is relative to release. Each slot contains x/y/z and the expiry tick (0 means live).
# No snapshot ever includes the unseen x=35 or the key of a reused visit.
SAMPLES = (
    (0, "-"),
    (1, "0:1/0/2@0,1:-5/0/2@0"),
    (2, "0:2/0/3@0,1:-5/0/2@0"),
    (3, "0:2/0/3@93,1:-5/0/2@93"),
    (91, "0:2/0/3@93,1:-5/0/2@93"),
    (92, "0:6/0/7@0,1:-5/0/2@0"),
    (93, "0:6/0/7@183,1:-5/0/2@183"),
    (182, "0:6/0/7@183,1:-5/0/2@183"),
    (183, "-"),
    (184, "0:-5/0/2@0,1:7/0/8@0"),
    (185, "1:8/0/9@0"),
    (186, "0:9/0/10@0,1:9/0/10@0"),
    (187, "-"),
    (188, "0:11/0/12@0"),
    (189, "-"),
)


def compare(logs):
    if len(logs) != 3:
        raise ValueError("Expected three local players")
    roles = {"bird0", "bird1", "human"}
    assignments = []
    for side, log in enumerate(logs):
        rows = [line.split() for line in log.splitlines() if line.startswith("MARK ")]
        if len(rows) != len(SAMPLES) * 3 or any(len(row) != 5 for row in rows):
            raise ValueError(f"Missing, extra or malformed marker records from player {side}")
        history = []
        for draw in range(1, 4):
            start = (draw - 1) * len(SAMPLES)
            role = rows[start][3]
            history.append(role)
            for index, (tick, positions) in enumerate(SAMPLES):
                expected = "-" if role == "human" else positions
                if rows[start + index] != ["MARK", str(draw), str(tick), role, expected]:
                    raise ValueError(f"Incorrect marker view for player {side} on draw {draw} at +{tick}")
        if set(history) != roles:
            raise ValueError(f"Player {side} did not rotate through all three roles")
        assignments.append(history)
    if any(set(group) != roles for group in zip(*assignments)):
        raise ValueError("Expected two pigeons and one human on every draw")
    return {"roles": assignments, "draws": 3, "samples_per_player": 3 * len(SAMPLES)}


def compare_scored(logs, roles):
    """Check all scored ticks, using the role rotation from the synthetic draws."""
    labels = [str(i) for i in range(186)] + ["neighbour", "penalty", "shopper", "result"]
    scores = {"bird0": "0 1 0 True", "bird1": "1 0 1 True", "human": "2 0 0 False"}
    views = {}
    if len(logs) != 3 or len(roles) != 3:
        raise ValueError("Expected three scored players")
    for side, log in enumerate(logs):
        # The replicated score can arrive before the last custom message.
        rows = [line for line in log.splitlines() if line.startswith("PURSUIT ")]
        results = [line for line in log.splitlines() if line.startswith("PURSUIT_RESULT ")]
        if len(rows) != 3 * len(labels) or len(results) != 3:
            raise ValueError(f"Missing or extra scored rows on player {side}")
        for draw, role in enumerate(roles[side], 1):
            start = (draw - 1) * len(labels)
            seat = scores[role][0]
            samples = {}
            for offset, label in enumerate(labels):
                prefix = f"PURSUIT {draw} {label} {seat} "
                row = rows[start + offset]
                if not row.startswith(prefix):
                    raise ValueError(f"Incorrect scored recipient or tick on player {side}: expected {prefix}")
                samples[label] = row[len(prefix):]
            if role == "human":
                if any(value != "-" for value in samples.values()):
                    raise ValueError(f"Private mark sent to human on draw {draw}")
            elif draw in views:
                if views[draw] != samples:
                    raise ValueError(f"Birds disagree on draw {draw}")
            else:
                views[draw] = samples
            if results[draw - 1] != f"PURSUIT_RESULT {draw} {scores[role]}":
                raise ValueError(f"Incorrect scored outcome for player {side} on draw {draw}")

    # Positions are world millimetres. Validate each transition even when both
    # birds received exactly the same wrong point, slot or expiry.
    for draw, samples in views.items():
        def live(label, slot):
            match = re.fullmatch(rf"{slot}:(-?\d+/-?\d+/-?\d+)@0", samples[label])
            if not match:
                raise ValueError(f"Bad live mark at {label} on draw {draw}")
            return match[1]

        first, last, regained = (live(label, 0) for label in ("1", "2", "92"))
        # The stall can rotate. The scripted steps move 10 cm forward and 15 cm back.
        a, b, c = (tuple(map(int, point.split("/"))) for point in (first, last, regained))
        if (abs(math.dist(a, b) - 100) > 2 or abs(math.dist(b, c) - 150) > 2 or
                abs(math.dist(a, c) - 50) > 2 or live("184", 1) != first):
            raise ValueError(f"Incorrect tracking or fresh selection on draw {draw}")
        for begin, end, point, expiry in ((3, 92, last, 93), (93, 183, regained, 183)):
            for tick in range(begin, end):
                if samples[str(tick)] != f"0:{point}@{expiry}":
                    raise ValueError(f"Hidden marker changed on draw {draw} at {tick}")
        for label in ("0", "183", "185", "penalty", "result"):
            if samples[label] != "-":
                raise ValueError(f"Uncleared mark at {label} on draw {draw}")
        live("neighbour", 0)
        live("shopper", 1)
    return {"draws": len(views), "samples_per_player": 3 * len(labels), "frozen_ticks_per_draw": 179}
