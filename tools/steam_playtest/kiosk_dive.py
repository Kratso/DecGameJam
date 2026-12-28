"""Cross-check real kiosk events, private grants and the two scored owner recaps."""


def require(ok, message):
    if not ok:
        raise SystemExit("Kiosk dive " + message)


def records(log):
    draws = {str(n): {} for n in range(1, 7)}
    current = 0
    for line in log.splitlines():
        if not line.startswith("KDR "):
            continue
        parts = line.split()
        require(len(parts) >= 4, f"malformed trace {line}")
        _, kind, draw, *fields = parts
        require(draw in draws and kind not in draws[draw], f"unexpected or duplicate {line}")
        require(current <= int(draw) <= current + 1, f"out-of-order draw {draw}")
        current = int(draw)
        draws[draw][kind] = fields
    return draws


def compare(logs):
    require(len(logs) == 2, "needs a host and a guest")
    host, guest = map(records, logs)
    summary = {}
    for number, age in enumerate((32, 32, 33, 33, 34, 34), 1):
        draw = str(number)
        launch = host[draw].get("launch", [])
        service = host[draw].get("serve", [])
        require(len(launch) == 3 and len(service) == 2, f"draw {draw} missing launch or service")
        visit, start = service
        ticket = launch[2]
        ids = visit.split(".")
        require(len(ids) == 2 and all(v.isdecimal() and 0 < int(v) <= 255 for v in ids)
                and start.isdecimal() and int(start) > 0 and ticket.isdecimal() and int(ticket) > 0,
                f"draw {draw} invalid visit, tick or ticket")
        start = int(start)
        impact = start + age
        paid = age > 33
        public = {"serve": service}
        if paid:
            public["transfer"] = [visit, str(start + 33)]
        public["hide"] = [visit, str(impact)]
        result = ["LastHumanDown", str(impact)]
        host_bird = number % 2 == 1
        for side, actual, bird in (("host", host[draw], host_bird), ("guest", guest[draw], not host_bird)):
            expected = dict(public)
            if side == "host":
                expected["launch"] = [visit, str(impact - 2), ticket]
                if paid:
                    expected["credit"] = [str(start + 33)]
            if bird:
                expected["bird"] = ["private=0"]
                expected["result"] = result + ["bird", "1", "1", str(impact + 60)]
            else:
                expected["buyer"] = [ticket, "False", "Paper" if paid else "None", "0"]
                expected["result"] = result + ["buyer", "True", str(paid)]
                if paid:
                    expected["grant"] = ["None", "Paper"]
            different = sorted(k for k in actual.keys() | expected.keys() if actual.get(k) != expected.get(k))
            require(not different, f"draw {draw} {side} unexpected fields {different}")
            sequence = [k for k in actual if k in public or k == "result"]
            require(sequence == [*public, "result"], f"draw {draw} {side} public event order")
        summary[f"draw{draw}"] = dict(bird="host" if host_bird else "guest", start=start, impact=impact,
                                       transfer=start + 33 if paid else None, recovery=impact + 60)
    return summary
