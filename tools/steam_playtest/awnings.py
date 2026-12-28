"""Independent clock and pose check for the two published rotations."""
import re


def compare(logs):
    if len(logs) != 2:
        raise ValueError("Expected a host and guest.")
    expected = [[], []]
    results = []
    for draw, ring in enumerate(((4, 0, 5, 3, 1, 2), (3, 2, 1, 4, 0, 5)), 1):
        start = 7000 * draw + 90
        mask = sum(1 << position for position in ring[:4])
        initial = f"AWNING {draw} {start} 0 {mask} -1 -1 0 Restored"
        for rows in expected:
            rows.append(initial)
        for swap in range(8):
            off, on = ring[swap % 6], ring[(swap + 4) % 6]
            at = start + (swap + 1) * 600
            warn = f"AWNING {draw} {at - 150} {2 * swap + 1} {mask} {off} {on} {at} Warning"
            mask ^= (1 << off) | (1 << on)
            change = f"AWNING {draw} {at} {2 * swap + 2} {mask} {off} {on} {at}"
            expected[0].extend((warn, change + " Exchange"))
            # The guest receives warning 3 after its exchange, and a snapshot
            # instead of exchange 8. Neither repair should repeat the sound.
            if (draw, swap) != (2, 1):
                expected[1].append(warn)
            repair = draw == 2 and swap in (1, 3)
            expected[1].append(change + (" Restored" if repair else " Exchange"))
        results.append(f"Draw {draw} finished at mask {mask} after eight swaps")
    for peer, log in enumerate(logs):
        if re.search(r"Exception:|Assertion failed|\[Error\]|ROUND FAIL", log):
            raise ValueError(f"Peer {peer} logged an error.")
        seen = [line for line in log.splitlines() if line.startswith(("AWNING ", "ROUND "))]
        if seen != expected[peer] + ["ROUND PASS"]:
            raise ValueError(f"Peer {peer} has a missing, repeated or mistimed roof event.")
    return results
