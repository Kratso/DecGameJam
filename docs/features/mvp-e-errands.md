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

After D, the gameplay owner claims Walker, ErrandLine, ErrandProps gameplay
state and avatar input. Bind the real front ticket and contact data. Preserve
capacities of 4, 3, 2 and 3. Agree on the postbox contact with #50. Extend T3
to every stop with mixed queues, movement, death, a seven-second obstruction,
alternate exits and rejoining. Review both views for leftovers and privacy.

## Phase 3 — Maintain street traffic

The gameplay owner coordinates PlazaCrowd, routing and visit release with #51.
Exercise the starting-human population bands up to 74 neighbours, 30–45 s
rerolls, varied itineraries and concealed replacement through every street.
Repeat two-process checks after a death, disconnect and redraw. Review actual
queue recovery and matching looks on both screens before completing #49.
