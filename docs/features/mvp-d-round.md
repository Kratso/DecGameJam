# El mercado · A timed round and a rematch

[Gameplay #47](https://github.com/Kratso/DecGameJam/issues/47) · [MVP D](multiplayer-mvp.md#d-finish-a-short-match)

## Goal

Two friends get one verdict for a timed dive and can exchange roles in the same lobby.
For the first match a human must buy the paper and survive. The full errand list belongs to #49.

## Dependencies and shared assets

The isolated checks take simulated inputs from the host. Live integration needs #45. Its screens
are placeholders until #46 and #48.
Team 2 owns all interface, models, animation and sound. No shared Unity assets are reserved.
Coordinate changes to the room, avatars, controls and bird motor before integrating them.

## Phase 1 — Resolve a draw from host events

Kratso with Codex owns `feature/47-1-round-rules`. Add internal gameplay rules in
`Runtime/Multiplayer`, tests and an isolated two-process check in `tools/steam_playtest`.
Keep the shipped lobby and wire protocol unchanged. Only tests and the detached diagnostic
player call the new rules. The fixture supplies contacts and completed tasks.

- T1 checks all 2–12 player splits. Require ready members, invalidate readiness on a change,
  lock the roster on draw and shuffle privately. Support a default limit equal to the initial
  human count, a positive fixed limit and unlimited mistakes.
- Use the existing 30 Hz clock. Wait up to 20 seconds for loaded members, count down 3 seconds
  and play for 180. Controls and damage open together. A local menu stops new input while time runs.
- T2 checks the [four outcomes](multiplayer-mvp.md#how-to-award-exactly-one-result).
  Process a tick's contacts in stable attacker order before credit. Ignore the deadline tick,
  duplicates, stale draws and anything after a decision. A dead finisher cannot win.
- Record each accepted impact and the attacker's recovery deadline. Lock attacks for 2 seconds
  on a human, 3 on a miss and 10 on a neighbour. Count mistakes in unlimited mode too.
- T5 covers loading timeout, cancellation, departure, a frozen result and fresh reversed roles
  with old-round events rejected. Compare the host and guest traces for all four endings.

### Verification

Run the repository and offline tooling checks. Queue Edit Mode, Play Mode, a standard Windows x64
build and the detached diagnostic player through the [Unity queue](../workflows/unity-queue.md).
Check that only the owner receives their recap and that both processes report the same outcome.
Record tested commits, requests, trace examples and limitations in the draft.

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. Queue `python tools/unity_queue.py test --mode editmode --agent reviewer`, repeat with
   `playmode` and build with `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Wait for each request. Look for `RoundTests` and `RoundLifecycleTests`.
3. Use `python tools/steam_playtest/round_check.py build Builds/RoundReview` from the exact head.
   Wait with `python tools/unity_queue.py wait <request> --json`, then use
   `python tools/steam_playtest/round_check.py run "<queued exe>"`.
4. Compare the `ROUND` lines in host.log and guest.log in the printed directory.
   Each player should receive the same result and only their own role and recap.

The test pair uses NGO over loopback. The guest acknowledges each draw and sends one mock
intent. The host steps a synthetic clock. The kiosk deadline represents an already validated
service, so the first impact and credit can arrive together. A second bird striking the same
fallen body counts a miss and takes the ordinary three-second recovery in this phase.

| Draw | Bird | Limit | Expected outcome |
| --- | --- | --- | --- |
| 1 | Host | Starting humans | Last human down at +33 ticks, before simultaneous paper credit |
| 2 | Guest | One | One neighbour hit at +33 wins for humans |
| 3 | Host | Unlimited | One mistake and a surviving buyer. Humans win at +5400 |
| 4 | Guest | Unlimited | Miss and first credit at the exclusive deadline. Draw |

A dive key is the round, the attacking seat and its release sequence. The host derives
the seat from the sender. A recovery deadline is absolute. An owner recap includes no target
identifier. This diagnostic exchange has no listeners in the standard build.

## Phase 2 — Sweep a committed dive in isolation

Kratso with Codex owns `feature/47-2-dive-contacts`. Use the host round in
`Runtime/Multiplayer`, Play Mode fixtures and the detached two-player check.
Only tests and the diagnostic player supply dive requests and body motion in this phase.

- Validate the host pose, downward aim, range and perch clearance. Commit once and sweep
  the launch and straight flight at 18 m/s on the 30 Hz clock. Stop at the first contact.
- T4 covers static roof edges and ground, moving humans and layer 2 neighbours, initial
  overlaps and crowded queries. Ignore self, triggers, cosmetics and boundary helpers.
  Check a target moving out and a bystander crossing the path within a tick.
- Feed impacts to the round before credit. Test duplicate releases, simultaneous dives,
  attack and roof lock deadlines, interruption and stale events after a redraw.
- T5 uses the kiosk fixture to check life loss immediately before, on and after the
  paper transfer. Keep the fixture's tick subscription out of the shipped game.

### Host inputs and impact order

Create one [RoundDives](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/RoundDives.cs)
per draw. The host supplies the bird's feet, mode and original perch yaw. The only aim input
is a finite world point 1–40 m from the start of the straight leg, with a downward slope of
at least 0.17 m per metre of travel. The 1.8 m forward, 0.5 m upward perch leap comes first,
at the same speed. Reject a blocked launch and consume its sequence. After release the bird
continues along the committed direction for up to 40 m even if the intended target moves.

Give [DiveSweep](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/DiveSweep.cs) only solid
cover. Pass one pair of feet positions per current pedestrian visit on every active tick.
Use the same position twice for a new arrival. Never interpolate across a change of generation.
The host resolves relative capsule motion independently of the visible pose. Cover wins equal
distances, then the lower packed visit number wins. A body already down on a previous tick
cannot shield a surviving pedestrian. Simultaneous hits follow the phase 1 attacker order.
The host-only `ImpactResolved` notification carries the actual outcome before task credit.

### Verification

Repeat the verification above, including the paired traces. For a focused pass queue
`python tools/unity_queue.py test --mode playmode --filter Dive --agent reviewer`.
Check the market perches, ground, layer 2 neighbour and the kiosk's service ticks 32,
33 and 34. Only the last case should keep paper credit. The detached host flies a 20 m
line toward the buyer. A neighbour crosses it on draws 2 and 3. Cover stops draw 4.
All four contacts must resolve on tick 33 with the same verdicts and recaps as phase 1.

## Phase 3 — Recover on a free roof and clear the draw

Kratso with Codex owns `feature/47-3-roof-recovery`. Keep the host rules in
`Runtime/Multiplayer` and use the existing market perches from isolated tests.
Only the fixtures and detached round check drive the new mechanics.

- T2 checks the three recovery deadlines, menus, simultaneous mistakes, duplicate
  contacts and the first terminal hit. One penalty must leave other birds free to act.
- T4 returns each penalised bird to a distinct unoccupied slot, including at the
  11-pigeon split. Prevent takeoff, movement and attack for 300 host ticks.
- T5 clears reservations, active dives and subscriptions on departure, cancellation
  and result. Draw again with swapped roles and reject stale releases and completions.
  Exercise teardown with an actual kiosk ticket in the market fixture.

### Host rules

Start birds in draw order on the existing market slots. An approach reserves one slot.
Reject occupied spots and release failed approaches immediately. A blocked launch keeps
its place. A committed dive frees it. A nonterminal neighbour hit assigns the lowest
free slot in attacker order, even during a menu. [RoundRoofs](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/RoundRoofs.cs)
uses the existing host motor to settle there. Unlocking allows takeoff or another dive
but leaves the slot occupied until the bird departs. A terminal hit freezes the result
without moving the bird again.

The last impact reaches gameplay before the draw ends. The `Ended` callback runs once
and clears outstanding flights without waiting for another tick. Retain the completed
draw's recaps for the result. A new draw starts with fresh seats and reservations.

### Verification

Repeat the verification above. Look for `RoundTests`, `RoofRecovery`, `CancellingADive`
and `TenReversedDraws`. In the detached check the host trace must show
`ROUND roof 3 0 474 774` for the one nonterminal penalty. Each side must receive only
its own recap. Both processes must record one reset per draw before going on.
Live input, room, voice and network integration remain for the following phases.

## Phase 4 — Check cover, focus loss and kiosk impacts in isolation

Kratso with Codex owns `feature/47-4-gameplay-checks`. Add a host credit check to
the isolated `MatchRound`, Edit Mode and Play Mode tests and a two-player diagnostic
in `tools/steam_playtest`. Keep the market, live controls and shipped protocol unchanged.

- T4 checks a protected human under both canvas panels at each of the six stalls.
  Prove the same dive could reach the human if the panel were absent.
- T5 interrupts input during a committed dive. The buyer stops moving and remains
  vulnerable. The bird resolves the dive once. The host keeps time and no held
  aim or stale release survives the interruption.
- T6 compares a real kiosk visit with an impact before, on and after the transfer.
  Check both role assignments. Only a purchase completed before impact should count.

The host steps dives before the street services the queue. After the street tick,
use the buyer's actual completed task to call `TryCreditPaper`. It accepts a receipt
once for a living human in the current draw, after all contacts on that tick.
Advancing the host clock or ending the draw closes that tick to further receipts.

### Verification

Repeat the verification above. Look for `PaperRequiresAllContacts`,
`DiveStopsAtBothCanvasPanels`, both `FocusLoss` cases and the three `DiveOnTick`
tests. The focus tests call the same pause path as losing focus. They do not switch
OS windows. The canvas control omits one panel from the query without editing the map.

1. Run `python tools/steam_playtest/verify.py build Builds/KioskDiveReview` from the
   exact commit. Use a fresh directory. Wait for the shared queue request.
2. Run `python tools/steam_playtest/verify.py run "<queued exe>" --kiosk-dive --seed 47`.
   Repeat with `--kiosk --seed 45` for the original shared queue regression.
3. Compare the `KDR` lines in `0.log` and `1.log` and the generated `kiosk_dive.json`.
   Both players should see one service and the same visit disappear on impact.
   The bird gets one hit and a 60-tick recovery. Only the buyer sees a ticket and
   private credit. Neither player should retain a ticket after impact.

| Draws | Host bird | Guest bird | Service age at impact | Expected paper credit |
| --- | --- | --- | --- | --- |
| Before transfer | 1 | 2 | 32 | None |
| At transfer | 3 | 4 | 33 | None |
| After transfer | 5 | 6 | 34 | One grant at 33 |

This pair uses the real room, kiosk request, buyer and host clock over impaired loopback.
The host stages the approach and release against the buyer's capsule. Only the detached
player sends results over the diagnostic channel. Live input and the two-screen review
remain separate.

## Phase 5 — Play the round online with placeholder screens

Kratso with Claude owns `feature/47-5-live-match`. Kratso chose on 2026-12-28 to connect the
rules before the interface in #46 and #48 is ready. This phase changes the room, session,
street, avatar, bird motor and voice scripts, and adds plain screens to the existing
`PlazaMenu`. No scene, prefab, package or project setting changes. Protocol 6 cannot join 5.

- `PlazaRoom.StartMatch` needs every guest ready. Any change to the roster or rules clears
  readiness. The host sets the pigeons and the shared mistakes: one per starting human,
  1 to 99, or unlimited.
- [LiveRound](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/LiveRound.cs) runs on the host.
  `PlazaStreet` starts it when everybody has the street and their own body, then steps it once
  per network tick. Impacts resolve before anybody walks and before the paper is credited.
  The street stands still in the countdown and behind the result.
- The host's sweep moves a diving bird, so people see the path that counts. A neighbour hit
  returns the bird to a roof for 10 seconds. A human hit takes 2 seconds and a miss takes 3.
- Everybody receives the stage, the end of the clock, the mistakes and the result. Only its
  owner receives a player's paper, hits and misses.
- An opaque card hides the plaza until play starts, so nobody can study the frozen street for
  a player who has not settled in yet.
- A departure, cancellation or loading timeout returns to the lobby and says why. A finished
  result stays until the host returns, even if somebody leaves.
- `PlazaRoom.Draw` still gives random roles without a clock or score. Only the diagnostics and
  maps without a crowd use it.

The placeholder screens cover readiness, the two host settings, the role and countdown, the
clock and mistakes, both penalties, elimination and the result. Team 2 replaces them in #48
and #54. The full list from #49 replaced the single newspaper in
[phase 4 of E](mvp-e-errands.md#phase-4--play-the-full-list-in-live-matches).

### Verification

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. Queue `python tools/unity_queue.py test --mode playmode --filter Live --agent reviewer`,
   then both full test modes and the standard build.
3. Queue `python tools/steam_playtest/verify.py build Builds/MatchReview` from the exact commit
   and wait for it. Run `python tools/steam_playtest/verify.py run "<queued exe>" --match`.
4. Compare the `MATCH` lines in `0.log` and `1.log`. Add `--pictures` to open two windows and save
   each placeholder screen beside the logs.

| Draw | Bird | What happens | Expected result |
| --- | --- | --- | --- |
| 1 | Host | One neighbour hit of two allowed, then the guest visits all four stops | Living finisher at 180 s |
| 2 | Guest | The guest dives at the host by the kiosk | Last human down |
| 3 | Host | The host cancels during the countdown | Back in the lobby, no result |

The host stages positions and skips the quiet middle of draw 1. Readiness, countdown, inputs,
contacts, credit and results travel as in the game, with simulated delay and loss.

To play it, host a Steam lobby and invite a friend. The friend presses **Ready** and the host
presses **Start match**. Tab opens the menu, where the host can cancel.

## Phase 6 — Verify the playable rematch

Kratso with Codex owns automated preparation on `feature/47-6-scored-recovery`.
Use two local sessions in El mercado through #83's scored room. Drop a guest during play,
lose the host and withhold the guest's loading acknowledgement through the timeout.
Check the reason and absence of a winner, inspect actors, tickets and voice after cleanup,
and try old input and events on a fresh draw. Only new Play Mode tests and this plan change.
Run the repository check, offline tests and queued Play Mode tests (filter `ScoredRecovery`).

### Pending two-PC trial

Play complete matches between two PCs over Steam with real input and microphones. Exchange
roles, check that lobby mutes survive and that no body, task or ticket carries over. Review the
kiosk dive on both screens with Team 2 and record playtest feedback before expanding the rules.
