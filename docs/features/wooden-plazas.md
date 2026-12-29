# Wooden plazas

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

Issue [#28](https://github.com/Kratso/DecGameJam/issues/28)

![Wooden street furniture, a newsstand, a flower cart and produce with the existing seated player and wind-up pigeon](wooden-plazas/workshop.jpg)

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

## Using the models

1. Open `Assets/HumanosVsPalomas/Scenes/ElMercado.unity` in Unity 6000.6.7f1.
   The shared prefabs already show their wooden seats, trees, counters and
   shopfronts. The original fabric stripes and building colours still vary by instance.
2. Select **Humanos vs Palomas → Legacy → Fit wooden models** outside Play Mode. This fits
   the newsstand, red mailbox and toy shop to the parents of the three errand poses.
   On the layouts from [#25](https://github.com/Kratso/DecGameJam/pull/25) it also
   finds the matching street props and structures, including nested instances.
3. Use **Check market layout** on the foundation or **Check map layout** on #25.
   Look under the awnings and check the view from the perches. Undo restores the
   scene in one step. Redo and run the fitting command again to check that the
   number of models stays the same.
4. Save only when you own the scene. The command edits the active scene, leaves
   its source prefabs alone and never runs in the player. Repeat per map.

### Model library

The [31 FBX files](../../Assets/HumanosVsPalomas/Woodwork/Models) use metre units,
one mesh each and a shared [painted wood material](../../Assets/HumanosVsPalomas/Woodwork/PaintedWood.mat).
Drag a model into a scene for a new visual prop. Use the existing prefabs or
the fitting command for placements that need the original colliders. The frame
and trim models pair with the existing canvas or facade.

| Set | Models |
| --- | --- |
| Errands | Bench, mailbox, newsstand, toy shop window |
| Market | Apple, orange, pear and bread crates, crate stack, clothes rack, flower bucket, planter and cart |
| Street | Café set and board, payphone, newspaper box, litter bin, lamp, two car colours |
| Landmarks | Plane tree, garden, fountain, clock tower |
| Architecture | Market stall joinery, three awning frames, arcade trim and central block trim |

Grain runs along the boards. The 2048 × 2048 atlas also holds the price cards,
shop signs and newspaper. Keep the imported vertex colours when editing a mesh.
RGB carries contact shading and alpha controls the finish on wood, paint and brass.
The existing characters in the studio view above show scale only.

## Map comparison

Unity captures of [the three layouts at `1b9b45a`](https://github.com/Kratso/DecGameJam/tree/1b9b45aa5ebfd647236e866fcb5e5aaf03699082).
Each pair uses the same camera. The fitted scenes were temporary review copies.

| Plaza | Original | Wooden models |
| --- | --- | --- |
| El mercado | ![Original striped market](wooden-plazas/market-before.jpg) | ![Market stalls, lamp and shopfronts](wooden-plazas/market.jpg) |
| La rotonda | ![Original fountain square](wooden-plazas/round-before.jpg) | ![Enamel fountain with brass and maple trim](wooden-plazas/round.jpg) |
| Las gemelas | ![Original central block](wooden-plazas/twins-before.jpg) | ![Carved clock and covered gallery](wooden-plazas/twins.jpg) |

| Plaza | Wooden placements | Colliders unchanged | Enabled mesh renderers | Total triangles |
| --- | ---: | ---: | ---: | ---: |
| El mercado | 246 | 811 | 2,682 → 543 | 594,636 → 734,962 |
| La rotonda | 140 | 675 | 1,768 → 333 | 198,852 → 491,142 |
| Las gemelas | 139 | 676 | 1,902 → 338 | 208,504 → 513,550 |

The count includes every enabled mesh in the scene before camera culling.
Consolidating the primitive pieces reduces renderer counts. The carved details
add triangles, especially around the perimeter and fountain. Check performance
on the target hardware before setting a frame budget.
