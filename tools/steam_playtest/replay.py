"""Validate and stream the authored El mercado A example, without a running game."""
import argparse
import json
import math
from pathlib import Path
import re

FIXTURE = Path(__file__).parent / "fixtures" / "market-a"

# Closed shapes keep presentation data separate from the owner's consequences.
COMMON = set("v round seq tick type".split())
PUBLIC = {
    "LobbySnapshot": "seats ready pigeons lengthTicks limit",
    "RoundStarted": "endTick deployed",
    "ActorShown": "actor gen look pos yaw motion prop",
    "QueueJoined": "actor gen station slot",
    "QueueAdvanced": "actor gen station slot yaw endTick to",
    "QueueLeft": "actor gen station endTick to",
    "ActionStarted": "actor gen action station slot clip contactTick",
    "ActionCancelled": "actor gen action station prop released",
    "PaperTransferred": "actor gen action prop hand",
    "CoverWarning": "roll deploy switchTick",
    "CoverSwitched": "roll deploy",
    "DiveReleased": "actor gen action origin direction speed",
    "Impact": "actor gen action target targetGen point",
    "Result": "winner reason mistakes",
    "Reset": "",
}
OWNER = {
    "RoleBound": "actor gen role",
    "QueueAccepted": "actor gen cause slot",
    "TaskCredited": "actor gen action cause completed required",
    "Recap": "cause completed required survived",
}
ROOFS = {"NW", "NC", "NE", "SW", "SC", "SE"}
CHOICES = {
    "look": {"AlbaAnimated", "Paloma01"}, "motion": {"Idle", "Hover"},
    "prop": {"FoldedPaper", "None"}, "hand": {"LeftHand"}, "station": {"Quiosco"},
    "clip": {"BuyPaper"}, "roll": ROOFS, "deploy": ROOFS, "role": {"Human", "Pigeon"},
    "winner": {"Pigeons"}, "reason": {"LastHumanEliminated"},
}


def require(ok, message):
    if not ok:
        raise ValueError(message)


def unique_object(pairs):
    result = dict(pairs)
    require(len(result) == len(pairs), "duplicate JSON key")
    return result


def number(value):
    return type(value) in (float, int) and math.isfinite(value)


def validate_shape(row, schema):
    require(isinstance(row, dict), "expected an object")
    require(type(row.get("v")) is int and row["v"] == 1, "unsupported version")
    kind = row.get("type")
    require(isinstance(kind, str) and kind in schema, "unknown event for this stream")
    fields = COMMON | set(schema[kind].split())
    if kind == "ActorShown" and ("station" in row or "slot" in row):
        fields.update(("station", "slot"))
    if kind == "RoleBound" and row.get("role") == "Human":
        fields.add("tasks")
    if kind == "QueueLeft" and "action" in row:
        fields.add("action")
    require(row.keys() <= fields, f"unexpected or private field in {kind}")
    require(fields <= row.keys(), f"missing {', '.join(sorted(fields - row.keys()))}")
    for key, value in row.items():
        if key == "type":
            continue
        if key in CHOICES:
            valid = isinstance(value, str) and value in CHOICES[key]
        elif key in ("actor", "target", "action"):
            valid = isinstance(value, str) and re.fullmatch(r"[a-z][0-9]{1,4}", value)
        elif key in ("pos", "to", "origin", "point", "direction"):
            valid = isinstance(value, list) and len(value) == 3 and all(map(number, value))
        elif key in ("yaw", "speed"):
            valid = number(value)
        elif key in ("survived", "released"):
            valid = type(value) is bool
        elif key == "deployed":
            valid = (isinstance(value, list) and len(value) == 4 and
                     all(isinstance(s, str) and s in ROOFS for s in value) and len(set(value)) == 4)
        elif key == "tasks":
            valid = value == ["Quiosco"]
        else:
            valid = type(value) is int and value >= 0
        require(valid, f"invalid {key}")


def read_stream(directory, stream):
    path = directory / (stream + ".jsonl")
    rows = []
    round_id = seq = tick = 0
    line = 1
    try:
        with path.open("rb") as source:
            for line, raw in enumerate(source, 1):
                row = json.loads(raw.decode("utf-8"), object_pairs_hook=unique_object)
                validate_shape(row, PUBLIC if stream == "public" else OWNER)
                if row["round"] != round_id:
                    require(row["round"] == round_id + 1, "unexpected round")
                    round_id, seq, tick = row["round"], 0, 0
                require(round_id > 0 and row["seq"] == seq + 1, "duplicate, missing or reordered sequence")
                require(row["tick"] >= tick, "tick went backwards")
                seq, tick = row["seq"], row["tick"]
                rows.append((line, dict(row, stream=stream)))
        require(rows, "empty stream")
    except (ValueError, OverflowError) as error:
        raise ValueError(f"{path.name}:{line}: {error}") from error
    return rows


