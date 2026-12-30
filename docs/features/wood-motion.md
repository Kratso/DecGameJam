# Wooden motion studies

[Issue #44](https://github.com/Kratso/DecGameJam/issues/44) · [G2 claim](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8183940835) · [Animator follow-up](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8188606913) · [Contact rules](multiplayer-mvp.md#animation-and-contact-timing)

## Goal

See the same weighted walk on a neighbour and a player. See the pigeon push off, flap hard and remember its feet a beat late. Review these two performances before changing the live library. Start with new poses and curves. Preserve the existing rig, scale, controller interface and timing.

## Dependencies and shared assets

The base project supplies Human01RoundHands and the eight Paloma01 pivots. The [painted models in G1](https://github.com/Kratso/DecGameJam/pull/91) are an additional fitting check. Both review controllers also work on the original cast. Keep the two pilots in Assets/Characters/MotionStudies. Keep authoring sources under tools/wood_motion. Do not edit the existing clips, prefabs, controllers, shared scenes, package manifest, project settings or gameplay.

## Phase G2 — Walk and takeoff

- David with Codex owns `feature/44-2-motion-pilots`.
- Human walk. Two alternating steps, grounded heel and toe roll, readable changes of weight and a continuous loop. Test the same motion on Alba and Bruno. The motor owns horizontal movement.
- Pigeon takeoff. Short gather, a forceful downstroke and staggered foot recovery. Check both launch points. Keep the winding key hidden on the painted model and the beak available. The motor owns ascent.
- Check root stability, feet, wing clearance, bindings and transitions using the shared queue on Unity 6000.6.7f1. Run `python tools/check_repository.py`. Review the poses at normal and half speed from the side and from a tracking camera in the plaza.
- Leave the issue open. Art review comes before calibration in the shipping controller or replacement of any clip.

## Review in Unity

Open **Humanos vs Palomas → Motion studies → Preview in Animator**. Choose Alba, Bruno or Paloma. Check both human speeds, pause and drag the frame slider to 5 and 22. The window shows the active review controller, pose number, clip weight and the lowest point on the visible human shoes in millimetres. The horizontal line is the support plane. Use the half-speed toggle to check weight transfer. The preview runs in its own temporary Editor scene and closes without saving. It uses the painted character if installed and labels the original fallback. Tick **Modelo original** to force the original look with the same motion. The longer original boots use WalkPace even at 0.93 m/s. A warning identifies a stale first-pass Walk even when its GUID is unchanged.

For a separate test in context, use disposable scene instances. For a painted look, bring in G1 separately. No production prefab needs a reference to a review asset.

| Instance | Review controller | What to check |
| --- | --- | --- |
| AlbaAnimated and BrunoAnimated | `WalkReview` | Keep Apply Root Motion off. Set `Speed` to 1 in Ground. Translate at 0.93 m/s. Repeat three cycles. Watch the supporting foot and check the seam from behind. |
| A temporary walking human | `WalkPace` | Compare the walk at 0.93, 1.13, 1.40 and 1.59 m/s with a start and a stop. At 1.40 m/s, `Speed` is 1.24479. This preview contains Ground only. |
| Paloma01Animated | `TakeOffReview` | Enter from Ground, then separately from Perch. Set `Perched` false and `Airborne` true. Look for two beats, different foot folds, then the existing Fly state. |

`Walk.anim` contains humanoid curves. No object root advances. The 64-frame cycle at 60 Hz covers two 0.496 m steps at the [walk blend point](../../Assets/HumanosVsPalomas/Runtime/Crowds/PedestrianVisual.cs). In Blender frame 64 closes the loop with frame 0, and playback ends on 63. Bruno can start 19 frames ahead in the same cycle to compare weights across outfits.

`TakeOff.anim` contains Transform curves below the root. The non-looping action has 49 samples across 48 intervals at 60 Hz. Body motion is relative to the motor. The wing pivots sweep out of the torso and the tail counters the pitch. Neither the key nor the beak has an animation binding.

| Action | Frames | Acting notes for the first review |
| --- | --- | --- |
| Walk | 0, 5, 16, 21, 27, 32 | Lead with the heel. Let the hips settle after contact. Pass, rise, roll over the toe, then mirror the weight on the other side. |
| TakeOff | 0–8 | Glance and gather. Check both feet against the starting plane as the wings open. |
| TakeOff | 15, 20, 25, 29 | Drive down, hang and fold the feet four frames apart. Keep the head readable against the wings. |
| TakeOff | 35, 45–48 | Give the second stroke a distinct accent, then pitch into flight. |

### What to compare in the Animator

The first G2 review used the new clip. With Apply Root Motion off, the Animator discarded the body’s vertical travel, sway and heading. Direct clip sampling bypassed that extraction. In the flat plaza at 0.93 m/s the painted Alba sole was 21.72 mm above the plane at frame 5 and 36.39 mm below it at frame 22. Baking the three root channels into the pose restores the Blender motion and keeps the motor anchor still. The lowest sole stayed within 0.05 mm of the plane over 64 whole frames on this rig. Use the Animator to measure contacts after each bake.

[HumanMotor](../../Assets/HumanosVsPalomas/Runtime/HumanMotor.cs) defaults to 1.4 m/s. At this speed the shipping blend gives the current Run about 24.5% weight even with WalkReview. That override is for testing the original state graph. For an isolated walk at player and crowd speeds use the separate WalkPace preview.

- Use the existing mapping from [PedestrianVisual.Stride](../../Assets/HumanosVsPalomas/Runtime/Crowds/PedestrianVisual.cs). Below 0.93 m/s, Speed is velocity divided by 0.93. Above it, add 1 to the fraction between 0.93 and 2.85 m/s. Smooth the value over 0.08 seconds.
- The Ground tree plays the same Walk at different rates through 1.60 m/s. For a new walk sample at speed `v`, set its threshold using the mapping above and its time scale to `v / 0.93`. Faster motion blends toward the existing Run. Other states, jumps and network play remain outside this preview.
- During idle blends the rigid shoes can intersect the plane even when both input poses are supported. The layer’s IK pass lets WalkContact measure both shoe rims in foot space and raise the visual body by the penetration depth. It never writes to the driver or the object root. The painted figures use the LOD group and the original figures use the older boot profile. Check these profiles if the rig, LOD setup or shoes change. This assumes a level surface at the visual anchor.
- For the bird, inspect `Base Layer.Flight.TakeOff` in isolation from frame 0 to 48. Then compare a real launch from both surfaces.

[PigeonMotor](../../Assets/HumanosVsPalomas/Runtime/PigeonMotor.cs) begins ascent immediately. The first eight frames of planted feet are relative to the root and the controller blends into the gather while rising. Compare the studio and in-engine beats before deciding on a visual adjustment. Keep input response and network timing intact. Coordinate changes to the live blend with #42, #52 and #53.

## Edit and rebuild

1. Use Blender 5.1.1 at the repository root. Choose a fresh output directory to preserve previous hand edits. The default path through the script only needs the original rigs in the checkout. It disables FBX animation import. The pigeon fallback builds a skeleton from the rigid mesh pivots.

   ```sh
   blender --background --factory-startup --python-exit-code 1 --python tools/wood_motion/author.py -- --out Builds/MotionPilot
   ```

   For the painted cast, append `--masters <G1-master-directory> --actor Alba Bruno Paloma` with the three packed G1 files named by actor. The rig space and exported poses are the same. Keep all working files outside Assets.
2. Tune the timing and pose charts in [moves.py](../../tools/wood_motion/moves.py), or edit the actions directly in the output directory. With direct edits, keep the rig, frame range and animated channels. Run the same command with `--resample` to read the edited actions without replacing them. The canonical files for Unity are `Alba-Walk.json` and `Paloma-TakeOff.json`. Bruno is a second fitting of Walk.
3. In the Editor choose **Humanos vs Palomas → Motion studies → Bake from Blender samples** and select that output directory. The tool uses a preview scene and the avatar bind rotations to get human muscles. For the bird it converts model-space poses to local transforms. It compares reduced curves with the dense curves at quarter-frame intervals. Re-baking writes the two review clips in place to keep their GUIDs.
4. Stage any intended changes and run `python tools/check_repository.py`. Use the shared [Unity queue](../workflows/unity-queue.md) for all agent verification. The review tests can run independently of G1.

   ```sh
   python tools/unity_queue.py test --agent codex --filter "HumanosVsPalomas.MotionStudies.MotionChecks"
   ```

## Acceptance for this pass

- Only Walk and TakeOff are overridden, one per controller. Check clip bindings, finite curves, frame rate, duration, root stability and matching loop values and tangents.
- At the walk anchor, the flat part of the support foot should travel less than 2 mm in world space after accounting for translation. Check soles against the ground within 5 mm during Animator playback, including acceleration and braking in WalkPace. At steady walking speeds check timing and require at least 99.9% Walk weight. Check animated mesh bounds on the base cast and on every painted LOD when present.
- Compare two instances at each key time, one playing the isolated state and one sampling the authored clip. Keep the checked landmarks within 1 mm and 0.15 degrees. Cover the hips, head, hands and feet plus the pigeon body, head, wings, tail and feet.
- Test both rigid wings for clearance. Check planted feet through frame 8, lift and transition to Fly from ground or perch at 30 and 60 Hz.
- Review at speed, in slow motion and from a rear view. Watch the shoulder counter-rotation, the swing of the rigid hands and the delay in the feet. These are provisional art criteria for the next review. Capture feedback with the view and frame number before extrapolating to other clips.
