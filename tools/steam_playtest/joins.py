"""Check joins that must fail. The one extra process is last. Everybody else must not notice it."""
STAGES = ("full", "version", "countdown", "playing")
WAITS = (0, 1, 50, 120, 250, 500, 1000)
FULL, STARTED = "The lobby is full.", "A match is already running. Try again when it ends."
MESSAGES = {"full": FULL, "countdown": STARTED, "playing": STARTED,
            "version": "Could not join. The host may have left or has a different game version."}


def compare(logs, seats, impaired=False):
    if len(logs) != seats + 1:
        raise ValueError("Expected one more process than seats")
    rows = [[line.split()[1:] for line in log.splitlines() if line.startswith("JOIN ")] for log in logs]
    full = [["roster", "full", str(seats)]]
    others = [["roster", stage, str(seats - 1)] for stage in ("version", "cancel", "countdown", "playing")]
    last = [["roster", "retry", str(seats)]]
    for peer, seen in enumerate(rows[:-1]):
        # The last seat leaves after the first check, to make room.
        wanted = full if peer == seats - 1 else full + others + last
        if seen != wanted:
            raise ValueError(f"Player {peer} roster {seen}, expected {wanted}")
    outsider = rows[-1]
    refused = {row[1]: (float(row[2]), " ".join(row[3:])) for row in outsider if row[0] == "refused"}
    cancelled = {int(row[1]): (row[2], float(row[3])) for row in outsider if row[0] == "cancel"}
    retried = [float(row[1]) for row in outsider if row[0] == "retry"]
    if tuple(refused) != STAGES or tuple(cancelled) != WAITS or len(retried) != 1 or len(outsider) != len(STAGES) + len(WAITS) + 1:
        raise ValueError(f"Missing or repeated join records: {outsider}")
    for stage, (_, message) in refused.items():
        # The explanation can be lost together with the connection. Then the general one appears.
        if message != MESSAGES[stage] and not (impaired and message == MESSAGES["version"]):
            raise ValueError(f"The {stage} join said: {message}")
    return dict(seconds={stage: seconds for stage, (seconds, _) in refused.items()},
                messages={stage: message for stage, (_, message) in refused.items()},
                cancelled={wait: dict(state=state, seconds=seconds) for wait, (state, seconds) in cancelled.items()},
                retry_seconds=retried[0])
