"""Check that both players see the host's street, and an empty plaza between rounds."""
from collections import Counter
import json
import math
from pathlib import Path
import subprocess
import sys
import uuid

PROJECT = Path(__file__).resolve().parents[2]
RECEIPTS = PROJECT / "Builds" / "market-a-requests"
STAGES = (
    ("initial", "joined"),
    ("spawned", "walked", "flying", "moved", "settled", "street-errand", "kiosk", "lobby"),
    ("redrawn", "departure", "rejoined", "offline", "rehosted"),
    ("fresh-draw", "offline-again", "solo"),
)
EXPECTED = [(r, i, name) for r, group in enumerate(STAGES) for i, name in enumerate(group, 1)]
BIRD = {"spawned": "Perch", "walked": "Perch", "flying": "Fly", "moved": "Ground",
        "settled": "Ground", "street-errand": "Perch", "kiosk": "Perch", "redrawn": "Perch", "fresh-draw": "Perch"}
STREET_CM = 3
SOLO = {"initial", "offline", "offline-again", "solo"}  # The guest has also left by "departure".


def remember(checkout, request):
    """Keep provenance outside the queue and outside the Unity snapshot."""
    commit = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=checkout, text=True).strip()
    RECEIPTS.mkdir(parents=True, exist_ok=True)
    data = {"commit": commit, "snapshot": request["snapshot"], "request": request["request"]}
    (RECEIPTS / f"{request['request']}.json").write_text(json.dumps(data), encoding="utf-8")


def identify(player, seed):
    # A queue result can be reused across commits. Match the actual returned
    # executable, not the current branch or the latest build of another project.
    for path in sorted(RECEIPTS.glob("*.json"), key=lambda p: p.stat().st_mtime_ns, reverse=True):
        data = json.loads(path.read_text(encoding="utf-8"))
        check = subprocess.run([sys.executable, "tools/unity_queue.py", "wait", str(data["request"]),
                                "--seconds", "0", "--json"], cwd=PROJECT, capture_output=True, text=True)
        if check.returncode:
            continue
        result = json.loads(check.stdout)
        if (result.get("build") and Path(result["build"]).resolve() == player
                and result["snapshot"] == data["snapshot"]):
            return dict(data, run=uuid.uuid4().hex[:12], seed=seed or 0)
    raise SystemExit("Use the queued executable from verify.py build in this checkout for --baseline.")


def key(row):
    if row is None:
        return "missing"
    return row["round"], row["seq"], row["kind"]


def bodies(row):
    return [(v["actor"], v["gen"], v["look"], v["mode"]) for v in row["avatars"]]


def poses(row):
    # Multisets compare what was visible, even after independent removals.
    return Counter((w["look"], w["action"], *w["cm"]) for w in row["walkers"])


def differences(a, b):
    for field in ("count", "target", "histogram"):
        if a[field] != b[field]:
            yield field, a[field], b[field]
    for x, y in zip(a["lines"], b["lines"]):
        if x != y:
            yield "line", x, y
            break
    left, right = poses(a), poses(b)
    if left != right:
        yield "pose", min(left - right, default=None), min(right - left, default=None)


def position_ok(body):
    cm = body["cm"]
    return isinstance(cm, list) and len(cm) == 3 and all(type(n) is int for n in cm)


def solo(row, side):
    return row["kind"] in SOLO or side == "guest" and row["kind"] == "departure"


def crowd_ok(row, side):
    """One local crowd in solo play, the host's in a round, and none for a guest or in the lobby."""
    playing = row["kind"] in BIRD
    if not (solo(row, side) or playing and side == "host"):
        return row["enabled"] is False and row["count"] == 0 and not row["walkers"] and playing == bool(row["people"])
    low = 24 if playing else 36  # One human starts these rounds. The solo preset stands for four.
    return (row["enabled"] is True and low <= row["target"] <= low + 10 and row["count"] > 0
            and playing == bool(row["people"])
            and all(map(position_ok, row["walkers"]))
            and len(row["histogram"]) == len({entry["look"] for entry in row["histogram"]})
            and len(row["walkers"]) == row["count"] == len({w["local"] for w in row["walkers"]})
            and Counter(w["look"] for w in row["walkers"]) ==
            {entry["look"]: entry["count"] for entry in row["histogram"]}
            and [line["station"] for line in row["lines"]] == ["Paper", "Post", "Bench", "Window"]
            and all(line["count"] == len(line["looks"]) <= capacity
                    for line, capacity in zip(row["lines"], (4, 3, 2, 3))))


def street(row):
    return {(p["id"], p["gen"]): (p["look"], p["hold"]) for p in row["people"]}


def street_error(a, b):
    """The sampled host stands still, so nothing but rounding may differ."""
    left, right = street(a), street(b)
    if len(left) != len(a["people"]) or left != right:
        return "public street", sorted(left.items() - right.items()), sorted(right.items() - left.items())
    for x, y in zip(a["people"], b["people"]):
        if not (position_ok(x) and position_ok(y)) or math.dist(x["cm"], y["cm"]) > STREET_CM:
            return f"pedestrian {x['id']} position", x["cm"], y["cm"]


