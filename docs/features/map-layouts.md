# Map layouts and props

Issue [#24](https://github.com/Kratso/DecGameJam/issues/24)

## Goal

Give the team three plazas to walk through and compare in Unity. El mercado gets props and
colour. La rotonda and Las gemelas move from [plan](palomas.md#tres-alternativas-para-la-plaza)
to scene. El mercado stays the map for the first playtest. Gameplay, NPCs, folding awnings
and working clothes racks are out of scope.

## Dependencies and shared assets

- Builds on the [market foundation](market-base.md). Uses only Unity's built-in shapes.
- Claims `ElMercado.unity`, `MarketChecks.cs`, a comment in `MarketLayout.cs` and `README.md`.
- Leaves existing prefabs, `ProjectSettings` and `Packages` alone, so it does not overlap #22.

## Phase 1 — Three dressed maps

- Owner: Kratso, on `claude/project-thread-ldgc43`.
- Expected files: two scenes, 6 materials and the prefabs in `Props/`, `Structures/` and
  `Dressing/`, under `Assets/HumanosVsPalomas`.
- Acceptance criteria:
  - Each scene has four errands, four human starts and four perches, and passes
    **Humanos vs Palomas → Check map layout**.
  - Every errand and all four openings can be reached on foot.
  - Props do not hide a pedestrian from above. Only awnings, trees and buildings do.
  - Streets continue past the openings, so neighbours can come and go out of sight.
- Verification: run `python tools/check_repository.py`. In the pinned Editor, check the
  Console and the menu check in each scene, then build Windows x64.
- To review, open each scene and compare its Game view with the previews below. Walk the
  blue route of each plan in the Scene view.

## The maps

Previews drawn from the scene files outside Unity, with its Gamma colours approximated.

All three scenes use softer sun and ambient light than the first El mercado. In Unity, the
old values turned sunlit paving almost white.

| Map | What it tests | Walkable area under cover |
|---|---|---|
| El mercado | Losing a mark under six awnings | 21 % |
| La rotonda | Whether one perch can watch three errands | 10 % |
| Las gemelas | Splitting two courtyards between pigeons | 13 % |

![El mercado with red and teal awnings, flower planters, café tables and a clock tower](mapas/el-mercado.jpg)

![La rotonda with a central fountain, four gardens and three awnings](mapas/la-rotonda.jpg)

![Las gemelas with two courtyards split by a yellow block, a brick block and a small garden](mapas/las-gemelas.jpg)

Two changes from the drawings. The central blocks of Las gemelas are 14 m wide, not 16, to
leave 3 m on each side of the north and south openings. Awning sizes are rounded to three
reusable prefabs.

## Working with the props

- `Props/` holds the loose pieces. Lamp posts have a flat top where a pigeon can land, but
  they are not listed as starting perches.
- `Dressing/` holds one prefab per map. Edit it instead of the scene. Disable its instance
  to see the bare layout.
- Clothes racks sit under the north-west, north-east and south-central awnings of El mercado,
  as in the design. The other maps have two each. They are scenery until outfit changes exist.
- Avoid roofs, parasols or anything else a person fits under. They would change the balance.
- Do not decorate with pigeons. They would be confused with players.
- New props are marked for static batching. Clear that flag on any that must move.

El mercado now has about 2,700 renderers. Measure the frame rate with 66 neighbours before
adding more, and merge the produce into single meshes if it is too slow.
