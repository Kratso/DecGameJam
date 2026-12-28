# El mercado · Shared pigeon marks

[Gameplay #51](https://github.com/Kratso/DecGameJam/issues/51) · [Phase F](multiplayer-mvp.md#f-make-pursuit-fair)

## Goal

Two pigeons can follow a suspect together. Once both lose sight, the marker
stays at the last visible spot for three seconds. A new arrival never inherits
the suspicion of a pedestrian who left.

## Dependencies and shared assets

The isolated [D simulation](mvp-d-round.md) supplies the host clock, roles,
life state, contact results and roof locks. Live work waits for #47 and #48.
Use the current street ID and generation. No dependency on the #49 branch.
Leave shared crowd files to the E owner until the ticket and replacement
handoff. No shared Unity assets reserved. No changes to the room, network
protocol, avatar, controls, motor, scene, prefabs, packages or settings.

## Phase 1 — Track a visible pedestrian in isolation

Kratso with Codex owns `feature/51-1-shared-marks`. Add internal host rules
under `Runtime/Multiplayer`, tests and a detached `tools/steam_playtest`
diagnostic. Only the tests and that diagnostic call the rules.

- Use the trusted roster, bird eye positions and pedestrian visits. Check
  the owner's own sight to select a visit. Never use a camera offset, a
  guest-supplied origin or a player flag to select the target. Reject stale
  requests, duplicates, invalid targets and new input through a menu.
- Give each bird one replaceable mark. Follow the visit if any bird sees
  it. A penalised bird may observe and mark during its ten-second roof lock.
  A blocked replacement must leave the previous mark intact.
- In the first completely hidden tick freeze the last visible point. Keep
  it for 90 host ticks at 30 Hz. Resume up to tick 89. At tick 90 discard
  the mark before checking visibility. Require a new selection thereafter.
  Clear the mark on death, departure or a changed generation. Clear all
  marks on abort, result or redraw.
- Give living pigeons only the marker slot, position and expiry. No player
  binding, visit key, character type or current hidden movement goes into
  a marker. A human gets no marks. Team 2 owns live and stale marker shapes.
- Test deterministic sightlines, the existing market canvas and a side view,
  both kinds of pedestrian, duplicate targets, the 11-bird draw and the
  boundaries above. Compare three Windows players under delay, loss and
  reordering. Rotate the human and both bird roles.

### Reproduce

1. Check out the PR head and run `python tools/check_repository.py` and
   `python -m unittest discover -s tools/tests`.
2. With Unity 6000.6.7f1 use the [queue](../workflows/unity-queue.md).
   Run `python tools/unity_queue.py test --mode editmode --agent reviewer`,
   repeat with `playmode`, then `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Use `python tools/unity_queue.py wait <request> --json` for each request.
3. Run `python tools/steam_playtest/verify.py build Builds/MarkReview` in a
   fresh directory. Wait for the detached build. Run
   `python tools/steam_playtest/verify.py run "<queued exe>" --marks --seed 51`.
   Compare the three logs and `marks.json`. Repeat with seed 5101 and run
   `--kiosk-dive --seed 47` for the scored kiosk regression.

## Phase 2 — Bind input and flight

After D, claim PigeonMotor, PlazaAvatar, the eye source and mark replication.
Connect zoom, middle click and the alternative key. Review actual selection
and cover with the camera owner. Exercise the 13 m ceiling, 9 m/s flight,
6 m perch reach, approach reservations and eleven roof returns. Verify the
second bird can still act after a penalty. Compare both views with #55.

## Phase 3 — Recover after a mistaken hit

After the #49 crowd handoff, claim the shared files for this phase. Release
the fallen neighbour's ticket, trigger the proposed 6 m scatter for 2–4 s
and reintroduce the replacement through normal traffic. Exercise simultaneous
hits, a moving crosser, obstacles, blocked exits, a recovered queue and
unlimited mistakes. Review both perspectives in a live draw before closing #51.
