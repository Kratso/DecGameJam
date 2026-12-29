# Scored match load checks

Issue [#58](https://github.com/Kratso/DecGameJam/issues/58) · [K acceptance](multiplayer-mvp.md#k-integrate-and-profile)

## Goal

Check that every local player sees the same score and can play again without
seeing another player's private results. Establish a repeatable measurement
route before integrated acceptance.

## Dependencies and shared assets

Use the scored lifecycle merged in #83 and the detached NGO diagnostic build.
No shared Unity assets, production code, mark, recovery or #84 fixture edits.
Integrated K waits for #52, #53, #54, #55, #56 and #57 and a common candidate with #59.

## Phase 1 — Local scored load

Kratso with Codex owns new load scripts, tests and this document plus the
diagnostic entry points in verify.py and PlazaCheck.cs on feature/58-1-scored-load.

- Run two scored draws per session at 2, 3, 5, 8 and 12 seats, including
  11 humans with 74 neighbours and the inverse team split. Repeat with seeded
  35–85 ms one-way delay, 5% loss and reordering.
- Reject missing peers, divergent scores, leaked private state and stale draws.
  Measure host cadence, clock and position differences and silent UDP rates.
- Review by running repository and tooling tests, building the committed
  diagnostic via the queue and replaying representative cases within capacity.
  Report failures, sampling limits and unrun cases separately.
- For the clock follow-up on draft #89, trace the same two draws across
  lobby, countdown, play, diagnostic pause and skip. Separate the published
  deadline, host match progression, guest clock estimate and process clock
  origin on a shared Windows counter. Repeat impaired 12/1 against a clean
  control. Keep the trace and analysis diagnostic-only.
- Pair NGO time-sync ticks at host enqueue and guest receipt with the
  same frame's clock adjustment. Check both reset thresholds and separate
  loss from jitter with a delay-only control. Use the current three-errand
  scorecard after #84. Keep all probes in the detached build.

## Phase 2 — Integrated candidate

Gameplay and UI agree on a candidate and machines after prerequisites land.
Extend the fixtures for the complete crossing, events, failures and soak.
Reproduce T1–T6 and N1–N6 against the issue matrix and review the regular
Windows build on separate PCs with Steam friends and consenting speakers.
Attach paired evidence, hardware profiles and unresolved blockers before signoff.

## Reproduce phase 1

Use the repository Python environment and Windows with Unity 6000.6.7f1.
Start in a committed checkout and choose an unused diagnostic directory.

    python tools/check_repository.py
    python -m unittest discover -s tools/tests
    python tools/steam_playtest/verify.py build Builds/LoadReview
    python tools/unity_queue.py wait <request> --json

Use the returned executable in this checkout so the runner can verify its
queue receipt. Run one case at a time. For each row substitute the player
and bird counts below and run once without and once with impairment.

    python tools/steam_playtest/verify.py run "<exe>" --players 2 --load 1 --seed 58
    python tools/steam_playtest/verify.py run "<exe>" --players 2 --load 1 --seed 58 --impaired

| Processes | --load birds | Humans | Opening neighbours |
| ---: | ---: | ---: | ---: |
| 2 | 1 | 1 | 34 |
| 3 | 1 | 2 | 38 |
| 5 | 2 | 3 | 42 |
| 8 | 2 | 6 | 54 |
| 12 | 1 | 11 | 74 |
| 12 | 11 | 1 | 34 |

The runner launches one headless host and one process per guest on loopback,
with two job workers each. Each guest has its own UDP relay in both modes.
The impaired relay samples uniform 35–85 ms one-way delay independently
per datagram, drops 5% probabilistically and counts out-of-order delivery.
Seed 58 repeats the random sequence. OS scheduling changes packet arrival
order and connection order. Role shuffles use lobby order with seeds 59
(61 at three seats) and 58. Crowd seed 58 fixes the opening population at
the top of the human band's range. Public body IDs and cosmetics can vary.

### Expected evidence

Each process must join, ready, play through countdown, see two results,
clear the lobby between draws and return to solo. Players stay at their
starts as the crowd walks. With #84 merged the host gives humans a fixed
paper, bench and window card. After the clock sample on draw one it stages
all three observations at the scoring boundary for one guest in the skipped
interval and checks that duplicate completions fail.
Draw two awards nothing. Both skip to the last second of the 180-second
clock. Expect LivingFinisher then Draw, zero mistakes and matching private
recaps for each owner. Guests check human object visibility and remote bird
fields at countdown, during sampling and at results. Keep raw temporary logs
local. The runner waits for its own players to exit and stops stragglers
on failure. Inspect the printed report directory for load.json and peer logs.

- Each draw samples six seconds of walking ticks. The host brackets the
  street publication callback on the NGO tick event, including simulation,
  scoring and queuing motion. Read Hz, p95 and maximum milliseconds and
  percent within 16 ms. This excludes the rest of the frame and transport.
- Clock spread in ms compares predicted deadlines on the same PC's monotonic
  clock before the pause. max_cm is the largest horizontal difference across
  matched pedestrian IDs, generations, looks and holds after a 1.2 s host
  pause. It measures settled positions. It cannot certify moving convergence
  within one second.
- UDP mean and peak are KiB/s of offered payload before loss over the entire
  relay lifetime including startup and teardown. Peaks use aligned one-second
  bins. Host sums combine guests in each bin before taking maxima. Guest
  routes follow launch order. Voice stays silent.
- A pass checks the lifecycle, peer agreement and impairment evidence.
  Compare measurements separately with the proposed 30 Hz, 95% within 16 ms,
  25 cm, 250 ms and guest 32 up / 160 down targets. Reserve event ordering
  across outfits and kills, full interactions, continuous drift, sustained
  missed ticks, speech, Steam, hardware and soak conclusions for integrated K.

### Clock investigation on Windows

Use a fresh build with the clock trace. Run the 12-player, one-bird case
with seed 58 clean and at least twice with impairment. The runner saves
one CSV per process (`clock-0` is the host) next to `load.json`. These local
files cover both draws and the intervening lobby. Each LateUpdate records
Windows QueryPerformanceCounter time, Mono Stopwatch time, NGO ServerTime,
the received RoundState.Until, draw, phase, host match tick and target tick,
and unscaled frame duration. Times are integer microseconds. The host target
is the start tick during countdown and the deadline tick during play.
Use only these phases for deadline comparisons. Flush happens after play.

Read `clocks` in draw order. All spreads and components are milliseconds.

- `sample` compares each process at its original six-second checkpoint.
  A predicted deadline on the shared counter equals wall time plus Until
  minus ServerTime. For the latest minus earliest peer, the signed Until
  and clock lag components sum to the spread. Peer zero is the host.
  `legacy_ms` repeats the calculation with Stopwatch. `origin_span_ms`
  tests whether its origin is comparable across processes. Check
  `sample_window_ms` for differences in when peers took their samples.
  The lobby uses a distinct barrier from the pre-pause wait. A negative
  `pause_margin_ms` means the first paused host frame preceded the last
  checkpoint and invalidates the run.
- `countdown` and `playing` align the nearest frame from every guest within
  30 ms of each host frame in that draw and phase. Compare aligned counts
  with host frames. The peak and last aligned spreads exclude the deliberate
  host pause and skip by cutting off at the host checkpoint. The host tick
  deadline uses wall time plus remaining ticks at 30 Hz, independently of
  the published Until. Allow for tick quantization and frame scheduling.
- `progression` lists processes in launch order, from join or the previous
  checkpoint through this one. Compare the largest signed change in NGO
  ServerTime beyond unscaled frame duration against frame and wall gaps.
  This includes the intermission. `jumps` lists individual corrections of
  at least 100 ms in either direction with their frame and wall durations.
  The trace marks paused host frames and
  the manual skip so a staged change need not be mistaken for drift.
  Frame samples cannot establish the exact packet responsible for a correction.

### What the 12-player traces showed

Queue build 440 (96df542) reproduced a 590.876 ms second-draw spread.
The lobby and street comparison reused the same readiness files. The host
could pause while guests were still sampling. During that pause the match
tick stood still while NGO time advanced. A late guest received an Until
233.326 ms later than the host's checkpoint. Its estimated server clock
accounted for the remaining 357.550 ms. Also, the original Stopwatch
origins differed across processes by up to 240 ms in the clean control.
Treat the earlier single-point numbers as historical observations only.

Queue build 444 (8997ef3) separated the two barriers. Same machine, seed 58,
11 humans, 74 neighbours and one bird. All six checkpoints below preceded
the pause. Each cell gives draw one / draw two in milliseconds.

| Relay | Checkpoint spread | Peak aligned countdown | Peak aligned play | Host tick deadline span during play |
| --- | ---: | ---: | ---: | ---: |
| Impaired A | 133 / 237 | 394 / 596 | 653 / 440 | 33 / 34 |
| Impaired B | 134 / 364 | 372 / 506 | 421 / 429 | 37 / 34 |
| Clean | 67 / 65 | 164 / 70 | 131 / 68 | 31 / 37 |

In each phase the published deadline was identical across all traces before
the host checkpoint. Host cadence was 29.93–30.00 Hz. In B, 333 ms before
guest 7's second checkpoint, its NGO clock advanced 252.935 ms less than
the 16.667 ms frame delta (16.648 ms between samples). Its lag went from
113 to 366 ms. The second checkpoint spread of 364.377 ms came entirely
from the estimated server clocks. At the same time the host tick-derived
deadline varied by about one tick over the six seconds.

This isolates guest time synchronization as the source of the remaining
excursions. They also occurred on draw one. The earlier untraced runs cannot
be decomposed retrospectively. To identify the trigger, correlate time-sync
message ticks and arrival times with these guest corrections in a separate
diagnostic. No shipping clock or networking settings changed.

### Time-sync packet trace

The detached build copies SyncTrace under Assets. Its assembly reference
compiles a passive message observer into the diagnostic NGO assembly.
Only scored loads register the observer. The package cache, project settings
and regular player stay untouched. Run these commands on the same queued
executable, repeating the impaired case to sample different loss patterns.

    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --impaired
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --delay-only
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58

The middle case retains 35–85 ms one-way jitter and reordering with zero
injected drops. In each temporary directory read `load.json` → `sync` and
filter `sync.csv` on negative `change_ms`. The latter pairs each host enqueue
with the guest's NGO handler by connection and sync tick. Enqueue and arrival
are shared Windows counter microseconds. Age includes transport, scheduling
and dispatch. The raw `sync-N` files give the next zero-based clock row.
When several syncs arrive in one frame only the last sets the target used by
Advance. Superseded arrivals and receipts outside the paired window count
separately. Check for unmatched backward frames and residuals before drawing
conclusions.

NGO 2.14.0 sends TimeSyncMessage every 30 ticks here. The hook observed
ReliableFragmentedSequenced delivery. In NetworkTimeSystem.Sync the server
target is tick time minus the 50 ms server buffer. The local target adds
half the measured RTT and the local buffer to tick time. The trace compares
each target with its respective pre-advance clock. When either absolute
error exceeds 200 ms, Advance applies the **entire signed server error**
alongside the normal frame delta. Thus a sufficiently old tick can move
ServerTime backward. The trigger is the target error, not packet age alone.

#### Queue 448 on Windows x64

Same local split, seed and headless settings as above. Results cover the
whole observation window including lobbies and diagnostic pauses.

| Relay | Dropped / reordered UDP | Paired syncs | Median / max age ms | Resets | Backward frames |
| --- | ---: | ---: | ---: | ---: | ---: |
| Impaired A | 543 / 1107 | 308 | 81 / 586 | 29 | 15 |
| Impaired B | 551 / 1126 | 319 | 82 / 627 | 47 | 24 |
| Impaired C | 531 / 1083 | 297 | 79 / 458 | 26 | 13 |
| Delay only | 0 / 1148 | 286 | 78 / 116 | 0 | 0 |
| Clean | 0 / 0 | 275 | 15 / 23 | 0 | 0 |

All 52 backward frames followed in-order syncs aged 263–627 ms. All
crossed the server threshold and 51 also crossed the local threshold.
The predicted correction matched the observed change minus the frame
delta to microsecond precision. Three early tick-60 receipts in A lacked
host enqueue records. No backward frame was unmatched.

In C on redraw, guest 3 handled tick 720 after 458.313 ms. The server
error was −351.082 ms, so the 16.667 ms frame moved its clock backward
334.415 ms. At the checkpoint 522 ms later the guest lagged by 491.573 ms
with an identical published deadline. Tick 750 arrived after 400.746 ms
but the guest was already behind, leaving only +56.983 ms server error.
Tick 780 arrived after 83.967 ms and triggered a +366.753 ms correction.

The controls implicate loss-related delays in reliable delivery. The probes
cannot distinguish a retransmission of the sync itself from waiting behind
an earlier missing reliable packet. No transport or clock fix was applied.
