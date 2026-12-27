"""Synthetic copies of the detached players' records. Never start a player here."""
from pathlib import Path
import sys
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "steam_playtest"))
import kiosk_dive  # noqa: E402


def traces():
    host, guest = [], []
    for draw in range(1, 7):
        bird, buyer = (host, guest) if draw % 2 else (guest, host)
        start = 100 * draw
        impact = start + 32 + (draw - 1) // 2
        paid = draw >= 5
        for peer in (host, guest):
            peer.append(f"KDR serve {draw} 4.2 {start}")
            if peer is host:
                peer.append(f"KDR launch {draw} 4.2 {impact - 2} 7")
            if paid:
                peer.append(f"KDR transfer {draw} 4.2 {start + 33}")
            peer.append(f"KDR hide {draw} 4.2 {impact}")
        if paid:
            host.append(f"KDR credit {draw} {start + 33}")
            buyer.append(f"KDR grant {draw} None Paper")
        bird.extend((f"KDR result {draw} LastHumanDown {impact} bird 1 1 {impact + 60}",
                     f"KDR bird {draw} private=0"))
        buyer.extend((f"KDR result {draw} LastHumanDown {impact} buyer True {paid}",
                      f"KDR buyer {draw} 7 False {'Paper' if paid else 'None'} 0"))
    return ["\n".join(peer) for peer in (host, guest)]


class KioskDiveTraceTest(unittest.TestCase):
    def test_both_owners_keep_only_a_transfer_before_impact(self):
        results = list(kiosk_dive.compare(traces()).values())
        self.assertEqual(["host", "guest"] * 3, [r["bird"] for r in results])
        self.assertEqual([None] * 4 + [533, 633], [r["transfer"] for r in results])

    def test_agreement_alone_does_not_prove_correct_timing_or_score(self):
        for old, new in (("4.2 533", "4.2 534"), ("4.2 333", "4.2 334"), ("launch 4 4.2 431", "launch 4 4.2 432"),
                         ("bird 1 1 192", "bird 2 1 192"), ("bird 1 1 192", "bird 1 1 193"),
                         ("buyer 1 7 False None 0", "buyer 1 7 False None 7"), ("credit 6 633", "credit 6 634"),
                         ("LastHumanDown 333", "Draw 333"), ("buyer True False", "buyer True True"),
                         ("4.2", "0.2"), ("KDR serve 2", "KDR serve 7")):
            with self.subTest(old=old), self.assertRaises(SystemExit):
                kiosk_dive.compare([log.replace(old, new) for log in traces()])

    def test_missed_event_wrong_owner_private_leak_or_duplicate_fails(self):
        host, guest = traces()
        for pair in ([host], [guest, host], [host, guest.replace("hide 4 4.2", "hide 4 4.3")],
                     [host.replace("buyer 2 7 False", "buyer 2 8 False"), guest],
                     [host, guest.replace("buyer 1 7 False", "buyer 1 8 False")],
                     [host, guest.replace("KDR grant 5 None Paper", "")],
                     [host, guest.replace("KDR transfer 5 4.2 533", "")],
                     [host, guest + "\nKDR grant 5 None Paper"], [host + "\nKDR grant 5 None Paper", guest],
                     [host, guest + "\nKDR grant 3 None Paper"], [host, guest + "\nKDR credit 6 633"],
                     [host, guest + "\nKDR hide 6 4.2 634"], [host, guest + "\nKDR buyer 6 7 False Paper 0"]):
            with self.assertRaises(SystemExit):
                kiosk_dive.compare(pair)

    def test_replayed_draw_or_result_before_removal_fails(self):
        host, guest = traces()
        for marker in ("KDR hide 1", "KDR result 1"):
            lines = guest.splitlines()
            late = next(line for line in lines if line.startswith(marker))
            lines.remove(late)
            lines.insert(2 if marker == "KDR hide 1" else len(lines), late)
            with self.subTest(marker=marker), self.assertRaises(SystemExit):
                kiosk_dive.compare([host, "\n".join(lines)])
