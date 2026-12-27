# El mercado · Shared crowd and the street errand

26 December 2026 · Mechanics and gameplay · [#41](https://github.com/Kratso/DecGameJam/issues/41), with one errand from [#49](https://github.com/Kratso/DecGameJam/issues/49) · [MVP B](multiplayer-mvp.md#b-run-the-crowd-once)

## Goal

Everybody online sees the same pedestrians, and only you know which one you are. A human can leave
the plaza by a street and come back by another. The trip is on their private errand list. Pedestrians who walk
in are no longer certain to be neighbours.

Out of scope: buying, posting, feeding and browsing as a player, dive hits, scoring and changing clothes.

## What a player sees

- The plaza behind the lobby menu is empty. A draw fills it with 20 neighbours plus four per starting
  human, and up to ten more. It then rises and falls as before.
- Humans look like one of the twelve neighbours, begin at random places in the plaza and cannot jump
  online. The map's own human starts are kept clear of neighbours, so standing there would give a human away.
- A human's list appears at the top left of their own screen. It holds **Leave and come back** and
  [buying a newspaper](mvp-c-kiosk.md). #49 adds the other stops.
- In a street opening, **E** walks the body out behind the facade. Five to ten seconds later it returns by
  another street and the player regains control inside. Nobody can hear or speak to them while they are away.
- If another player can see the exit, the body turns round and the trip does not count. Try again
  after three seconds. A completed trip can be repeated after 45 seconds, without a second credit.
- Solo play keeps its own crowd, controls and jump.

## How it works

| Part | Responsibility |
| --- | --- |
| [PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs) | The simulation. It runs in solo play and on the host. `LeadOut` and `LeadIn` walk a player's body with the neighbours' own code. |
| [PlazaStreet](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaStreet.cs) | On the host, gives every visible body a public ID and sends it. On a guest, receives. |
| [PublicBody](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PublicBody.cs) | All that is public about a pedestrian. There is no field for its controller. |
| [StreetView](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/StreetView.cs) | A guest's copy, shown 100 ms late. It has no plans, queues or random choices. |
| [PlazaAvatar](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs) | Input, motor, errand list and trip. A human's object exists only on the host and for that player. |

[NETWORKING.md](../../NETWORKING.md#the-shared-street) describes the messages.

Phase 1 published at 30 Hz and simulated once per frame. Phase 2 moves online pedestrian gameplay
onto the network tick. The full population stays in regular matches. Only the T6 test uses eight neighbours.

## Dependencies and shared assets

The branch builds on the baseline in #40. No scene, prefab, package or project settings file changes.
#45 extends `Walker`, `ErrandLine` and `PlazaAvatar`, so it should start after this merges.

## Phase 1 — One street for everybody

- Owner: Kratso with Claude, on `feature/40-1-market-baseline` in [#63](https://github.com/Kratso/DecGameJam/pull/63)
- Acceptance criteria:
  - Every player shows the same IDs, looks, poses and positions with delay and packet loss.
  - A guest has no object, owner, count or label for another human.
  - A departure, a new draw or a new host leaves no old pedestrian behind.
  - A trip counts once, only after the return, and the body has a new public ID.
- Automated verification: the [group check](steam-multiplayer.md#simulate-a-group-without-steam). It stops time on the
  host at each checkpoint and compares every pedestrian on every player. One human makes the trip.
  Edit Mode covers the records, IDs and stale rounds. Play Mode covers a whole trip on one host.
- Results: see [#63](https://github.com/Kratso/DecGameJam/pull/63) for the tested commit and requests.

### Reviewer steps

1. Start the regular build on two PCs and draw with one human and one pigeon. Point at the same three
   pedestrians on both screens and compare looks, queues and papers.
2. As the human, walk into a street opening and press E with the pigeon far away. Check the countdown,
   the return by another street and the credit. The pigeon should see nothing that marks the arrival.
3. Repeat with the pigeon hovering in that street. The body should turn back without a credit.
4. As the pigeon, try to pick out a silent human by looks, gait, shadow, camera or sound alone.
5. End the round, draw again, then leave and host again. Look for leftover pedestrians.

## Phase 2 — Start together and advance on host ticks

Kratso with Codex owns `feature/41-2-host-ticks` for [#41](https://github.com/Kratso/DecGameJam/issues/41).
Start from #40 and phase 1 on main. No shared Unity assets. Leave appearance, animation, audio and
interface work with Team 2. #45 owns the service deadline and ticket rules.

- Step online walkers, guided trips and human movement together once per 30 Hz host tick.
  Keep the independent solo update and give guests no simulation.
- Hold all controls until every guest has a complete baseline and its own binding. Aborting must
  discard pending acknowledgements, old bodies, input and tick handlers.
- Update the wire version. Stamp actions and reject stale rounds, reused generations, duplicate
  requests and invalid inputs. Repair state without replaying a gesture. Use the same public
  records and cadence for every pedestrian.
- Run the repository check, Edit Mode and Play Mode through the queue, then a queued Windows
  diagnostic build. Run T6 with a street player and a perched bird, eight neighbours, repeated
  looks and impaired transport. Compare event IDs and snapshots after replacement, abort twice,
  start again and enter solo. Repeat a normal population draw with the existing group check.

Review the two process traces together. Check the bird's public fields and avatar set, compare
the restored ID, generation and pose on both sides, then check the solo crowd and local controls.
The separate two-PC Steam and appearance checks still need human testers.

## Known limits

- The host's own computer knows who everybody is. A modified host could show it. This MVP trusts friends.
- The host tests whether an exit is seen from each player's body, in all directions. A third-person camera can
  look slightly further round a corner.
- A human can only queue and read at the kiosk so far, so a patient pigeon can still tell. #49 closes that gap.
- Speech still gives away a position. That is intended.
