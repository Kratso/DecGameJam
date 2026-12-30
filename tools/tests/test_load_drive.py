"""Actual handler decisions, missing sends, and the two live time estimates."""
from pathlib import Path
from dataclasses import replace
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

    def test_fast_window_ends_once_and_splits_the_boundary_frame(self):
        start = Frame(0, 0, 350000, 0, 0, "Lobby", 0, 0, 0, "joined")
        first = replace(start, draw=1, stage="Countdown")
        frames = [start, first, first, first, replace(first, draw=2)]
        path = self.root / "fast-1"
        data = ("mono_us,server_us,acquiring\n0,0,1\n100000,200000,1\n"
                "1000000,1100000,1\n1200000,1410000,0\n2200000,2510000,0\n")
        path.write_text(data)
        result = load_drive.fast_trace(path, frames, 350000)
        self.assertEqual(result[-1].server_us, 2510000)
        with self.assertRaisesRegex(ValueError, "offset"):
            load_drive.fast_trace(path, frames, 0)
        for bad in (data.replace("2510000,0", "2510000,1"), data.replace("1410000", "1420000"),
                    data.replace("2510000", "2700000"), data.replace("2510000", "2300000")):
            path.write_text(bad)
            with self.assertRaises(ValueError):
                load_drive.fast_trace(path, frames, 350000)

    def test_fast_tick_rounding_and_handler_check(self):
        header, *rows = self.send.read_text().splitlines()
        fast = [header.replace("smooth,", "smooth,fast_us,")]
        for row in rows:
            tick = int(row.split(",")[4])
            fast.append(row.replace(",send", f",{round(tick * 1e6 / 30)},send"))
        self.send.write_text("\n".join(fast))
        first, _ = load_drive.movement(self.root, 2, "fast")
        self.assertEqual(first["stale"], 1)
        self.assertEqual(first, load_drive.movement(self.root, 2, "production")[0])
        self.send.write_text(self.send.read_text().replace("333333,send", "366668,send"))
        with self.assertRaisesRegex(ValueError, "send"):
            load_drive.movement(self.root, 2, "fast")

    def test_production_trace_can_start_after_clock_seed_and_on_a_later_draw(self):
        start = Frame(0, 0, 500000, 0, 0, "Lobby", 0, 0, 0, "joined")
        first = replace(start, draw=4, stage="Countdown")
        path = self.root / "fast-1"
        path.write_text("mono_us,server_us,acquiring\n0,510000,1\n100000,610000,1\n"
                        "1100000,1610000,0\n2100000,2610000,0\n")
        frames = [start, first, first, replace(first, draw=5)]
        result = load_drive.fast_trace(path, frames, None)
        self.assertEqual(result[-1].server_us, 2610000)
        with self.assertRaisesRegex(ValueError, "offset"):
            load_drive.fast_trace(path, frames, 0)

    def test_join_check_uses_last_join_and_ignores_different_stages(self):
        h = Frame(0, 0, 0, 0, 0, "Lobby", 0, 0, 0, "connected")
        f = replace(h, marker="frame")
        host = [h, replace(f, wall_us=1000000), replace(f, wall_us=1105000, server_us=1105000)]
        guest = [replace(h, wall_us=100000), replace(f, wall_us=1100000, server_us=850000,
                                                   until_us=9000000, stage="Countdown")]
        self.assertEqual(load_drive.after_join([host, guest]), dict(at_ms=1005, spread_ms=250))
        self.assertIsNone(load_drive.after_join([host[:-1], guest]))

    def test_late_barrier_does_not_hide_a_slow_join(self):
        def row(at, marker, lag=0):
            return Frame(at, at, at-lag, 0, 0, "Lobby", 0, 0, 0, marker)

        host = [row(0, "connected"), row(680000, "barrier"), row(1100000, "frame"), row(1700000, "frame")]
        guest = [row(100000, "connected"), row(700000, "barrier"),
                 row(1100000, "frame", 350000), row(1700000, "frame", 90000)]
        traces = [host, guest]
        join = load_drive.after_join(traces)
        barrier = load_drive.after_join(traces, "barrier")
        self.assertEqual(join, dict(at_ms=1000, spread_ms=350))
        self.assertEqual(barrier, dict(at_ms=1000, spread_ms=90))
        with self.assertRaisesRegex(ValueError, "exceeds 250"):
            load_drive.check_production_join({"after_join": {"fast": join}, "after_barrier": {"fast": barrier}})
        load_drive.check_production_join({"after_join": {"fast": dict(spread_ms=250)}})
        with self.assertRaisesRegex(ValueError, "No aligned"):
            load_drive.check_production_join({"after_join": {"fast": None}})
        for bad in ([row(0, "joined")], [host[0], host[0]]):
            with self.assertRaisesRegex(ValueError, "connected"):
                load_drive.after_join([bad, guest])

    def test_connection_hook_follows_clock_seed_once(self):
        session = self.root / "PlazaSession.cs"
        source = TOOLS.parents[1] / "Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaSession.cs"
        session.write_bytes(source.read_bytes())
        load_drive.install_connection(session)
        patched = session.read_text(encoding="utf-8")
        hook = "PlazaCheck.LoadConnected?.Invoke();"
        self.assertEqual(patched.count(hook), 1)
        self.assertLess(patched.index("Clock = new GuestClock"), patched.index(hook))
        self.assertLess(patched.index(hook), patched.index("Clock.Advance"))
        with self.assertRaises(SystemExit):
            load_drive.install_connection(session)

    def test_hook_only_matches_expected_production_gates(self):
        avatar = self.root / "PlazaAvatar.cs"
        source = TOOLS.parents[1] / "Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs"
        avatar.write_bytes(source.read_bytes())
        load_drive.install(avatar)
        patched = avatar.read_text(encoding="utf-8")
        self.assertEqual(patched.count("DriveStamp(sent, session.MovementTick)"), 2)
        self.assertEqual(patched.count("ObserveDrive(round, sequence, tick, accepted)"), 1)
        self.assertIn("Accept(round, received, sequence, tick, 15) &&", patched)
        with self.assertRaises(SystemExit):
            load_drive.install(avatar)
