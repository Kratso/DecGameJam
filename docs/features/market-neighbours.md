# Neighbours of El mercado

[Issue #32](https://github.com/Kratso/DecGameJam/issues/32) · [Game design](palomas.md)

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

Run **Humanos vs Palomas → Check market neighbours**. Drag the animated
prefabs into a temporary scene alongside Human01Animated. Enter Play Mode
and try the [Animator controls](character-animations.md). Compare Idle, Walk,
Run, a seated feeding sequence and Fall → Down → GetUp. Look for planted
soles, attached accessories, readable silhouettes and matching timing.
