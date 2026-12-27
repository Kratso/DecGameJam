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
                self.logs[i] += f"ROUND role {draw} {own.split()[0]}\n"
                if draw == 3 and i == 0:
                    self.logs[i] += "ROUND roof 3 0 474 774\n"
                self.logs[i] += (f"ROUND result {draw} {result}\nROUND owner {draw} {own}\n"
                                 f"ROUND reset {draw}\n")
        self.logs = [log + "ROUND PASS\n" for log in self.logs]

    def test_four_verdicts(self):
        self.assertEqual(len(compare(self.logs)), 4)

    def test_require_exact_roof_interval_and_paired_resets(self):
        host, guest = self.logs
        roof = "ROUND roof 3 0 474 774\n"
        for pair in ([host.replace(roof, ""), guest], [host.replace("474 774", "474 773"), guest],
                     [host, guest + roof], [host, guest.replace("ROUND reset 1\n", "")],
                     [host.replace("reset 2", "reset 1"), guest]):
            with self.subTest(pair=pair), self.assertRaises(ValueError):
                compare(pair)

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
