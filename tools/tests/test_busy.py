"""Regression cases for the readers of the combined load and the failed joins."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
import busy
import joins


def fixture():
    """Three players, one bird. One kill and one change in draw 1. An interrupted change and the last hunt in draw 2."""
    logs, streets = [""] * 3, [{} for _ in range(3)]
    waves = {1: [("changed 1 1", "0 2")], 2: [("changed 1 1", "0 2"), ("interrupted 1 1", "")]}
    for draw, outcome in ((1, "Draw"), (2, "LastHumanDown")):
        dead = {1} if draw == 1 else {1, 2}
        recap = [f"{i} {'bird' if i == 0 else 'human'} {len(dead) if i == 0 else 0} 0 0 {i not in dead}" for i in range(3)]
        for i in range(3):
            for w, (_, living) in enumerate(waves[draw], 1):
                ids = living.split()
                heard = " ".join(x for x in ids if x != str(i)) if str(i) in ids else ""
                logs[i] += f"BUSY heard {draw} {w} {i} {heard}\n"
            logs[i] += f"BUSY frames {draw} 100 16.7 20.0 30.0\nBUSY own {draw} {recap[i]}\nBUSY result {draw} {outcome} 0 9\n"
            streets[i][f"busy-{draw}"] = {"3.1.0.0": (0, i)}
        for w, (change, living) in enumerate(waves[draw], 1):
            logs[0] += f"BUSY wave {draw} {w} {change}\nBUSY living {draw} {w} {living}\n"
        logs[0] += f"BUSY ticks {draw} 301 10000.0 40.0\nBUSY work {draw} 1000 2000 17000\n"
        logs[0] += "".join(f"BUSY seat {draw} {row}\n" for row in recap)
    events = {d: [f"{d} 5 Show 1.1 early{i}\n{d} 20 Hide 1.1 -\n{d} 20 Change 1.1 x\n" for i in range(3)] for d in "12"}
    return logs, streets, events, {"1": 10, "2": 10}


class BusyTests(unittest.TestCase):
    def compare(self, logs, streets, events, starts):
        return busy.compare(logs, streets, events, starts, 3, 1)

    def test_agreement(self):
        first, second = self.compare(*fixture())
        self.assertEqual((first["kills"], first["changed"], first["events"], first["hz"]), (1, 1, 2, 30))
        self.assertEqual((second["kills"], second["interrupted"], second["kills_during_change"]), (2, 1, 2))
        self.assertEqual((first["max_cm"], first["within_16_pct"]), (2, 66.67))

    def test_reject_different_stories(self):
        for peer, old, new in (
                (2, "heard 1 1 2 0", "heard 1 1 2"),          # silence
                (1, "heard 1 1 1 ", "heard 1 1 1 0"),         # the dead still hear
                (2, "heard 1 1 2 0", "heard 1 1 2 0 1"),      # the dead still talk
                (1, "own 1 1 human 0 0 0 False", "own 1 1 human 0 0 0 True"),
                (2, "LastHumanDown", "Draw"), (0, "changed 1 1", "none 1 1"),
                (0, "wave 1 1 changed 1", "wave 1 1 changed 2")):
            logs, streets, events, starts = fixture()
            self.assertIn(old, logs[peer])
            logs[peer] = logs[peer].replace(old, new)
            with self.subTest(new=new), self.assertRaises(ValueError):
                self.compare(logs, streets, events, starts)

    def test_events(self):
        for change in (lambda t: t.replace("20 Hide 1.1 -\n", ""), lambda t: t + "1 30 Hide 2.1 -\n"):
            logs, streets, events, starts = fixture()
            events["1"][2] = change(events["1"][2])
            with self.assertRaises(ValueError):
                self.compare(logs, streets, events, starts)
        logs, streets, events, starts = fixture()
        events["2"] = [t + "2 20 Change 1.1 x\n" for t in events["2"]]
        with self.assertRaisesRegex(ValueError, "Duplicate"):
            self.compare(logs, streets, events, starts)


def knocks():
    seated = "".join(f"JOIN roster {s} {n}\n" for s, n in (
        ("full", 2), ("version", 1), ("cancel", 1), ("countdown", 1), ("playing", 1), ("retry", 2)))
    outsider = "".join(f"JOIN refused {s} 0.50 {joins.MESSAGES[s]}\n" for s in joins.STAGES[:2])
    outsider += "".join(f"JOIN cancel {w} Connecting 0.10\n" for w in joins.WAITS)
    outsider += "".join(f"JOIN refused {s} 0.50 {joins.MESSAGES[s]}\n" for s in joins.STAGES[2:]) + "JOIN retry 0.40\n"
    return [seated, "JOIN roster full 2\n", outsider]


class JoinTests(unittest.TestCase):
    def test_all_refusals(self):
        found = joins.compare(knocks(), 2)
        self.assertEqual(found["seconds"]["full"], .5)
        self.assertEqual(found["cancelled"][0]["state"], "Connecting")

    def test_wrong_explanation(self):
        logs = knocks()
        logs[2] = logs[2].replace(joins.FULL, joins.MESSAGES["version"])
        with self.assertRaises(ValueError):
            joins.compare(logs, 2)
        joins.compare(logs, 2, impaired=True)

    def test_ghost_or_missing_record(self):
        for peer, old, new in ((0, "cancel 1", "cancel 2"), (2, "JOIN retry 0.40\n", ""), (1, "full 2", "full 3")):
            logs = knocks()
            logs[peer] = logs[peer].replace(old, new)
            with self.subTest(old=old), self.assertRaises(ValueError):
                joins.compare(logs, 2)


if __name__ == "__main__":
    unittest.main()
