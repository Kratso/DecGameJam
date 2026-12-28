"""Regression cases for the detached N1 preparation."""
from pathlib import Path
import subprocess
import sys
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import scored_load


def fixture(players, birds):
    logs = [""] * players
    streets = [{} for _ in logs]
    for draw, outcome in enumerate(("LivingFinisher", "Draw"), 1):
        logs[0] += f"LOAD timing {draw} 100000 1000 2000 17000\n"
        for i in range(players):
            logs[i] += f"LOAD clock {draw} {10000 + i}\n"
            streets[i][f"load-{draw}"] = {"3.1.0.0": (0, i)}
        for i in range(players):
            owner = f"{draw} {i} {i < birds} {draw == 1 and i == players - 1}"
            logs[0] += f"LOAD seat {owner}\n"
        for i in range(players):
            owner = f"{draw} {i} {i < birds} {draw == 1 and i == players - 1}"
            logs[i] += f"LOAD result {owner} {outcome} 180 0\n"
    return logs, streets


class ScoredLoadTests(unittest.TestCase):
    def test_matrix(self):
        for players, birds in scored_load.SPLITS:
            draws = scored_load.compare(*fixture(players, birds), players, birds)
            self.assertEqual(len(draws), 2)
            for draw in draws:
                self.assertEqual((draw["clock_ms"], draw["max_cm"]), (players - 1, players - 1))
                self.assertEqual((draw["hz"], draw["p95_ms"], draw["within_16_pct"]), (30, 17, 66.67))

    def test_reject_bad_peer(self):
        for old, new in (("LivingFinisher", "Draw"), ("180 0", "180 1"), ("False True", "False False"),
                         ("result 2", "result 1"), ("clock 1", "seat 1"), ("result 2 2", "result 2 1")):
            logs, streets = fixture(3, 1)
            logs[2] = logs[2].replace(old, new)
            with self.subTest(old=old), self.assertRaises(ValueError):
                scored_load.compare(logs, streets, 3, 1)

    def test_duplicate_paper_even_with_host_agreement(self):
        logs, streets = fixture(3, 1)
        with self.assertRaises(ValueError):
            scored_load.compare([log.replace("1 1 False False", "1 1 False True") for log in logs], streets, 3, 1)

    def test_missing_and_divergent_streets(self):
        logs, streets = fixture(3, 1)
        with self.assertRaises(ValueError):
            scored_load.compare(logs[:-1], streets, 3, 1)
        streets[1]["load-1"] = {"3.2.0.0": (0, 0)}
        with self.assertRaises(ValueError):
            scored_load.compare(logs, streets, 3, 1)

    def test_aggregate_host_by_second_and_reverse_direction(self):
        data = {(1, True, 0): 4096, (2, True, 1): 3072, (2, True, 0): 1024, (1, False, 0): 512}
        rates = scored_load.traffic(data, [1, 2], 2)
        self.assertEqual(rates["host"]["up"], {"mean": 4, "peak": 5})
        self.assertEqual(rates["host"]["down"]["mean"], .25)
        self.assertEqual(rates["guests"][1]["down"]["peak"], 3)

    def test_reject_invalid_load_before_launch(self):
        for extra in (["--players", "2", "--load", "2"], ["--players", "3", "--load", "1", "--partition"]):
            result = subprocess.run([sys.executable, TOOLS / "verify.py", "run", "missing", *extra],
                                    capture_output=True, text=True)
            self.assertEqual(result.returncode, 2)
            self.assertIn("--load needs", result.stderr)
