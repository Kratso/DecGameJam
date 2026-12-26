# Player movement and test team selector

Issue [#26](https://github.com/Kratso/DecGameJam/issues/26)

## Try it

Open [ElMercado](../../Assets/HumanosVsPalomas/Scenes/ElMercado.unity) and press Play. Choose a team
under **Explore solo** with the buttons or with 1 and 2. Tab or Esc opens the menu again. Each choice
replaces your character at the next start. In the [Steam playtest](steam-multiplayer.md), the host
draws the teams and these movement controls apply to the role you receive.

| Human | |
| --- | --- |
| WASD | Walk relative to the camera at 1.4 m/s |
| Shift | Run at 2.85 m/s |
| Space | Jump on the spot or while moving, in solo play only. Neighbours never jump, so online it would give a human away. The clip lifts the body while the collider stays grounded. |
| Mouse | Look around without turning the character |

| Paloma | |
| --- | --- |
| WASD | Fly relative to the camera, or walk after landing. Without input it glides in small circles. |
| Space | Take off, then climb up to the 13 m ceiling |
| Ctrl | Descend. Touching any surface lands. |
| E | Perch, when a map perch is within 6 m and in sight |
| Hold left click | Aim. A ring marks the first surface in the way. |
| Release left click | Dive straight at the ring, then pull up. No attack for 3 s. |
| Shift | Run on the ground |

## Goal

Let the team feel both sides of [the design](palomas.md) on any map before errands and neighbours
exist. Running, jumping and all speeds are starting values to tune. This phase excludes errands, neighbours,
eliminations, marking, zoom, outfit changes and awning turns. Every dive counts as a miss.
[Issue #31](https://github.com/Kratso/DecGameJam/issues/31) builds multiplayer on this phase.

## How it fits together

- `HumanMotor` and `PigeonMotor` move a character and drive its Animator. They take directions from any
  caller, so neighbours can use the same motor as players. Tune speeds on the
  [Human](../../Assets/HumanosVsPalomas/Prefabs/Players/Human.prefab) and
  [Pigeon](../../Assets/HumanosVsPalomas/Prefabs/Players/Pigeon.prefab) prefabs.
- `HumanControls` and `PigeonControls` read the keyboard and mouse. The menu adds them to the player only.
- `TeamTest` starts by itself in a scene with a `MarketLayout`, so no map scene changes. It also adds
  invisible walls at the 100 × 70 m edge. Delete `Resources/TeamTest.prefab` to turn it off.

## Dependencies and shared assets

Needs the clips and animated prefabs from [#22](character-animations.md). Adds files under
`Assets/HumanosVsPalomas/` in `Runtime`, `Prefabs/Players` and `Resources`. No scene, existing prefab,
package or project settings edits.

## Phase 1 — Movement and team menu

- Owner: Kratso, on `claude/project-thread-vsz0de`, starting from `feature/22-1-character-animations`.
- Acceptance criteria:
  - Both teams start from the menu at a valid start and can be swapped during play.
  - Both characters move with matching clips and cannot leave the map.
  - The Paloma takes off, flies, circles, lands, perches and dives to the marked point.
- Verification: run `python tools/check_repository.py`, then build through the
  [Unity queue](../workflows/unity-queue.md) and play both teams.
- Reviewer reproduction steps: follow **Try it** and use every control in the tables. Dive from a perch
  and from flight, land on a roof and on the plaza, and switch team in the middle of each.
