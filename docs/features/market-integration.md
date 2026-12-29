# El mercado · Production assets

[Scene and environment](https://github.com/Kratso/DecGameJam/issues/43#issuecomment-8202022903) · [G5 integration](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8202021054) · [Audio and deferred SFX](https://github.com/Kratso/DecGameJam/issues/56#issuecomment-8202024745)

## Where to start

Open [ElMercado.unity](../../Assets/HumanosVsPalomas/Scenes/ElMercado.unity). The Windows player and the Market Development profile share the same first enabled scene. It contains **Sol de azulejo**, the Mediterranean square with the town hall, six groups of stalls, four paving materials and the market lighting pass. The scene keeps its original GUID so existing references lead to the new square.

![The fitted square and its six stall groups](mercado/sol/layout.jpg)

| For new work | Use these assets |
| --- | --- |
| Buildings, stalls, paving, props and lights | [Market](../../Assets/HumanosVsPalomas/Market/), [editing the plaza](mvp-g-market.md) and [Blender sources](../../ArtSource/Market/README.md). Use **Humanos vs Palomas → Edit market stall** to change the goods or cloth. |
| Playable actors and neighbours | Start with [Live](../../Assets/Characters/Live/). The [solo player prefabs](../../Assets/HumanosVsPalomas/Prefabs/Players/) and [online variants](../../Assets/HumanosVsPalomas/Resources/) keep the game components. [PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/Resources/PlazaCrowd.asset) lists the twelve public looks. |
| New models, garments and textures | Edit the [painted cast](painted-cast.md) with its [source tools](../../tools/painted_cast/). Keep [MarketFittings](../../Assets/Characters/MarketFittings/) aligned with the live skeleton at all three distances. |
| Movement and interactions | Follow the [motion authoring guide](market-motion.md) and [gameplay bindings](live-motion.md). [MarketMotion](../../Assets/Characters/MarketMotion/) contains both controllers. The approved Walk and TakeOff in [MotionStudies](../../Assets/Characters/MotionStudies/) remain production assets. |
| Sound | Use the [J2 mixer and controls](market-audio.md). The [J3 action SFX pass](market-audio.md#j3-complete-action-sfx) is still pending. |

## Legacy and compatibility

The earlier wooden dressing, structures, props and `Prefabs/CoveredStalls.prefab` are legacy. The market stall kit is under `Market/Prefabs/Stalls/`. The comparison scenes La Rotonda and Las Gemelas still use earlier art. **Legacy → Fit wooden models** is disabled on ElMercado.

The old Human01, Paloma01 and Neighbours visuals and clips are reference fixtures. The rig tools still read bind poses and pivots from them. Keep those dependencies and the original hand props for comparison scenes. The **Legacy** menu checks those references. Use the production check below for new work.

## G5 · Integration and review

David1705 with Codex owns `feature/44-5-market-integration` from main `6b9f163`. This single integration carries the fitted environment from #85, the production assets and live bindings from #91–94 and the J2 mix from #90 and #95. The isolated two-clip review controllers remain in [the pilot study](https://github.com/Kratso/DecGameJam/pull/92). The live graphs already include both clips. Keep the guest clock in #89 separate.

1. In Unity 6000.6.7f1 run **Humanos vs Palomas → Check production market** to verify the saved entry scene, fitted assets and active cast. Run **Check map layout** in ElMercado for poses, references and clearance.
2. Follow the [queue workflow](../workflows/unity-queue.md) for both test suites, a normal Windows build and the [development build](live-motion.md#reproduce-the-checks). Launch each. Compare the crossing, stalls, kiosk and street from ground level and a roof.
3. In solo play try **1**, **E** at the kiosk, the open paper, **C** at a rack and **2** for the pigeon. Take off with Space and check **F8**. In the development player use **F6** offline to inspect all 50 clips. Verify the normal player excludes the review controls.
4. Verify the paired sale, reading, hit and redraw tests. Record the tested commit, any remaining two-PC checks and review status on the consolidated PR. Use one independent approval on the latest head and a single squash merge.
