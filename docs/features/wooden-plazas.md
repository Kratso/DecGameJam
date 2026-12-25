# Wooden plazas

Issue [#28](https://github.com/Kratso/DecGameJam/issues/28)

## Goal

Fit the three plazas with wooden scenery at the scale of Human01 and Paloma01.
Use softly cut edges, visible grain, enamel paint and small brass fittings. Keep
the errand silhouettes distinct at street level and the colour blocks readable
from a perch. The layouts, cover, lighting, character art and gameplay stay fixed.

## Dependencies and shared assets

Start from the [market foundation](market-base.md). The three layouts in
[PR #25](https://github.com/Kratso/DecGameJam/pull/25) supply the prop dimensions
and the alternate plaza arrangements. While #24 owns the map scenes and dressing
prefabs, test those files separately and leave them unchanged in this branch.
No package, build list or project settings changes.

## Phase 1 — A reusable set of wooden scenery

- Kratso (Codex) owns `feature/28-1-wooden-plazas`.
- Work under `Assets/HumanosVsPalomas`. Claim the existing `Bench`, `PlaneTree`,
  `CoveredStalls` and `Arcade` prefabs. Add models, shared materials, textures and
  an Editor tool for fitting the other props to the layouts.
- Keep the original root transforms, serialized scene overrides, colliders and
  interaction poses. Fit the loose props, errands and landmarks in their original
  spaces. Do not introduce new cover, decorative pigeons or per-frame scripts.
- Validate tracked files with `python tools/check_repository.py`. Use the queue
  with Unity 6000.6.7f1 to check references, physical support and clearance, compare
  original and dressed layouts, inspect the visuals and build Windows x64.
- To review, open ElMercado, check the shared prefabs and run the wooden scenery
  command. Check the market layout and compare the view from the stalls and a
  perch. Repeat for LaRotonda and LasGemelas with #25 present.
