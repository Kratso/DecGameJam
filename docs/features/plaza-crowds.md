# A crowd in every plaza

[Issue #35](https://github.com/Kratso/DecGameJam/issues/35) · [Design](palomas.md#rutinas-de-los-vecinos) · [Cast](market-neighbours.md)

![Neighbours crossing the market while four customers wait at the newsstand](plaza-crowds/street.jpg)

## Try the crowd

Open a scene with a `MarketLayout` and enter Play Mode. Neighbours appear
under **Neighbours** on the layout at runtime. In the combined player, press
**1** to walk or **2** to fly. **F1**, **F2** and **F3** switch plazas.
**Tab** pauses the simulation. Choosing the same team again cycles starts.

| Map | What to watch |
| --- | --- |
| El mercado | Look left from the first human start. Watch the front customer collect a paper, step clear and make room for the second. Follow someone who stops to read. |
| La rotonda | Walk around the fountain towards the garden. A visitor turns around, backs up to the bench, sits, scatters three handfuls of crumbs and gets up. |
| Las gemelas | Find the mailbox near the fountain. Watch for the envelope, then cross to the toy shop and see who stops to browse. |

| The next customer steps up | Reading clear of the counter |
| --- | --- |
| ![Dani leaves the line as Alba moves up](plaza-crowds/queue.jpg) | ![Dani opens The Plaza](plaza-crowds/paper.jpg) |
| **A turn on the bench** | **Posting a letter** |
| ![Lena feeds the birds in La rotonda](plaza-crowds/bench.jpg) | ![Violeta with a stamped letter in Las gemelas](plaza-crowds/post.jpg) |

The images follow the live simulation with a separate camera and fill light.
The game has no extra labels or route markers on the neighbours.

## Tune the population

Select [PlazaCrowd.asset](../../Assets/HumanosVsPalomas/Runtime/Crowds/Resources/PlazaCrowd.asset)
in the Project window. Change the settings before loading a scene.

| Setting | Effect |
| --- | --- |
| Starting Humans | Four by default. The preset uses 20 plus four per starting human, up to ten more. Four gives 36–46 neighbours, six gives 44–54 and nine gives 56–66. |
| Fixed Population | Zero keeps the range. Set 66 to hold the upper test size for a whole visit. |
| Seed | Zero rolls a new crowd. Use a nonzero seed to repeat the initial distribution. Later routes also depend on timing, visibility and the player. |
| Neighbours | Direct references to the twelve animated variants. A shuffled bag cycles through the cast. |

Around a third of the initial cast stay. Other visitors come and go through
the streets, sometimes in pairs. A new target rolls every 30–45 seconds.
Arrivals and departures change the population gradually. A walker still in
view at the exit can turn back. There is no on-screen population counter.

## How it works

The [scene component](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs)
surveys the existing floor, curbs and obstacles once at load. It uses the
three plazas' common, level 100 × 70 metre footprint and the street extensions.
Walking works at any frame rate, including starts from a standstill above 168 frames a second.
A* finds corners on a 40 cm grid. Local steering handles other walkers and
the player. Pausing stops travel and gestures. Changing scenes discards
the old crowd and its lines.

A plan has one to three errands and may start with a stroll. A hurried walker can
skip an occupied line. Others wait at the back, advance in order and give
the departing customer space. A person standing in the way can temporarily
hold up a line. Walk away to let it resume.

The controller drives walk, run, wait, purchase, reading, post, browsing
and the sit, feed and stand sequence. Hand props follow the evaluated pose.
At the bench the feet move from the approach marker to local Z 0.52, facing
the square. The queues are for NPCs in this solo test. Player objectives,
combat, scoring and multiplayer remain separate.

![Two shoppers in front of the toy display](plaza-crowds/window.jpg)

## Build the combined playtest

The feature branch includes the foundation El mercado scene. The
[preparation script](../../tools/plaza_crowds/prepare.py) combines the
separately owned scenes, woodwork, player controls and crowds in a new
detached worktree. Keep any integration commits local.

1. Fetch the feature refs listed in the [wooden playtest guide](wooden-playtest.md).
   From the crowd branch run `python tools/plaza_crowds/prepare.py Builds/CrowdTour`
   with a new destination. If you already have a saved local wooden tour commit,
   append `--fitted <local-commit>` to reuse its fitted maps in a fresh copy.
2. With the default assembly, fit, check and save each of the three scenes
   in Unity 6000.6.7f1 as in the wooden playtest guide. Skip this step when
   using a fitted base. Keep all work in the new copy.
3. Run **Humanos vs Palomas → Check plaza crowd** and **Check map layout**.
   Review the Console. Stage the fitted scenes, run `python tools/check_repository.py`
   and commit the isolated test snapshot locally. Follow the
   [shared queue](../workflows/unity-queue.md) for all agent Editor work.
4. From the isolated checkout run `python tools/unity_queue.py build --agent codex --timeout 1500`
   and `python tools/unity_queue.py wait <request>`. The Editor log should
   confirm the three layouts, twelve models, 26 clips each and four props.
5. In a writable copy of the build, use the commands below. Look for
   `Tour PASS`, three `Crowd result` lines per crowd run and
   `Crowd check complete, failures=0`. The crowd check uses fixed simulation
   steps. Its rate argument does not measure rendered frame rate.

```powershell
.\DecGameJam.exe -tourCheck -logFile tour.log
.\DecGameJam.exe -batchmode -nographics -crowdCheck -crowdSeed 35 -crowdRate 30 -crowdBlock -logFile queue.log
.\DecGameJam.exe -batchmode -nographics -crowdCheck -crowdSeed 128 -crowdCount 66 -crowdSeconds 300 -crowdRate 30 -logFile stress.log
```

The check follows the actual controller states and tests movement,
spacing, collisions, service order, line progress, successive errands,
turnover, scene changes and pause. The optional block test puts a human
between the first two kiosk customers for seven seconds, walks away and
checks that the waiting customer gets served.

## Original phase plan

### Goal

Start each plaza with people already crossing the square, joining lines and
running errands. Give neighbours short, varied plans. A person can buy a paper
and step aside to read, post a letter on the way across town, feed birds or
stop at the window. Keep the queue moving when somebody leaves. This phase
covers NPCs in the solo playtest. Player objectives, scoring, combat and
network replication stay with their respective features.

### Dependencies and shared assets

Start from `origin/main` at `9d39e84` and take the unchanged model dependency
[#33](https://github.com/Kratso/DecGameJam/pull/33) at `6ea25b4`. Reference
the twelve animated variants directly. Use each scene's existing
`MarketLayout` and floor and obstacle colliders. Keep the character assets,
saved scenes, existing prefabs, movement, package files and settings intact.
Verify all three maps in an isolated [wooden plaza playtest](wooden-playtest.md)
with the layouts from #24, player controls from #26 and models from #28.

### Phase 1 — Crowds and queues

Kratso (Codex) owns `feature/35-1-plaza-crowds`. This phase owns the new
files under `Assets/HumanosVsPalomas/Runtime/Crowds/`, including a new
Resources configuration, the crowd checks and assembly tools under
`tools/plaza_crowds/` and this guide with review images.

- Populate El mercado, La rotonda and Las gemelas. With the four-human
  design preset, start between 36 and 46 neighbours. Support the 66-person
  stress case. Keep regulars and passers-by, and use the street entrances.
- Route around blocked ground, other walkers and occupied lines. Vary pace,
  turns and destinations. Use the player's movement blend and in-place clips.
- At each of the four interaction points, join the back of the line, face the
  right way, wait, advance in order, finish the interaction and clear the spot.
  Pause with the game and start fresh on map changes.
- Stage files and metadata, run `python tools/check_repository.py`, use the
  [queue](../workflows/unity-queue.md) with Unity 6000.6.7f1 and record the
  exact snapshots on the draft PR. Exercise the population, paths, lines,
  animations and map changes in the Windows player.
