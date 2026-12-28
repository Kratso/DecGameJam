# El mercado · Three private errands

[Gameplay #49](https://github.com/Kratso/DecGameJam/issues/49) · [Phase E](multiplayer-mvp.md#e-open-all-four-destinations)

## Goal

A human can finish any three assigned errands in any order. Another shopper
can copy the same actions without learning which visits counted. Only a
living finisher at the end of the clock can win on time.

## Dependencies and shared assets

The [street decision](https://github.com/Kratso/DecGameJam/issues/49#issuecomment-8101395332)
and [current design](multiplayer-mvp.md#human-movement-and-errands) give five
choices, including the street trip. This supersedes the original four-choice
checklist. There are ten possible lists.

Live work waits for #47 and #48. [D](mvp-d-round.md) keeps its paper-only
rule. No shared Unity assets reserved. The scene, station geometry, network
messages, controls, animation and UI stay unchanged. Team 2 owns the contact
poses and private prompts. Coordinate the shared crowd code with #51 before
integrating stations or replacing pedestrians.

## Phase 1 — Deal and score in isolation

Kratso with Codex owns `feature/49-1-private-errands`. Use the host simulation
in `Runtime/Multiplayer`, Edit Mode and Play Mode tests and a detached
`tools/steam_playtest` diagnostic. Only tests and that diagnostic opt in.
Use a private source of randomness separate from the public street replay.

- During loading, deal each human three distinct choices once. Birds have
  no card. Return a copy of the assigned and completed sets only to the owner.
- Start at the first valid service tick. The host supplies a new action number
  per shopper and checks the ticket, pose and alignment. Test these inputs
  with simulated visits. Never accept a client claim of task completion.
- The newspaper transfers at +33 ticks. For the postbox use the first tick
  at or beyond 76% of the current 1.8 s clip, +42, pending #50. Feeding starts
  seated and takes 150 continuous ticks. Browsing takes 120 facing the window.
  Looking around with the camera alone does not interrupt it. A street trip
  requires an unseen departure and a confirmed return inside after at least
  five seconds. A watched turn-back earns nothing.
- Apply impacts before service. Reject stale actions, skipped alignment,
  interrupted visits and the deadline itself. Preserve earned progress.
  Repeats and decoys finish just like assigned actions. Only private progress
  can change, once per assignment. Keep the clock running after the third.
- Exercise all 66 legal team splits, all ten lists in all six orders, role
  swaps and clean resets. Compare the same public visits and different
  owner receipts from two local players.

### Reproduce

1. From the PR head, run `python tools/check_repository.py` and
   `python -m unittest discover -s tools/tests`.
2. With Unity 6000.6.7f1 use the [queue](../workflows/unity-queue.md).
   Run `python tools/unity_queue.py test --mode editmode --agent reviewer`,
   repeat with `playmode`, then `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Use `python tools/unity_queue.py wait <request> --json` for each request.
3. Run `python tools/steam_playtest/round_check.py build Builds/ErrandReview`
   in a fresh directory. Wait for the detached build. Run
   `python tools/steam_playtest/round_check.py run "<queued exe>" --errands`
   and repeat without `--errands` for the four original endings. Inspect
   both logs for matching visits, private grants and a reset between draws.

## Phase 2 — Serve at the four stops

Kratso with Codex owns the [isolated queue work](https://github.com/Kratso/DecGameJam/issues/49#issuecomment-8159496297)
on `feature/49-2-mixed-queues`. Use the host simulation, the actual market
lines, walkers and player bodies, tests and a detached Windows check. Only
the fixtures call the new entry point. Keep the live kiosk request, solo
play, input bindings, protocol and Team 2 presentation intact. No shared
assets reserved. This phase builds from main independently of #75 and #76.

- Use the actual host seat, draw, controller, visible shopper and next
  ticket. Check identity, current position, reach, blockers, queue order,
  duplicate requests and capacities of 4, 3, 2 and 3 including service.
- Sample the front ticket after host impacts. Start at the aligned gesture,
  seated at the bench. Use the phase 1 clock for the provisional contact
  times. Waiting, approach and exit never count. Turning the camera alone
  cannot cancel browsing. A repeated or unassigned visit looks identical
  to an assigned one. Keep progress in the owner's card.
- Try movement, lost alignment, death, disconnect, reset and restart.
  Drop unearned progress. Preserve completed visits. Release seats,
  gestures and tickets, try the other exit and recover after a seven-second
  obstruction. Confirm the next customer can continue.

### Reproduce the mixed queues

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. With Unity 6000.6.7f1 run `python tools/unity_queue.py test --mode playmode --filter MixedQueue --agent reviewer`.
   Repeat without the filter and in Edit Mode. Request a regular Windows
   player with `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Collect each request with `python tools/unity_queue.py wait <request> --json`.
3. From the committed checkout run `python tools/steam_playtest/verify.py build Builds/MixedPair`.
   Wait for the request as above, then use the returned executable with
   `python tools/steam_playtest/verify.py run "<exe>" --mixed --seed 49`.
   Under delay, loss and reordering both players should see ten pairs of
   gestures on identical ticks. Swap roles on the second draw. Only the
   owner sees a ticket. The host checks both cards, including a decoy and
   a repeat. Confirm the standard build starts without the diagnostic.

After D, agree on the final postbox contact with #50, bind live E input,
owner prompts and the actual contact events. Review both perspectives
with Team 2 before closing #49.

## Phase 3 — Maintain street traffic

The gameplay owner coordinates PlazaCrowd, routing and visit release with #51.
Exercise the starting-human population bands up to 74 neighbours, 30–45 s
rerolls, varied itineraries and concealed replacement through every street.
Repeat two-process checks after a death, disconnect and redraw. Review actual
queue recovery and matching looks on both screens before completing #49.
