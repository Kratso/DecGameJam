"""Both players must agree on each result without seeing the other's private score."""

from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import matches  # noqa: E402
import verify  # noqa: E402


class MatchTraceTests(unittest.TestCase):
    def setUp(self):
        self.logs = ["".join(f"MATCH {row}\n" for row in matches.expected(peer)).replace("*", "4")
                     for peer in range(2)]

    def test_matching_players(self):
        self.assertEqual({"matches": 2, "cancelled": 1, "second_match_seconds": 4}, matches.compare(self.logs))

    def test_wrong_on_both_screens(self):
        for old, new in (("LivingFinisher", "Draw"), ("LastHumanDown 0", "LastHumanDown 1"), (" 180", " 179"),
                         ("lobby 3 Cancelled", "lobby 3 None"), ("countdown 2", "countdown 1"),
                         ("stop 1 Post human 2", "stop 1 Post human 6")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                matches.compare([log.replace(old, new) for log in self.logs])

    def test_leaks_and_disagreement(self):
        host, guest = self.logs
        for bad in ([host], [guest, host], [host, guest + "MATCH lobby 3 Cancelled\n"],
                    [host, guest.replace("LastHumanDown 0 4", "LastHumanDown 0 5")],
                    [host, guest.replace("neighbour 1 human 0 None", "neighbour 1 human 1 Neighbour")],
                    [host.replace("stop 1 Paper bird 0", "stop 1 Paper bird 2"), guest]):
            with self.assertRaises(ValueError):
                matches.compare(bad)

    def test_pictures_keep_their_pixels(self):
        with tempfile.TemporaryDirectory() as folder:
            raw = Path(folder) / "one.ppm"
            # A byte that looks like a line break must stay a pixel.
            raw.write_bytes(b"P6\n2 1\n255\n" + b"\n\x01\x02\x03\x04\x05")
            verify.png(raw)
            data = raw.with_suffix(".png").read_bytes()
        self.assertEqual((2, 1), struct.unpack(">II", data[16:24]))
        start = data.index(b"IDAT") + 4
        self.assertEqual(b"\0\n\x01\x02\x03\x04\x05", zlib.decompressobj().decompress(data[start:]))

    def test_pictures_need_a_match(self):
        result = subprocess.run([sys.executable, str(TOOLS / "verify.py"), "run", "missing", "--pictures"],
                                text=True, capture_output=True)
        self.assertEqual(2, result.returncode)

    def test_incompatible_flags_never_launch_a_player(self):
        for args in ("--players 3", "--baseline", "--street", "--kiosk", "--partition", "--address 0.0.0.0"):
            with self.subTest(args=args):
                result = subprocess.run([sys.executable, str(TOOLS / "verify.py"), "run", "missing", "--match",
                                         *args.split()], text=True, capture_output=True)
                self.assertEqual(2, result.returncode, result.stderr)
