"""Compare T3 public records against the host ledger and the buyer's private receipts."""

NPC = ("npc", "advanced")
MIXED = ("full", "front", "mixed", "cancel", "stale", "rejoin", "paid", "read", "stop-read", "repeat", "exit")


def require(ok, message):
    if not ok:
        raise SystemExit("T3 " + message)


def rows(log, kind, draw):
    prefix = f"T3 {kind} {draw} "
    return [line[len(prefix):].split() for line in log.splitlines() if line.startswith(prefix)]


def stages(log, kind, draw, expected):
    records = rows(log, kind, draw)
    require(tuple(r[0] for r in records) == expected, f"draw {draw} {kind} checkpoints missing or repeated")
    return {key: values for key, *values in records}


def services(events, actor, expected):
    attempts = []
    for tick, body, slot, hold, gesture, count, start in events:
        if body != actor:
            continue
        tick, slot, hold, gesture, count, start = map(int, (tick, slot, hold, gesture, count, start))
        if tick == start and gesture == 0 and count:
            require(slot == 1 and not hold & 8, "service began outside the front or with a paper")
            attempts.append(dict(start=start, count=count, contact=None, stop=None))
        if not attempts:
            continue
        current = attempts[-1]
        if gesture == 255 and tick == start:
            require(current["stop"] is None, "duplicate cancellation")
            current["stop"] = tick
        if hold & 8 and current["contact"] is None:
            require(gesture == 0 and current["count"] == count and start == current["start"] and
                    slot == 1 and tick - start == 33, "paper transferred off the contact tick")
            current["contact"] = tick
    require(len(attempts) == len(expected), f"expected {len(expected)} service attempts for {actor}")
    for attempt, outcome in zip(attempts, expected):
        begin, contact, stop = (attempt[k] for k in ("start", "contact", "stop"))
        if outcome == "cancel":
            require(contact is None and stop is not None and 0 < stop - begin < 33, "pre-contact cancellation")
        elif outcome == "interrupt":
            require(contact is not None and stop is not None and stop > contact, "post-contact interruption")
        else:
            require(contact is not None and stop is None, "uninterrupted purchase")
    return attempts


def compare(logs):
    require(len(logs) == 2, "expected two traces")
    host, guest = logs
    summary = {}
    for draw in (1, 2, 3):
        owner, observer = (guest, host) if draw == 2 else (host, guest)
        expected = NPC if draw == 1 else MIXED
        public = stages(host, "public", draw, expected)
        require(public == stages(guest, "public", draw, expected), f"draw {draw} public queue mismatch")
        events = rows(host, "event", draw)
        require(events and events == rows(guest, "event", draw), f"draw {draw} public event mismatch")
        require(len({(r[0], r[1]) for r in events}) == len(events), "duplicate public event")
        require(not rows(guest, "tickets", draw) and not rows(observer, "owner", draw) and
                not rows(observer, "grant", draw), "private records on the wrong peer")
        checks = stages(observer, "observer", draw, expected)
        require(all(v == ["private=0"] for v in checks.values()), "observer has a private visit")
        ledger = stages(host, "tickets", draw, expected)
        receipts = stages(owner, "owner", draw, expected)
        require(rows(owner, "grant", draw) == ([] if draw == 1 else [["None", "Paper"]]),
                "owner must advance exactly once per mixed draw")
        lines = {}
        for label in expected:
            entries = ledger[label][0]
            queue = [] if entries == "-" else [entry.split(":") for entry in entries.split(",")]
            numbers = [int(n) for n, _ in queue]
            require(numbers == sorted(set(numbers)) and len(numbers) <= 4, f"invalid FIFO at {label}")
            require(public[label] == [",".join(actor for _, actor in queue) or "-"], f"ticket mismatch at {label}")
            ticket, place, step, refused, paper, done = receipts[label]
            require((ticket, place) == ("0", "0") or
                    0 < int(place) <= len(queue) and queue[int(place) - 1][0] == ticket, f"private place at {label}")
            require(int(done) == (label in ("paid", "read", "stop-read", "repeat", "exit")),
                    f"private credit at {label}")
            require(int(paper) == (label in ("paid", "exit")), f"carried paper at {label}")
            require(refused == {"full": "LineFull", "front": "GoToBack"}.get(label, "None"),
                    f"wrong refusal at {label}")
            require(step == ("InLine" if label in ("mixed", "rejoin", "repeat") else
                             "Reading" if label == "read" else "None"), f"wrong visit step at {label}")
            lines[label] = queue
        if draw == 1:
            require(len(lines["npc"]) == 4 and lines["advanced"] == lines["npc"][1:], "NPC-only order")
            attempts = services(events, lines["npc"][0][1], ["purchase"])
        else:
            mixed = lines["mixed"]
            require(len(lines["full"]) == 4 and len(mixed) == 3 and lines["front"] == mixed[:1] and
                    lines["cancel"] == lines["stale"] == mixed[2:], "mixed line order after cancellation")
            require(len(lines["rejoin"]) == 2 and lines["rejoin"][0] == mixed[2] and
                    len(lines["repeat"]) == 1, "wrong rear or empty join")
            visits = [mixed[1], lines["rejoin"][1], lines["repeat"][0]]
            require(len({v[1] for v in visits}) == 1 and len({v[0] for v in visits}) == 3 and
                    all(receipts[label][0] == v[0] for label, v in zip(("mixed", "rejoin", "repeat"), visits)),
                    "expected three fresh tickets for one shopper")
            actor = mixed[1][1]
            attempts = services(events, actor, ["cancel", "interrupt", "purchase"])
            require(any(r[1] == actor and r[2] == "0" and int(r[3]) & 2 for r in events), "no off-counter read")
        summary[f"draw{draw}"] = dict(events=len(events), attempts=attempts)
    return summary
