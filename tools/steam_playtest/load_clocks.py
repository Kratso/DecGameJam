"""Audit predicted deadlines on one Windows machine. All raw times are microseconds."""
from bisect import bisect_left
import csv
from dataclasses import dataclass


@dataclass(frozen=True)
class Frame:
    wall_us: int
    mono_us: int
    server_us: int
    until_us: int
    draw: int
    stage: str
    tick: int
    end_tick: int
    delta_us: int
    marker: str

    @property
    def lag(self):
        # The absolute epoch is arbitrary. Subtract the host value to get guest lag.
        return self.wall_us - self.server_us

    @property
    def deadline(self):
        return self.until_us + self.lag


def read_trace(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.DictReader(stream)
        if reader.fieldnames != list(Frame.__annotations__):
            raise ValueError(f"{path.name}: unexpected clock columns")
        frames = []
        for row in reader:
            if None in row or None in row.values():
                raise ValueError(f"{path.name}: malformed clock row")
            frames.append(Frame(**{k: v if k in ("stage", "marker") else int(v) for k, v in row.items()}))
    if (not frames or frames[0].marker not in ("connected", "joined") or frames[-1].marker != "closed" or
            any(b.wall_us < a.wall_us for a, b in zip(frames, frames[1:]))):
        raise ValueError(f"{path.name}: incomplete or unordered clock trace")
    return frames


def span_ms(values):
    values = list(values)
    return (max(values) - min(values)) / 1000


def spread(group):
    # The high and low peers can differ for each component. Decompose the actual extremes.
    low = min(range(len(group)), key=lambda i: group[i].deadline)
    high = max(range(len(group)), key=lambda i: group[i].deadline)
    a, b = group[low], group[high]
    return dict(low=low, high=high, spread_ms=(b.deadline - a.deadline) / 1000,
                until_component_ms=(b.until_us - a.until_us) / 1000,
                lag_component_ms=(b.lag - a.lag) / 1000,
                until_span_ms=span_ms(f.until_us for f in group),
                lag_span_ms=span_ms(f.lag for f in group))


def nearest(frames, times, stamp):
    pos = bisect_left(times, stamp)
    frame = min(frames[max(0, pos - 1):pos + 1], key=lambda f: abs(f.wall_us - stamp))
    return frame if abs(frame.wall_us - stamp) <= 30000 else None


def phase(traces, draw, stage, cutoff):
    # Use the same draw and phase and stop at the host's checkpoint, before the
    # diagnostic pause advances public Until while the match tick stands still.
    peers = []
    for frames in traces:
        rows = [f for f in frames if f.draw == draw and f.stage == stage and f.wall_us <= cutoff]
        if not rows:
            raise ValueError(f"No {stage} frames for draw {draw}")
        peers.append((rows, [f.wall_us for f in rows]))
    host = peers[0][0]
    points = []
    for h in host:
        group = [h] + [nearest(rows, times, h.wall_us) for rows, times in peers[1:]]
        if None not in group:
            points.append(dict(at_ms=(h.wall_us - host[0].wall_us) / 1000, **spread(group)))
    if not points or any(f.tick < 0 or f.end_tick < f.tick for f in host):
        raise ValueError(f"Missing aligned clocks or host ticks for {draw} {stage}")
    # Reconstruct the tick-derived deadline independently of RoundState.Until.
    settled = [p["spread_ms"] for p in points if p["at_ms"] >= 1000]
    first = next((p for p in points if p["at_ms"] >= 1000), None)
    return dict(aligned=len(points), host_frames=len(host),
                first_after_second=first,
                settled_host_frames=sum(h.wall_us - host[0].wall_us >= 1000000 for h in host),
                last_over_ms=max((p["at_ms"] for p in points if p["spread_ms"] > 250), default=None),
                settled=dict(aligned=len(settled), peak_ms=max(settled, default=None),
                             over_250=sum(v > 250 for v in settled)),
                peak=max(points, key=lambda p: p["spread_ms"]), last=points[-1],
                over_250=sum(p["spread_ms"] > 250 for p in points),
                host_until_span_ms=span_ms(f.until_us for f in host),
                host_clock_span_ms=span_ms(f.lag for f in host),
                host_tick_deadline_span_ms=span_ms(f.wall_us + round((f.end_tick - f.tick) * 1e6 / 30)
                                                   for f in host),
                host_max_frame_ms=max(f.delta_us for f in host) / 1000)


def progression(frames, previous, sample):
    # One LateUpdate per frame. Exclude the extra coroutine markers (same frame).
    # NGO advances by unscaled delta plus its sync correction. A wall-time gap
    # alone could also be scheduling or frame work, so keep both measurements.
    rows = [f for f in frames if previous <= f.wall_us <= sample.wall_us and f.marker in ("frame", "paused")]
    if len(rows) < 2:
        raise ValueError("Missing frame history before checkpoint")
    corrections = [(b.server_us - a.server_us - b.delta_us, a, b) for a, b in zip(rows, rows[1:])]
    jump, _, at = max(corrections, key=lambda item: abs(item[0]))
    # Keep individual large corrections. A countdown correction can otherwise
    # hide a smaller one just before a divergent playing checkpoint.
    jumps = [dict(draw=b.draw, stage=b.stage, before_sample_ms=(sample.wall_us - b.wall_us) / 1000,
                  correction_ms=value / 1000, frame_ms=b.delta_us / 1000,
                  wall_gap_ms=(b.wall_us - a.wall_us) / 1000)
             for value, a, b in corrections if abs(value) >= 100000]
    return dict(max_correction_ms=jump / 1000, stage=at.stage, draw=at.draw,
                jumps=jumps,
                before_sample_ms=(sample.wall_us - at.wall_us) / 1000,
                max_frame_ms=max(f.delta_us for f in rows) / 1000,
                max_wall_gap_ms=max(b.wall_us - a.wall_us for a, b in zip(rows, rows[1:])) / 1000)


def analyze(traces, draw):
    samples = []
    history = []
    for frames in traces:
        check = [f for f in frames if f.draw == draw and f.marker == "sample"]
        if len(check) != 1 or check[0].stage != "Playing":
            raise ValueError(f"Expected one playing checkpoint for draw {draw}")
        samples.append(check[0])
        previous = next((f.wall_us for f in frames if f.marker == "sample" and f.draw == draw - 1), 0)
        history.append(progression(frames, previous, check[0]))
    cutoff = samples[0].wall_us
    pause = next((f.wall_us for f in traces[0] if f.draw == draw and f.marker == "paused"), None)
    if pause is None:
        raise ValueError(f"No diagnostic pause recorded for draw {draw}")
    return dict(sample=dict(**spread(samples),
                            pause_margin_ms=(pause - max(f.wall_us for f in samples)) / 1000,
                            legacy_ms=span_ms(f.mono_us + f.until_us - f.server_us for f in samples),
                            origin_span_ms=span_ms(f.mono_us - f.wall_us for f in samples),
                            sample_window_ms=span_ms(f.wall_us for f in samples)),
                progression=history, countdown=phase(traces, draw, "Countdown", cutoff),
                playing=phase(traces, draw, "Playing", cutoff))
