# El mercado · A timed round and a rematch

[Gameplay #47](https://github.com/Kratso/DecGameJam/issues/47) · [MVP D](multiplayer-mvp.md#d-finish-a-short-match)

## Goal

Two friends get one verdict for a timed dive and can exchange roles in the same lobby.
For the first match a human must buy the paper and survive. The full errand list belongs to #49.

## Dependencies and shared assets

The isolated checks take simulated inputs from the host. Live integration waits for #45 and #46.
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

## Phase 2 — Connect live contacts and the kiosk

After C, claim the shared scripts on #47. Bind the ready roster and clock to the actual room,
baseline acknowledgement, input and owner messages. T4 must sweep launch and travel at 18 m/s
up to 40 m against static cover, initial overlaps and moving bodies including layer 2.
Resolve the first eligible hit, including full buffers. Apply life loss before same-tick kiosk
credit, release tickets, cancel speech and inputs, and enforce the return to a roof.

## Phase 3 — Verify the playable rematch

Run T4 and T5 in the market and repeat the two-process cases with real input and contact.
Verify teardown, preserved lobby mutes, zero stale actors or task state, and replay with exchanged
roles. Review the kiosk dive on both screens with Team 2 and record internal playtest feedback
before expanding the rules.
