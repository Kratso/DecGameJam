"""An owner and observer must see the same line without sharing a private card."""
from pathlib import Path
import sys
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import verify  # noqa: E402


class MixedTraceTests(unittest.TestCase):
    def setUp(self):
        self.logs = ["", ""]
        tick = 10
        for draw, scores in enumerate(((0, 4, 12, 28, 28), (2, 2, 10, 26, 26)), 1):
            stops = ("Paper", "Post", "Bench", "Window", "Post")
            for action, (stop, score) in enumerate(zip(stops, scores), 1):
                self.logs[0] += f"STATIONS card {draw} {action} {score}\n"
                for i in range(2):
                    role = "owner" if i + 1 == draw else "observer"
                    self.logs[i] += f"STATIONS view {draw} {action} {stop} {role} {tick} {tick + 70}\n"
                tick += 300

    def test_two_draws_swap_roles(self):
        self.assertEqual({"draws": 2, "visits": 10, "gestures": 20}, verify.check_mixed(self.logs))

    def test_guest_must_not_see_cards_or_missing_services(self):
        for log in (self.logs[1] + "STATIONS card 2 3 10\n", self.logs[1].split("\n", 1)[1],
                    self.logs[1].replace("observer", "owner"), self.logs[1].replace("10 80", "10 81")):
            with self.assertRaises(SystemExit):
                verify.check_mixed([self.logs[0], log])

    def test_matching_logs_still_need_the_expected_credit_and_order(self):
        for old, new in (("card 1 1 0", "card 1 1 2"), ("card 2 5 26", "card 2 5 30"),
                         ("10 80", "80 10"), ("310 380", "10 80"), ("Bench", "Window")):
            with self.assertRaises(SystemExit):
                verify.check_mixed([log.replace(old, new) for log in self.logs])
