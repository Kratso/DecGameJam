# Wooden cast in motion

> **Production library.** The [live cast](live-motion.md) and [painted source prefabs](painted-cast.md) share these controllers. The G3 plan below describes the earlier isolated review. Start new work from the [production market](market-integration.md).

[Issue #44](https://github.com/Kratso/DecGameJam/issues/44) · [G3 claim](https://github.com/Kratso/DecGameJam/issues/44#issuecomment-8189907169) · [Timing contract](multiplayer-mvp.md#animation-and-contact-timing)

## Goal

Review a full set of fifty original performances for the existing characters. Preserve the approved human walk and pigeon takeoff from [G2](https://github.com/Kratso/DecGameJam/pull/92). Rebuild the remaining 25 human and 23 bird actions. Read the paper between two real hands and follow every object through its contact, release and interruption.

## Dependencies and shared assets

The base project supplies the Human01RoundHands rig, Paloma01 pivots, state graphs, errand props and interaction anchors. G1 adds optional painted looks. Keep the two approved clips, their GUIDs and shared Blender helpers identical to G2. Own the new review assets under `Assets/Characters/MarketMotion`, `tools/market_motion`, the animation skill and this guide. Keep production controllers, existing clips, drivers, scene assets, shared prefabs, host decisions and networking unchanged. Coordinate live consumption with #42, #46, #50 and #53.

## Phase G3 — Complete movement library

- David with Codex owns `feature/44-3-market-motion`. Work in an isolated checkout of origin/main.
- Calibrate paper, letter, bench, crumbs, display and garment gestures to actual geometry and published times. Author expressive performances with planted weight, delayed secondary motion and a clean handoff to the next state.
- Preserve the clip names, clocks, loop intent, pivots, support plane and the two approved takes. Check all 50 through the Animator and exercise actual props, transitions, cancellations and floor clearance in Unity 6000.6.7f1. Compare both base and painted figures at low and high rates. Run the existing character and neighbour checks and `python tools/check_repository.py`.
- Review the actions individually and in sequences at normal and reduced speed. Keep scene changes disposable. Supply a reviewer package, editable actions and a gallery. Document measured results, remaining integration and reproduction steps on the draft PR. Keep #44 open for the team handoff.

## See the animation in Unity

1. Use **Unity 6000.6.7f1**. All twelve looks, fittings and the pigeon are in the checkout. Run **Humanos vs Palomas → Check production market** first.
2. In **Humanos vs Palomas → Market motion → Preview in Animator** select a take. The preview creates and disposes its own scene. Choose the family, group and action. Play, scrub, orbit, zoom and compare the time, active clip weight and costume. Toggle **Suelo** to see a removable reference plane at ground height. Use the **Legacy** toggle for rig comparisons only. A missing painted model is an error. An outfit confirmation needs both a painted character and a matching fitting. The articulated lower bill is optional on the original pigeon.
3. Start with **H.ReadPaper** at 37, 61 and 111. Look along the page edges and check both hands while the eyes move above the fold. Then try **H.BuyPaper** at 52 and 66, **H.PostLetter** at 82 and 83, **H.Feed** around each throw and **P.Peck** at 44 and 45. Scrub back through the same poses. Check **H.ChangeOutfit** at 179 and 180.
4. Follow a full seated turn from the side. Watch a fall settle into Down and check that recovery is a separate choice. Compare wing clearance, head lead, leg tuck and tail braking across TakeOff, Fly, Glide, Hover, Aim, Dive, PullUp and Land. Human flight and the free gestures remain available for review without adding new gameplay commands.

The library contains one new performance per existing clip name, including the bonus actions. [Take.cs](../../Assets/Characters/MarketMotion/Take.cs) maps each ID to the state path, duration in 60 Hz intervals and loop flag. Its paths disambiguate human and pigeon clips that share a name. The two approved pilots are the only clips under `MotionStudies`. Everything else lives under `MarketMotion`. These graphs drive the players and neighbours. Locomotion and flight trees can contain more than one take.

### Contact rules

| Action | Presentation to check |
| --- | --- |
| Buy, carry and read | The folded copy rests between the stacks, lifts from 41% to 52% of 2.10 seconds and follows the left palm. Ownership follows the game decision at tick 33 at 30 Hz. Unfold into one open copy as both hands lift. The eyes follow the lines, then peek above the sheet. |
| Post | Guide the stamped letter through the slot before hiding it at 76% of 1.80 seconds. Keep the hand clear of the face of the mailbox. |
| Bench | Align the character at local Z 0.52 facing out. Test both the rounded shorts and the turned legs. Seat height follows clothing thickness. Hands balance the little rebound as the feet dangle. |
| Feed and peck | Launch a group of eight crumbs from the moving wrist at 0.95, 2.40 and 3.92 seconds in the five-second feed. Seek from each launch to restore its arc. In the pecking study the second jab closes the beak and removes the sample crumb at frame 45. |
| Window and wardrobe | Allow four seconds for browsing and three for changing. Model a confirmation at the last frame in the inspector. Preserve the original on cancellation. Hat and jacket follow the same skeleton at all three distances. |
| Reactions and flight | Fall settles into Down until a separate GetUp. A stun performance lasts three seconds. The host owns the penalty clock. Keep airborne motion relative to the motor. The lower bill can move without rotating the tool socket. |

The newspaper, letter, bench and crumbs use the fitted market meshes. Blocks in the inspector stand in for the counter, piles, mailbox, window and ledge at calibrated dimensions. Use the offline F6 viewer in the development player to check contact with the actual buildings and furniture.

## Edit and rebuild

Use Blender 5.1 from the repository root. Start in a new output directory to avoid overwriting manual animation edits. The optional `--masters` directory holds the G1 rest files `Alba.blend` and `Paloma.blend`. By default the builder generates the painted figures in memory and loads the near meshes of the market props. Pass `--masters` to use your own edited copies. The fast `--direct` diagnostic only needs the reference rigs.

```sh
blender --background --factory-startup --threads 2 --python-exit-code 1 --python tools/market_motion/build.py -- --out Builds/Motion/Charts --files Builds/Motion/Blender
blender --background --factory-startup --threads 2 --python-exit-code 1 --python tools/market_motion/build.py -- --out Builds/Motion/Checked --files Builds/Motion/Blender --resample
```

- Use the scene selector in `Humanos.blend` and `Paloma.blend`. Each scene has its own action, edit keys and markers. Work on a copy. Preserve the end key of cyclic actions and omit it from the playback range. Keep 60 fps with base 1 after every import. Importing the bench or paper can set the clock to 24.
- Edit the actor performance in Blender and run the second command on the edited pair. `--only H.ReadPaper` or `--direct` is useful for diagnostics in a separate folder. Build a full set before a Unity rebake. Pose samples contain only the actor. Prop staging illustrates the separate presentation pass. Update `blocking.py` and the corresponding presentation code together when changing a grip or contact time.
- G2 helpers supply the calibrated rig and both approved performances. `timing.py` sets action lengths and beat markers. Human gestures, errands and tumbles build on rigid lengths and joint arcs. Pigeon curves preserve the short neck and rigid wings. World sampling converts Blender axes into Unity metres. The extra shoulder reach used for the counter and slot is muted during export because the existing prop driver already applies it.
- In a disposable authoring checkout select **Humanos vs Palomas → Market motion → Rebuild from Blender charts** and point it at the full set of verified JSON files. This replaces 48 production clips and relinks both live controllers. Inspect the diff and run the suites before sharing. Keep the GUIDs. Machine paths, renders, pose charts, local packages and editable binary libraries stay outside version control.
- On Humanoid retain root orientation and body position in the pose with Apply Root Motion off. For the bird, write local transforms below the locomotion root. Avoid animating the key, scale or tool socket. For Blender and Unity verification see the [project skill](../../.agents/skills/animar-mercado/SKILL.md).

## Integration boundary

The review code binds the existing errand driver once per disposable actor. Reproduce the ordering in [Performance.cs](../../Assets/Characters/MarketMotion/Editor/Performance.cs) when extending the contact system. Evaluate the Animator including support corrections, resolve the authoritative carry state, apply the late prop pose once, then refine the same objects with `PaperGrip`. The fitted mesh swap in the inspector illustrates a successful receipt. Game ownership, networking, rewards, input, throwing, hit results and respawn timers stay with the existing gameplay systems. The approval of a clip does not grant a network event.

After visual review coordinate with owners of the live controllers, drivers and prefabs. Verify with a late arrival, interruption on either side of contact, cancellation, falling and the same action on host and guest at low and high rates before switching references. Keep #44 open through those checks.

## Repeat the checks

```sh
python tools/check_repository.py
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex --filter HumanosVsPalomas.MarketMotion.MotionPlayChecks
```

Wait on each returned request with `python tools/unity_queue.py wait <number> --seconds 900`. The edit suite exercises the original character and neighbour checks, all 50 state and motion bindings, loop seams, supported shoes, the bench lip, object handoffs and cancellations. Play Mode uses the production motors on a separate support with temporary figures at 30 and 120 Hz. The package can also be tested in a separate clean checkout with both the G1 and G3 test namespaces.

### Observations from the fitted cast

- All 50 saved Blender scenes use 60 Hz. Reopening and resampling produced matching charts with 5,686 samples, including the duplicate closing key of each cycle. Rebuilding with the project rigs alone reproduced the same joint positions.
- A local fitting sweep sampled 57,886 final poses across 1,994 combinations. Each human clip was checked against 12 looks with and without a clothing change, three distances and the original figure. Each pigeon clip used three distances and the original rig. Dense checks on the two reference figures were supplemented with sampled frames on the other looks. The lowest measured floor clearances were −1.21 mm in a human fall and −0.04 mm on the bird, within the 5 mm support threshold.
- At the ordinary motor walk speeds the original blend settings put 24.5% run into the human walk and 37.8% into the pigeon walk. The review graphs use the walk at its adjusted cadence. On a flat section of the bird's left support at 0.35 m/s the measured travel went from 5.79 to 0.07 mm at 120 Hz.
- For Alba, the largest difference in palm height and depth between the saved Blender pose and the Unity pose after the arm pass was 0.12 mm across buying, reading, posting and feeding. Both open edges of the sheet grip the round hands by about 4–4.5 mm. The reference mailbox plane retained 18.3 mm of clearance on the painted figures.
- The front slat has a 21 mm bevel and sits at 610 mm, below the lateral rivets. Check triangle edges through the bevel as well as mesh vertices. For the two reference looks and the original character the sampled seated and feeding support error remained below 2.3 mm. The [live outfit variants](../../Assets/Characters/MarketFittings/) are production dependencies.
