"""Pair NGO TimeSyncMessage observations with the frame that applies each sync."""
import csv
from dataclasses import dataclass
from statistics import median


@dataclass(frozen=True)
class Packet:
    wall_us: int
    next_row: int
    client: int
    tick: int
    delivery: str
    server_error_us: int
    local_error_us: int
    threshold_us: int
    rtt_us: int
    buffer_us: int


def read_packets(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if reader.fieldnames != list(Packet.__annotations__):
            raise ValueError(f"{path.name}: unexpected sync columns")
        packets = []
        for row in reader:
            if None in row or None in row.values():
                raise ValueError(f"{path.name}: incomplete sync row")
            packets.append(Packet(**{k: v if k == "delivery" else int(v) for k, v in row.items()}))
    if not packets:
        raise ValueError(f"{path.name}: no time sync")
    return packets


def pair_frames(frames, received):
    # NGO handles messages during EarlyUpdate before the clock advances once.
    # An extra checkpoint may precede LateUpdate. Use only its regular frame row.
    arrivals = {}
    for packet in received:
        row = packet.next_row
        if not (0 < row < len(frames) and frames[row-1].wall_us <= packet.wall_us <= frames[row].wall_us):
            raise ValueError("Sync receipt outside its frame")
        while row < len(frames) and frames[row].marker not in ("frame", "paused"):
            row += 1
        arrivals.setdefault(row, []).append(packet)

    previous = None
    for i, current in enumerate(frames):
        if current.marker not in ("frame", "paused"):
            continue
        if previous is not None:
            yield previous, current, arrivals.get(i, [])
        previous = current


def analyze(traces, packets):
    sent = {(p.client, p.tick): p for p in packets[0]}
    if len(sent) != len(packets[0]) or len(traces) != len(packets) or len(traces) < 2:
        raise ValueError("Duplicate sends or missing peers")
    events = []
    receipts = superseded = unmatched_backward = out_of_order = 0
    clients = set()
    for peer, (frames, received) in enumerate(zip(traces[1:], packets[1:]), 1):
        ids = {p.client for p in received}
        if len(ids) != 1 or clients & ids or any(p.delivery != "receive" for p in received):
            raise ValueError("Invalid sync owner")
        clients.update(ids)
        out_of_order += sum(b.tick <= a.tick for a, b in zip(received, received[1:]))
        receipts += len(received)
        count = 0
        for before, after, batch in pair_frames(frames, received):
            change = after.server_us - before.server_us
            correction = change - after.delta_us
            if not batch:
                unmatched_backward += change < 0
                continue
            # Only the last Sync call sets the desired offsets used in Advance.
            superseded += len(batch) - 1
            packet = batch[-1]
            tx = sent.get((packet.client, packet.tick))
            if tx is None:
                unmatched_backward += change < 0
                continue
            age = packet.wall_us - tx.wall_us
            if age < 0 or packet.threshold_us <= 0:
                raise ValueError("Invalid sync timing")
            server = abs(packet.server_error_us) > packet.threshold_us
            local = abs(packet.local_error_us) > packet.threshold_us
            trigger = "both" if server and local else "server" if server else "local" if local else "none"
            events.append(dict(peer=peer, tick=packet.tick, draw=after.draw, stage=after.stage,
                               delivery=tx.delivery, enqueue_us=tx.wall_us, arrival_us=packet.wall_us,
                               age_ms=age / 1000, rtt_ms=packet.rtt_us / 1000, buffer_ms=packet.buffer_us / 1000,
                               threshold_ms=packet.threshold_us / 1000, server_error_ms=packet.server_error_us / 1000,
                               local_error_ms=packet.local_error_us / 1000, trigger=trigger,
                               wall_gap_ms=(after.wall_us - before.wall_us) / 1000,
                               frame_ms=after.delta_us / 1000, correction_ms=correction / 1000,
                               change_ms=change / 1000))
            count += 1
        if not count:
            raise ValueError(f"No paired sync observations for guest {peer}")
    ages = [e["age_ms"] for e in events]
    backwards = [e for e in events if e["change_ms"] < 0]
    resets = [e for e in events if e["trigger"] != "none"]
    return dict(paired=len(events), superseded=superseded, unpaired=receipts - len(events) - superseded,
                out_of_order=out_of_order,
                median_ms=round(median(ages), 3), max_ms=max(ages), resets=len(resets),
                min_backward_age_ms=min((e["age_ms"] for e in backwards), default=None),
                backwards=len(backwards), unmatched_backward=unmatched_backward,
                backward_without_reset=sum(e["trigger"] == "none" for e in backwards),
                max_reset_residual_ms=round(max((abs(e["server_error_ms"] - e["correction_ms"])
                                                 for e in resets), default=0), 3)), events


def report(directory, traces):
    packets = [read_packets(directory / f"sync-{i}") for i in range(len(traces))]
    summary, events = analyze(traces, packets)
    with (directory / "sync.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(events[0]))
        writer.writeheader()
        writer.writerows(events)
    return summary
