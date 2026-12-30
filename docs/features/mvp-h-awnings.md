# El mercado · Awnings on the round clock

[Gameplay #52](https://github.com/Kratso/DecGameJam/issues/52) · [Phase H](multiplayer-mvp.md#h-connect-cover-and-disguise) · [Claim and phase plan](https://github.com/Kratso/DecGameJam/issues/52#issuecomment-8156001330)

## Goal

Two viewers see the same four roofs deployed, get five seconds to react
and agree on the tick a gap opens. Give #53 a replayable rotation for a
separate review prefab. Only tests and a detached player drive these rules.

## Dependencies and shared assets

Use [D's host clock](mvp-d-round.md) and its existing 30 Hz draw. Keep the
[network decisions](../../NETWORKING.md). Use a separate public rotation
seed so nobody can infer private assignments. No shared Unity assets claimed.
No live binding, scene, prefab, package, settings, controls or protocol changes.

## Phase 1 — Rotate six awnings

Kratso with Codex owns `feature/52-1-awning-schedule`. Add isolated rules in
`Runtime/Multiplayer`, Edit Mode and Play Mode cases, a detached round check
under `tools/steam_playtest` and offline checks for the paired trace.

- Number the north row west to east 0–2 and the south row 3–5. Bit 0 is
  northwest. A set bit means the cloth blocks overhead sight and dives.
  The three positions for racks are 0, 2 and 4.
- Shuffle the six positions once. Deploy the first four, roll the other two.
  Every 600 host ticks retract the oldest deployed roof and extend the
  oldest rolled one. All six retract once before any repeats. Warn 150
  ticks ahead. Run eight swaps in 180 seconds. No warning or switch for
  the deadline. End and abort invalidate the draw.
- Sample the host clock before the sweep, then use that same cover for
  sight and rack decisions. Expose the first uncovered tick to the rack
  rules. Recover missed snapshots without replaying old cues.
- Test nonzero clock origins, the full crossing, skipped ticks, stale draws,
  all positions, real sight and swept dives using temporary blockers. Check
  two Windows players, duplicate delivery, missed messages and a fresh draw.

### Replay for #53

Use rotation seed **53** for the [sample crossing](multiplayer-mvp.md#one-round-in-el-mercado).
The opening mask is 57. Read the table in elapsed seconds from the first
playing tick. The last column is the new mask in decimal, applied in one
step at the exchange. Warning poses keep the old mask. Both stalls get
the same warning time.

| Warn | Exchange | Retract | Extend | Deployed mask |
| --- | --- | --- | --- | --- |
| 15 | 20 | 4 | 1 | 43 |
| 35 | 40 | 0 | 2 | 46 |
| 55 | 60 | 5 | 4 | 30 |
| 75 | 80 | 3 | 0 | 23 |
| 95 | 100 | 1 | 5 | 53 |
| 115 | 120 | 2 | 3 | 57 |
| 135 | 140 | 4 | 1 | 43 |
| 155 | 160 | 0 | 2 | 46 |

At 02:34 remaining, north-central (1) is covered. South-central (4)
stays covered from 01:42 through 01:39 while the adjacent roof moves.
For a refusal, seed **52** retracts 4 at 01:40. The rack has only two
seconds of cover at 01:42.

The host samples `RoundAwnings.TrySample` on the incoming step before
`RoundDives.Step`, then calls `CoveredUntil(stall)` on the settled step.
Use `Round` and `Version` together to identify a change. The opening
has version 0. Odd versions warn, even positive versions exchange.
`SwitchAt` is the absolute host tick for that pair. For a warning,
derive progress from the time remaining to that tick. `View.Apply`
restores the pose silently after a gap, on first receipt or on explicit
repair. Ignore older versions and other draws. Clear the view when the
round ends.

### Reviewer reproduction steps

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. With Unity 6000.6.7f1 use the [queue](../workflows/unity-queue.md).
   Run `python tools/unity_queue.py test --mode editmode --agent reviewer`,
   repeat with `playmode`, then `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Use `python tools/unity_queue.py wait <request> --json` for each request.
3. Run `python tools/steam_playtest/round_check.py build Builds/AwningReview`
   in a fresh directory. Wait for the detached build, then run
   `python tools/steam_playtest/round_check.py run "<queued exe>" --awnings`.
   Repeat with `--seed 5201` to change the packet loss pattern. The two
   rotation seeds stay fixed. Compare the views, warning and exchange
   ticks, masks and recovery. The guest gets a delayed warning and a
   replacement snapshot on the second draw. Rerun without `--awnings`
   and with `--errands` for the other round cases.

## Phase 2 — Reserve a rack and change clothes

Kratso with Codex owns `feature/52-2-rack-disguises` separately from main.
Use a cover query, placeholder outfits and a private use ledger. Check
the strict finish boundary, resets and lost sight. Combine the two heads
in a separate checkout for verification.

## Phase 3 — Clear moving canvas

[Kratso with Codex](https://github.com/Kratso/DecGameJam/issues/52#issuecomment-8168161565)
owns `feature/52-3-canvas-clearance`, a new host helper in Runtime/Multiplayer
and Play Mode fixtures. No shared Unity assets. Use the
[Team 2 handoff](https://github.com/Kratso/DecGameJam/pull/85) as a reference.
Leave live binding, authored rigs, visuals and committed dive simulation with
their owners.

- Establish the opening mask. After applying all six groups and syncing
  transforms, compare complete masks, including across skipped frames.
  Clear birds supported by retracting cloth or caught in extending cloth
  once. A duplicate tick or stale frame must leave them alone.
- Try nearby flight positions in stable bird order. Sweep against fixed
  solids and unchanged panels, check the destination against deployed
  cover, and respect other birds and reserved perches. Keep motor recovery
  and host attack time.
- [Retry blocked exits](https://github.com/Kratso/DecGameJam/issues/52#issuecomment-8168438303).
  Call `CanvasClearance.Apply(frame, hostTick)` after syncing each incoming
  host tick, even when the version stays the same. Leave trapped birds in
  place and report how many remain blocked. Retry only their affected
  stalls using current collisions and reservations. Stop after escape, loss
  of contact, a change to an ineligible mode or the end of the draw.
- [Test a single shared opening](https://github.com/Kratso/DecGameJam/issues/52#issuecomment-8168901087)
  with two blocked birds. Open the path at 601. The lower ID escapes first.
  Keep the second bird waiting through 602, free the exit at 603 and verify
  the second escape preserves motor recovery and the original attack deadline.
- Run the repository check and queue Play Mode in Unity 6000.6.7f1.
  Review `CanvasClearanceTests` with seed 53 at elapsed ticks 599 and 600.
  Check both cover directions, post obstruction, simultaneous birds,
  reservations, blocked escape and repair. Block all exits at 600 and 601,
  open a path before 602 and verify one escape without another cover swap.
  Inspect the resulting feet against the temporary colliders. Repeat on
  the real rig at integration.

## Phase 4 — Awnings and racks in live matches

Kratso with Claude owns `claude/project-thread-hzhqjm`, from main after #98.
It connects phases 1 to 3 and the [rack rules](mvp-h-disguises.md) to the
shipped match, ahead of the final visuals and prompts from #50 and #53. The
network protocol goes from 8 to 9. No scenes, prefabs, packages or settings
change.

Kratso decided on 30 December that two outfits per character are enough for
the MVP and that neighbours arrive in either one at random.

- The host picks a separate random seed for the awnings. Four are out from
  the countdown on. Cloth, collision, sight, dives and racks change on the
  same host tick, before that tick's dives. All six return between matches.
- Five bytes in each motion packet carry the complete awning state. A guest
  shows it in step with the delayed street, so a lost packet needs no resend.
- E at a covered rack walks the body to the rail and starts the three
  seconds. Neighbours use the same steps. Each character switches between
  its normal and spare outfit, and only while a neighbour wears a matching
  hat and jacket. `Outfits` holds the table from [the cast](painted-cast.md).
- The outfit travels as one flag in the public pose. The reason for a refusal
  and the used racks go only to that player.
- Players start in either outfit too. The prompts are placeholders for #53.

### Check the live awnings and racks

1. Run `python tools/unity_queue.py test --mode playmode --filter "LiveCover" --agent reviewer`
   and the Edit Mode filter `LiveCoverTests`, then both full suites, the
   Windows build and the paired checks from phases 1 and 2.
2. In a match, watch one awning warn for five seconds and close. Compare the
   two screens. Stand on it as a pigeon and dive across the change.
3. Change clothes at a covered rack. Try to move away, repeat at the same
   rack, use an open one and use one that a neighbour has taken.
4. Mark a shopper, then compare a change seen from the side with one hidden
   for more than three seconds.

## Phase 5 — Dives across a switch

Kratso with Claude owns `claude/project-thread-fsspbo`, from main after #99.
Play Mode tests on the shipped market and match, plus one fix in
`CanvasClearance`. No protocol or shared Unity assets.

- A dive is decided on the tick it reaches the cloth, not the tick of its
  release. The new cover applies before that tick's sweep.
- `LiveCoverDecidesADiveOnTheTickItMeetsTheCloth` releases a dive three, four
  and five ticks before the first switch of seed 53. It starts two and a half
  ticks above the cloth. Under the awning that rolls up only the last release
  gets through. Under the one that rolls out only the first does. The one in
  between is still inside the cloth when it closes and counts as a miss.
- That last bird used to stay stuck in the cloth. The dive sweep owns a bird
  until its dive ends, so the clearance of phase 3 skipped it. It now looks
  again on the next tick and moves a bird that is still inside to a clear
  side. The normal three seconds of recovery stay.
- `LiveCoverStopsOneDiveAndLetsTheNextThroughOnBothScreens` repeats both
  directions between a host and a guest on one PC. Both agree on the cover,
  the miss, the hit and the result.
- The gesture rehearsal test in `LiveGestureTests` now runs on frames of equal
  length, because a slow frame could fail it.

Run `python tools/unity_queue.py test --mode playmode --filter "LiveCover;LiveLocalGestures" --agent reviewer`.
Two PCs and live Steam remain for #52.

## Integration after the handoffs

After #49, #50, #51, #43 and #44, claim the scene with its named editor.
Bind actual cloth and rack anchors once, leave posts solid, and check a
bird displaced by moving canvas keeps its attack timer. Compare both
screens, presentation, hit timing and the sample crossing with Team 2.
