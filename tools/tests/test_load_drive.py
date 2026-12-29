"""Actual handler decisions, missing sends, and the two live time estimates."""
from pathlib import Path
import sys
import tempfile
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import load_drive
from load_clocks import Frame


class DriveTests(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.root = Path(work.name)
        self.send = self.root / "drive-1"
        self.host = self.root / "drive-0"
        self.send.write_text(
            "wall_us,client,draw,seq,tick,raw,smooth,result\n"
            "10,7,1,1,10,10,20,send\n"
            "20,7,1,2,11,11,21,send\n"
            "30,7,1,3,12,12,22,send\n"
            "40,7,1,4,13,13,23,send\n"
            "50,7,2,1,50,50,51,send\n")
        self.host.write_text(
            "wall_us,client,draw,seq,tick,host,previous,result\n"
            "31,7,1,2,11,26,0,accepted\n"
            "32,7,1,1,10,27,2,sequence\n"
            "33,7,1,3,12,28,2,stale\n"
            "55,7,2,1,50,43,0,future\n")

    def test_age_overlap_sequence_and_unobserved(self):
        first, second = load_drive.movement(self.root, 2, "raw")
        self.assertEqual((first["sent"], first["handled"], first["accepted"], first["rejected"],
                          first["unobserved"]), (4, 3, 1, 2, 1))
        self.assertEqual((first["sequence"], first["stale"], first["raw_over_15"],
                          first["smooth_over_15"]), (1, 1, 2, 0))
        self.assertEqual(second["future"], 1)

    def test_smooth_mode_checks_the_tick_actually_sent(self):
        with self.assertRaisesRegex(ValueError, "send"):
            load_drive.movement(self.root, 2, "smooth")
        header = self.send.read_text().splitlines()[0]
        self.send.write_text(header + "\n10,7,1,1,10,1,10,send\n20,7,1,2,11,2,11,send\n"
                             "30,7,1,3,12,3,12,send\n50,7,2,1,50,49,50,send\n")
        first, _ = load_drive.movement(self.root, 2, "smooth")
        self.assertEqual(first["raw_over_15"], 3)
        self.assertEqual(first["smooth_over_15"], 2)

    def test_bad_receipts_fail(self):
        original = self.host.read_text()
        for bad in (original.replace(",stale", ",accepted"), original.replace("31,7,", "31,8,"),
                    original.replace("31,7,", "11,7,"), original + original.splitlines()[1] + "\n",
                    original.split("55,7")[0]):
            self.host.write_text(bad)
            with self.assertRaises(ValueError):
                load_drive.movement(self.root, 2, "raw")

    def test_missing_or_backward_live_time_fails(self):
        frames = [Frame(0, 0, 0, 0, 0, "Lobby", 0, 0, 0, "joined")] * 2
        for trace in ("1\n", "2\n1\n"):
            (self.root / "smooth-1").write_text(trace)
            with self.assertRaisesRegex(ValueError, "smoothed"):
                load_drive.report(self.root, [frames, frames], "raw")

    def test_hook_only_matches_expected_production_gates(self):
        avatar = self.root / "PlazaAvatar.cs"
        source = TOOLS.parents[1] / "Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs"
        avatar.write_bytes(source.read_bytes())
        load_drive.install(avatar)
        patched = avatar.read_text(encoding="utf-8")
        self.assertEqual(patched.count("DriveStamp(sent)"), 2)
        self.assertEqual(patched.count("ObserveDrive(round, sequence, tick, accepted)"), 1)
        self.assertIn("Accept(round, received, sequence, tick, 15) &&", patched)
        with self.assertRaises(SystemExit):
            load_drive.install(avatar)
