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

Kratso with Claude owns the isolated part on `feature/51-2-flight-perches`,
from main and independent of #75 to #81. Extend `RoundRoofs`, the host's
binding between a draw and its bird motors. Only tests call the new rules.
No shared Unity assets reserved and no input, protocol or camera changes.

- Offer the nearest free perch within 6 m and in sight, the lower slot on a
  tie. Requests are taken in host order. The loser is offered the next free
  perch. Hold the slot from the start of the approach. A repeated request, a
  dive during the approach or a blocked path must not lose or strand a slot.
  A departing bird keeps its perch blocked until its body has cleared it.
- Drive movement, perching and aim through the host clock. A bird on its
  penalty roof cannot move, take off, perch elsewhere or aim until tick 300,
  through a menu too. After a human or a miss only the aim waits. The other
  birds keep every control.
- A forced return drops the held direction, aim and stretched dive animation.
- Check the 13 m ceiling, within 1 cm, and 9 m/s flight at 30, 60 and 144
  frames per second. Long level flight must not creep above it.

To check it, run `python tools/unity_queue.py test --mode playmode --filter Flight --agent reviewer`,
then both full suites and a Windows build as in phase 1.

After D, claim PigeonMotor, PlazaAvatar, the eye source and mark replication.
Connect zoom, middle click and the alternative key. Review actual selection
and cover with the camera owner. Exercise the 13 m ceiling, 9 m/s flight,
6 m perch reach, approach reservations and eleven roof returns. Verify the
second bird can still act after a penalty. Compare both views with #55.

## Phase 3 — Recover after a mistaken hit

Kratso with Codex owns `feature/51-3-crowd-reactions`. The [traffic handoff](https://github.com/Kratso/DecGameJam/issues/49#issuecomment-8153638563)
leaves population and entrances to #49. Prepare this part ahead of live
input. Only tests and a detached player subscribe the host crowd to
`MatchRound`. Use the current visit ID and generation, and supply the
removal callback separately so the two branches can be reviewed from main.
No shared Unity assets, protocol, input, camera or presentation changes.

- Respond once to a resolved neighbour death. Free the ticket and retire
  the body through the host's street. Ignore a miss, human hit, stale visit
  or guided walker. A terminal hit removes its victim without starting a run.
- Try a 6 m radius and 60–120 host steps. Release nearby neighbours' tickets
  immediately, stop gestures and put away props. Leave player decisions alone.
  Keep the reaction private to the host. Observers see normal changes of pose
  and movement through the existing anonymous street records.
- Clear the reserved lane before using the market routes. If both sides
  are blocked, wait for a safe way out. Avoid people and scenery. Return
  to ordinary itineraries without restoring old tickets or replaying service.
- Check two simultaneous dives, independent bird recovery, a delayed
  replacement, clean redraw and a usable queue. Keep the two-screen review
  of real controls and final animation for integration after #47 and #48.

### Check the reaction

1. Repeat the repository, offline, queued Edit Mode, Play Mode and Windows
   checks above. Inspect the reaction tests for movement, queue recovery,
   elimination, timing and cancellation.
2. Run `python tools/steam_playtest/verify.py build Builds/ReactionReview`
   and wait for the queue. Run
   `python tools/steam_playtest/verify.py run "<queued exe>" --reactions --seed 51`.
   Compare the two players' street events and positions through removal,
   flight, refill and redraw. Repeat with the traffic branch applied to use
   the #49 removal callback in the same detached street fixture.

## Phase 4 — Share marks on the scored market street

Kratso with Codex owns `feature/51-4-scored-marks`. Add a host adapter and
Play Mode tests only. Use LiveRound after contact resolution, PlazaStreet
visits, the two pigeon head meshes and MarkSight against El Mercado.
Leave the detached transport check synthetic. No shared Unity assets.
Live input, zoom and rendering stay with the camera handoff.

- Mark the host human from two pigeon bodies. Move one above a canvas,
  then both. Check both private views and the empty human view. Move the
  human behind cover for 90 ticks. Compare reacquisition on ticks 89 and
  90 and require a new selection after expiry.
- Check neighbour and human deaths, generation reuse and a clean redraw.
  Do not consume the dive sampler's previous positions.
- Repeat the repository and Python checks in phase 1. Queue Play Mode
  filtered to ScoredMark for the fixture or run both full suites and the
  Windows build. Inspect both bird views at the visibility boundaries.

### Phase 4 extension — Three Windows players

Kratso with Codex continues on the same branch and draft #88. Extend the
opt-in `--marks` diagnostic after the synthetic regression. Install the same
ScoredMarks adapter only in the detached build. No shared Unity assets,
shipped input, zoom or presentation changes.

- Rotate three clients through the two perches and the human seat over three
  scored draws. Use the actual ready gate, countdown, canvas, pigeon heads,
  street and scored contacts. Stage the host poses and control the host
  steps for repeatable 89/90 tick boundaries and a copied generation change.
- Compare each private trace to the staged geometry, including the empty
  human view, hidden movement, expiry, fresh selection, deaths and redraw.
  Fail on missing evidence or a wrong recipient even if both birds agree.
- Run the phase 1 repository and offline checks, then build with
  `python tools/steam_playtest/verify.py build Builds/MarkNetworkReview`.
  Collect the queue result and run the phase 1 `--marks` commands on that
  executable with seeds 51 and 5101. Inspect marks.json and all three logs
  for role rotation, scored outcomes, packet drops and reordering.

## Phase 5 — Mark and zoom in live matches

Kratso with Claude owns `claude/project-thread-nx9dat`, from main after #89,
#96 and #97. Flight, roof penalties and crowd reactions already run in the
live round. This phase connects the marks of phases 1 and 4 to it and adds
the missing controls. The network protocol goes from 7 to 8. No scenes,
prefabs, packages or settings change.

- `ScoredMarks` moves from the tests into the game. The host samples it once
  per tick, after contacts and walking, and sends the result to living
  pigeons only. The message holds a slot, a position and the ticks left. It
  goes out every tick, so a lost packet cannot leave an old mark up. A guest
  shows it in step with the delayed street.
- Middle click or Q marks the pedestrian in the middle of the view. The
  player's computer skips anybody the bird cannot see. The host repeats the
  check from its own copy of the eyes and rejects late or repeated requests.
  A bird on its penalty roof can still watch and mark.
- Hold right mouse to narrow the view from 60 to 24 degrees, solo as well.
  The mouse slows down with it. Zoom changes neither sight nor aim.
- Placeholder markers use a filled arrow for a live target and an empty
  square with a countdown for a last-seen spot. #55 owns the final shapes,
  effects and zoom feel. It can read `PlazaStreet.Marks`.

### Check the live pursuit

1. Run `python tools/unity_queue.py test --mode playmode --filter "LivePursuit;ScoredMark" --agent reviewer`,
   then both full suites, the Windows build and the phase 1 `--marks` commands.
2. In a match with two pigeons, mark a neighbour and a human. Check that both
   pigeons see the same arrow and the human sees nothing. Fly behind a roof
   with both, compare the last-seen square, then return before and after
   three seconds.
3. Hit a neighbour. From the penalty roof, zoom and mark without being able
   to move, take off or dive.
