# First Paloma character

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

Issue: [#18](https://github.com/Kratso/DecGameJam/issues/18)

## Goal

Have the first Paloma in the Unity project as a wind-up pigeon whose parts can move for the flight, perching and dive described in [the design](palomas.md). Animations, controls, colliders and scene placement are out of scope.

## Dependencies and shared assets

Only the new folder `Assets/Characters/Paloma01/`. No package, scene or ProjectSettings changes.

## Phase 1 — Model import

- Owner: Kratso, on `claude/project-thread-1zoxsx`.
- Expected files and Unity assets: `Assets/Characters/Paloma01/` with the model, its material and three textures.
- Acceptance criteria:
  - The pigeon stands 0.35 m tall with its feet at the origin and faces +Z.
  - Head, wings, tail and key are children of `Body`, as are the legs. Each turns around its own joint, and every part imports with zero rotation and a scale of 1.
  - No holes show when the wings lift, the head turns or the legs swing.
  - The feet stand level and side by side without overlapping, and the body behind the wings looks like the rest of it.
  - The material shows its colour, normal and smoothness textures.
- Automated and manual verification: run `python tools/check_repository.py` and a compile through the [Unity queue](../workflows/unity-queue.md), then inspect the model in the pinned Editor.
- Reviewer reproduction steps: drag `Paloma01.fbx` into an empty scene. Check its height, facing and materials. Rotate `WingLeft` and `WingRight` around Z, `LegLeft` and `LegRight` around X, and `Head` and `Key` around Y.

## Source and conversion

The source is a Tripo-generated GLB supplied by Kratso (10,083 triangles, no skeleton or animations). The parts are rigid, so they are separate objects instead of a skinned mesh. Scripts or animation clips can move their transforms without an avatar. The conversion split the mesh, scaled it from 1 m to 0.35 m and closed the openings behind the wings, at the neck and at the tops of the legs, which brings it to 11,259 triangles. The source stood with one leg ahead and its feet overlapping, so the left leg was centred and mirrored for the right. The colour and normal textures were cleaned of a smudge under the right wing, a dark outline around the wing openings and the marks of the old leg positions. Metallic and roughness are packed into one Standard shader texture at 1024 px.
