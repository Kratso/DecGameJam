# Wooden plaza playtest

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

[Issue #28](https://github.com/Kratso/DecGameJam/issues/28) · Phase 2

Kratso (Codex) owns the playtest preparation files on
`feature/28-2-playable-plazas`. Make a Windows exploration build with all three
wooden layouts and both animated characters. Combine the map, movement and
woodwork contributions in an isolated worktree. Keep shared scenes, project
settings and player prefabs untouched on their source branches.

Verify the fitted layouts, queued Windows build and actual character movement
and third-person cameras for both teams in all three plazas. Run
`python tools/check_repository.py` and record results and limitations in the PR.

## Explore

Extract the Windows build and run `DecGameJam.exe`. Select **1 Human** or
**2 Pigeon**. Use **F1** for El mercado, **F2** for La rotonda and **F3** for
Las gemelas. During play the next map starts you on the same team. Re-select
your team to cycle through its starting positions. Tab or Escape opens the
menu to pause, resume or quit.

Move with WASD, turn the camera with the mouse and run with left Shift.
Space plays the human jump or launches the pigeon. Hold Space to climb,
left Ctrl to descend and land, and E to return to a nearby visible perch.
Hold the left mouse button to aim and release to dive. This is a solo
exploration test. Combat, errands and multiplayer are outside this phase.

## Reproduce the build

The [preparation script](../../tools/wooden_playtest/prepare.py) assembles
an isolated worktree from the [woodwork](https://github.com/Kratso/DecGameJam/pull/29),
[map layouts](https://github.com/Kratso/DecGameJam/pull/25) and
[character movement](https://github.com/Kratso/DecGameJam/pull/27) revisions.
The three commits must be available locally. Fetch the feature refs first.
The patch targets only those versions of the team selector and scene list.

1. Run `python tools/wooden_playtest/prepare.py Builds/PlazaTour` from the
   repository root. Choose a new directory. All remaining steps take place
   in that detached worktree. Keep its temporary integration commits local.
2. In Unity 6000.6.7f1 open each of the three scenes in
   `Assets/HumanosVsPalomas/Scenes`. Run **Humanos vs Palomas → Legacy → Fit wooden models**,
   then **Check map layout** and save each copy. There should be 246, 140 and
   139 wooden placements respectively, including the shared prefabs.
3. Check the three maps in Play Mode. Stage the fitted scenes with their
   unchanged metadata and run `python tools/check_repository.py`. Commit
   the integration snapshot locally. Follow the [shared queue](../workflows/unity-queue.md)
   for agent Editor access, tests and builds.
4. Run `python tools/unity_queue.py build --agent codex --timeout 1500` and
   `python tools/unity_queue.py wait <request>`. Check the Editor log for all
   three layout results. Launch the Windows player and explore using the
   controls above. Keep the executable beside all its supporting files.
5. To exercise the player automatically, run `DecGameJam.exe -tourCheck -logFile tour.log`
   from a writable build folder. The test visits all three scenes, checks the
   wood counts, switches teams, drives the motors, checks active animation,
   landing and camera tracking, writes six raw camera frames beside the log
   and exits. Look for `Tour PASS`. Check physical input separately.
