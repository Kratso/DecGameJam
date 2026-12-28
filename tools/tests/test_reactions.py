"""Paired reaction traces must show the same three survivors leaving the counter."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
import reactions  # noqa: E402


class ReactionTraceTest(unittest.TestCase):
    def setUp(self):
        self.logs = ["", ""]
        self.street = {}
        for draw in (1, 2):
            for peer in range(2):
                role = "bird" if peer == draw - 1 else "human"
                self.logs[peer] += (f"T6 event {draw} 40 Hide 1.1 -\n"
                                    f"T6 event {draw} 41 Show 6.1 2.0.0.0.0.0\n"
                                    f"REACTION {draw} {role} clear\n")
            for stage in ("line", "vacancy", "moving", "recovered"):
                snapshot = {}
                for actor in range(1, 7):
                    if actor == 1 and stage != "line" or actor == 6 and stage in ("line", "vacancy"):
                        continue
                    place = actor if actor <= 4 and stage == "line" else 0
                    moved = 160 if stage in ("moving", "recovered") and 2 <= actor <= 4 else 0
                    snapshot[f"{actor}.1.2.0.0.0.0.{place}"] = (actor * 120, moved)
                self.street[f"{stage}-{draw}"] = snapshot

    def test_two_role_swaps_and_three_survivors(self):
        report = reactions.compare(self.logs, self.street)
        self.assertEqual([[160, 160, 160]] * 2, report["travel_cm"])

    def test_identical_traces_are_insufficient_without_flight(self):
        self.street["moving-1"]["3.1.2.0.0.0.0.0"] = (360, 0)
        with self.assertRaisesRegex(SystemExit, "bystander"):
            reactions.compare(self.logs, self.street)

    def test_requires_matching_pose_and_own_role(self):
        for before, after in (("2.0.0.0.0.0", "2.0.0.0.0.3"), ("2 bird", "2 human")):
            with self.subTest(before=before), self.assertRaises(SystemExit):
                reactions.compare([self.logs[0], self.logs[1].replace(before, after)], self.street)

    def test_a_replayed_hide_and_a_stale_ticket_are_not_recovery(self):
        with self.assertRaisesRegex(SystemExit, "Duplicate"):
            reactions.compare([log + "T6 event 1 40 Hide 1.1 -\n" for log in self.logs], self.street)
        gap = self.street["vacancy-2"]
        gap["3.1.2.0.0.0.0.1"] = gap.pop("3.1.2.0.0.0.0.0")
        with self.assertRaisesRegex(SystemExit, "ticket"):
            reactions.compare(self.logs, self.street)
