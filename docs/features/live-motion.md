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
- Reviewers should start offline, try both roles, compare a shopper to a neighbour, inspect the paper and launches at low and high rates, then check a paired round. Detailed controls and reproduction instructions follow after verification.
