"""Check both pigeon views and the human's empty view against the scripted sightlines."""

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
