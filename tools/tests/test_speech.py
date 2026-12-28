"""Incomplete runs, echoes and the wrong muted seat must fail the speech check."""
from pathlib import Path
import subprocess
import sys
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import speech  # noqa: E402


class SpeechChecks(unittest.TestCase):
    def setUp(self):
        self.logs = []
        for slot in range(3):
            rows = ["PLAZA invalid voice silent"]
            for stage, levels in speech.LEVELS.items():
                level = levels[slot]
                rows.append(f"SPEECH {stage} {slot} {40 if level else 0} {level} {level}")
            self.logs.append("\n".join(rows + ["SPEECH stopped"]))

    def test_guest_order_is_irrelevant(self):
        host, first, second = self.logs
        result = speech.compare([host, second, first])
        self.assertEqual(0, result["max_gain_error_per_thousand"])
        self.assertEqual(33, result["levels_checked"])

    def test_missing_or_repeated_observers(self):
        host, first, second = self.logs
        for logs in ([host, first], [host, second, second], [second, first, host],
                     [host, first, second + "\nSPEECH stopped"]):
            with self.assertRaises(ValueError):
                speech.compare(logs)

    def test_silence_gain_echo_rejoin_and_cleanup(self):
        for old, new in (("range 2 0 0 0", "range 2 1 1 1"),
                         ("range 1 40", "range 1 0"),
                         ("height 0 40 533 533", "height 0 40 533 1000"),
                         ("height 1 0 0 0", "height 1 3 533 533"),
                         ("muted 0 0 0 0", "muted 0 3 1000 1000"),
                         ("incoming 2 0 0 0", "incoming 2 9 1000 1000"),
                         ("reply 1", "reply 2"),
                         ("PLAZA invalid voice silent", ""),
                         ("SPEECH stopped", "")):
            with self.subTest(old=old), self.assertRaises(ValueError):
                speech.compare([log.replace(old, new) for log in self.logs])

    def test_only_three_loopback_players(self):
        for args in (["--players", "2"], ["--address", "0.0.0.0"], ["--partition"],
                     ["--baseline"], ["--street"], ["--kiosk"], ["--marks"]):
            with self.subTest(args=args):
                run = subprocess.run([sys.executable, str(TOOLS / "verify.py"), "run",
                                      "unused", "--speech", *args], capture_output=True)
                self.assertEqual(2, run.returncode)
