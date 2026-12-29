# Wooden motion studies

[Issue #44](https://github.com/Kratso/DecGameJam/issues/44) · [G2 claim](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8183940835) · [Contact rules](multiplayer-mvp.md#animation-and-contact-timing)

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

Use disposable scene instances. For a painted look, bring in G1 separately. No production prefab needs a reference to either review asset.

| Instance | Animator override | What to check |
| --- | --- | --- |
| AlbaAnimated and BrunoAnimated | `WalkReview` | Keep Apply Root Motion off. Set `Speed` to 1 in Ground. Translate at 0.93 m/s. Repeat three cycles. Watch the supporting foot and check the seam from behind. |
| Paloma01Animated | `TakeOffReview` | Enter from Ground, then separately from Perch. Set `Perched` false and `Airborne` true. Look for two beats, different foot folds, then the existing Fly state. |

`Walk.anim` contains humanoid curves. No object root advances. The 64-frame cycle at 60 Hz covers two 0.496 m steps at the [walk blend point](../../Assets/HumanosVsPalomas/Runtime/Crowds/PedestrianVisual.cs). In Blender frame 64 closes the loop with frame 0, and playback ends on 63. Bruno can start 19 frames ahead in the same cycle to compare weights across outfits.

`TakeOff.anim` contains Transform curves below the root. The non-looping action has 49 samples across 48 intervals at 60 Hz. Body motion is relative to the motor. The wing pivots sweep out of the torso and the tail counters the pitch. Neither the key nor the beak has an animation binding.

| Action | Frames | Acting notes for the first review |
| --- | --- | --- |
| Walk | 0, 5, 16, 21, 27, 32 | Lead with the heel. Let the hips settle after contact. Pass, rise, roll over the toe, then mirror the weight on the other side. |
| TakeOff | 0–8 | Glance and gather. Check both feet against the starting plane as the wings open. |
| TakeOff | 15, 20, 25, 29 | Drive down, hang and fold the feet four frames apart. Keep the head readable against the wings. |
| TakeOff | 35, 45–48 | Give the second stroke a distinct accent, then pitch into flight. |

Two integration decisions remain. [HumanMotor](../../Assets/HumanosVsPalomas/Runtime/HumanMotor.cs) defaults to 1.4 m/s, where the controller mixes the walk with the current run. [PigeonMotor](../../Assets/HumanosVsPalomas/Runtime/PigeonMotor.cs) begins ascent immediately. The first eight frames of planted feet are relative to the root and the controller blends into the gather while rising. Compare the studio and in-engine beats before deciding on a visual adjustment. Keep input response and network timing intact. Coordinate changes to the live blend with #42, #52 and #53.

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
- At the walk anchor, the flat part of the support foot should travel less than 2 mm in world space after accounting for translation. Check soles against the ground within 5 mm. Check animated mesh bounds on the base cast and on every painted LOD when present.
- Test both rigid wings for clearance. Check planted feet through frame 8, lift and transition to Fly from ground or perch at 30 and 60 Hz.
- Review at speed, in slow motion and from a rear view. Watch the shoulder counter-rotation, the swing of the rigid hands and the delay in the feet. These are provisional art criteria for the next review. Capture feedback with the view and frame number before extrapolating to other clips.
