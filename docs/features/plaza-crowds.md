# A crowd in every plaza

[Issue #35](https://github.com/Kratso/DecGameJam/issues/35) · [Design](palomas.md#rutinas-de-los-vecinos) · [Cast](market-neighbours.md)

## Goal

Start each plaza with people already crossing the square, joining lines and
running errands. Give neighbours short, varied plans. A person can buy a paper
and step aside to read, post a letter on the way across town, feed birds or
stop at the window. Keep the queue moving when somebody leaves. This phase
covers NPCs in the solo playtest. Player objectives, scoring, combat and
network replication stay with their respective features.

## Dependencies and shared assets

Start from `origin/main` at `9d39e84` and take the unchanged model dependency
[#33](https://github.com/Kratso/DecGameJam/pull/33) at `6ea25b4`. Reference
the twelve animated variants directly. Use each scene's existing
`MarketLayout` and floor and obstacle colliders. Keep the character assets,
saved scenes, existing prefabs, movement, package files and settings intact.
Verify all three maps in an isolated [wooden plaza playtest](wooden-playtest.md)
with the layouts from #24, player controls from #26 and models from #28.

## Phase 1 — Crowds and queues

Kratso (Codex) owns `feature/35-1-plaza-crowds`. This phase owns the new
files under `Assets/HumanosVsPalomas/Runtime/Crowds/`, including a new
Resources configuration, the crowd checks and assembly tools under
`tools/plaza_crowds/` and this guide with review images.

- Populate El mercado, La rotonda and Las gemelas. With the four-human
  design preset, start between 36 and 46 neighbours. Support the 66-person
  stress case. Keep regulars and passers-by, and use the street entrances.
- Route around blocked ground, other walkers and occupied lines. Vary pace,
  turns and destinations. Use the player's movement blend and in-place clips.
- At each of the four interaction points, join the back of the line, face the
  right way, wait, advance in order, finish the interaction and clear the spot.
  Pause with the game and start fresh on map changes.
- Stage files and metadata, run `python tools/check_repository.py`, use the
  [queue](../workflows/unity-queue.md) with Unity 6000.6.7f1 and record the
  exact snapshots on the draft PR. Exercise the population, paths, lines,
  animations and map changes in the Windows player.

### Reproduce

Open a map and enter Play Mode. In the combined player, choose **1 Human** or
**2 Pigeon**. Use **F1–F3** to switch plazas. Watch at least two neighbours
advance through a line. Follow one away to its next stop. Pause with Tab and
resume. Repeat from above and check the bench alignment at street level.
