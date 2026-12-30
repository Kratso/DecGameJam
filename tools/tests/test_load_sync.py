"""Regression cases for NGO tick, recipient and frame attribution."""
import csv
from dataclasses import replace
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
from load_clocks import Frame
from load_sync import Packet, analyze, report


class SyncTests(unittest.TestCase):
    def setUp(self):
        first = Frame(500000, 0, 1000000, 0, 2, "Playing", -1, -1, 16000, "frame")
        self.frames = [first, replace(first, wall_us=515000, marker="sample"),
                       replace(first, wall_us=516000, server_us=766000)]
        self.tx = Packet(100000, 0, 7, 30, "ReliableFragmentedSequenced", 0, 0, 0, 0, 0)
        self.rx = Packet(510000, 1, 7, 30, "receive", -250000, -180000, 200000, 120000, 50000)

    def test_same_frame_correction_through_extra_marker(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            for i, packet in enumerate([self.tx, self.rx]):
                with (root / f"sync-{i}").open("w", newline="") as stream:
                    writer = csv.DictWriter(stream, fieldnames=list(vars(packet)))
                    writer.writeheader()
                    writer.writerow(vars(packet))
            result = report(root, [[], self.frames])
            with (root / "sync.csv").open() as stream:
                row, = csv.DictReader(stream)
            self.assertEqual(row["trigger"], "server")
            self.assertEqual(float(row["correction_ms"]), -250)
            self.assertEqual(float(row["change_ms"]), -234)
            self.assertEqual(result["min_backward_age_ms"], 410)
            self.assertEqual(result["max_reset_residual_ms"], 0)

    def test_strict_threshold_and_local_trigger(self):
        for local, expected in [(200000, "none"), (-200001, "local")]:
            rx = replace(self.rx, server_error_us=-200000, local_error_us=local)
            summary, events = analyze([[], self.frames], [[self.tx], [rx]])
            self.assertEqual(events[0]["trigger"], expected)
            self.assertEqual(summary["backward_without_reset"], int(expected == "none"))

    def test_last_arrival_wins_within_frame(self):
        first = replace(self.rx, tick=60, server_error_us=300000)
        summary, events = analyze([[], self.frames], [[self.tx, replace(self.tx, tick=60)], [first, self.rx]])
        self.assertEqual((summary["superseded"], summary["out_of_order"]), (1, 1))
        self.assertEqual([e["tick"] for e in events], [30])

    def test_unmatched_jump_is_not_attributed_to_previous_packet(self):
        self.frames.append(replace(self.frames[-1], wall_us=532000, server_us=500000))
        summary, _ = analyze([[], self.frames], [[self.tx], [self.rx]])
        self.assertEqual((summary["backwards"], summary["unmatched_backward"]), (1, 1))

    def test_reject_wrong_recipient_bad_time_and_duplicate_host_tick(self):
        for tx in ([replace(self.tx, client=1)], [replace(self.tx, wall_us=511000)], [self.tx, self.tx]):
            with self.assertRaises(ValueError):
                analyze([[], self.frames], [tx, [self.rx]])

    def test_control_only_for_load(self):
        for args in ([], ["--players", "12", "--load", "1", "--impaired"]):
            result = subprocess.run([sys.executable, TOOLS / "verify.py", "run", "missing", "--delay-only", *args],
                                    capture_output=True, text=True)
            self.assertEqual(result.returncode, 2)
            self.assertIn("--delay-only requires", result.stderr)
