# El mercado · Sol de azulejo

[Market art #43](https://github.com/Kratso/DecGameJam/issues/43) · [Phase G](multiplayer-mvp.md#g-deliver-working-art) · [Scene ownership](https://github.com/Kratso/DecGameJam/issues/43#issuecomment-8163147713)

## Goal

Replace the visible market as a complete Mediterranean square. A shopper
should recognise the four destinations from the crossing. A pigeon should
see the same places, roof edges and cloth state from above. Use the approved
2.40 m bench, tiled planter, town hall and limestone paving as references.
Keep the wooden characters, current controls, game state and other maps.

## Dependencies and shared assets

Start at `fab551194e4d18122c52d2afa243c0c0476ecba6` after #40. The
[market](market-base.md) and [map](map-layouts.md) contracts apply. Use
[the existing six-bit order and warning time](mvp-h-awnings.md). Gameplay
owns the clock, queries, tickets, movement and live binding. Keep the
network and player presentation work in #46, #47, #50 and #53 independent.

## Phase 1 — Fit the complete environment in the playable scene

David1705 with Codex is the only scene editor on
`feature/43-1-sol-de-azulejo`. The fitted scene, its dependent art and
its reference tests ship together. Keep the GUID and path of
`Assets/HumanosVsPalomas/Scenes/ElMercado.unity`. Use market-specific art
and prefabs, a local lighting and post-processing setup, visual components,
tests and handoff documentation. The [fit note](https://github.com/Kratso/DecGameJam/issues/43#issuecomment-8163486761)
also covers the hand-prop selection and a guard on the legacy wooden scene
command. Leave the original models used by La Rotonda and Las Gemelas,
Smoke, packages and project settings alone.

1. Measure the live layout and the 31 reference models. Capture fixed
   cameras. Check the interaction offsets, line exits, rack order, starts,
   roof anchors, collision volumes and openings used by the game.
2. Build the 34 design families, including the approved pilots, in Blender.
   Keep editable sources and export game meshes at metre scale. Bake the four
   repeating floor materials to flat surfaces. Test silhouettes, repeated
   edges, shading, import settings and the views from both roles.
3. Replace the old dressing, buildings, stalls and landmarks in the enabled
   market. Place a single clock and a single task window. Keep four open
   entrances, the central crossing, two rows of three stalls and the racks
   at 0, 2 and 4. Use one stall base with shared meshes, swapping the stripe
   colour and merchandise. Separate the moving fabric and crank from solid supports.
   Light the square and compare the camera effect at both heights.
4. Check the real scene with the layout validator. Compare matching street
   and roof views, place a queue at each station, test exits, fly the route
   and replay the warning and cover exchange from above and beside a stall.
   Check for missing or duplicate assets, blocked routes and displaced poses.

### Verification and reviewer steps

Run `python tools/check_repository.py` after staging, then use the
[queue](../workflows/unity-queue.md) for Edit Mode, Play Mode and Windows
x64 on the committed snapshot. Launch the player. Open ElMercado in the
pinned editor, run **Humanos vs Palomas → Check map layout** and use
**Explore solo** to compare the four stops, stairs or curbs, roof edges and
moving cover preview with the recorded views. Record the source, snapshots,
import and lighting settings, contact and switch markers, visual evidence,
attributions and outstanding checks in the handoff. Require independent
review and successful checks before merging.

## Fitted scene

The feature branch started at `fab5511` and fast-forwarded to `287f67d` for the
live-round work in #83 before integration. The enabled scene and its
`f3968aaf74bb2814c8a628abbd9d5ab7` GUID are unchanged in Build Settings.
The previous version can be inspected on the base commit. No second market
is loaded, and the old fitting command skips this scene.

![Market crossing with pedestrians](mercado/sol/market.jpg)

### Reference views

The stills below use the same camera transforms, fields of view and 16:9
frame for each pair. The fixed cameras are clear of actors to make a direct
comparison possible. All positions are in metres, north along +Z.

| View | Existing market | Sol de azulejo |
| --- | --- | --- |
| Crossing | ![Previous crossing](mercado/sol/cross-before.jpg) | ![Fitted crossing](mercado/sol/cross-after.jpg) |
| North perch | ![Previous roofs](mercado/sol/roof-before.jpg) | ![Fitted roofs](mercado/sol/roof-after.jpg) |
| Paper | ![Previous kiosk](mercado/sol/kiosk-before.jpg) | ![Kiosk](mercado/sol/kiosk-after.jpg) |
| Post | ![Previous mailbox](mercado/sol/mail-before.jpg) | ![Post box](mercado/sol/mail-after.jpg) |
| Feed | ![Previous bench](mercado/sol/bench-before.jpg) | ![Bench](mercado/sol/bench-after.jpg) |
| Shop | ![Previous window](mercado/sol/window-before.jpg) | ![Tailor](mercado/sol/window-after.jpg) |

The two reference cameras for HUD and camera work are the crossing
`(-10, 1.68, -4) → (4, 1.9, 8)`, 54° vertical, and the north perch
`(-11, 9, 29) → (-8, 0, 7)`, 60° vertical. See the [overhead layout](mercado/sol/layout.jpg),
[street with readers](mercado/sol/read.jpg), [flight](mercado/sol/flight.jpg)
and [peak crowd from above](mercado/sol/air.jpg). Crowd and flight frames
were captured in Play Mode with the local session.

### What changed from the wooden fit

The [31 original models](wooden-plazas.md) remain available for the other
layouts. The new scene uses 34 design families. They resolve to 78 placed
modules and 4 hand modules, plus a separate ground FBX. The counts include
common subassemblies such as shutters, returns, glasses and the base.
The art is under [Market](../../Assets/HumanosVsPalomas/Market).

| Previous set | Fitted artwork |
| --- | --- |
| Bench, mailbox, newsstand, toy shop window | 2.40 m M02 bench, M01 enamel box, K01 kiosk and E02 tailor. D04 has four pictograms on a shared post. |
| Apple, orange, pear and bread crates, crate stack | D01 and D02 empty, filled and stocked versions. D03 balance and separate produce, bread, pottery and cheese displays. |
| Clothes rack, bucket, planter and cart | P04 rail, hats, mirror and folded clothes. J02 tiled planter, J03 cart and J04 buckets with five arrangements. |
| Café set and board, phone, newspaper box, litter bin, lamp, two cars | M03–M08 street pieces, café furniture, cups and press trolley. V01 delivery trike and V02 with two enamel finishes on one body. |
| Plane tree, garden, fountain, clock tower | J01 orange trees in planted corners. Clock integrated into E01. The fountain stays in La Rotonda, leaving the central route open. |
| Stall joinery, three frames, arcade and central trim | One P00 assembly, two wings and six trades. 10 m buildings with common walls, roof, cap and corner pieces. E03 bakery, E04 café, E05 housing and E06 corner groceries complete the street. The separate structures for other layouts remain in place. |
| Hand props | R01 folded and open newspaper, R02 letter, R03 crumb. The market supplies the four prefabs to the existing hand poses. Other scenes retain their original fallback. |

### Change the stall once

[Stall Base](<../../Assets/HumanosVsPalomas/Market/Prefabs/Stalls/Stall Base.prefab>)
is the source of the six trade variants P01–P06. Each
[CoveredStalls](../../Assets/HumanosVsPalomas/Market/Prefabs/Stalls/CoveredStalls.prefab)
contains three instances of the base. Both sides can have different stock.
There are 18 instances and one shared timber mesh at each detail level,
32 counters, three clothes rails and one kiosk. The base has the same
size for every trade. A group has one crank and six strips of cloth.
The fixed parts keep occlusion and reflection flags. The moving parts
have no static flags. Red and teal are retained on the outer faces.

| Empty | Change display | Change stripe |
| --- | --- | --- |
| ![Empty frame](mercado/sol/frame.jpg) | ![Flowers on teal](mercado/sol/flowers.jpg) | ![Flowers on rose](mercado/sol/rose.jpg) |

1. Select the fitted group or a child of a bay in Edit Mode. Choose
   **Humanos vs Palomas → Edit market stall**.
2. Select bay 0, 1 or 2 and its South or North face. Pick a canvas finish.
   Fabric, hem and the matching roll use existing shared materials and
   the same atlas. A different stripe adds no vertices or textures.
3. On a single counter, replace the display. P01 fruit, P02 flowers,
   P03 bakery, P05 pottery and P06 cheese use the same 1.14 m surface.
   The [clothes rail](mercado/sol/rack.jpg), kiosk, inherited goods and
   custom crate arrangements are protected. Undo each step separately.
   Change common geometry in the base or its child prefab. Keep the
   nested link and the 16 m overall cover width.

### Layout and contacts

Use **Humanos vs Palomas → Check map layout**. Start from the crossing,
visit all four line tails and test both exits of each full line. Move
through the four openings and look down each side of the stalls.
The scene keeps 11 human starts and 11 roof starts, including the four
reference locations below. The visible side streets continue outside
the original 100 × 70 m play bounds.

| Start | Human X, Z | Roof X, Y, Z |
| --- | --- | --- |
| 0 | −38, 0 | −11, 8.25, 29 |
| 1 | 38, 0 | 44, 8.25, 9 |
| 2 | 0, −26 | 11, 8.25, −29 |
| 3 | 0, 26 | −44, 8.25, 9 |

| Destination | Line entrance X, Z | Exits X, Z | World socket X, Y, Z |
| --- | --- | --- | --- |
| Quiosco | −26.60, 1.88 | −28.24 and −24.96 at 6.96 | Paper contact −26.73, 1.080, 8.376 |
| Buzón | 12.80, 18.42 | 11.16 and 14.44 at 22.26 | Mail slot 12.82, 1.475, 23.63 |
| Banco | 12.80, −8.71 | 14.44 and 11.16 at −11.31 | Feet 12.80, 0, −12.28. Seat 12.80, .52, −12.779 |
| Escaparate | 35, −22.72 | 36.64 and 33.36 at −25.56 | Glass 35, 1.471, −29.161 |

The rail approaches are (−26.6, 19.41), (26.6, 19.41) and (0, −19.41)
in X, Z. The rig number is the authoritative bit, independent of hierarchy
order. Hand models follow the existing animation events, including the
folded paper contact 33 ticks into the purchase. These prop meshes have
no gameplay colliders.

### Awning handoff to H

View the [seven-second synchronized replay](mercado/sol/awnings.mp4) from
above, by the counter, in front and by the crank. The source is Unity,
30 frames per second, elapsed ticks 435–644. This is a deterministic replay
of the existing round sampler. The first frame in the movie is tick 435.

| Elapsed | Tick | State |
| --- | --- | --- |
| 14.5 s | 435 | Mask 57. Covered groups 0, 3, 4 and 5. |
| 15 s | 450 | Five-second warning for 4 to retract and 1 to extend. |
| 19.7 s | 591 | Turning roller and moving hem. The cover bits still match the old state. |
| 19.967 s | 599 | Ratio of cloth to full reach on groups 1 and 4 is .4406 and .5914. |
| 20 s | 600 | Mask 43. The same ratios are .5160 and .4918. Both panels on 1 enable, both panels on 4 disable. |
| 20.333 s | 610 | The roller retains 3.2% of the folded cloth. |
| 20.7 s | 621 | Crank has settled. Four roofs remain active. |

At each sample the [rig](../../Assets/HumanosVsPalomas/Runtime/Market/MarketAwning.cs)
takes a complete `RoundAwnings.Frame` and the matching host tick. Call
`MarketAwning.Apply(frame, hostTick)` on all six rigs in the market before
the gameplay queries. A missed update or seek can apply a full pose
immediately. Each rig reads `Stall` in row order, north 0–2 and south
3–5. The x coordinates are −26.6, 0, 26.6 and row z is ±13.5. The two
16 × .14 × 7.11 m boxes stay aligned with the pitched roof. The 3.5 m
centre of each wing is crossed on the blocking tick.

The eight replay switches used masks 43, 46, 30, 23, 53, 57, 43 and 46
at 20 s intervals. Default placement in the scene keeps six roofs deployed.
H owns the live connection to the shared round, including repair and
gameplay queries. This change introduces no independent gameplay timer.

### Lighting

| Same light without the camera pass | With the market pass |
| --- | --- |
| ![Raw light](mercado/sol/raw.jpg) | ![Colour and contact shading](mercado/sol/grade.jpg) |

Built-in forward renderer, existing gamma project. The sun uses rotation
(45.2°, 40°, 0°), colour `#FFEACB`, intensity .898 and soft shadows.
Trilight sky, equator and ground use `#96B4DA`, `#98A2B3` and `#916C60`.
A painted bay and exponential-squared haze at density .0056 continue
behind the streets. The camera far plane is 327 m.

`MarketFinish` is attached to Market overview. Adjust contact, radius,
glow, exposure, saturation, corner falloff and split tone there. Disable
it for the left-hand view. Two temporary half-resolution targets are
returned after each pass. Contact shading needs full shadows and a
perspective depth texture. An orthographic view or disabled shadows
uses the colour pass alone. Unsupported shaders fall back to a plain blit.
No project quality tier, renderer package or UI camera changes are needed.

### Checks and limits

- The layout validator, all 22 start offsets, clearances at 12 roof
  panels, eight street approaches, four full lines and their side exits
  and all three rails passed the fitting pass. The navigation probe
  counted 30,173 connected samples including the adjacent streets.
- The six variants and all 18 installed bays share the timber. Both
  the goods and paint changes were undone in the Editor with the original
  nested prefab link preserved. All 83 imported models and 43 maps are
  scene dependencies. No temporary authoring script ships in the scene.
- The route and swap captures use the queue's private fitting checkout.
  The final committed test and build request numbers, exact snapshots and
  remaining checks belong to the PR. The tests in the branch check the
  shared frame, colour atlas, cover tick, flat materials, approaches,
  service contacts, camera and roster of six groups.
- For orientation, a Play Mode stress sample with 74 walkers, Ultra,
  D3D12 and an RTX 4070 recorded two 480-frame windows per view at 1080p.
  Median frame intervals at the crossing were 11.98 and 13.36 ms, with
  95th percentiles of 15.01 and 20.06 ms. The two aerial medians were
  12.44 and 12.11 ms. There were occasional spikes up to 86.58 ms.
  This measures an Editor run with an offscreen camera. Standalone and
  target-hardware performance need their own measurements.
- [Editable sources, texture channels, imports and credits](../../ArtSource/Market/README.md).
  The approval of the integrated square and an independent review of the
  latest commit are separate from the earlier pilot approvals.
