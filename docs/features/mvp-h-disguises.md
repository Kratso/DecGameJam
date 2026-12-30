# El mercado · A three-second disguise

[Gameplay #52](https://github.com/Kratso/DecGameJam/issues/52) · [Phase H](multiplayer-mvp.md#h-connect-cover-and-disguise) · [Claim and phase plan](https://github.com/Kratso/DecGameJam/issues/52#issuecomment-8156001330)

## Goal

A shopper can copy a compatible neighbour's jacket and hat under cover.
A bystander sees the same attempt from a neighbour or a player. Only the
shopper learns why a change failed or which racks they have used.

## Dependencies and shared assets

Use [D's host clock](mvp-d-round.md), [F's sight rules](mvp-f-pursuit.md)
and [the existing host model](../../NETWORKING.md). Use simulated visits,
host observations and outfit IDs pending #44. Only tests and a detached
player opt in. No shared Unity assets claimed. Leave the live network,
controllers, art, camera, UI, scene, prefabs, packages and settings alone.

## Phase 1 — Supply a cover deadline

The separate `feature/52-1-awning-schedule` branch numbers each row west to
east, north first. The host supplies the exclusive end tick of current cover
at a stall. Return zero for an uncovered stall. A test schedule can supply
the same query while this branch is reviewed independently from main.

## Phase 2 — Reserve and change in isolation

Kratso with Codex owns `feature/52-2-rack-disguises`. Add isolated rules in
`Runtime/Multiplayer`, Edit Mode and Play Mode cases, a detached check
under `tools/steam_playtest` and offline checks for the paired trace.

- Offer northwest (0), northeast (2) and south-central (4). Validate the
  round, visit with generation, player or neighbour, life, access and
  current cover on the host. One user per rack, one rack per shopper.
- Reserve a compatible present neighbour's different hat and jacket as
  a pair. Keep the same body, visit, hit volume, gait, tasks and marks.
  Stow props during the attempt. A neighbour can make the same gesture.
- Require 90 uninterrupted host ticks and finish strictly before exposure.
  Check 3.1, 3.0 and 2.9 seconds left. Process impacts before completion.
  Cancel privately on movement, death, lost access, missing observations,
  lost cover or loss of the last matching outfit. Charge only a success.
- Remember each human's successful racks for the draw. Reject duplicates,
  stale packets and replay. Reset on end, departure or redraw. Compare the
  public state and private outcomes under loss, including a missed update.
- Use real mark tracking to check a side observer, full sight loss, expiry
  and a fresh visit. Recheck against the real rotation in a separate checkout.

### Replay for #53

The paired clothes in this example are placeholder hat and jacket IDs.
Treat the street visit as opaque. Drive the gesture from `Stall` and
`Since` in the current pose, using the draw's 30 Hz host clock. A
nonnegative stall stows the props. Keep the original clothes until the
completion pose arrives. Apply the pair together, keeping the same actor.

| Elapsed ticks | Public state of both shoppers | Version | Clothes |
| --- | --- | --- | --- |
| 0 | Visible at rest | 0 | 1 and 2 |
| 1 | Begin changing at stalls 4 and 0 | 1 | 1 and 2 |
| 2 | Both move, return to rest | 2 | 1 and 2 |
| 3 | Both start again | 3 | 1 and 2 |
| 92 | Still changing | 3 | 1 and 2 |
| 93 | Both finish | 4 | 3 and 4 |
| 94 | Restore any missed state without a second gesture | 4 | 3 and 4 |

For a new visit or draw, bind a fresh `DisguisePose.View`. Use the first
pose or a repair to update the visible state silently. Do not start
another sound for a duplicate or an older version. The three detached
players rotate observer, customer and rival each draw. Each sees the
two poses. The observer misses the completion and receives the repair.
Only the customer gets the use mask. The rival gets their own refusal.

### Host handoff

1. After `MatchRound.Step` has resolved every impact, supply one `Observe`
   sample of the current street. Include each live visit once, with its
   host-only owner or no owner for a neighbour. Supply a stall only while
   in reach, unobstructed and available. Use a matching fit code for
   interchangeable sets pending #44.
2. Call `Begin` in host arrival order, with the authenticated seat and
   current visit, or no seat for a neighbour. Use an increasing action
   number per seat or NPC visit for the draw. Only the host chooses a
   different matching pair. Lowest eligible visit breaks ties. Another
   neighbour in the same pair can keep it available if the first leaves.
   Simultaneous finishes check the same post-impact wardrobe before
   applying any of the new pairs.
3. Pass `RoundAwnings.CoveredUntil` from [the rotation branch](https://github.com/Kratso/DecGameJam/pull/77)
   as the host cover query when testing both changes. Publish only the
   anonymous pose. Return refusals, later outcomes and use history to
   the authenticated owner. Bits 0, 1 and 2 correspond to stalls 0, 2 and 4.

### Reviewer reproduction steps

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. With Unity 6000.6.7f1 use the [queue](../workflows/unity-queue.md).
   Run `python tools/unity_queue.py test --mode editmode --agent reviewer`,
   repeat with `playmode`, then `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Use `python tools/unity_queue.py wait <request> --json` for each request.
3. Run `python tools/steam_playtest/verify.py build Builds/DisguiseReview`
   in a fresh directory. Wait for the detached build, then run
   `python tools/steam_playtest/verify.py run "<queued exe>" --disguises --seed 52`.
   Repeat with `--seed 5202`. Compare public visits and looks, private
   receipts, resync and redraw. Rerun with `--marks --seed 51` in place
   of the disguise option to check the original mark cases.

## Live matches

Phase 4 of the [awning plan](mvp-h-awnings.md#phase-4--awnings-and-racks-in-live-matches)
connects these rules to the shipped match, with two outfits per character.

## Integration after the handoffs

After #49, #50, #51, #43 and #44, claim the scene with its named editor.
Use the final reach and approach data, rig compatibility table, garment
meshes, prop sockets and prompts. Check both roles against the live
wardrobe and stalls with Team 2. Keep #52 open through that review.
