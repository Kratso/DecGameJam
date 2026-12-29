"""Check that both players saw the same three matches and only their own private results."""


def expected(peer):
    """Everything one player must log, in order. The host is the bird on draws 1 and 3."""
    host = peer == 0
    # Errand bits: newspaper 2, bench 8 and window 16 are on the list. The letter, 4, is a decoy.
    first, second = ("bird", "human") if host else ("human", "bird")
    return [
        f"countdown 1 {first} 2",
        f"neighbour 1 {first} " + ("1 Neighbour" if host else "0 None"),
        *(f"stop 1 {stop} {first} {0 if host else done}"
          for stop, done in (("Paper", 2), ("Post", 2), ("Bench", 10), ("Window", 26))),
        "result 1 LivingFinisher 1 180",
        f"own 1 {first} " + ("0 0 0 1 0 True" if host else "26 26 0 0 0 True"),
        "lobby 1 None",
        f"countdown 2 {second} 2",
        "result 2 LastHumanDown 0 *",
        f"own 2 {second} " + ("26 0 0 0 0 False" if host else "0 0 1 0 0 True"),
        "lobby 2 None",
        f"countdown 3 {first} 2",
        "lobby 3 Cancelled",
    ]


def compare(logs):
    if len(logs) != 2:
        raise ValueError("Expected two local players")
    seconds = []
    for peer, log in enumerate(logs):
        rows = [line[6:].strip() for line in log.splitlines() if line.startswith("MATCH ")]
        # Only the length of the second match can vary between runs.
        for index, row in enumerate(rows):
            if row.startswith("result 2 "):
                rows[index], elapsed = row.rsplit(" ", 1)
                rows[index] += " *"
                seconds.append(int(elapsed))
        wanted = expected(peer)
        if rows != wanted:
            at = next((i for i, pair in enumerate(zip(rows, wanted)) if pair[0] != pair[1]), min(len(rows), len(wanted)))
            raise ValueError(f"Player {peer} record {at + 1}: expected {wanted[at:at + 1]}, got {rows[at:at + 1]}")
    if seconds[0] != seconds[1]:
        raise ValueError(f"Players saw different match lengths: {seconds}")
    return {"matches": 2, "cancelled": 1, "second_match_seconds": seconds[0]}
