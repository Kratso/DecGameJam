# Scored match load checks

Issue [#58](https://github.com/Kratso/DecGameJam/issues/58) · [K acceptance](multiplayer-mvp.md#k-integrate-and-profile)

## Goal

Check that every local player sees the same score and can play again without
seeing another player's private results. Establish a repeatable measurement
route before integrated acceptance.

## Dependencies and shared assets

Use the scored lifecycle merged in #83 and the detached NGO diagnostic build.
No shared Unity assets, mark, recovery or #84 fixture edits.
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
- Trace reliable delivery in the local relay. Map sync ticks to their
  transport sequences, record original drops and retransmissions, and
  compare guest acknowledgement gaps with NGO handling time. Repeat the
  impaired split and controls. Retain metadata only.
- Trial a live guest clock from join through redraw. Compare raw and
  smoothed deadline spread on the same frames. In separate opt-in runs
  stamp real movement with each clock, trace actual host decisions, and
  separate age, sequence, other rejections and missing receipts. Repeat
  impaired 12/1 and controls without changing the host rules or shipping code.
- Compare faster initial forward correction against continuous smoothing
  on the same live frames. End acceleration once during the first countdown.
  Check 250 ms from one second onward, verify normal smoothing on redraw
  and trace real movement decisions. Separate natural impaired 12/1 runs
  from a deliberately late guest start.

## Phase 1B — Guest clock

Kratso with Codex owns the production clock follow-up on #89. Keep the
clock per guest connection in PlazaSession, use it for the PlazaMenu round
timer and scored PlazaAvatar movement and stop timestamps. Retain the host
clock and freshness gates. Leave NGO, transport, scoring and actions alone.

- Seed from synchronized time on connection, catch up at up to 2× through
  the first countdown's first second and preserve 99–110% smoothing across
  redraws. Reset on disconnect. Test stalls, backwards samples, reconnect
  and redraw with queued Edit Mode and Play Mode checks.
- Build the regular Windows player and verify the actual shipping clock
  and movement timestamps in the detached impaired 12/1 load. Compare
  deadline spread after one second and actual rejection reasons. Record
  sampling gaps, controls and remaining live checks for review.

The estimate belongs to a connection. PlazaSession seeds it from NGO when
the room connects and advances it with local monotonic time every Update,
including in the lobby. A guest that reconnects gets a fresh estimate even
when its first draw number is greater than one. The first observed countdown
ends accelerated catch-up one second later. Only the matching open street
draw can arm that cutoff. During a quick reconnect NGO can initially send
the previous room value while the lobby update is pending. Queue 468
caught this in the reconnect test. The regression covers a closed street,
a mismatched draw and the first matching countdown. The session keeps the clock
through subsequent lobbies and redraws and discards it on leaving.

The round HUD subtracts this estimate from the published deadline. Scored
movement and its immediate stop packet use the same estimate, floored to
30 Hz ticks. Hosts keep NGO time. Unscored movement, reliable actions,
trip and flight timers, sequence checks and the host's age limits are
unchanged. This does not change NGO's own clock or its delivery channel.

### Connection timing after #97

The detached player records each process entering Connected immediately after
the guest clock is seeded. The shared Windows performance counter lets the
runner compare different processes. It samples through lobby setup, the
550 ms wait and the synchronization barrier. The packet observer still
starts after the barrier.

Use the regular reproduction steps below and add `--drive-clock production`
to a load run. Check `load.json` in the printed report directory.

- `drive.after_join.fast` measures production spread at the first aligned
  host sample 1,000–1,030 ms after the last connection. All guests must have
  a sample within 30 ms of that host frame. The production check fails on
  missing coverage or spread above 250 ms and preserves the report.
- `drive.after_barrier.fast` measures the same interval from the later
  lobby barrier for comparison. A good result here cannot clear a failed
  connection check.
- Earlier results in this document through queue 454 used the later
  barrier for their “join” columns. They cannot establish convergence
  within one second of connection. Rebuild before repeating the test.

## Phase 1C — Busy load and failed joins

Kratso with Claude, on claude/project-thread-h5e9cc. An early pass over parts
of N1 and N2, before the integrated candidate. Repeat both in phase 2, once
#53–#56 have landed. Issue #58 stays open.

- Run kills, outfit changes and synthetic speech together with 12 local
  processes at 1, 4 and 11 birds, two draws each, clean and impaired. Every
  player must see the same events, outfits, victims, positions and result,
  and hear exactly the living players.
- Let a 13th process knock at a full lobby, with another game version, during
  the countdown and during play, and cancel seven joins between 0 and 1,000 ms.
  The others must notice nothing and the player must be able to retry.
- Shared files: `verify.py`, `PlazaCheck.cs`, `PlazaSession.cs` and
  `PlazaRoom.cs`. No scenes, prefabs or settings.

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

### Reliable delivery follow-up

With the same queued load player, add `--trace-delivery` to each packet
trace command. For example, run this case three times, then replace
`--impaired` with `--delay-only` and finally omit both impairment flags.

    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --impaired --trace-delivery

This Python observer is specific to the short Windows loopback check
(UTP 6.6.0, reliable pipeline 3 with a 64-packet window, NGO 2.14.0).
It uses the shared Windows performance counter. Use Python 3.10 or later
for a common counter epoch. Each relay route corresponds to a guest launch
index. The observer temporarily reassembles the downstream reliable stream
in memory, parses length-prefixed NGO batches and maps each TimeSyncMessage
tick to its sequence range and batch end. It skips unrelated message bodies.
The report stores metadata only. Sequence rollover and reconnects reusing
sequence numbers are outside this short fixture.

- `attempts.csv` records each sequence attempt, relay drop and forwarding
  time. A duplicate after a successful first copy does not establish loss.
- `delivery.csv` joins those records to `sync.csv` by guest and tick.
  `sync_loss` requires a dropped original carrying the sync and a forwarded
  copy. `earlier_loss` means an earlier dropped sequence was the last
  missing part of the ordered stream through the batch end. `both` means
  the sync also needed a retry. The trace separates ordinary reordering,
  a later batch fragment and direct delivery.
- `wait_ms` measures the interval from forwarding the sync bytes until
  forwarding the last required sequence. These are relay timestamps.
  `dispatch_ms` includes the remaining path to the NGO handler.
  A nonempty `gap_ack_us` confirms the guest acknowledged the sync before
  that gap closed. In the guest's selective ACK, bit zero names `ack_high`
  and bit N names sequence `ack_high` minus N. The sync bits are set and
  the `release_seq` bit is clear. Even an ACK lost on the return path can
  supply this evidence.
- `load.json` → `delivery` separates message age over 250 ms (a reporting
  cutoff) from actual backward frames. NGO resets on clock error.

#### Queue 448 reused with the relay observer

Both mechanisms occurred. Of 957 paired syncs in three impaired runs,
76 took more than 250 ms from host enqueue to guest handling. **62 needed
their own retransmission and 14 waited behind an earlier loss.** All 14
blocked syncs were sent just once and had selective ACK evidence.
Their relay waits ranged from 169 to 302 ms. No paired sync was missing
a sequence mapping. These are new samples on the same queued player.
The previous packet-only captures cannot identify individual retransmits.

| Run | UDP drops / reorders | Paired | Peak age ms | Late own retry | Late earlier loss | Backward frames |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Impaired A | 552 / 1102 | 319 | 557 | 14 | 11 | 21 |
| Impaired B | 549 / 1156 | 319 | 568 | 27 | 0 | 23 |
| Impaired C | 561 / 1098 | 319 | 650 | 21 | 3 | 20 |
| Delay only | 0 / 1133 | 286 | 159 | 0 | 0 | 0 |
| Clean | 0 / 0 | 275 | 53 | 0 | 0 | 0 |

Two examples from A during the second draw illustrate the distinction.

- Guest 9, tick 660, sequence 80. The relay dropped attempt one and
  forwarded attempt two. NGO handled the sync at 344.038 ms, with a
  −278.118 ms correction.
- Guest 5, tick 630, sequence 73. The relay forwarded it once, 58.354 ms
  after enqueue. The guest acknowledged 73 with 72 missing. The first
  two copies of 72 were dropped. Its third copy closed the gap 230.028 ms
  after forwarding 73. NGO handled 73 another 7.295 ms later.

Of 64 backward frames, 52 followed sync retransmission and 11 followed
confirmed earlier loss. One small backward step (11.273 ms) followed
direct delivery in 83.882 ms. Only the local error crossed the reset
threshold in that case. These short simulated runs do not establish Steam
transport behavior or change the shipping delivery policy.

## Live guest clock and movement trial

Build the detached diagnostic above. Use the same executable for each
case, one at a time. Without `--drive-clock` the stationary load is unchanged.

    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock raw --impaired
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock smooth --impaired
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock smooth --delay-only
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock smooth

Each guest starts its estimate from NGO server time at the joined marker.
At each sample or movement send it advances toward the current NGO clock by
99–110% of its own elapsed Stopwatch time. It keeps that estimate through
both draws. Both modes collect both estimates. Only the selected timestamp
goes on the wire. The host clock, score, action requests, NGO synchronization
and shipping HUD are unchanged.

All eleven guests alternate forward and back every half second for six
seconds per draw via the normal Drive rate limiter. The detached builder
instruments both DriveRpc send sites and the host's actual Accept and
ValidInput result before the received sequence changes. It fails on source
drift at those sites. Host checks include a signed sequence advance and a
tick age from −6 to 15 inclusive. If two gates fail, sequence comes before
age. No probe sends extra acknowledgements or changes the host limits.

- In `load.json`, compare `clocks` with `drive.smooth` on identical frames.
  `smooth-N` holds one live server estimate in microseconds per clock row.
  `settled` starts one second after the first host frame of each phase.
- `drive.movement` lists both draws in order. Match `drive-N` sends to
  `drive-0` decisions by NGO client, draw and sequence. A send without a
  handler observation is `unobserved`, never a rejection. Absent reason
  counts are zero. `raw_over_15` and `smooth_over_15` compare both stored
  timestamps to the same handler tick, including sequence failures. These
  are age comparisons only. Use `stale` for actual age rejections.

### Queue 449 on Windows x64

Unity 6000.6.7f1, source 00476873b9985d1e30df62c875dae8649a598bd8
plus detached fixtures, snapshot 951688086b9359309bec51db4c024e0566473883.
Headless loopback with 11 humans, one bird, 74 neighbours and no speech.
All six sessions completed both results, privacy and cleanup checks with
zero connection retries. Loss and reordering depend on process scheduling
even with the same relay seed. Runs are separate trials.

| Timestamp and run | Drops / reorders | Handled / sent | Accepted | Stale by draw | Sequence | Unobserved | Max age ticks |
|---|---:|---:|---:|---:|---:|---:|---:|
| Raw A 1293d6623971 | 712 / 1609 | 3578 / 3785 | 3372 | 15 / 0 | 191 | 207 | 28 |
| Smooth A 3358896cf5f3 | 721 / 1658 | 3672 / 3846 | 3464 | 0 / 0 | 208 | 174 | 8 |
| Raw B 019a3b95ff05 | 721 / 1592 | 3629 / 3806 | 3427 | 0 / 16 | 186 | 177 | 20 |
| Smooth B 0aac18f34f3a | 736 / 1710 | 3643 / 3827 | 3430 | 0 / 0 | 213 | 184 | 7 |
| Smooth delay e94e28f28dd0 | 0 / 1654 | 3830 / 3830 | 3599 | 0 / 0 | 231 | 0 | 7 |
| Smooth clean 2b1a2f79bb70 | 0 / 0 | 3835 / 3835 | 3835 | 0 / 0 | 0 | 0 | 3 |

Across impaired runs the host rejected 31 of 7,207 handled raw inputs for
age and zero of 7,315 handled smoothed inputs for age. Sequence rejections
persisted. Two raw inputs failed both sequence and age. In the smooth runs
65 raw timestamps would have exceeded 15 ticks at the observed handler time.
The host accepted 62 of those inputs with their actual smoothed timestamps.
The other three failed sequence.

- Raw A, draw 1, peer 6, client 11. Sync tick 210 arrived after 782.714 ms
  and the guest clock went back 663.683 ms. Sequence 33 carried tick 208.
  After 99.6 ms the host handled it at tick 236 and rejected it at age 28.
  The simultaneous smooth estimate was 229.
- Smooth B, redraw, peer 6, client 9. Sync tick 630 arrived after 489.540 ms
  and the guest clock went back 378.786 ms. Sequence 37 carried tick 641
  instead of raw tick 629. The host accepted it at tick 647, age 6.

Peak aligned predicted deadline spread in ms, countdown / play per draw.

| Run | Raw draw 1 | Smooth draw 1 | Raw redraw | Smooth redraw |
|---|---:|---:|---:|---:|
| Raw A | 610 / 825 | 157 / 146 | 440 / 386 | 124 / 136 |
| Smooth A | 544 / 467 | 207 / 177 | 597 / 475 | 135 / 141 |
| Raw B | 457 / 396 | 322 / 138 | 624 / 569 | 133 / 145 |
| Smooth B | 380 / 385 | 177 / 154 | 431 / 572 | 142 / 137 |
| Delay | 173 / 138 | 201 / 137 | 143 / 143 | 143 / 140 |
| Clean | 144 / 112 | 142 / 111 | 64 / 83 | 60 / 60 |

Across 4,004 aligned impaired observations, raw exceeded 250 ms on 1,621
and smooth on 45. After one second the counts were 1,373 and 17 of 3,304.
All smooth misses came from peer 6 during Raw B's first countdown. It
started about 398 ms behind. NGO caught up before countdown but the 10%
catch-up cap left the estimate over target through 1.287 s. No smoothed
play or redraw observation exceeded target. Test initial synchronization
and reconnect separately before adopting a clock. The short, staged runs
do not establish sustained movement quality, Steam behavior or K acceptance.

## Faster initial guest synchronization

Use the detached build procedure above, then repeat the first command and
run the deliberate late start separately.

    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock fast --impaired
    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock fast --impaired --late-start

Both guest estimates start together. The original smoother advances at
99–110% of elapsed local time. The trial permits up to 200% forward speed
to catch up to NGO from join through the first second of the guest's first
countdown. It then uses 99–110% for the rest of the connection. The cutoff
splits the crossing frame and never restarts. Only the fast estimate stamps
DriveRpc in these runs. The optional late start subtracts 350 ms from both
initial estimates for process 1 only. NGO and the host remain unchanged.

- Compare `load.json` → `clocks`, `drive.smooth` and `drive.fast` on the same
  frames. The reader checks the initial offset, monotonic rate bounds and
  single acquisition window in `fast-N` through redraw. Guest movement
  rows record `fast_us` at send for checking the selected 30 Hz tick.
- `drive.after_join` compares just clock offsets despite different lobby or
  loading stages. Use the first host frame 1,000–1,030 ms after the last
  joined marker with all guest frames within 30 ms. Null means unverified.
- In each countdown and play phase, `first_after_second` shows the first
  aligned observation at or after 1,000 ms from the host phase start.
  `settled` reports all such observations through the usual cutoff.
  Compare aligned counts with `settled_host_frames` for sampling gaps.
  `last_over_ms` is the last observed exceedance anywhere in that phase.
  A successful fixture run can still miss a timing target.

### Queue 450 on Windows x64

Unity 6000.6.7f1, source bf31a0377f478d8ee2889ea16add7b8fab60a7be
plus detached fixtures, snapshot 30de2a2d4097fb2117d06d90ba9fdc08bb2c5217.
Five natural starts and one offset start, all impaired loopback, 11 humans,
one bird and 74 neighbours. Each completed both results, privacy and cleanup
checks with zero retries. All players exited. Times below are milliseconds.
Draw peaks combine countdown and play samples from one second into each
phase. Sequence counts are actual host rejections in draw order.

| Start and run | Drops / reorders | Fast at join + 1 s | Fast peaks by draw | Aligned / host | Handled / sent | Sequence by draw |
|---|---:|---:|---:|---:|---:|---:|
| A c30ce2599a3d | 722 / 1612 | unavailable | 213.5 / 152.1 | 828 / 828 | 3573 / 3758 | 78 / 120 |
| B 16b410635428 | 737 / 1781 | 120.9 | 144.9 / 134.8 | 797 / 805 | 3573 / 3748 | 101 / 97 |
| C 335623d3e3f2 | 721 / 1615 | 178.7 | 179.6 / 151.2 | 827 / 827 | 3575 / 3763 | 92 / 109 |
| D 88f948dc14e7 | 721 / 1641 | unavailable | 159.7 / 145.5 | 828 / 828 | 3602 / 3783 | 97 / 108 |
| E dc847c0e7450 | 723 / 1661 | 198.8 | 186.1 / 137.3 | 827 / 827 | 3620 / 3797 | 95 / 108 |
| Offset be6fc7d3eefb | 708 / 1652 | 192.6 | 181.1 / 148.9 | 811 / 815 | 3446 / 3632 | 68 / 105 |

**Natural starts.** Neither smoother exceeded 250 ms on any of 4,107
aligned observations after one second. Raw exceeded it on 1,566. No
acceleration restarted on redraw. The previous slow-start miss did not
recur naturally. Loading gaps prevented a join-window verdict in A and D.
Their first full samples were 210.4 ms at 1,038.5 ms and 165.4 ms at
1,099.0 ms respectively. Eight phase observations in B also lacked alignment.

**Deliberate offset.** Guest 1 already started about 502 ms behind the host
before the extra 350 ms. At 1,000.1 ms after the last join the old smoother
had 756.4 ms spread and fast had 192.6 ms. Of 811 aligned phase observations
after one second, 166 exceeded target with the old smoother and zero with
fast. Four host observations lacked alignment. In a separate offline replay
of queue 449 Raw B's original first countdown, applying both caps to the
recorded frame deltas and NGO estimates reduced the post-second peak from
277.5 to 155.9 ms and misses from 17 to zero of 114.

**Movement.** Across natural sessions the host accepted 16,938 of 17,943
handled inputs and rejected 1,005 for sequence. Another 906 sends had no
handler record. In the offset case it accepted 3,273 of 3,446, rejected
173 for sequence and had no record for 186 sends. Zero stale or future
rejections across both draws in all six sessions. At the observed handler
ticks 80 natural raw timestamps exceeded 15 ticks. Of those packets actually
sent with fast timestamps, 77 were accepted and three failed sequence.
No observed original smoothed timestamp exceeded 15 ticks in these runs.
There is no demonstrated incremental movement benefit over ordinary smoothing.

These are short headless diagnostics from before the production change.

## Production clock verification

Run the Edit Mode suite, Play Mode reconnect and lifecycle checks, and
regular player build from the committed checkout through the queue.

    python tools/unity_queue.py test --mode editmode --agent codex58
    python tools/unity_queue.py test --mode playmode --agent codex58 --filter "GuestClockSurvivesRedrawAndRestartsOnReconnect;RoundLifecycle"
    python tools/unity_queue.py build --agent codex58

Use the detached build procedure under phase 1 for the following checks.
Run the impaired case repeatedly, then repeat without impairment.

    python tools/steam_playtest/verify.py run "<exe>" --players 12 --load 1 --seed 58 --drive-clock production --impaired

In this mode the observer passes through the game's actual movement tick.
It reads the session clock used by PlazaMenu, including its sample time and
acquisition state. In `load.json`, `drive.fast` is this production trace.
The earlier `clocks` and `draws[].clock_ms` remain the raw NGO comparison.
The diagnostic `fast` mode uses a separate instance of the same GuestClock
starting at the all-peer check so `--late-start` can still inject its offset
without changing the game's connection clock.

### Production checks on Windows x64

Unity 6000.6.7f1. Requests 451–453 used a75b0919f95e65d4a405256f77b84a115a682fd7
and snapshot 4f279bff4d89a9f751d6343e64bc4879c58fd104. All 105 Edit Mode
tests passed. The new Play Mode test preserved the same guest clock across
two draws and acquired a new one after reconnect. Four round lifecycle
tests passed. The regular player built and ran headlessly for ten seconds
without logged exceptions. This startup check did not inspect the HUD.

One additional recovery test failed on its empty-score expectation at
`ScoredRecoveryTests.cs:207`. Request 455 reproduced the same failure on
unchanged main 6b9f163, snapshot d49151f18f0c59cec394bef4e3a7033a914088e9.
The human now receives an assigned errand card. The main branch fixed the expectation in #96.
The current branch includes that fix and the prop correction from #97.

Queue 454 used b1acc4d88ae9008d1e8d5b5f0f5cf127ddb4c1bd plus the detached
observers, snapshot 6ad097fd5147f461074d672301ec5ad650f3978c. The following
sessions used production stamps, two draws, 11 humans, one bird, 74 neighbours
and seed 58. All passed result, privacy and teardown checks without retries.
Spread peaks in ms include countdown and play from one second into each
phase. The join column is a separate measurement after the last joined marker.

| Run | Drops / reorders | Join + 1 s | Production peaks by draw | Raw NGO peak | Handled / sent | Sequence rejected |
|---|---:|---:|---:|---:|---:|---:|
| Impaired 68f5fb13386d | 711 / 1601 | unavailable | 157.1 / 143.4 | 799.4 | 3498 / 3676 | 185 |
| Impaired 77e181a2827b | 725 / 1605 | 174.1 | 162.5 / 136.9 | 498.2 | 3583 / 3759 | 193 |
| Impaired ef0688242f60 | 717 / 1616 | 175.2 | 164.7 / 208.2 | 502.2 | 3550 / 3744 | 187 |
| Clean 9ea78e666986 | 0 / 0 | 127.5 | 124.2 / 67.2 | 124.2 | 3808 / 3808 | 0 |

Across all 2,492 aligned impaired phase observations after one second,
production exceeded 250 ms zero times, original smoothing twice and raw
NGO 983 times. No host frame in that window lacked alignment. The first
impaired join lacked a complete sample within 30 ms of the one-second
mark. Its first complete sample at 1,035.1 ms measured 53.8 ms. Leave
the join check unverified for that session.

The host accepted 10,066 of 10,631 handled impaired movement requests.
All 565 rejections failed the sequence check. No stale or future timestamps
were rejected. Another 548 sends had no handler observation. The clean
control accepted all 3,808 requests. These short simulated tests leave
Steam, hardware, a visual HUD check and sustained K acceptance open.

Separate offset regression 7c9964323098 used `--drive-clock fast --impaired
--late-start` on queue 454. With 350 ms deliberately added to guest 1's
initial lag, GuestClock measured 185.3 ms at join + 1,019.8 ms compared
with 374.1 ms for ordinary smoothing. It stayed within target on all 831
aligned observations after one second. There were 203 sequence rejections
and no age rejections among 3,570 handled requests.

## Busy load and failed joins

Build the diagnostic as in phase 1, then run one load at a time. `--busy`
takes 1, 4 or 11 birds. Add `--impaired` for 35–85 ms of one-way delay, 5%
loss and reordering. The reports are in the printed directory, in
`busy.json` and `joins.json`.

    python tools/steam_playtest/verify.py run <player.exe> --players 12 --busy 4 --seed 58
    python tools/steam_playtest/verify.py run <player.exe> --joins

The host stages positions, roles and the end of the first draw. Dives, rack
visits, hits and speech go through the same RPCs as the real controls. A
neighbour takes the outfit that a change needs when nobody wears it. Both
checks exclude Steam, real microphones, rendering and menus.

### What a refused player sees

A refused player used to read "Disconnected from the host. You can rejoin from
the menu." in every case. The host now gives its reason.

| Join | Message |
|---|---|
| Full lobby | The lobby is full. |
| Countdown or play | A match is already running. Try again when it ends. |
| Closed Steam lobby or not a member | The lobby is closed. Ask the host for a new invite. |
| Another version, or the reason was lost | Could not join. The host may have left or has a different game version. |

NGO refuses another version without a reason, so that message stays general.
Packet loss can also lose the host's reason. This happened once in the two
impaired runs below, for the full lobby.

### Results on 1 January 2027

Queue 526, commit d850854, snapshot 78973745d3, seed 58, on one Ryzen 7
7800X3D with 32 GB. Both draws of every row passed with no retries and no
position difference after the first wave. With 1 bird, every change had a
kill inside its three seconds at the rack. With 4 birds, two of the three
changes in each draw did, with three or four kills at once. One change per
second draw was interrupted by a kill and left the rack free. With 11 birds
the only kill ends the draw, so no kill overlaps a change there.
Values are draw 1 / draw 2, in ms unless noted.

| Birds | Network | Bodies | Kills | Changes | Host Hz | Host step p95 | Longest tick gap | Host frame p99 | Worst guest frame p99 | PC busy before, % |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | clean | 84 / 84 | 3 / 11 | 3 / 2 | 30 / 30 | 2.58 / 2.127 | 78 / 48 | 21.2 / 19.5 | 21.1 / 19.3 | 92 |
| 1 | impaired | 84 / 84 | 3 / 11 | 3 / 2 | 30 / 29.99 | 2.169 / 2.224 | 41.8 / 43.8 | 19 / 19.7 | 18.6 / 20.1 | 91 |
| 4 | clean | 66 / 66 | 7 / 8 | 3 / 2 | 30 / 30 | 2.052 / 1.399 | 67.6 / 355.1 | 24.9 / 24.9 | 24.4 / 36.1 | 76 |
| 4 | impaired | 66 / 66 | 7 / 8 | 3 / 2 | 30 / 30 | 1.5 / 1.486 | 43.6 / 52.9 | 17 / 17.9 | 17.3 / 18.4 | 62 |
| 11 | clean | 35 / 35 | 0 / 1 | 3 / 3 | 30.01 / 30 | 1.569 / 1.571 | 505.5 / 111.8 | 64.6 / 50.7 | 89.1 / 54.5 | 100 |
| 11 | impaired | 35 / 35 | 0 / 1 | 3 / 3 | 30.01 / 29.99 | 1.464 / 1.161 | 103 / 79.4 | 45.5 / 32 | 52.6 / 39.8 | 100 |

Other programs kept the PC between 60% and 100% busy. The passes show that the
game stays correct under that load. Treat the timings as an upper bound and
do not use them to accept the 16.7 ms target.

Earlier runs stopped on staging mistakes in the new fixture and not on a
difference between players: birds that dived twice left earshot, and the
host gave up when no rack or outfit was free. One of two impaired 11-bird
runs on queue 526 failed this way, and the fixture now waits longer.

**Small crowds can block a change.** In that failed run the only human had 34
neighbours and about three per look. The last neighbour with the needed
outfit left during the change, and for the next 26 seconds nobody with that look could lend
one. The game answered with its ordinary "no outfit" refusal. The rule works
as written, but a lone human can lose a rack to chance.

Joins ran on queues 522 and 525, 12 seats plus one outsider, clean and
impaired. Every refusal ended offline with solo play working, in 0.12–0.48 s
clean and 0.41–6.94 s impaired. All seven cancelled joins left no seat behind, and the same
player joined afterwards. Queue 519 and 520, commit 6be5f59, passed 172 Edit
Mode and 158 Play Mode tests. Later commits change only the detached fixtures and documents.

Not covered: joins refused by Steam itself, such as a full Steam lobby, the
version in its lobby data, an invalid ID or a cancelled Steam request. Real
invitations, a second PC, real microphones and the soak also remain open.
