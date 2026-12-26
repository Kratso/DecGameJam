"""Offline checks for the market fixture and detached player reports."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest

TOOLS = Path(__file__).resolve().parents[1] / "steam_playtest"
sys.path.insert(0, str(TOOLS))
import replay  # noqa: E402


class MarketReplayTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.script = self.root / "replay.py"
        self.data = self.root / "fixtures" / "market-a"
        shutil.copyfile(TOOLS / "replay.py", self.script)
        shutil.copytree(replay.FIXTURE, self.data)

    def cli(self, *args, error=None):
        result = subprocess.run([sys.executable, str(self.script), *args],
                                text=True, capture_output=True)
        if error:
            self.assertNotEqual(0, result.returncode)
            self.assertIn(error, result.stderr)
            self.assertEqual("", result.stdout, "no partial dispatch")
            return
        self.assertEqual(0, result.returncode, result.stderr)
        return [json.loads(line) for line in result.stdout.splitlines()]

    def change(self, stream, line, **fields):
        path = self.data / (stream + ".jsonl")
        rows = path.read_text(encoding="utf-8").splitlines()
        rows[line-1] = json.dumps(dict(json.loads(rows[line-1]), **fields))
        path.write_text("\n".join(rows) + "\n", encoding="utf-8")

    def test_seed_40_is_repeatable_and_public_never_needs_owner(self):
        combined = self.cli("--view", "owner")
        self.assertEqual(30, len(combined))
        self.assertEqual(combined, self.cli("--view", "owner"))
        public = [r for r in combined if r["stream"] == "public"]
        self.assertEqual(24, len(public))
        self.assertEqual(public, self.cli())
        (self.data / "owner.jsonl").unlink()
        self.assertEqual(public, self.cli("--view", "public"))
        self.assertEqual(["AlbaAnimated"] * 2, [r["look"] for r in public[2:4]])
        self.assertEqual(30, len({(r["round"], r["stream"], r["seq"]) for r in combined}))

    def test_cancellation_and_credit_edges(self):
        for tick in (92, 93, 152, 153, 154):
            with self.subTest(tick=tick):
                rows = self.cli("--view", "owner", "--round", "1", "--through-tick", str(tick))
                self.assertTrue(all(r["tick"] <= tick and r["round"] == 1 for r in rows))
                self.assertEqual(["a1"], [r["action"] for r in rows if r["type"] == "ActionCancelled"])
                events = [(r["stream"], r["type"], r["action"]) for r in rows
                          if r["type"] in ("PaperTransferred", "TaskCredited")]
                self.assertEqual([] if tick < 153 else [("public", "PaperTransferred", "a2"),
                                                        ("owner", "TaskCredited", "a2")], events)
                if tick == 154:
                    self.assertEqual("QueueLeft", rows[-1]["type"])
                    self.assertEqual(13, rows[-2]["cause"])

    def test_fresh_draw_has_no_previous_binding_or_reward(self):
        rows = self.cli("--view", "owner", "--round", "2")
        self.assertEqual(["LobbySnapshot", "RoundStarted", "ActorShown", "ActorShown", "RoleBound"],
                         [r["type"] for r in rows])
        self.assertEqual(("b2", "Pigeon", 1), (rows[-1]["actor"], rows[-1]["role"], rows[-1]["seq"]))
        self.assertNotIn("q7", json.dumps(rows))
        first = self.cli("--view", "owner", "--round", "1")
        self.assertEqual(["CoverWarning", "CoverSwitched", "DiveReleased", "Impact", "Result", "Recap", "Reset"],
                         [r["type"] for r in first[-7:]])
        state = replay.Round()
        for row in first:
            state.apply(row)
        self.assertFalse(state.credit or state.binding or state.tickets or state.bodies or state.attempts)

    def test_terminal_validation_before_dispatch(self):
        self.cli("--through-tick", "1", error="requires --round")
        self.cli("--round", "0", error="unknown round")
        self.change("public", 24, v=2)
        self.cli("--round", "1", "--through-tick", "1", error="public.jsonl:24: unsupported version")

    def test_duplicate_transfer_with_new_sequence_rejected(self):
        path = self.data / "public.jsonl"
        rows = path.read_text(encoding="utf-8").splitlines()
        rows[13] = json.dumps(dict(json.loads(rows[12]), seq=14))
        path.write_text("\n".join(rows) + "\n", encoding="utf-8")
        self.cli(error="public.jsonl:14: duplicate or orphan PaperTransferred")

    def test_public_allowlist_rejects_private_and_nested_fields(self):
        self.change("public", 3, owner="secret")
        self.cli(error="public.jsonl:3: unexpected or private field")
        self.change("public", 2, deployed=["NW", "NC", "NE", {"role": "Human"}])
        self.cli(error="public.jsonl:2: invalid deployed")

    def test_stale_or_reordered_rows_rejected(self):
        self.change("public", 18, targetGen=2)
        self.cli(error="public.jsonl:18: stale impact target")
        self.change("public", 14, gen=2)
        self.cli(error="public.jsonl:14: unknown actor or stale generation")
        self.change("public", 12, tick=109)
        self.cli(error="public.jsonl:12: tick went backwards")
        self.change("public", 7, seq=6)
        self.cli(error="public.jsonl:7: duplicate, missing or reordered sequence")
        self.change("public", 1, tick=False)
        self.cli(error="public.jsonl:1: invalid tick")

    def test_private_credit_requires_same_attempt_cause_and_owner(self):
        for mutation in (dict(cause=10), dict(action="a1"), dict(actor="m4"), dict(tick=154)):
            with self.subTest(mutation=mutation):
                self.change("owner", 4, **dict(dict(cause=13, action="a2", actor="q7", tick=153), **mutation))
                self.cli("--view", "owner", error="owner.jsonl:4:")
        self.assertEqual(24, len(self.cli()))

    def test_contact_and_warning_read_from_data(self):
        self.change("public", 16, tick=599)
        self.cli(error="public.jsonl:16: unmatched cover switch")
        self.change("public", 12, contactTick=152)
        self.cli(error="public.jsonl:13: transfer without ticket at contact")
        self.change("public", 9, contactTick=92)
        self.cli(error="public.jsonl:10: invalid cancellation")

    def test_duplicate_json_key_rejected(self):
        path = self.data / "public.jsonl"
        path.write_text(path.read_text(encoding="utf-8").replace('"v":1', '"v":2,"v":1', 1), encoding="utf-8")
        self.cli(error="public.jsonl:1: duplicate JSON key")
