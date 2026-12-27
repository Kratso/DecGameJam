# El mercado · Queue at the kiosk and buy a paper

26 December 2026 · Mechanics and gameplay · [#45](https://github.com/Kratso/DecGameJam/issues/45) · [MVP C](multiplayer-mvp.md#c-share-the-kiosk)

## Goal

A player queues between two neighbours at the kiosk, takes a newspaper and leaves. Everybody sees an
ordinary shopper. Only the player learns that the purchase counted.

Out of scope: the other three stops as player errands (#49), hits and death (#47), and the final prompts,
hand contact and sounds (#46).

## Rules

- **Join.** Press E within 1.5 m of the place behind the last customer, or of the counter when nobody waits. Four
  people fit, counting the one being served. The keys held at that moment do not count as moving.
- **Wait.** The body moves up, idles and takes its turn by itself, at a neighbour's pace.
- **Leave.** Moving gives up the place at once. Control returns when the body stands still, about 0.2 seconds later.
- **Paper.** It reaches the hand 1.1 seconds (33 network ticks) after the purchase begins. Moving away before then
  earns nothing. From then on the errand is done and stays done.
- **Afterwards.** The body steps clear of the counter by itself and the player regains control. The paper stays in the
  hand for ten seconds. E opens it for 4 to 8 seconds, like a neighbour. Moving puts it away.
- **Again.** Another purchase looks the same and changes nothing. A request sent twice takes one place.
- A neighbour walks up from the entrance after taking its place. The end of the line is behind that neighbour.
- Whoever cannot move up for six seconds gives up their place. At the counter a customer tries either
  exit and waits through brief obstructions. If both remain blocked for six seconds, the player
  gets control back with any earned paper and a neighbour looks for a wider gap.
- Solo play has no player errands.

| Private refusal | When |
| --- | --- |
| Line full | Four people are in line |
| Move to the back of the line | Beside or ahead of the last customer, or too far behind them |
| Step up to the counter | Nobody waits and the player is too far back |
| Somebody or something is in the way | Scenery blocks the step into place, or the line did not move |
| Find a clear spot to read | In the line's way or too close to a wall |
| Already queued | A fresh join request while holding a ticket. An identical packet is ignored |

## How it works

The host turns the player's body into a `Walker` for the length of the visit. It uses the same line, steps,
pauses, clip and exits as the neighbours. `PlazaAvatar.Interact` decides what E does and `Attend` follows the visit.
`ErrandLine` keeps one order for everybody. The player's own computer receives `Visit` (ticket, step, place, refusal and paper)
and the errand list. Nobody else does.

The host checks the route into the reserved lane with a capsule cast. It checks the current ticket
and distance again before advancing the line. An interaction names the intended activity, so an old
kiosk request cannot start reading or take a street exit. Only the host can end a life with
`PlazaAvatar.EndLife()`. The hook releases a ticket immediately and preserves any earned credit.

### For UI (#46)

| Need | Where |
| --- | --- |
| Public line | `PublicBody.KioskPlace` runs from 1 at the counter to 4 at the rear. Zero means outside the line |
| Public start of a purchase | A Change message with a new gesture count and gesture 0. Round, ID, generation and `ActionTick` identify the purchase |
| Paper in the hand | `ActionTick + PublicBody.PaperTicks` (33 ticks). The host checks the front ticket before granting it. Edit Mode compares this deadline with `ErrandProps.PaperContact` |
| Public cancellation | A Change message with gesture 255. The clip blends to `Ground` in 0.15 s |
| Folded and open paper | The Carrying and Reading flags. They are the same for neighbours and players |
| Private queue place, refusal and progress | `PlazaAvatar.AtStop`, `ToDo` and `Done` on the owner |

The texts in `PlazaMenu.Situation` are placeholders. UI owns their final form.

## Dependencies and shared assets

Builds on the [shared crowd](mvp-b-shared-crowd.md) and its host clock in [#66](https://github.com/Kratso/DecGameJam/pull/66).
No scene, prefab, package or project settings file changes. #41 and #42 must be accepted before integration.

## Phase 1 — One line for everybody

- Owner: Kratso with Claude, on `feature/45-1-kiosk-queue`
- Acceptance criteria: those of [#45](https://github.com/Kratso/DecGameJam/issues/45), except release on death, which arrives with #47
- Automated verification: Play Mode covers a full line, a wrong end, a double request, cancelling before and after the paper,
  reading, and a second purchase. The [group check](steam-multiplayer.md#simulate-a-group-without-steam) has one player give up at
  the counter and then buy. Every other player must see the same clip and paper, and the same street afterwards.
- Results: on the pull request

### Reviewer steps

1. Draw one human and one pigeon on two PCs. As the human, press E at the end of the kiosk line and wait with your hands off the
   keys. The pigeon should be unable to tell you from the other customers.
2. Move away just after the purchase starts. No credit, no paper, and the next customer steps up.
3. Queue again and take the paper. Check the errand, read, then buy a second one.
4. Try to join from the front, from the side and with four people waiting.

## Phase 2 — Enforce the contact tick and release every ticket

Kratso with Codex owns `feature/45-2-host-contact` for [#45](https://github.com/Kratso/DecGameJam/issues/45).
The first mixed line works in #64. Allow another 1–2 person-days for gameplay rules and regression checks.
Team 2 owns prompts, models, the hand socket, animations and sound.

- Use the same four places and first-come order for walkers and people. Check the owner, round, life,
  ticket, actual position and path. Give only the player the refusal, place and progress.
- Apply one paper transfer on host tick 33 after service starts. A movement or loss of eligibility
  before contact cancels the sale. A later interruption keeps earned progress. A second purchase
  and reading have the same public state as a neighbour's.
- Release the place on cancellation, departure, life end, disconnect and reset. #47 will call the life
  hook when combat lands. Exercise one blocked exit and both exits blocked, then let the next ticket advance.
- Run repository and tooling checks, queued Edit Mode and Play Mode, standard and diagnostic Windows builds.
  In T3 compare a guest between two neighbours with NPC-only service. Inspect the host ticket order,
  private owner messages and public events. Inject duplicated and delayed requests and interrupt on
  each side of the deadline. Repeat the normal group and street tests.

### Reproduce the gameplay checks

1. Queue Play Mode. The kiosk tests include tick 32 cancellation, tick 33 retention, life loss on ticks
   32 and 34, displacement, disconnect, reset, the exact 1.5 m radius and a two-sided obstruction.
2. Build the [isolated group player](steam-multiplayer.md#simulate-a-group-without-steam) from this commit
   and run `python tools/steam_playtest/verify.py run "<queued exe>" --kiosk --seed 45`.
3. Check `kiosk.json` and the paired `T3` lines. Draw one serves neighbours only. Draws two and three
   exchange the human and pigeon roles. Compare the public queues and events on both processes with
   the host tickets and owner receipts. Only one grant may appear in each mixed draw.

## Known limits

- The other three stops still serve neighbours only, so a player who never uses them stands out over time.
- Standing in the line without pressing E sends neighbours away after six seconds. It is an obvious tell.
