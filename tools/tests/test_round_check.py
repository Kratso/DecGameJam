"""The isolated pair must fail on matching but wrong results or a private recap leak."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
from round_check import compare  # noqa: E402


class RoundTraceTest(unittest.TestCase):
    def setUp(self):
        rows = [
            ("LastHumanDown 191 224 0 1", "bird False False 1 0 0 1 284", "human False True 0 0 0 0 0"),
            ("MistakeLimit 316 349 1 1", "human False False 0 0 0 0 0", "bird False False 0 1 0 1 649"),
            ("LivingFinisher 441 5841 1 unlimited", "bird False False 0 1 0 1 774", "human True False 0 0 0 0 0"),
            ("Draw 5933 11333 0 unlimited", "human False False 0 0 0 0 0", "bird False False 0 0 1 1 6056"),
        ]
        self.logs = ["", ""]
        for draw, (result, *recaps) in enumerate(rows, 1):
            for i, own in enumerate(recaps):
                self.logs[i] += (f"ROUND role {draw} {own.split()[0]}\nROUND result {draw} {result}\n"
                                 f"ROUND owner {draw} {own}\n")
        self.logs = [log + "ROUND PASS\n" for log in self.logs]

    def test_four_verdicts(self):
        self.assertEqual(len(compare(self.logs)), 4)

    def test_wrong_on_both_sides(self):
        for before, after in (("5841", "5840"), ("MistakeLimit", "Draw"), ("ROUND PASS", ""),
                              ("ROUND PASS", "ROUND PASS\nROUND PASS")):
            with self.subTest(before=before), self.assertRaises(ValueError):
                compare([log.replace(before, after) for log in self.logs])

    def test_wrong_owner_replay_or_recovery(self):
        host, guest = self.logs
        for bad in (host, guest + "ROUND owner 1 bird False False 1 0 0 1 284\n",
                    guest.replace("owner 3", "owner 1"), guest.replace("649", "648"),
                    guest.replace("human True", "human False"), guest + "Exception: bad packet"):
            with self.subTest(log=bad), self.assertRaises(ValueError):
                compare([host, bad])
