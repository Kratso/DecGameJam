# Painted cast for El mercado

> Use [Live](../../Assets/Characters/Live/) for game actors and [PaintedCast](../../Assets/Characters/PaintedCast/) to edit their source models. Both use the production controllers. See the [market guide](market-integration.md).

[Issue #44](https://github.com/Kratso/DecGameJam/issues/44) · [G1 claim](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8181333349) · [MVP handoff](multiplayer-mvp.md#character-modelling-and-rigging)

## Goal

Use the same painted wooden figures for neighbours and players. Make the pigeon read as an ordinary city pigeon sculpted from the same wood, with a working lower beak pivot and no visible mechanism.

## Dependencies and shared assets

#40 is complete. Read the Alba bind rig, Human01RoundHands and Paloma01 contact conventions without changing them. Coordinate live assignment with #42, #52 and #53. Preserve scene, network roots, collider radius (0.28 m), avatar, controllers, animation clips and settings.

## Phase 1 — Modular model library

- David with Codex on `feature/44-1-painted-cast` owns the new `Assets/Characters/PaintedCast` library, its isolated checks, `tools/painted_cast` and this guide.
- Prototype Alba and Bruno on the same skeleton, then make the full twelve looks and the pigeon. Supply editable sources, tintable wood, optimized meshes, tangent normals, prefab variants, review sheets and a compatibility table.
- Validate one-metre units, feet at ground, +Z facing, 1.75 m reference body, 0.35 m bird, shared finishes and pivot continuity. Check import, rig references, LODs, bounds and existing poses using the queue with Unity 6000.6.7f1. Run repository checks and review in the market.

![The twelve painted neighbours and the pigeon in the market](painted-cast/all.jpg)

## Open a figure

Drag a [prefab](../../Assets/Characters/PaintedCast/Prefabs/) into an empty scene in Unity 6000.6.7f1. Place the root at floor level at scale one, looking along +Z. The prefabs contain the LOD group and material assignments. The FBX by itself contains all three resolutions at once. Switch between the LODs in the Inspector to compare the same pose.

- The human rig uses the 78 bone bindings from the existing Alba export. The common unadorned head reaches 1.75 m in the reference pose. Hair and hats add height. Body, speed, controller, root and the gameplay capsule stay independent of the outfit.
- The pigeon uses a 0.35 m reference height and the eight existing Paloma01 pivots. A hidden Key transform preserves the animation path. The ten bindings also include `Body/Head/BeakLower` and `Body/Head/BeakSocket`. At rest both beak halves meet. Rotate the lower joint by +27° around local X to test clearance. The socket belongs to the head and points forward along +Z. Keep it empty until the gameplay team assigns an upgrade.
- The Animator references the [market controllers](market-motion.md), with root motion off. For a bench test use its existing local seating marker at (0, 0, 0.52). Inspect the clips as fit references. This library defines no motion, equipment or network behaviour.
- The human prefabs are FBX variants. The bird prefab references the FBX meshes directly, with the extra FBX conversion node removed to keep the original paths. If a skeleton changes, use **Humanos vs Palomas → Painted cast → Rebuild library variants** after import and inspect the resulting prefab diffs. The rebuild owns the fourteen generated prefab definitions.
- One active skinned renderer, one submesh and one material per figure. Screen-height thresholds are 20%, 7.5% and 0.2% before the project's LOD bias. All three meshes live in one FBX and share the same rig. LODs reduce visible triangles. They do not stream mesh memory.

## Modelling and finish

The [editable sources](../../tools/painted_cast/) rebuild each part in Blender 5.1.1 at metre scale, Z up, −Y forward. The masters keep individual pieces with packed images and an unkeyed inspection pose. Turn on overlays, reveal the armature and clear the pose to see the bind position. The game meshes are independently tessellated from the same shapes. They keep the eyes, mouth, silhouette and beak joints. Finer trim, highlights and small hardware simplify at a distance.

The two original image-generated sheets are [beech](../../tools/painted_cast/source/Beech.png) and [painted enamel](../../tools/painted_cast/source/Enamel.png). They provide the wood grain and brushwork. The atlas builder adds original anchor, zip, rib, straw and stitching patterns. [Paint](../../Assets/Characters/PaintedCast/Surfaces/Paint.png) is sRGB. [Relief](../../Assets/Characters/PaintedCast/Surfaces/Relief.png) is a positive-Y tangent-space normal map derived from the finish height field. Both are 2048 × 2048 with mipmaps. Large ornaments use geometry. UVs reuse the same material regions, so changing a tint does not require baking another atlas.

The `Finish` vertex attribute carries paint in RGB and smoothness in alpha. The upper alpha range also marks brass. Preserve alpha when repainting. The shader handles the vertex palette in both project colour spaces. FBX import preserves normals, generates tangents, disables clip import and CPU readability and remaps the material to [PaintedWood](../../Assets/Characters/PaintedCast/Surfaces/PaintedWood.mat).

### Outfits and budgets

The *Default* column names the shipped look. The optional looks live in the source wardrobe. Each combination replaces the garment shell, sleeves and hat, shortens concealed hair and preserves the wearer's face, limbs, shoes and skin tone. The table lists the combinations selected for this phase. Keep other combinations in preview until their clearance is checked.

- **Sail** uses the sailor blouse and straw hat. Alba's default is Sail.
- **SailCap** pairs that blouse with the green cap.
- **Track** uses the blue jacket and green cap.
- **TrackStraw** pairs that jacket with the straw hat.

| Figure | Default | Additional fittings | Master tris | LOD 0 | LOD 1 | LOD 2 |
| --- | --- | --- | ---: | ---: | ---: | ---: |
| Alba | Sail | Track, TrackStraw, SailCap | 76882 | 18346 | 7266 | 3902 |
| Bruno | Track jacket, glasses | Track, Sail, TrackStraw, SailCap | 74688 | 18104 | 7116 | 3654 |
| Dani | Headphones, V jacket | Sail | 77384 | 19332 | 7892 | 4240 |
| Hugo | Linen suit | Track | 74912 | 17564 | 6586 | 3340 |
| Inés | Orange apron | Sail | 81470 | 20070 | 8090 | 4004 |
| Iris | Diagonal sweater | Track | 66812 | 16042 | 6020 | 3046 |
| Lena | Fitted top | TrackStraw | 70658 | 16696 | 6122 | 3102 |
| Leo | Polo and cap | Sail | 82294 | 19892 | 7590 | 3988 |
| Nico | Varsity jacket | Track | 70438 | 17840 | 6854 | 3534 |
| Paco | Waistcoat | SailCap | 72746 | 17044 | 6242 | 3146 |
| Rosa | Pink blouse | TrackStraw | 85442 | 19994 | 7248 | 3516 |
| Violeta | Lavender cardigan | Track | 77676 | 18410 | 7206 | 3868 |
| Base | Bare wood | — | 45724 | 10370 | 3656 | 1850 |
| Paloma | Painted wood | — | 31164 | 8296 | 3484 | 2018 |

![A full-size fitting of Alba and Bruno next to the pigeon](painted-cast/hero.jpg)

![The hinged lower beak during the clearance check](painted-cast/beak.jpg)

## Rebuild from source

Run from the root with Blender 5.1.1 on PATH. The optional atlas step needs Python, Pillow and NumPy. Use a disposable checkout if you intend to regenerate the tracked FBXs. Blender can write fresh binary identifiers and timestamps even when the mesh is unchanged.

```powershell
$cast = 'Base Paloma Alba Bruno Dani Hugo Ines Iris Lena Leo Nico Paco Rosa Violeta'.Split(' ')
$out = 'Builds/Reparto-v02'
python tools/painted_cast/finish.py
blender -b --factory-startup --python-exit-code 1 --python tools/painted_cast/build.py -- $out $cast --master --views hero back --size 1050 --samples 14
blender -b --factory-startup --python-exit-code 1 --python tools/painted_cast/build.py -- $out Paloma --master --preview --views side open
blender -b --factory-startup --python-exit-code 1 --python tools/painted_cast/closet.py -- $out
blender -b --factory-startup --python-exit-code 1 --python tools/painted_cast/build.py -- $out $cast --views hero --size 840 --samples 9
blender -b --factory-startup --python-exit-code 1 --python tools/painted_cast/build.py -- "$out/Taller" Alba_Track Bruno_Sail --models-dir "$out/Taller/Models" --views hero
```

Open `Blender/<name>.blend` under the output directory to sculpt a single figure. In `Taller/Armario.blend`, choose a View Layer to inspect one of the thirty setups on the same human rig. Identical pieces are linked. The first twelve layers are the regular cast, layer 13 is Base and 14–30 are fittings. To carry adjustments into every resolution, edit the shared section profiles or palette and rebuild. Manual changes to an individual .blend do not flow back into the procedural sources. Review medium or distant resolution using `--preview --views hero --lod 2` or `--lod 3`. Generated .blend files, rendering studies and packages stay outside version control.

## Verification and handoff

1. Stage the new library and its .meta files, then run `python tools/check_repository.py`.
2. Run `python tools/unity_queue.py test --mode editmode --agent codex --filter PaintedCastChecks`. Collect the reported request using `python tools/unity_queue.py wait <number>`.
3. Check all three meshes for material, UVs, tangents, finish, budgets, bones and bounds. Tests sample all 26 human and 24 pigeon clips on LOD 0, contact and fitting clips on LOD 1 and 2, and 33 points of Walk. They check a 5 mm ground tolerance, root stability, motion and isolated beak opening at all distances.
4. In a disposable copy of El Mercado, place the figures at the stalls and bench. Compare the three levels at the same camera. Review shaded faces, hat clearance, seat alignment, wings, and the closed and open beak. The [existing character](character-animations.md) and [neighbour](market-neighbours.md) checks still apply to the untouched source library.

The existing project supplies the original rig, contact conventions and clips. The new meshes, paint palettes, details, shader and image-generated finish inputs were produced for this project. The market review images use the environment from [PR #85](https://github.com/Kratso/DecGameJam/pull/85) in a separate test checkout.

## Later phases — Animation and gameplay

See [live motion](live-motion.md) for the integrated timings, outfit changes, interruptions and multiplayer checks.