def compare(host, guest, seed):
    """Require the same session and the same street at every checkpoint."""
    last = None
    farthest = people = 0
    drift = {}
    for i, expected in enumerate(EXPECTED):
        a = host[i] if i < len(host) else None
        b = guest[i] if i < len(guest) else None

        def fail(reason, left, right):
            raise ValueError(f"{expected}: {reason}; host={left}, guest={right}; last match={last}")

        if key(a) != expected or key(b) != expected:
            fail("checkpoint", key(a), key(b))
        for name, value in (("seed", seed), ("scene", 0)):
            if a[name] != value or b[name] != value:
                fail(name, a[name], b[name])
        kind = a["kind"]
        if bodies(a) != bodies(b):
            fail("actor or draw", bodies(a), bodies(b))
        if kind in BIRD:
            ids = [(actor, gen) for actor, gen, _, _ in bodies(a)]
            if ids != [("v1", 1)] or [(v["look"], v["mode"]) for v in a["avatars"]] != [("Paloma01", BIRD[kind])]:
                fail("wrong draw or motion", bodies(a), bodies(b))
        elif a["avatars"]:
            fail("surviving avatar", bodies(a), bodies(b))
        if not all(map(position_ok, a["avatars"] + b["avatars"])):
            fail("invalid position", [v["cm"] for v in a["avatars"]], [v["cm"] for v in b["avatars"]])
        if kind == "settled":
            for x, y in zip(a["avatars"], b["avatars"]):
                distance = math.dist(x["cm"], y["cm"])
                drift[x["actor"]] = round(distance, 2)
                if distance > 25:
                    fail(f"{x['actor']} settled drift {distance:.1f} cm", x["cm"], y["cm"])
        if not crowd_ok(a, "host") or not crowd_ok(b, "guest"):
            fail("invalid crowd", (a["enabled"], a["count"]), (b["enabled"], b["count"]))
        # The host's own neighbours plus its one human are what everybody sees.
        if kind in BIRD and len(a["people"]) != a["count"] + 1:
            fail("published street", len(a["people"]), a["count"] + 1)
        wrong = street_error(a, b)
        if wrong:
            fail(*wrong)
        people = max(people, len(a["people"]))
        farthest = max([farthest, *(math.dist(x["cm"], y["cm"]) for x, y in zip(a["people"], b["people"]))])
        if seed and i == 0:
            for field, x, y in differences(a, b):
                fail("seeded initial " + field, x, y)
        last = expected
    if len(host) != len(EXPECTED) or len(guest) != len(EXPECTED):
        fail("extra checkpoint", len(host), len(guest))
    return {"checkpoints": len(EXPECTED), "settledCm": drift, "people": people, "streetCm": round(farthest, 2)}


def read(directory, side):
    path = directory / (side + ".jsonl")
    if not path.is_file():
        return []  # Diagnose a missing first checkpoint against the other peer.
    with path.open(encoding="utf-8") as source:
        return [json.loads(line) for line in source]


def check_pair(directory, metadata):
    host, guest = (read(directory, side) for side in ("host", "guest"))
    summary = compare(host, guest, metadata["seed"])
    print(f"Run {metadata['run']}, seed {metadata['seed']}, {summary['checkpoints']} checkpoints matched.")
    print(f"Shared street of up to {summary['people']} pedestrians. Largest difference {summary['streetCm']} cm.")
    return summary


def record_success(directory, metadata, summary, retries):
    # A complete trace alone does not prove a clean exit and passing stock checks.
    result = dict(summary, run=metadata["run"], connectionRetries=retries)
    (directory / "comparison.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")


def repeat(first, second):
    """Compare two complete run pairs without assuming the same role shuffle."""
    pairs = []
    for directory in (first, second):
        meta = json.loads((directory / "pair.json").read_text(encoding="utf-8"))
        host, guest = (read(directory, side) for side in ("host", "guest"))
        compare(host, guest, meta["seed"])
        report = directory / "comparison.json"
        if not report.is_file() or json.loads(report.read_text(encoding="utf-8")).get("run") != meta["run"]:
            raise ValueError(f"Run {meta['run']} has no matching successful verification.")
        pairs.append((meta, host))
    (a, left), (b, right) = pairs
    if (not a["seed"] or a["run"] == b["run"] or
            any(a[k] != b[k] for k in ("commit", "snapshot", "seed"))):
        raise ValueError("Use distinct runs of the same build and nonzero crowd seed.")
    for field, x, y in differences(left[0], right[0]):
        raise ValueError(f"Initial {field} differs between runs: {x} vs {y}")
    print(f"Runs {a['run']} and {b['run']} match on seed {a['seed']}, initial crowd, "
          f"line order and all {len(EXPECTED)} checkpoint and actor keys.")
