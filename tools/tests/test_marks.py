"""A match between observers is insufficient if both can see through cover."""

from pathlib import Path
import subprocess
import sys
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import marks  # noqa: E402


class MarkTraceTests(unittest.TestCase):
    def setUp(self):
        self.logs = ["", "", ""]
        for draw in range(1, 4):
            for side in range(3):
                role = ("bird0", "bird1", "human")[(side - draw + 1) % 3]
                for tick, sample in marks.SAMPLES:
                    view = "-" if role == "human" else sample
                    self.logs[side] += f"MARK {draw} {tick} {role} {view}\n"

    def test_guest_connection_order_is_irrelevant(self):
        host, first, second = self.logs
        result = marks.compare([host, second, first])
        self.assertEqual(45, result["samples_per_player"])
        self.assertEqual(["bird0", "human", "bird1"], result["roles"][0])

    def test_wrong_on_all_screens(self):
        for old, new in (("2/0/3@93", "35/0/36@93"), ("@183", "@184"),
                         ("183 bird0 -", "183 bird0 0:6/0/7@0"),
                         ("187 bird1 -", "187 bird1 0:10/0/11@0"),
                         ("189 bird0 -", "189 bird0 0:11/0/12@0"),
                         ("human -", "human 0:2/0/3@93"), ("human -", "human - actor=1.1"),
                         ("MARK 2 92", "MARK 2 91")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                marks.compare([log.replace(old, new) for log in self.logs])

    def test_one_missing_duplicate_or_wrong_recipient(self):
        host, first, second = self.logs
        for bad in ([host, first], [host, host, second], [host, first, second + "MARK extra\n"],
                    [host, first.replace("bird1", "human"), second],
                    [host.replace("0:2/0/3@93", "0:2/0/3@0"), first, second]):
            with self.assertRaises(ValueError):
                marks.compare(bad)

    def test_incompatible_flags_never_launch_a_player(self):
        for args in ("--players 2", "--players 4", "--baseline", "--street", "--kiosk", "--kiosk-dive",
                     "--partition", "--address 0.0.0.0"):
            with self.subTest(args=args):
                result = subprocess.run([sys.executable, str(TOOLS / "verify.py"), "run", "missing", "--marks",
                                         *args.split()], text=True, capture_output=True)
                self.assertEqual(2, result.returncode, result.stderr)
                self.assertIn("--marks", result.stderr)

    def scored_logs(self):
        logs = self.logs.copy()
        for side, roles in enumerate(marks.compare(self.logs)["roles"]):
            for draw, role in enumerate(roles, 1):
                seat = ("bird0", "bird1", "human").index(role)
                score = ("1 0 True", "0 1 True", "0 0 False")[seat]
                samples = {"1": "0:0/0/0@0", "2": "0:0/0/100@0", "92": "0:0/0/-50@0",
                           "184": "1:0/0/0@0", "neighbour": "0:30/0/50@0", "shopper": "1:30/0/50@0"}
                samples.update({str(i): "0:0/0/100@93" for i in range(3, 92)})
                samples.update({str(i): "0:0/0/-50@183" for i in range(93, 183)})
                for label in [str(i) for i in range(186)] + ["neighbour", "penalty", "shopper", "result"]:
                    if label == "result":
                        logs[side] += f"PURSUIT_RESULT {draw} {seat} {score}\n"
                    payload = "-" if seat == 2 else samples.get(label, "-")
                    logs[side] += f"PURSUIT {draw} {label} {seat} {payload}\n"
        return logs

    def test_scored_draws_need_every_private_view_and_score(self):
        logs = self.scored_logs()
        roles = marks.compare(logs)["roles"]
        self.assertEqual(570, marks.compare_scored(logs, roles)["samples_per_player"])
        for old, new in (("100@93", "101@93"), ("-50@183", "-50@184"), ("-50@0", "-5@0"),
                         ("183 1 -", "183 1 0:0/0/0@0"), ("185 0 -", "185 0 1:0/0/0@0"),
                         ("1 92 2 -", "1 92 2 0:0/0/-50@0"), ("penalty 0 -", "penalty 0 id=1"),
                         ("1 0 True", "0 0 True"), ("0 0 False", "0 0 True"),
                         ("PURSUIT 3 55", "PURSUIT 3 56"), ("PURSUIT 2 3 1", "PURSUIT 2 3 0")):
            with self.subTest(old=old):
                bad = [log.replace(old, new) for log in logs]
                self.assertNotEqual(logs, bad)
                with self.assertRaises(ValueError):
                    marks.compare_scored(bad, roles)
        with self.assertRaises(ValueError):
            marks.compare_scored(self.logs, roles)
        with self.assertRaises(ValueError):
            marks.compare_scored([logs[0].replace("30/0/50", "31/0/50"), *logs[1:]], roles)
