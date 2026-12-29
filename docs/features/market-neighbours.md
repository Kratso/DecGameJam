# Neighbours of El mercado

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

[Issue #32](https://github.com/Kratso/DecGameJam/issues/32) · [Game design](palomas.md)

![Rosa, Bruno, Violeta, Paco, Alba, Nico, Iris, Hugo, Lena, Leo, Inés and Dani in their market outfits](market-neighbours.jpg)

## Place a neighbour

1. In Unity **6000.6.7f1**, drag a prefab such as
   [RosaAnimated](../../Assets/Characters/Neighbours/RosaAnimated.prefab) from
   [Neighbours](../../Assets/Characters/Neighbours/) into a temporary scene.
   The twelve prefabs face +Z at scale 1. Place their roots at floor level.
2. Enter Play Mode and select the instance. Open **Window → Animation →
   Animator → Parameters**. Set `Speed` to 0 for Idle, 1 for Walk or 2 for Run.
   Keep **Apply Root Motion** off. Move the root from gameplay code.
3. Return `Speed` to 0 and try `Waiting`, `Wave` or `DodgeLeft`. See the
   [human controls and bench alignment](character-animations.md#human01--26-clips)
   for the rest of the 26 clips. Props and clothing swaps are separate from
   the gestures.

Each prefab is a variant of its own FBX in `Models/`. The prefab supplies the
same `Human01RoundHands` avatar and Animator controller as the player. Each
figure has one skinned mesh and uses the shared `NeighbourEnamel` material.
Vertex RGB carries paint and shading. Preserve vertex alpha when editing
the finish on wood, polished shoes, glasses and brass pins.

## At the crossing

Compare [the concept](mercado/pausa.png) with the Windows player capture
below. Rosa stands beside the yellow-jacketed player, Bruno crosses in blue
and Violeta walks away in lilac. This shot uses the [wooden market
playtest](wooden-playtest.md) with temporary staging. The library leaves
the saved scenes unchanged.

![Rosa and the player watching Bruno cross between the two market awnings](market-neighbours-crossing.jpg)

## Goal

Give the market twelve painted wooden neighbours. Follow the [crossing](mercado/pausa.png)
for period clothing and the [toy kiosk](estilos/pigeon-street.png) for proportions.
The yellow-jacketed player and the crowd need to move alike, even when waiting
in line or scattering after a dive. This phase delivers characters. Spawning,
navigation, prop handling, clothing changes and errand logic stay with gameplay.

## Dependencies and shared assets

The [human model](human-character.md) from #16 defines the scale, rig and
rounded hands. Reuse the [human animations](character-animations.md) from #22.
Match the painted wood of #28 without depending on its scenes or materials.
Keep the source character, animations, scenes, packages, project settings
and existing prefabs unchanged.

## Phase 1 — Animated neighbour library

Kratso (Codex) owns `feature/32-1-market-neighbours` from `9d39e84`.
This phase owns the models, textures, material and animated prefabs in
`Assets/Characters/Neighbours/`, a neighbour check in `Assets/Characters/Editor/`
and this guide with review images.

- Create twelve distinct skinned figures with individual hairstyles or hats,
  clothes and small details that read at both street and rooftop height.
  Include the pink shopper, blue tracksuit, lilac cardigan and newspaper vendor.
- Keep the feet at ground level, facing +Z at player scale. Each prefab should
  start in Idle, share the human controller and play all 26 clips in place.
- Stage assets with their metadata and run `python tools/check_repository.py`.
  Use the [shared queue](../workflows/unity-queue.md) with Unity 6000.6.7f1.
  Check skinning, animation, references and the Windows player. Record the
  committed source, snapshots, results and any gaps on the draft PR.

### Reproduce

Run **Humanos vs Palomas → Legacy → Check market neighbours**. It samples nine poses
per clip on each prefab, including both endpoints. It checks references,
mesh movement, bounds, scale, root stability and ground contact. Look for
`Market neighbours passed. 12 unique models, 26 clips each.` in the Console.

Place the prefabs alongside Human01Animated in a temporary scene. Enter Play Mode
and try the [Animator controls](character-animations.md). Compare Idle, Walk,
Run, a seated feeding sequence and Fall → Down → GetUp. Look for planted
soles, attached accessories, readable silhouettes and matching timing.