class Round:
    """Check links in the example. Events, never a timer, cause transfers and credits."""

    def __init__(self):
        self.public = {}
        self.bodies = {}
        self.tickets = {}
        self.attempts = {}
        self.binding = None
        self.credit = None
        self.warning = None
        self.finished = self.reset = False

    def apply(self, row):
        kind = row["type"]
        actor = row.get("actor")
        gen = row.get("gen")
        action = row.get("action")
        require(not self.reset, "event after reset")
        if kind == "ActorShown":
            require(gen == self.bodies.get(actor, 0) + 1, "unexpected generation")
            self.bodies[actor] = gen
            self.tickets.pop(actor, None)
            if "slot" in row:
                self.tickets[actor] = row["slot"]
        elif actor:
            require(self.bodies.get(actor) == gen, "unknown actor or stale generation")
        if row["stream"] == "owner":
            self.owner(row)
            return

        require(not self.finished or kind == "Reset", "action after result")
        seq = row["seq"]
        self.public[seq] = row
        if seq <= 2 or kind in ("LobbySnapshot", "RoundStarted"):
            require((seq, kind) in ((1, "LobbySnapshot"), (2, "RoundStarted")) and row["tick"] == 0,
                    "expected lobby then draw at tick zero")
        if kind in ("QueueLeft", "QueueAdvanced"):
            require(row["endTick"] > row["tick"], "invalid motion interval")
        if kind == "QueueJoined":
            require(actor not in self.tickets, "already queued")
            self.tickets[actor] = row["slot"]
        elif kind == "QueueAdvanced":
            require(self.tickets.get(actor) == row["slot"] + 1, "invalid queue advance")
            self.tickets[actor] = row["slot"]
        elif kind in ("ActionStarted", "DiveReleased"):
            require(action not in self.attempts, "reused action")
            if kind == "ActionStarted":
                require(self.tickets.get(actor) == row["slot"] == 0, "missing front ticket")
                require(row["contactTick"] > row["tick"], "invalid contact time")
            self.attempts[action] = row
        elif kind in ("ActionCancelled", "PaperTransferred", "Impact"):
            start = self.attempts.get(action)
            expected = "DiveReleased" if kind == "Impact" else "ActionStarted"
            require(start and start["type"] == expected and start["actor"] == actor and start["gen"] == gen,
                    f"duplicate or orphan {kind}")
            if kind == "Impact":
                require(self.bodies.get(row["target"]) == row["targetGen"], "stale impact target")
            elif kind == "ActionCancelled":
                require(row["tick"] < start["contactTick"] and row["released"] and row["prop"] == "None",
                        "invalid cancellation")
                self.tickets.pop(actor, None)
            else:
                require(row["tick"] == start["contactTick"] and row["prop"] == "FoldedPaper"
                        and self.tickets.get(actor) == 0, "transfer without ticket at contact")
            self.attempts[action] = row
        elif kind == "QueueLeft":
            require(actor in self.tickets, "missing ticket")
            if action:
                transfer = self.attempts.get(action)
                require(transfer and transfer["type"] == "PaperTransferred" and transfer["actor"] == actor
                        and transfer["gen"] == gen, "exit without transfer")
            del self.tickets[actor]
        elif kind == "CoverWarning":
            require(row["switchTick"] > row["tick"], "invalid warning")
            self.warning = (row["roll"], row["deploy"], row["switchTick"])
        elif kind == "CoverSwitched":
            require(self.warning == (row["roll"], row["deploy"], row["tick"]), "unmatched cover switch")
            self.warning = None
        elif kind == "Result":
            self.finished = True
        elif kind == "Reset":
            require(self.finished, "reset before result")
            self.bodies.clear()
            self.tickets.clear()
            self.attempts.clear()
            self.binding = self.credit = None
            self.reset = True

    def owner(self, row):
        kind = row["type"]
        if kind == "RoleBound":
            require(not self.binding and not self.finished, "duplicate or late binding")
            self.binding = (row["actor"], row["gen"])
            return
        cause = self.public.get(row["cause"])
        expected = {"QueueAccepted": "QueueJoined", "TaskCredited": "PaperTransferred", "Recap": "Result"}
        require(cause and cause["type"] == expected[kind] and cause["tick"] == row["tick"],
                f"orphan {kind}")
        if kind == "Recap":
            require(self.binding and row["completed"] == int(self.credit is not None), "invalid recap")
            return
        require(self.binding == (row["actor"], row["gen"]) == (cause["actor"], cause["gen"]),
                "wrong owner or generation")
        if kind == "QueueAccepted":
            require(cause["slot"] == row["slot"], "wrong slot")
        else:
            require(self.credit is None and row["action"] == cause["action"]
                    and row["completed"] == row["required"] == 1, "duplicate or invalid credit")
            self.credit = row["action"]


def load(directory=FIXTURE, view="public"):
    rows = read_stream(directory, "public")
    if view == "owner":
        rows += read_stream(directory, "owner")
    # Python's stable sort leaves public first, then owner, in each stream's sequence order.
    rows.sort(key=lambda item: (item[1]["round"], item[1]["tick"]))
    current = 0
    state = None
    for line, row in rows:
        try:
            if row["round"] != current:
                require(state is None or state.reset, "new round before reset")
                current, state = row["round"], Round()
            state.apply(row)
        except ValueError as error:
            raise ValueError(f"{row['stream']}.jsonl:{line}: {error}") from error
    return [row for _, row in rows]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--view", choices=("public", "owner"), default="public")
    parser.add_argument("--round", type=int)
    parser.add_argument("--through-tick", type=int)
    args = parser.parse_args()
    if args.through_tick is not None and (args.round is None or args.through_tick < 0):
        parser.error("--through-tick must be nonnegative and requires --round")
    try:
        rows = load(view=args.view)
    except (OSError, ValueError) as error:
        parser.error(str(error))
    if args.round is not None and not any(r["round"] == args.round for r in rows):
        parser.error("unknown round")
    for row in rows:
        if ((args.round is None or row["round"] == args.round) and
                (args.through_tick is None or row["tick"] <= args.through_tick)):
            print(json.dumps(row, separators=(",", ":"), allow_nan=False))


if __name__ == "__main__":
    main()
