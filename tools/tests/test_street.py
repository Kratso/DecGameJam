"""The two-process proof must fail on stale, duplicate or private data."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
import verify  # noqa: E402


class StreetTraceTest(unittest.TestCase):
    def setUp(self):
        events = ["T6 event 3 6 Change 1.1 3.0.0.1.6",
                  "T6 event 3 7 Hide 9.1 -", "T6 event 3 8 Show 9.2 1.0.0.0.0",
                  "T6 event 3 9 Hide 9.2 -", "T6 event 3 10 Show 9.3 2.0.0.0.0"]
        rows = ["T6 abort 1 clear", "T6 abort 2 clear", "T6 solo clear", "T6 death and redraw clear",
                "T6 all entrances watched for six seconds, vacancy preserved", *events]
        for stage, generation in (("opening", 1), ("actions", 1), ("gone-1", 0), ("restored-1", 2),
                                  ("gone-2", 0), ("restored-2", 3)):
            ids = range(1, 10 if generation else 9)
            rows.append(f"PLAZA street {stage} " + " ".join(
                f"{i}.{generation if i == 9 else 1}.1.0.0.0.0:100,100" for i in ids))
            rows.append(f"T6 headings {stage} " + " ".join(f"{i}:0" for i in ids))
        fields = "ActionTick,Clip,ClipTime,Generation,Gesture,Gestures,Hold,Id,KioskPlace,Look,Position,Yaw"
        self.logs = ["\n".join([*rows, f"T6 view {role} fields={fields}", proof]) for role, proof in
                     (("street", "T6 clock steps=60 ticks=60"), ("perch", "T6 motion gaps=14"))]

    def check(self, logs):
        return verify.check_street(logs, list(map(verify.streets, logs)))

    def test_equal_snapshots_and_wrapped_heading(self):
        data = self.check([self.logs[0], self.logs[1].replace("1:0 ", "1:35999 ")])
        self.assertEqual((5, 6, 9, .01), (data["events"], data["checkpoints"], data["people"], data["max_degrees"]))

    def test_disagreement_and_missing_proof(self):
        for before, after in (("T6 event 3 6", "T6 event 3 7"), ("9.3.1.", "9.2.1."),
                              ("Position,Yaw", "Position,Yaw,Owner"), ("T6 abort 1 clear", ""),
                              ("T6 all entrances watched", ""), ("T6 death and redraw clear", ""),
                              ("gaps=14", "gaps=0"), ("100,100", "106,100"), ("1:0 ", "1:9000 ")):
            with self.subTest(before=before), self.assertRaises(SystemExit):
                self.check([self.logs[0], self.logs[1].replace(before, after)])

    def test_matching_logs_must_still_reject_a_duplicate(self):
        with self.assertRaisesRegex(SystemExit, "duplicate"):
            self.check([log + "\nT6 event 3 6 Change 1.1 3.0.0.1.6" for log in self.logs])
