# El mercado · Playing the painted cast

[Issue #44](https://github.com/Kratso/DecGameJam/issues/44) · [G4 claim](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8198134000) · [Animation contract](multiplayer-mvp.md#animation-and-contact-timing)

## Goal

Use the approved performances during ordinary solo and multiplayer gameplay. A pedestrian, a shopper on the host and the same shopper on the guest use the same painted cast. The playable pigeon uses the short-necked painted body and the moving bill. Provide a Windows development player with an offline way of trying all fifty motions, including gestures that have no gameplay action.

## Dependencies and shared assets

The base is origin/main at 6b9f163. Carry the [painted cast](painted-cast.md) from #91 and the complete [motion library](market-motion.md) from #93, including the approved G2 clips, without changing their identities. Coordinate visual hooks with #42, #46, #50 and #53. Leave the #58 clock, scene ownership, transport, scoring, inventory decisions, contact queries, project settings and package list alone. Verify the #85 market and #90 sound together in an isolated playtest.

## Phase G4 — Live motion and Windows development player

- David with Codex owns `feature/44-4-live-motion`. Scope includes character bindings, compatible outfits, player and crowd visuals, existing motor, shopper and prop presentation code, tests, offline development controls and this handoff.
- Keep the approved 26 human and 24 bird actions in the live controller graphs with in-place roots. Bind model, materials and animation together. Preserve the gameplay capsule, avatar, speed, camera and identifiers. Keep the queue, paper, letter, bench, crumbs, change of clothes, fall, observation and flight aligned with the existing gameplay decisions. No special match abilities from the development controls.
- Check every binding and contact, late pose and interruption, frame rates, role changes and rematch. Exercise real host and guest views and test ordinary play separately from the sampling controls. Use the repository checks and the shared Unity 6000.6.7f1 queue for both suites and a Windows x64 development player. Launch the player and record the precise coverage, provenance and limitations in the PR.
- Reviewers should start offline, try both roles, compare a shopper to a neighbour, inspect the paper and launches at low and high rates, then check a paired round. Use the controls and reproduction steps below.

### What a player can try

Press **1** for a human or **2** for a pigeon in the solo menu. Use Tab to return to the menu. The local shopper can press **E** at the back of a queue, including the paper counter, postbox, bench and shop window. For reading, walk to clear space with the folded copy and press E within ten seconds of leaving the counter. Move to leave a queue or close the paper. Stop at a clothing rail and press **C**. Moving cancels the three-second fitting. In a layout without rails, use the shop window. These local rehearsals award no credit.

Press Space to take off or climb, Ctrl to descend and E near a free roof to perch. Turn to see banking. Hold the left mouse button to aim and release to dive. Watch an idle bird on the ground or on the roof. An actual hit, miss or return to the roof still comes from the game.

In an offline development player, hold **G** for gesture help. Stand still with empty hands as a human. The keys Q, R and T wave, point and celebrate. Z and X dodge. F falls and gets back up on a second press after settling. Grounded pigeons can mark, wind up, celebrate, ruffle, hop and peck on those same keys. Q also marks from a roof or in flight. These visual tests grant no abilities or immunity in a match.

**F6** opens a paused view in the real market, including the three exhibition-only human flight clips. Switch with 1 or 2, use the arrow keys to browse and Tab to change the neighbour. Space pauses playback, comma and period step a frame and the time bar seeks. Drag with the right mouse button to orbit. Scroll to zoom, R to reset, L for fill light and H to hide the panel. Escape or F6 restores the previous character, ticket, view and time. The room and gesture keys are excluded from normal release builds and unavailable in online play.

### Integration boundaries

- The market uses the same animated human variants for neighbours and online shoppers. Existing player GUIDs and the public appearance index survive the change. The three levels of detail share the skeleton, clothing and contact pass. The bird uses a transform rig. Movement stays with the motor or guided walker and root motion stays off.
- The host and the guest show a folded paper at purchase, open it with both hands, align the letter to the slot and release crumbs at the three authored times. A late counter, feeding or window cue seeks to the current time. A stopped action cannot issue a second handoff.
- Only a confirmed impact emits a short visual reaction. The ordinary reliable Hide precedes an optional Change on the same tick using the existing public body, gesture 254 and matching id, generation and look. The guest consumes it once. There is no new message type, score, collider, owner or target. The visual plays Hit, Fall and Down and expires. Eliminated players do not get up.
- Existing match controls and server rules still apply. The offline wardrobe and optional gestures do not enable new disguises, marks or human flight in a scored round. The mechanical stall and the assignment of new gameplay actions belong to their respective gameplay phases.

### Reproduce the checks

Use the shared queue in [the Unity workflow](../workflows/unity-queue.md) with Unity 6000.6.7f1. Wait for the request numbers printed by the CLI.

```sh
python tools/check_repository.py
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex
python tools/unity_queue.py build --profile "Assets/HumanosVsPalomas/Editor/Market Development.asset" --agent codex
```

Look for the live binding checks, the 30 and 120 Hz flight, local gestures, solo visits, preview restore, replicated paper, late contact, impact and rematch tests. The paired test uses two NetworkManagers over local Unity Transport in one process. It waits for the actual sale, reading and confirmed dive with separate host and guest actors. A real two-account Steam session remains a separate manual check.

Launch the resulting Windows player normally to play. For a rendered check, give the development player `-motion-check -logFile "<new writable directory>/player.log"` in windowed mode. It starts both roles, samples all 50 actions on their actual controllers, checks the active state and clip weight, restores play and exits. The 54 camera images in the sibling `MotionChecks` directory are local evidence. Keep them out of source control.

### Local art playtest

The branch carries only the approved cast and motions plus this integration. The separate Windows review player also layers the assets from the unmerged market at #85 (`f323bb1`) and audio at #90 (`761b23d`) in a detached local worktree. This avoids overwriting the scene on the integration branch or changing either team's source branch. Check the draft PR for the tested revisions, results and any remaining limitations.
