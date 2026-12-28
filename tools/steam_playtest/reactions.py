"""Cross-check only the public street and the local player's post-hit status."""
import math


def visits(snapshot):
    people = {}
    for pose, point in snapshot.items():
        actor, generation, look, _, _, _, _, place = map(int, pose.split("."))
        key = actor, generation
        if key in people:
            raise SystemExit("Duplicate visit in reaction snapshot.")
        people[key] = (look, place, point)
    return people


def compare(logs, street):
    traces = [[line.split()[2:] for line in log.splitlines() if line.startswith("T6 event ")]
              for log in logs]
    if len(traces) != 2 or not traces[0] or traces[0] != traces[1]:
        raise SystemExit("Crowd events disagree.")
    if len({tuple(event[:4]) for event in traces[0]}) != len(traces[0]):
        raise SystemExit("Duplicate crowd event.")
    stages = ("line", "vacancy", "moving", "recovered")
    if set(street) != {f"{stage}-{draw}" for draw in (1, 2) for stage in stages}:
        raise SystemExit("Incomplete reaction checkpoints.")
    reports = []
    for draw in (1, 2):
        for peer, log in enumerate(logs):
            role = "bird" if peer == draw - 1 else "human"
            if log.splitlines().count(f"REACTION {draw} {role} clear") != 1:
                raise SystemExit("Missing role swap or owner evidence.")
        before, gap, moving, after = [visits(street[f"{stage}-{draw}"]) for stage in stages]
        by_place = {place: key for key, (_, place, _) in before.items()}
        if len(before) != 5 or set(by_place) != set(range(5)):
            raise SystemExit("Expected a four-person line and one other shopper.")
        target = by_place[1]
        if set(gap) != set(before) - {target} or any(place for _, place, _ in gap.values()):
            raise SystemExit("Wrong casualty or a ticket was left behind.")
        if len(after) != 5 or not set(gap) <= set(moving) <= set(after) or target in after:
            raise SystemExit("A survivor disappeared or the casualty came back.")
        for visit in gap:
            if any(frame[visit][0] != before[visit][0] for frame in (gap, moving, after)):
                raise SystemExit("A survivor changed looks.")
        distances = [math.dist(gap[key][2], moving[key][2]) for key in (by_place[i] for i in (2, 3, 4))]
        if min(distances) < 70:
            raise SystemExit("A waiting bystander did not leave the line.")
        replacement, = set(after) - set(gap)
        changes = [(kind, visit) for number, _, kind, visit, _ in traces[0]
                   if number == str(draw) and kind in ("Hide", "Show")]
        if changes != [("Hide", "%d.%d" % target), ("Show", "%d.%d" % replacement)]:
            raise SystemExit("Expected one exit and one replacement in order.")
        reports.append([round(distance) for distance in distances])
    return dict(events=len(traces[0]), checkpoints=len(street), travel_cm=reports)
