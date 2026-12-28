"""Independent oracle for the isolated private errand draw."""

import re


# Public station, objective bit, elapsed ticks, interrupted.
ROUTE = (
    ("Bench", 8, 149, True), ("Paper", 2, 33, False), ("Street", 1, 180, False),
    ("Window", 16, 120, False), ("Post", 4, 42, False), ("Bench", 8, 150, False),
    ("Paper", 2, 33, False),
)


def compare(logs):
    if len(logs) != 2:
        raise ValueError("Expected one host and one guest")
    size = len(ROUTE) + 2
    records = []
    for side, log in enumerate(logs):
        if re.search(r"Exception:|Assertion failed|\[Error\]|ROUND FAIL", log):
            raise ValueError(f"Player {side} logged an error")
        rows = [s for s in log.splitlines() if s.startswith(("ROUND ", "ERRAND "))]
        if len(rows) != 6 * size + 1 or rows[-1] != "ROUND PASS":
            raise ValueError(f"Missing, extra or unfinished records from player {side}")
        records.append(rows)

    cards = set()
    results = []
    for draw in range(1, 7):
        human = draw % 2
        offset = (draw - 1) * size
        first = records[human][offset]
        match = re.fullmatch(rf"ERRAND {draw} deal human ([0-9]{{1,2}}) 0", first)
        if not match:
            raise ValueError(f"Missing fresh human card in draw {draw}")
        card = int(match[1])
        if card > 31 or bin(card).count("1") != 3:
            raise ValueError(f"Invalid three-of-five card in draw {draw}")
        cards.add(card)
        done = tick = 0
        expected = [("deal", 0)]
        grants = []
        for action, (stop, bit, elapsed, cancel) in enumerate(ROUTE, 1):
            start = tick + 1
            tick = start + elapsed
            state = "Interrupted" if cancel else "Finished"
            if not cancel and card & bit and not done & bit:
                done |= bit
                grants.append(f"{stop}@{tick}")
            expected.append((f"{action} {stop} {start} {tick} {state}", done))
        expected.append(("result LivingFinisher 5400", card))
        for index, (event, progress) in enumerate(expected):
            for side in (0, 1):
                receipt = f"human {card} {progress}" if side == human else "bird"
                if records[side][offset + index] != f"ERRAND {draw} {event} {receipt}":
                    raise ValueError(f"Wrong event or private receipt at draw {draw}, row {index}, player {side}")
        results.append(f"Draw {draw}, human {human}, " + ", ".join(grants))
    if len(cards) < 2:
        raise ValueError("Expected different lists on the same public route")
    return results
