"""A prior owner must never keep receiving a private answer on the next draw."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
from disguises import compare  # noqa: E402


class DisguiseTraceTests(unittest.TestCase):
    def setUp(self):
        rows = [[], [], []]
        for draw in range(1, 4):
            start = 1000 * draw + 90
            for seat, trace in enumerate(rows):
                bird = seat == draw - 1
                customer = seat == draw % 3
                for tick in (0, 1, 2, 3, 92, 93, 94):
                    if tick == 93 and bird:
                        continue
                    v = min(3, tick) + int(tick >= 93)
                    since = start + (93 if v == 4 else v)
                    body = "3:4" if tick >= 93 else "1:2"
                    active = tick in (1, 3, 92)
                    event = ("Restored", "Started", "Stopped", "Started", "Stopped")[v]
                    if tick == 92 or tick == 94:
                        event = "Restored" if bird and tick == 94 else "Ignored"
                    private = "-"
                    if customer:
                        private = {1: "Started/0", 2: "OutOfReach/0", 3: "Started/0",
                                   93: "Changed/4", 94: "Spent/4"}.get(tick, "-")
                    elif not bird and tick == 1:
                        private = "Busy/0"
                    trace.append(f"RACK {draw} {tick} 273:{v}:{since}:{4 if active else -1}:{body}:{event} "
                                 f"274:{v}:{since}:{0 if active else -1}:{body}:{event} {private}")
        self.logs = ["\n".join(view) for view in rows]

    def test_guest_order_is_irrelevant(self):
        a, b, c = self.logs
        self.assertEqual(compare([a, c, b])["repairs"], 3)
        self.assertEqual(compare([a, b, c])["samples_per_player"], 20)

    def test_missing_role_extra_private_grant_or_doubled_effect_fails(self):
        a, b, c = self.logs
        for traces in ([a, b], [a, b, b], [b, a, c], [a, b + "\n" + b, c],
                       [a.replace("Restored -", "Restored Changed/4"), b, c],
                       [a.replace("3:4:Restored", "3:4:Stopped"), b, c]):
            with self.assertRaises(SystemExit):
                compare(traces)

    def test_shared_timing_appearance_and_payment_errors_fail(self):
        for old, new in ((":3:4:", ":3:7:"), ("1093:", "1092:"), ("Spent/4", "Changed/4"),
                         ("OutOfReach/0", "OutOfReach/4"), (":0:1:2:Started", ":4:1:2:Started")):
            with self.subTest(old=old), self.assertRaises(SystemExit):
                compare([log.replace(old, new) for log in self.logs])
