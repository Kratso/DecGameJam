"""Check both views against the fixture, including stale warnings and repairs."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
from awnings import compare  # noqa: E402


class AwningTraceTests(unittest.TestCase):
    def setUp(self):
        rows = [[], []]
        for draw, masks in enumerate(((57, 43, 46, 30, 23, 53, 57, 43, 46),
                                      (30, 23, 51, 57, 45, 46, 30, 23, 51)), 1):
            start = 7090 if draw == 1 else 14090
            for view in rows:
                view.append(f"AWNING {draw} {start} 0 {masks[0]} -1 -1 0 Restored")
            for step in range(1, 9):
                before, after = masks[step - 1:step + 1]
                off = (before & ~after).bit_length() - 1
                on = (after & ~before).bit_length() - 1
                switch = start + step * 600
                for peer, view in enumerate(rows):
                    if (peer, draw, step) != (1, 2, 2):
                        view.append(f"AWNING {draw} {switch - 150} {2 * step - 1} {before} {off} {on} {switch} Warning")
                    signal = "Restored" if peer and draw == 2 and step in (2, 4) else "Exchange"
                    view.append(f"AWNING {draw} {switch} {2 * step} {after} {off} {on} {switch} {signal}")
        self.logs = ["\n".join(view + ["ROUND PASS"]) for view in rows]

    def test_paired_rotation(self):
        self.assertEqual(len(compare(self.logs)), 2)

    def test_repair_must_not_replay_a_cue(self):
        host, guest = self.logs
        for other in (host, guest.replace("15290 Restored", "15290 Exchange"),
                      guest.replace("16490 Restored", "16490 Exchange"), guest + "\nROUND PASS"):
            with self.assertRaises(ValueError):
                compare([host, other])

    def test_even_matching_errors_fail(self):
        for old, new in (("7540 1", "7541 1"), ("43 4 1", "57 4 1"), ("Warning", "Exchange"),
                         ("ROUND PASS", "[Error]\nROUND PASS"), ("ROUND PASS", "ROUND PASS\nAWNING extra")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                compare([log.replace(old, new) for log in self.logs])
