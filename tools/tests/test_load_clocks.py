"""Separate wire deadlines, guest clock offsets and local stopwatch origins."""
from dataclasses import replace
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
from load_clocks import Frame, analyze, progression, read_trace


def peer(lag=0, wire=0, origin=0):
    def row(draw, stage, now, end, marker):
        return Frame(now, now + origin, now - lag, end + wire, draw, stage,
                     now * 30 // 1000000, end * 30 // 1000000, 16667, marker)

    return [row(0, "Lobby", 0, 0, "joined"),
            row(1, "Countdown", 1000000, 4000000, "frame"),
            row(1, "Playing", 4000000, 184000000, "frame"),
            row(1, "Playing", 10000000, 184000000, "sample"),
            row(1, "Playing", 11000000, 185000000, "paused"),
            row(1, "Playing", 12000000, 185000000, "skip"),
            row(0, "Lobby", 14000000, 0, "frame"),
            row(2, "Countdown", 15000000, 18000000, "frame"),
            row(2, "Playing", 18000000, 198000000, "frame"),
            row(2, "Playing", 24000000, 198000000, "sample"),
            row(2, "Playing", 25000000, 199000000, "paused"),
            row(0, "Lobby", 26000000, 0, "closed")]


class ClockTests(unittest.TestCase):
    def test_one_second_boundary_and_exact_target(self):
        host, guest = peer(), peer(lag=250000)
        for rows in (host, guest):
            start = rows[1]
            rows.insert(2, replace(start, wall_us=start.wall_us + 1000000,
                                   server_us=start.server_us + 1000000))
        guest[1] = replace(guest[1], server_us=guest[1].server_us - 1)
        countdown = analyze([host, guest], 1)["countdown"]
        self.assertEqual(countdown["first_after_second"]["at_ms"], 1000)
        self.assertEqual(countdown["last_over_ms"], 0)
        self.assertEqual(countdown["settled_host_frames"], 1)
        self.assertEqual(countdown["settled"], dict(aligned=1, peak_ms=250, over_250=0))

    def test_guest_clock_with_identical_published_deadline(self):
        clocks = analyze([peer(), peer(lag=380000)], 2)
        self.assertEqual(clocks["sample"]["spread_ms"], 380)
        self.assertEqual(clocks["sample"]["until_component_ms"], 0)
        self.assertEqual(clocks["playing"]["over_250"], 2)
        self.assertEqual(clocks["playing"]["settled"], dict(aligned=1, peak_ms=380, over_250=1))
        self.assertEqual(clocks["countdown"]["settled"], dict(aligned=0, peak_ms=None, over_250=0))
        self.assertEqual(clocks["playing"]["host_tick_deadline_span_ms"], 0)

    def test_stale_wire_value_and_opposing_lag(self):
        sample = analyze([peer(), peer(lag=80000, wire=-300000)], 1)["sample"]
        self.assertEqual((sample["low"], sample["high"]), (1, 0))
        self.assertEqual((sample["spread_ms"], sample["until_component_ms"],
                          sample["lag_component_ms"]), (220, 300, -80))

    def test_clock_origin_and_pause_do_not_affect_shared_deadline(self):
        clocks = analyze([peer(), peer(origin=510000)], 1)
        self.assertEqual(clocks["sample"]["legacy_ms"], 510)
        self.assertEqual(clocks["sample"]["spread_ms"], 0)
        self.assertEqual(clocks["playing"]["host_until_span_ms"], 0)
        self.assertEqual(clocks["playing"]["host_frames"], 2)

    def test_host_tick_slip(self):
        host = peer()
        host[3] = replace(host[3], tick=291)
        self.assertEqual(analyze([host, peer()], 1)["playing"]["host_tick_deadline_span_ms"], 300)

    def test_guest_sample_after_host_pause(self):
        guest = peer()
        guest[9] = replace(guest[9], wall_us=25200000, server_us=25200000, until_us=199000000)
        guest.pop(10)
        sample = analyze([peer(), guest], 2)["sample"]
        self.assertEqual(sample["pause_margin_ms"], -200)
        self.assertEqual(sample["until_component_ms"], 1000)

    def test_long_frame_is_not_a_sync_correction(self):
        first = peer()[2]
        stall = replace(first, wall_us=4500000, server_us=4500000, delta_us=500000)
        sync = replace(first, wall_us=4516000, server_us=4216000, delta_us=16000)
        result = progression([first, stall, sync], 0, peer()[3])
        self.assertEqual(result["max_frame_ms"], 500)
        self.assertEqual(result["max_correction_ms"], -300)
        self.assertEqual([j["correction_ms"] for j in result["jumps"]], [-300])

    def test_missing_duplicate_and_unaligned(self):
        guest = peer()
        for bad in (guest[:9], guest + [guest[9]], [replace(r, wall_us=r.wall_us + 50000) for r in guest]):
            with self.assertRaises(ValueError):
                analyze([peer(), bad], 2)

    def test_csv_trace_requires_order_and_teardown(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "clock-1"
            for rows in (peer(), peer()[:-1], peer()[::-1]):
                path.write_text(",".join(Frame.__annotations__) + "\n" +
                                "".join(",".join(map(str, vars(f).values())) + "\n" for f in rows))
                if rows == peer():
                    self.assertEqual(read_trace(path), rows)
                else:
                    with self.assertRaises(ValueError):
                        read_trace(path)
