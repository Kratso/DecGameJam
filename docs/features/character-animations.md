# Character animations

> **Legacy reference.** Start new work with the [production market and painted cast](market-integration.md). These earlier assets remain available for compatibility checks and comparison scenes.

Issue [#22](https://github.com/Kratso/DecGameJam/issues/22)

## Play the characters

Drag [Human01Animated](../../Assets/Characters/Human01/Human01Animated.prefab)
or [Paloma01Animated](../../Assets/Characters/Paloma01/Paloma01Animated.prefab)
into a temporary scene in Unity **6000.6.7f1**. Add a floor at Y = 0. Start
Play Mode, select the instance in the Hierarchy and open **Window → Animation
→ Animator → Parameters**. Both characters start in Idle.

| Parameter | How to use it |
| --- | --- |
| `Speed` (float) | Blend from Idle at 0 through Walk at 1 to Run at 2. |
| `Airborne` (bool) | Turn on for TakeOff → Fly. Turn off to Land and return to the ground blend. |
| `Celebrate` (trigger) | Play a celebratory jump on the ground. |

All 50 clips are editable in the model's `Animations` folder. They animate the
body relative to the prefab root. Leave **Apply Root Motion** off. A controller
or navigation system supplies travel and facing. As starting points for matching
foot speed, try 0.93 and 2.85 m/s for human walk and run, and 0.21 and 0.58 m/s
for the pigeon. The `Speed` parameter is a blend value, independent of m/s.

### Human01 · 26 clips

The animated variant uses the Humanoid avatar `Human01RoundHands` to leave
the finger joints in their original pose. The source avatar maps the rounded
hands as articulated fingers and distorts them. Neighbours that share this
model can use the same prefab, clips and controller.

| From | Control | Motion |
| --- | --- | --- |
| Ground | `Waiting` or `Reading` (bool) | Hold Wait or ReadPaper. Turn off before the next ground action. |
| Ground | `BuyPaper`, `PostLetter`, `WindowShop`, `ChangeOutfit` | Receive the paper, post a letter, browse for 4 s or mime changing clothes for 3 s. |
| Ground | `Sitting` (bool) | SitDown → Seated. Turn off to StandUp. |
| Seated | `Feed` | Scatter crumbs for 5 s, then return to Seated. |
| Ground | `Wave`, `Point`, `Jump` | Greet, point out a target or jump in place. |
| Ground | `DodgeLeft`, `DodgeRight`, `Hit` | Sidestep or recoil, then recover. |
| Ground | `Fall` | Fall and stay Down. Fire `GetUp` from Down to stand again. |

For the [market bench](../../Assets/HumanosVsPalomas/Prefabs/Bench.prefab),
align the character root with the bench's forward direction at local
`(0, 0, 0.52)` before sitting. The scene's Banco interaction marker faces
the seat and is an approach point. The seated animation faces away from the backrest.

### Paloma01 · 24 clips

The Animator drives the existing Body, Head, Key, Tail, wing and leg pivots.
Keep those names and the model hierarchy when reusing the clips.

| From | Control | Motion |
| --- | --- | --- |
| Ground | `Perched` (bool) | Settle on the perch. Clear to return to ground movement. |
| Ground or Perch | `Scan`, `Mark` | Look for a pedestrian or signal a suspect. |
| Ground | `Peck`, `Hop`, `Preen`, `Ruffle`, `WindUp` | Peck twice, spring up, groom a wing, shake feathers or wind the key. |
| Fly | `FlightMode` (float) | 0 flaps, 1 glides and 2 hovers. |
| Fly | `BankLeft`, `BankRight`, `MarkAir` | Bank to either side or mark in flight, then resume flying. |
| Fly | `Aiming` (bool) | Hold Aim while lining up a dive. Clear to resume flight. |
| Fly, Aim or Perch | `Dive` | Dive → PullUp → Fly. PullUp lasts 2 s. Clear `Aiming` for normal flight. |
| Ground, Perch, Fly, Aim, Dive or PullUp | `Stunned` | Play a 3 s dazed recovery. Clear `Airborne` to stay grounded afterward. |

Use triggers once from the indicated state. Let one-shot actions finish before
starting another. For a perch launch, clear `Perched` when you set `Airborne`.
A direct dive from Perch also works. Set `Airborne` during that dive to keep
flying after the pull-up.

## Goal

Give the [human](human-character.md) and [wind-up pigeon](paloma-character.md)
motion that reads at street level and from above. Humans and neighbours share
the same performances for the [market errands](palomas.md). These are gestures
only. Travel, input, props, outfit swaps, hit detection, scoring and timing
rules belong to gameplay. Human flight is a bonus animation.

## Dependencies and shared assets

The models from #16 and #18 remain unchanged. This phase owns the new animations,
controllers, animated prefabs and Editor checks under `Assets/Characters/`
and the built-in animation module in the manifest and lockfile. No scene,
existing prefab, material, FBX import or project settings edits.

## Phase 1 — Character motion libraries

- Kratso (Codex) owns `feature/22-1-character-animations`.
- Accept both animated variants when they start in Idle and play the listed
  movement, flight and action clips in place. Verify that loops join and
  one-shots reach their intended destinations.
- Run `python tools/check_repository.py` after staging. Use the
  [shared queue](../workflows/unity-queue.md) for Unity verification and
  report the final commit, snapshot and results in the PR.
- To review, run **Humanos vs Palomas → Legacy → Check character animations**. The
  check samples both variants in a temporary preview scene and reports the
  clip counts in the Console. Then try the parameters above, including the
  bench, both landing sequences and an interrupted dive. Check contact,
  silhouettes and loop continuity in the Scene view.
