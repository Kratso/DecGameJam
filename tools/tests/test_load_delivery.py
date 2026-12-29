"""Reliable relay evidence for the detached UTP 6.6 / NGO 2.14 fixture."""
import csv
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import load_delivery as delivery


def packet(seq, data=b"", ack=65535, mask=0):
    return struct.pack("<B8xBBBHHHQ", 1, 3, int(not data), 0, 0, seq, ack, mask) + data


def batch():
    # Two messages, one arbitrary and one sync tick 90. NGO pads batches to 8 bytes.
    body = bytes([11 << 3 | 1, 1 << 3 | 1, 42, 21 << 3 | 1, 2 << 3 | 1])
    body += struct.pack("<H", (90 << 4) | 2)
    return struct.pack("<IHHI8x", 24, 0x1160, 2, 24) + body + bytes(1)


class DeliveryTests(unittest.TestCase):
    def test_batch_and_message_spanning_multiple_packets(self):
        raw = batch()
        self.assertEqual(list(delivery.sync_sequences({0: raw[:24], 1: raw[24:-1], 2: raw[-1:]})),
                         [(90, 0, 1, 2)])
        self.assertEqual(list(delivery.sync_sequences({0: raw + raw})), [(90, 0, 0, 0)] * 2)

    def test_reject_incomplete_sequence_and_wrong_magic(self):
        with self.assertRaises(ValueError):
            list(delivery.sync_sequences({0: batch(), 2: batch()}))
        with self.assertRaises(ValueError):
            list(delivery.sync_sequences({0: batch()[:4] + bytes(24)}))

    def test_dropped_sync_and_later_copy(self):
        route = delivery.Route()
        with patch.object(delivery, "now_us", side_effect=[1000, 301000]):
            route.observe(packet(0, batch()), True, True)
            route.observe(packet(0, batch()), True, False).forwarded = 361000
        row = route.explain(route.index()[90], 900, 370000)
        self.assertEqual((row["cause"], row["sync_lost"], row["attempts"]), ("sync_loss", "0", 2))

    def test_ack_confirms_block_even_if_relay_drops_ack(self):
        route = delivery.Route()
        raw = batch()
        with patch.object(delivery, "now_us", side_effect=[1000, 30000, 110000, 300000]):
            route.observe(packet(0, raw[:20]), True, True)
            route.observe(packet(1, raw[20:]), True, False).forwarded = 100000
            route.observe(packet(0, ack=1, mask=1), False, True)
            route.observe(packet(0, raw[:20]), True, False).forwarded = 350000
        row = route.explain(route.index()[90], 900, 360000)
        self.assertEqual((row["cause"], row["gap_ack_us"], row["wait_ms"]), ("earlier_loss", 110000, 250))
        self.assertEqual(row["release_seq"], 0)
        self.assertEqual((row["ack_high"], row["ack_mask"]), (1, "0x1"))

    def test_slow_delivery_and_backward_frames_are_separate(self):
        events = [dict(age_ms=251, change_ms=10, cause="earlier_loss", gap_ack_us=123),
                  dict(age_ms=250, change_ms=-12, cause="direct", gap_ack_us="")]
        summary = delivery.summarize(events)
        self.assertEqual(summary["over_250_ms"], {"earlier_loss": 1})
        self.assertEqual(summary["gap_ack_over_250_ms"], 1)
        self.assertEqual(summary["backwards"], {"direct": 1})

    def test_reordering_and_late_duplicate_are_not_loss(self):
        route = delivery.Route()
        route.attempts[0] = [delivery.Attempt(1, False, 60000)]
        route.attempts[1] = [delivery.Attempt(2, False, 50000), delivery.Attempt(300000, False, 350000)]
        row = route.explain((1, 1, 1), 0, 70000)
        self.assertEqual((row["cause"], row["wait_ms"]), ("reordering", 10))

    def test_report_joins_same_tick_by_guest_and_discards_payloads(self):
        routes = [delivery.Route(), delivery.Route()]
        with patch.object(delivery, "now_us", side_effect=[1000, 1000, 251000]):
            routes[0].observe(packet(0, batch()), True, False).forwarded = 61000
            routes[1].observe(packet(0, batch()), True, True)
            routes[1].observe(packet(0, batch()), True, False).forwarded = 311000
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "sync.csv").write_text("peer,tick,enqueue_us,arrival_us,age_ms,change_ms\n"
                                           "2,90,900,320900,320,-210\n1,90,900,70900,70,16\n")
            summary = delivery.report(root, routes)
            self.assertEqual(summary["over_250_ms"], {"sync_loss": 1})
            with (root / "delivery.csv").open() as stream:
                self.assertEqual([row["cause"] for row in csv.DictReader(stream)], ["sync_loss", "direct"])
            with (root / "attempts.csv").open() as stream:
                reader = csv.DictReader(stream)
                self.assertEqual(reader.fieldnames, ["peer", "seq", "attempt", "offered_us", "dropped", "forwarded_us"])
                self.assertEqual([row["dropped"] for row in reader], ["0", "1", "0"])
            self.assertTrue(all(not route.payloads for route in routes))

    def test_combined_loss_and_inconclusive_ack(self):
        route = delivery.Route()
        route.attempts[0] = [delivery.Attempt(1, True), delivery.Attempt(10, False, 40)]
        route.attempts[1] = [delivery.Attempt(2, True), delivery.Attempt(20, False, 30)]
        route.acks = [(35, 1, 3), (45, 1, 1)]
        row = route.explain((1, 1, 1), 0, 50)
        self.assertEqual((row["cause"], row["gap_ack_us"]), ("both", ""))

    def test_delivery_is_load_only(self):
        result = subprocess.run([sys.executable, TOOLS / "verify.py", "run", "missing", "--trace-delivery"],
                                capture_output=True, text=True)
        self.assertEqual(result.returncode, 2)
        self.assertIn("--trace-delivery requires", result.stderr)
