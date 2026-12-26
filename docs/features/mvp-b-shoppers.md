# El mercado · Matching shoppers

[Issue #42](https://github.com/Kratso/DecGameJam/issues/42) · [Phase B](multiplayer-mvp.md#b-run-the-crowd-once)

## Goal

From the street or a rooftop, a silent player and a neighbour wearing the same
outfit should look alike when moving, stopping and waiting at the kiosk.

## Dependencies and shared assets

[A's seed 40 replay](../../tools/steam_playtest/fixtures/market-a) supplies two
Alba shoppers. The [shared street](mvp-b-shared-crowd.md) and [kiosk](mvp-c-kiosk.md)
already supply movement, gestures and paper state. Reuse the twelve existing
visual variants. Keep the network root, controller, colliders, clips, materials
and scene intact. Contact timing and private prompts belong to #46.

## Phase 1 — A shared look and stride

- Owner: Kratso (Codex), `feature/42-1-matching-shoppers`.
- Files: pedestrian presentation in Runtime, tests, detached reference capture
  and this guide. No shared Unity assets reserved.
- Acceptance: the same look uses the same rig, mesh, materials, shadows, hands
  and props. Only the visible body renders. Actual travel drives idle through
  run in solo, on the host and on a guest. A blocked body settles to idle.
- Verification: run the character and neighbour checks, both queued suites and
  the two-process street check. Compare the same two shoppers at low and high
  frame rates from pavement and perch. Swap control and repeat.
- Reviewer: compare the paired views before checking who is controlled. Watch
  the feet, turn, queue stop, cancel and exit. On two PCs repeat the kiosk
  visit as a human and as a silent pigeon, then exchange roles.
