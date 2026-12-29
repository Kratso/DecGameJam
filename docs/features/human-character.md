# First Human character

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

Issue: [#16](https://github.com/Kratso/DecGameJam/issues/16)

## Goal

Have the first Human in the Unity project, ready to place in a scene and to share animations with the neighbours described in [the design](palomas.md). Animations, controls, colliders, scene placement and clothing variants are out of scope.

## Dependencies and shared assets

Only the new folder `Assets/Characters/`. It stays outside `Assets/HumanosVsPalomas` while [#11](https://github.com/Kratso/DecGameJam/issues/11) reserves that folder. No package, scene or ProjectSettings changes.

## Phase 1 — Model import

- Owner: Kratso, on `claude/project-thread-1c25b0`.
- Expected files and Unity assets: `Assets/Characters/Human01/` with the model, its material and three textures.
- Acceptance criteria:
  - The character stands 1.75 m tall with its feet at the origin and faces +Z.
  - Unity imports it as Humanoid with a valid avatar.
  - The material shows its colour, normal and smoothness textures.
  - Legs and shoes bend without stretching across to the other leg.
- Automated and manual verification: run `python tools/check_repository.py` and a compile through the [Unity queue](../workflows/unity-queue.md), then inspect the model in the pinned Editor.
- Reviewer reproduction steps: select `Human01.fbx`, open Rig → Configure and confirm the bone mapping is green. Drag the model into an empty scene and check its height, facing and materials.

## Source and conversion

The source is a Tripo-generated GLB supplied by Kratso (12,094 triangles, 78 bones, no animations). The model was converted to FBX because Unity 6000.6 does not import GLB without an extra package and only builds Humanoid avatars from its own model importer. The conversion scaled it from 1 m to 1.75 m, moved shoe weights that the automatic rig had tied to the opposite leg, and packed metallic and roughness into one Standard shader texture at 1024 px.
