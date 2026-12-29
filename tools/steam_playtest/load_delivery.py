"""Read-only loopback observation of the pinned UTP 6.6 / NGO 2.14 load player."""
from bisect import bisect_right
from collections import Counter, defaultdict
import csv
from dataclasses import dataclass
import struct
import time


def now_us():
    # Windows perf_counter and the player's QueryPerformanceCounter share an epoch.
    return time.perf_counter_ns() // 1000


@dataclass
class Attempt:
    offered: int
    dropped: bool
    forwarded: int = 0


def packed(data, pos):
    """NGO ByteUnpacker.ReadValueBitPacked(uint)."""
    size = data[pos] & 7 if pos < len(data) else 0
    if not 1 <= size <= 5 or pos + size > len(data):
        raise ValueError("Invalid packed NGO integer")
    chunk = data[pos:pos + size]
    value = int.from_bytes(chunk[1:], "little") if size == 5 else int.from_bytes(chunk, "little") >> 3
    return value, pos + size


def sync_sequences(payloads):
    """Reassemble the reliable byte stream, mapping both message and batch boundaries."""
    if not payloads or sorted(payloads) != list(range(len(payloads))):
        raise ValueError("Expected contiguous short-run reliable sequence numbers starting at zero")
    starts = []
    data = bytearray()
    for seq in range(len(payloads)):
        starts.append(len(data))
        data.extend(payloads[seq])

    pos = 0
    while pos + 4 <= len(data):
        size, = struct.unpack_from("<I", data, pos)
        end = pos + 4 + size
        if end > len(data):
            break  # Teardown can end with an incomplete batch.
        if size < 16:
            raise ValueError("Short NGO batch")
        magic, count, length = struct.unpack_from("<HHI", data, pos + 4)
        if magic != 0x1160 or length != size:
            raise ValueError("Unexpected NGO batch framing")
        cursor = pos + 20
        for _ in range(count):
            start = cursor
            kind, cursor = packed(data, cursor)
            length, cursor = packed(data, cursor)
            cursor += length
            if cursor > end:
                raise ValueError("Message runs past end of NGO batch")
            if kind == 21:  # NetworkMessageTypes.TimeSync
                encoded, stop = packed(data, cursor - length)
                if stop != cursor or encoded & 1:
                    raise ValueError("Invalid sync tick")
                yield (encoded >> 1, bisect_right(starts, start) - 1,
                       bisect_right(starts, cursor - 1) - 1, bisect_right(starts, end - 1) - 1)
        pos = end


class Route:
    def __init__(self):
        self.payloads = {}
        self.attempts = defaultdict(list)
        self.acks = []

    def observe(self, packet, downstream, dropped):
        # SimpleConnectionLayer.Data, skip the 8-byte token, pipeline 3.
        # ReliableUtility.PacketHeader with a fixed 64-bit acknowledgement mask.
        if len(packet) < 26 or packet[0] != 1 or packet[9] != 3:
            return
        kind, mask_length, _, seq, ack, mask = struct.unpack_from("<BBHHHQ", packet, 10)
        if kind not in (0, 1) or mask_length:
            raise ValueError("Unexpected reliable pipeline header")
        if not downstream:
            # Even a dropped ACK tells us what the guest received before it sent it.
            if ack != 65535:
                self.acks.append((now_us(), ack, mask))
        elif kind == 0:
            payload = packet[26:]
            if self.payloads.setdefault(seq, payload) != payload:
                raise ValueError("Reliable sequence reused with different contents")
            attempt = Attempt(now_us(), dropped)
            self.attempts[seq].append(attempt)
            return attempt

    def index(self):
        ticks = {}
        for tick, first, last, end in sync_sequences(self.payloads):
            if tick in ticks:
                raise ValueError("Duplicate sync tick in reliable stream")
            ticks[tick] = first, last, end
        self.payloads.clear()
        return ticks

    def explain(self, span, enqueue, arrival):
        first, last, end = span
        # A late duplicate after delivery is not evidence that the first copy was lost.
        def first_forward(seq):
            return min((a.forwarded for a in self.attempts[seq] if a.forwarded), default=0)

        forwards = [first_forward(seq) for seq in range(end + 1)]
        if not all(forwards) or max(forwards) > arrival or self.attempts[first][0].offered < enqueue:
            raise ValueError("Sync timestamps inconsistent with relay sequence delivery")
        own = range(first, last + 1)
        lost = [seq for seq in own if self.attempts[seq][0].dropped]
        ready = max(forwards[first:last + 1])
        release = max(range(end + 1), key=forwards.__getitem__)
        gate = forwards[release]
        earlier = release < first and self.attempts[release][0].dropped
        proof = None
        if earlier:
            # Positive selective acknowledgement of the sync with a simultaneous
            # hole at the lower sequence, before the relay passed the missing copy.
            for stamp, ack, mask in self.acks:
                if (ready <= stamp < gate and last <= ack < release + 64 and
                        all(mask & (1 << (ack - seq)) for seq in own) and
                        not mask & (1 << (ack - release))):
                    proof = (stamp, ack, mask)
                    break
        if release > last:
            cause = "batch_tail"
        elif earlier:
            cause = "both" if lost else "earlier_loss"
        elif lost:
            cause = "sync_loss"
        elif release < first:
            cause = "reordering"
        else:
            cause = "direct"
        return dict(first_seq=first, last_seq=last, batch_end=end, sync_lost=" ".join(map(str, lost)),
                    attempts=sum(len(self.attempts[seq]) for seq in own),
                    first_offer_us=self.attempts[first][0].offered, sync_forward_us=ready,
                    release_seq=release, release_us=gate, gap_ack_us=proof[0] if proof else "",
                    ack_high=proof[1] if proof else "", ack_mask=hex(proof[2]) if proof else "",
                    wait_ms=(gate - ready) / 1000, dispatch_ms=(arrival - gate) / 1000, cause=cause)


def report(directory, routes):
    indexes = [route.index() for route in routes]
    with (directory / "sync.csv").open(encoding="utf-8", newline="") as stream:
        events = list(csv.DictReader(stream))
    for event in events:
        index = int(event["peer"]) - 1
        span = indexes[index].get(int(event["tick"]))
        if span is None:
            raise ValueError(f"No reliable sequence for guest {index+1} tick {event['tick']}")
        event.update(routes[index].explain(span, int(event["enqueue_us"]), int(event["arrival_us"])))
    with (directory / "delivery.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(events[0]))
        writer.writeheader()
        writer.writerows(events)
    with (directory / "attempts.csv").open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["peer", "seq", "attempt", "offered_us", "dropped", "forwarded_us"])
        for peer, route in enumerate(routes, 1):
            for seq, copies in sorted(route.attempts.items()):
                for n, copy in enumerate(copies, 1):
                    writer.writerow([peer, seq, n, copy.offered, int(copy.dropped), copy.forwarded or ""])

    return summarize(events)


def summarize(events):
    # A slow delivery and a backward clock step are distinct observations.
    late = [e for e in events if float(e["age_ms"]) > 250]
    backwards = [e for e in events if float(e["change_ms"]) < 0]
    return dict(all_syncs=Counter(e["cause"] for e in events),
                over_250_ms=Counter(e["cause"] for e in late),
                gap_ack_over_250_ms=sum(bool(e["gap_ack_us"]) for e in late),
                backwards=Counter(e["cause"] for e in backwards),
                gap_ack_backwards=sum(bool(e["gap_ack_us"]) for e in backwards))
