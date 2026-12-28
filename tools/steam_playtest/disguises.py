"""Compare exact public clothing poses, repairs and owner-only results."""
ROLES = ("observer", "customer", "rival")


def expected(draw, role):
    start = draw * 1000 + 90
    rows = []
    for tick, version, began, change, receipt in (
        (0, 0, 0, "Restored", "-"),
        (1, 1, 1, "Started", "Started/0"),
        (2, 2, 2, "Stopped", "OutOfReach/0"),
        (3, 3, 3, "Started", "Started/0"),
        (92, 3, 3, "Ignored", "-"),
        (93, 4, 93, "Stopped", "Changed/4"),
        (94, 4, 93, "Ignored", "Spent/4"),
    ):
        if role == "observer" and tick == 93:
            continue
        if role == "observer" and tick == 94:
            change = "Restored"
        if role != "customer":
            receipt = "Busy/0" if role == "rival" and tick == 1 else "-"
        clothes = "3:4" if version == 4 else "1:2"
        poses = [f"{visit}:{version}:{start + began}:{stall if version % 2 else -1}:{clothes}:{change}"
                 for visit, stall in ((273, 4), (274, 0))]
        rows.append(f"RACK {draw} {tick} {poses[0]} {poses[1]} {receipt}")
    return rows


def compare(logs):
    if len(logs) != 3:
        raise SystemExit("Expected three views of the rack.")
    # Guests may connect in either order. The host has the first seat.
    orders = []
    for peer, log in enumerate(logs):
        seen = [line for line in log.splitlines() if line.startswith("RACK ")]
        for seat in range(3):
            roles = [ROLES[(seat - draw + 1) % 3] for draw in range(1, 4)]
            wanted = [line for draw, role in enumerate(roles, 1) for line in expected(draw, role)]
            if wanted == seen:
                orders.append(roles)
                break
        else:
            raise SystemExit(f"Unexpected pose, timing, repair or private receipt at peer {peer}.")
    if orders[0][0] != "observer" or len({roles[0] for roles in orders}) != 3:
        raise SystemExit("The host and both guests must take all three roles.")
    return dict(draws=3, roles=orders, samples_per_player=20, repairs=3)
