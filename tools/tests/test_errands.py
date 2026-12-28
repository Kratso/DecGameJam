"""Both observers must agree even when the visits hide different lists."""

from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
from errands import compare  # noqa: E402


class ErrandTraceTests(unittest.TestCase):
    def setUp(self):
        rows = [
            ("deal", 0, 0),
            ("1 Bench 1 150 Interrupted", 0, 0),
            ("2 Paper 151 184 Finished", 2, 0),
            ("3 Street 185 365 Finished", 3, 1),
            ("4 Window 366 486 Finished", 3, 17),
            ("5 Post 487 529 Finished", 7, 17),
            ("6 Bench 530 680 Finished", 7, 25),
            ("7 Paper 681 714 Finished", 7, 25),
            ("result LivingFinisher 5400", 7, 25),
        ]
        self.logs = ["", ""]
        for draw in range(1, 7):
            for event, first, second in rows:
                for side in (0, 1):
                    receipt = f"human 7 {first}" if draw % 2 else f"human 25 {second}"
                    if side != draw % 2:
                        receipt = "bird"
                    self.logs[side] += f"ERRAND {draw} {event} {receipt}\n"
        self.logs = [log + "ROUND PASS\n" for log in self.logs]

    def test_owner_only_progress(self):
        self.assertEqual(len(compare(self.logs)), 6)

    def test_leaks_stale_progress_interruptions_and_decoys(self):
        host, guest = self.logs
        for old, new in (("1 deal bird", "1 deal bird 7"), ("2 deal human 25 0", "2 deal human 25 1"),
                         ("Interrupted human 25 0", "Interrupted human 25 8"),
                         ("184 Finished human 25 0", "184 Finished human 25 2"),
                         ("human 25", "human 27"), ("ROUND PASS", "ROUND PASS\nERRAND extra")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                compare([host.replace(old, new), guest])
        with self.assertRaises(ValueError):
            compare([guest, host])

    def test_even_matching_but_wrong_observations_fail(self):
        for old, new in (("150 Interrupted", "150 Finished"), ("151 184", "151 183"),
                         ("LivingFinisher", "Draw"), ("5400", "5399"), ("ROUND PASS", "Exception: fail")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                compare([log.replace(old, new) for log in self.logs])
