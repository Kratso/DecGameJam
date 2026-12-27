"""Regression checks for the two-player kiosk comparison, with synthetic records only."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
import kiosk  # noqa: E402


def traces():
    peers = [[], []]
    for draw in (1, 2, 3):
        guest_owner = int(draw == 2)
        owner, observer = peers[guest_owner], peers[1 - guest_owner]
        queues = {"npc": "1234", "advanced": "234", "full": "1234", "front": "1", "mixed": "156",
                  "cancel": "6", "stale": "6", "rejoin": "67", "repeat": "8"}
        for label in kiosk.NPC if draw == 1 else kiosk.MIXED:
            numbers = queues.get(label, "")
            actors = ["9.1" if n in "578" else n + ".1" for n in numbers]
            queue = ",".join(f"{n}:{actor}" for n, actor in zip(numbers, actors)) or "-"
            peers[0].append(f"T3 tickets {draw} {label} {queue}")
            for peer in peers:
                peer.append(f"T3 public {draw} {label} " + (",".join(actors) or "-"))
            observer.append(f"T3 observer {draw} {label} private=0")
            place = {"mixed": "5 2 InLine", "rejoin": "7 2 InLine", "repeat": "8 1 InLine",
                     "read": "0 0 Reading"}.get(label, "0 0 None")
            reason = {"full": "LineFull", "front": "GoToBack"}.get(label, "None")
            held = int(label in ("paid", "exit"))
            done = int(label in ("paid", "read", "stop-read", "repeat", "exit"))
            owner.append(f"T3 owner {draw} {label} {place} {reason} {held} {done}")
        if draw == 1:
            events = ("10 1.1 1 0 0 1 10", "43 1.1 1 8 0 1 10")
        else:
            owner.append(f"T3 grant {draw} None Paper")
            events = ("10 9.1 1 0 0 1 10", "30 9.1 0 0 255 2 30", "50 9.1 1 0 0 3 50",
                      "83 9.1 1 8 0 3 50", "90 9.1 0 8 255 4 90", "95 9.1 0 2 255 4 90",
                      "110 9.1 1 0 0 5 110", "143 9.1 1 8 0 5 110")
        for peer in peers:
            peer.extend(f"T3 event {draw} {event}" for event in events)
    return ["\n".join(peer) for peer in peers]


class KioskTraceTest(unittest.TestCase):
    def test_owner_switch_and_exact_contact(self):
        result = kiosk.compare(traces())
        self.assertEqual(43, result["draw1"]["attempts"][0]["contact"])
        for draw in ("draw2", "draw3"):
            self.assertEqual([None, 83, 143], [a["contact"] for a in result[draw]["attempts"]])

    def test_matching_clients_cannot_validate_wrong_host_timing_or_order(self):
        for before, after in (("83 9.1", "82 9.1"), ("30 9.1", "44 9.1"), ("143 9.1", "144 9.1"),
                              ("1:1.1,5:9.1", "6:1.1,5:9.1"), ("1.1,9.1,6.1", "1.1,6.1,9.1"),
                              ("cancel 0 0 None None 0 0", "cancel 0 0 None None 0 1")):
            with self.subTest(before=before), self.assertRaises(SystemExit):
                kiosk.compare([log.replace(before, after) for log in traces()])

    def test_leaks_duplicate_grants_and_missed_events_fail(self):
        host, guest = traces()
        for suffix in ("T3 grant 2 None Paper", "T3 grant 3 None Paper", "T3 tickets 2 mixed 5:9.1",
                       "T3 event 1 43 1.1 1 8 0 1 10"):
            with self.subTest(suffix=suffix), self.assertRaises(SystemExit):
                kiosk.compare([host, guest + "\n" + suffix])
