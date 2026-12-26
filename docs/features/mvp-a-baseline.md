# MVP A · Windows baseline and replayable round events

[Gameplay issue #40](https://github.com/Kratso/DecGameJam/issues/40) · [Tracker #39](https://github.com/Kratso/DecGameJam/issues/39) · [MVP phase A](multiplayer-mvp.md#a-establish-the-baseline) · [Integration handoffs](multiplayer-mvp.md#integration-handoffs)

**Ready now · Mechanics and gameplay · One writer · 1–2 person-days**

[Start the phase](#phase-1-implementation) · [Regular build](#a1-establish-the-untouched-windows-baseline) · [Replay data](#a2-publish-the-shopper-and-offline-replay) · [Process test](#a3-compare-two-real-processes) · [Sign-off](#a4-handoff-and-reviewer-reproduction)

## Goal

Give the team two things they can reproduce independently. A tester can launch the merged El mercado player and show where two players' views agree or differ. An artist can replay a shopper collecting a paper or cancelling one tick early without a Steam account, microphone or running host. Only the shopper sees task credit.

**Claim the implementation on #40, then build untouched `origin/main`.** Preserve that player and its results before adding a probe. Publish the shopper, transfer time and cancellation example first so UI can start staging them.

| What to deliver | How the reviewer can tell it works |
| --- | --- |
| A1 · Regular player inventory | A clean Windows x64 build has a commit, queue snapshot, test counts, street and roof views, a route audit and an offline solo result. |
| A2 · Offline event samples | UI can replay both sides of contact, see one private completion, follow a dive through reset and start a fresh round. |
| A3 · Two-process comparison | Two independent logs show the same session checkpoints, the actual crowds on both sides, a full shutdown and a successful new host. A repeated seed reproduces the agreed identifiers. |
| A4 · Handoff | The PR links evidence, reproducible failures, fixture instructions and a confirmed or explicitly pending two-PC test arrangement. |

These are checkpoints in **one mergeable implementation phase**. This document is the plan. It makes no claim that a build or playtest has passed.

## Dependencies and shared assets

On 26 December 2026 GitHub listed no blockers for #40. [#24](https://github.com/Kratso/DecGameJam/issues/24) (layout), [#26](https://github.com/Kratso/DecGameJam/issues/26) (movement), [#31](https://github.com/Kratso/DecGameJam/issues/31) (Steam) and [#35](https://github.com/Kratso/DecGameJam/issues/35) (crowds) explain the prototypes already on main. Their older results cover different builds.

After A, four issues can start together. Leave shared simulation and private player bindings to [#41](https://github.com/Kratso/DecGameJam/issues/41), matching visuals to [#42](https://github.com/Kratso/DecGameJam/issues/42), and fitting and wardrobe to [#43](https://github.com/Kratso/DecGameJam/issues/43) and [#44](https://github.com/Kratso/DecGameJam/issues/44). Use the fixtures for future events. Keep live tickets, scoring, cover changes, rematch rules, wire changes and production HUD out of this phase.

## Phase 1 implementation

Read the [README](../../README.md), [team rules](../../AGENTS.md), [phase workflow](../workflows/plan-phase.md), #40 and its comments. Fetch `origin/main` and record its full SHA. Link this plan in the implementation claim, using the draft's commit if the plan is still under review. The source review below used [d89da01](https://github.com/Kratso/DecGameJam/tree/d89da01a4a980ae77ee006b257cc7d99d2408099). Recheck the relevant files if main has advanced.

Post a claim on #40 before editing. The documentation claim leaves implementation available. Replace the placeholders with your name, commit and timing.

> `{writer}` owns implementation phase 1 on `feature/40-1-market-baseline` from `{main SHA}`. Scope covers the isolated Steam test tools, replay samples, Python checks and baseline report. No shared Unity assets reserved. The first shopper example is due at `{checkpoint}`. Plan link `{plan URL}`.

Start in a clean checkout, or use a separate worktree if another writer is active. Run all commands from that checkout's root.

```powershell
git fetch origin main
git switch --no-track -c feature/40-1-market-baseline origin/main
git rev-parse HEAD
git status --short
Get-Content ProjectSettings/ProjectVersion.txt
```

| Expected files | Responsibility |
| --- | --- |
| [verify.py](../../tools/steam_playtest/verify.py) and [PlazaCheck.cs](../../tools/steam_playtest/PlazaCheck.cs) | Extend the existing detached player and comparison runner behind an opt-in switch. Preserve ordinary runs. |
| `tools/steam_playtest/fixtures/market-a/` and `tools/steam_playtest/replay.py` | Hand-authored public and private examples, seed and playback instructions. Reuse an existing shopper prefab. |
| `tools/tests/test_market_baseline.py` | Run the replay and comparison checks without Unity or Steam using the Python standard library. |
| `docs/features/mvp-a-results.md` | Keep a short, sanitised inventory, test matrix, reproduction steps and links to evidence. Keep generated output outside Git. |

Leave `Assets/`, `Packages/` and `ProjectSettings/` unchanged in the feature checkout. Keep the existing `.meta` when the runner copies its probe into the detached project. Record any work beyond this scope on #40 before taking ownership.

## A1 Establish the untouched Windows baseline

Use Unity **6000.6.7f1** with Windows x64 support. Follow the [shared queue](../workflows/unity-queue.md) for all builds, tests, compile checks and Editor control. Submit the regular build first, then both suites against the same clean files.

```powershell
python tools/check_repository.py
python -m unittest discover -s tools/tests -v
python tools/unity_queue.py build --target windows64 --agent codex
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex
```

Collect each result with `python tools/unity_queue.py wait N --json`, replacing `N` with its request number. On exit 4 repeat the same wait. Do not resubmit. Record request, source, full snapshot, outcome and any reused run. Preserve the entire regular build directory locally. Check the first launch before modifying any tooling. If it fails, keep the first failing step and log excerpt, mark dependent checks blocked and continue independent fixture work.

On Windows, if the Python suite passes its first case and subsequent Git commands report a missing `GIT_CONFIG_VALUE_*`, rerun each test in a fresh Python process. From `tools/tests`, use `python -m unittest test_unity_queue.ClassName.test_name` for each ID from the verbose run. Record both outcomes. This preserves the inherited Git configuration.

### Inspect the player

Use a test environment with Steam unavailable, no App ID override and no microphone available. Launch the regular executable from its own directory. Under **Explore solo**, choose **1 Human**, walk with WASD, run with Shift, then choose **2 Pigeon** and take off with Space. Open and close the menu with Tab. Return to a human, repeat selection to cycle starts and relaunch cold. Check input, camera, crowd activity, absence of microphone capture and any errors. Report an unavailable device case as unverified if it could only be simulated.

Walk from each start to the crossing. Inspect **Quiosco → Buzón → Banco → Escaparate**, then fly the route from the four perches. For each stop, observe the approach, front pose, occupied queue, both side exits and the next customer's advance. Check street entrances, curb support, rack positions, signs, apparent cover and sightlines. Save a street and roof comparison. For a blockage, record the approach direction, X/Z in metres, collider or prop, what stopped, duration and repeat count. Distinguish a missing model from an obstructed route.

### Verify these source findings in the player

| What to inspect | What the planning checkout establishes |
| --- | --- |
| [Build scenes](../../ProjectSettings/EditorBuildSettings.asset) and [ElMercado](../../Assets/HumanosVsPalomas/Scenes/ElMercado.unity) | Only ElMercado is enabled. [MarketLayout](../../Assets/HumanosVsPalomas/Runtime/MarketLayout.cs) exposes four starts, four perches and four interaction transforms. The scene references six CoveredStalls and one ElMercadoDressing. |
| [Wooden set](wooden-plazas.md) | Following scene and nested prefab GUIDs reaches four of the 31 wooden FBX models — ArcadeTrim, Bench, PlaneTree and StallJoinery. Check the visible newsstand, mailbox and window against their models. Classify each model as fitted, blockout, absent, unused on this map or unverified. **Fit wooden models** edits the scene. Leave it untouched. |
| [TeamTest](../../Assets/HumanosVsPalomas/Runtime/TeamTest.cs) and [PlazaSession](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaSession.cs) | Check `Resources/TeamTest`, local Human/Pigeon, `PlazaRoom`, `OnlineHuman` and `OnlinePigeon`. Verify Steam availability, Opus startup, menu and camera. Record only whether local configuration is present. NGO ticks at 30 Hz. |
| [PlazaRoom.Draw](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaRoom.cs) and [PlazaAvatar](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs) | Each connection gets a player object. The host runs the motors. Guest `CharacterController` components are disabled, while local input still runs. The draw uses Unity random independently of the crowd. Check ownership and motor differences privately. |
| [PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs) and [preset](../../Assets/HumanosVsPalomas/Runtime/Crowds/Resources/PlazaCrowd.asset) | Each scene load can start its own crowd. Twelve looks, four configured humans, `seed=0` and `fixedPopulation=0` imply an initial target of 36–46 even in a two-process draw. Check actual count, enabled state and any “No clear approach” error before comparing queues. |
| [ErrandLine](../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandLine.cs) and [PlazaPaths](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaPaths.cs) | Only walkers join. Capacities in route order are 4/3/2/3, initial requested occupancies 4/3/2/2. Record actual occupants, entrances and `Exit(-1)` and `Exit(1)` clearance. |
| [Walker](../../Assets/HumanosVsPalomas/Runtime/Crowds/Walker.cs), [Sweep](../../Assets/HumanosVsPalomas/Runtime/Sweep.cs) and [PigeonMotor](../../Assets/HumanosVsPalomas/Runtime/PigeonMotor.cs) | Walker capsules (1.75 m high, radius 0.28 m) and boundary helpers use layer 2. Default raycast layers skip both. Compare a walker and a wall along an aim path. Record controller obstruction separately from the sphere cast. A dive currently uses miss recovery. Leave masks and scoring intact. |

Inventory the [Edit Mode](../../Assets/HumanosVsPalomas/Tests/Editor) and [Play Mode](../../Assets/HumanosVsPalomas/Tests/PlayMode) suites. The source contains 12 and 5 tests respectively. Report actual discovered, passed, skipped and failed counts. **Check map layout**, **Check character animations** and **Check market neighbours** are separate Editor commands. Use queued Editor control if available. The current manifest lacks `com.unity.pipeline`. Record unavailable checks separately. A detached Edit Mode test can use reflection to invoke these checks from the default Editor assembly through the queue — [MarketChecks.VerifySavedScenes](../../Assets/HumanosVsPalomas/Editor/MarketChecks.cs), [CharacterAnimationChecks.Verify](../../Assets/Characters/Editor/CharacterAnimationChecks.cs) and [MarketNeighbourChecks.Verify](../../Assets/Characters/Editor/MarketNeighbourChecks.cs).

### Capture the existing local test before extending it

```powershell
python tools/steam_playtest/verify.py build Builds/A40Stock
# Wait for the new queue request. Use its diagnostic executable below.
python tools/steam_playtest/verify.py run "<stock diagnostic exe>" --players 2
```

The builder creates a **new detached worktree at committed HEAD** and queues its own instrumented player. Choose a fresh directory for each build. This headless Unity Transport run checks draws, running, flight, synthetic voice, guest rejoin, host loss and solo. It does not show rendered art or compare walkers. The guest rejoins a surviving host. The [Play Mode rehost case](../../Assets/HumanosVsPalomas/Tests/PlayMode/PlazaPlayTests.cs) uses a single process. A3 must exercise a new host session with the guest present.

## A2 Publish the shopper and offline replay

Push the sample on the implementation branch as soon as the untouched run is recorded. Link its exact commit and playback command on #40. The names, numbers and file format below are **proposed test inputs**. They do not set a network protocol or final animation timing.

### Fixture contract

Use UTF-8 JSON Lines in `public.jsonl` and `owner.jsonl` under `tools/steam_playtest/fixtures/market-a/`. Document seed `40`, 30 ticks per second, map, units and schema version in the fixture README. The seed selects a stable, authored sequence. Never derive identifiers from accounts, owner numbers, object addresses, names or frame order.

- Key each row by `(round, stream, seq)`. Start each stream at 1 per round, increment without gaps, and order by integer `tick` then `seq`. Use an opaque `actor` and `gen` for a body, `action` for an attempt. A world event can omit the actor. Increment generation on reuse within a round.
- Public rows carry only visible state and shared rules. Private rows carry that owner's role, binding or credit. Link credit to the public transfer with `cause`, its public sequence number in the same round. Public playback must work with the owner file removed. Private rows consume no public sequence numbers.
- Use [AlbaAnimated](../../Assets/Characters/Neighbours/AlbaAnimated.prefab) for shopper `q7` and a second matching shopper `m4`. Supply position in world metres, yaw in degrees, look, movement, action, start tick and visible prop. Use the same public fields for both, adding station and slot only while queued. Use [Paloma01Animated](../../Assets/Characters/Paloma01/Paloma01Animated.prefab) for the `Paloma01` look.
- Use `MarketLayout.Newsstand` and `ErrandLine.Slot(0)` for the counter. At the reviewed commit the interaction marker is at X/Z `(-26.6, 7.2)` facing +Z. Service is 0.41 m forward. Derive this pose again if the layout moves.

[BuyPaper](../../Assets/Characters/Human01/Animations/BuyPaper.anim) lasts 2.1 s at speed 1. [ErrandProps.Collect](../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandProps.cs) lifts `FoldedPaper` toward the left hand from 41% to 52%. Trial contact is the first tick at the end of that lift, `ceil(2.1 × 0.52 × 30) = 33` ticks after action start. Let UI confirm the socket and timing. Put the marker in the data once. Playback reads it independently of render rate.

### One example timeline

Use a one-task demonstration with one human and one pigeon. Timings are relative to play start. Stage the lobby and initial state at tick 0 in sequence order. For actions in the same tick, apply public rows before their private consequences.

| Round / tick | Public sample | Private or observable check |
| --- | --- | --- |
| 1 / 0 | `LobbySnapshot`, `RoundStarted`, `ActorShown` for the three bodies. Two anonymous ready seats, one pigeon, 180 s, mistake limit 1, four awnings down, two rolled. | `RoleBound` selects q7 for the human's view only. Both shoppers have the same silhouette. |
| 1 / 6 → 54 | `QueueJoined` at Quiosco slot 1, then `QueueAdvanced` to slot 0 as the first customer clears. | Show the walk, stop and facing. The queue response belongs to its owner. |
| 1 / 60 → 92 | `ActionStarted` for attempt a1, contact due at 93. `ActionCancelled` at 92 releases the slot. | Clear the unfinished prop and ticket. Tick 93 produces no transfer or credit. |
| 1 / 110 → 120 | Rejoin the free counter. Start a2 at 120 with contact at 153. | A new attempt has a new action ID. |
| 1 / 153 → 154 | `PaperTransferred` once, then `QueueLeft` on movement one tick later. | Show the folded paper in the left hand. `TaskCredited` once for the owner. Leaving keeps credit. Play continues. |
| 1 / 450 → 600 | `CoverWarning` with a switch tick, then `CoverSwitched`. Roll northwest and deploy southwest together. | Start with NW, NC, NE and SC deployed. Five seconds of warning, still four deployed after the change. |
| 1 / 630 → 645 | `DiveReleased` with origin and direction. `Impact` on q7 at first contact, then one `Result` with pigeons winning by last human eliminated. | Show a neutral hit. Only the owner sees their recap. Freeze further actions. |
| 1 / 690 → 2 / 0 | `Reset`, then a fresh lobby and draw under round 2. | Stop cues and capture, release props and tickets, discard credit and old bindings. No old impact or reward on replay. |

<details>
<summary>Copy the full seed 40 example · 24 public rows and 6 owner rows</summary>

Use these as the starting data for the worker's two fixture files. This is a staged example, with instant lobby transitions and an abbreviated second draw. `pos` and `to` are world XYZ in metres. For a row with `endTick` and `to`, move from the current pose to the destination over that interval. Stop on arrival. The dive uses metres per second. Confirm the poses on the review stage before treating them as spatial measurements.

**public.jsonl**

```jsonl
{"v":1,"round":1,"seq":1,"tick":0,"type":"LobbySnapshot","seats":2,"ready":2,"pigeons":1,"lengthTicks":5400,"limit":1}
{"v":1,"round":1,"seq":2,"tick":0,"type":"RoundStarted","endTick":5400,"deployed":["NW","NC","NE","SC"]}
{"v":1,"round":1,"seq":3,"tick":0,"type":"ActorShown","actor":"q7","gen":1,"look":"AlbaAnimated","pos":[-26.69,0,5.96],"yaw":0,"motion":"Idle","prop":"None"}
{"v":1,"round":1,"seq":4,"tick":0,"type":"ActorShown","actor":"m4","gen":1,"look":"AlbaAnimated","station":"Quiosco","slot":0,"pos":[-26.6,0,7.61],"yaw":0,"motion":"Idle","prop":"FoldedPaper"}
{"v":1,"round":1,"seq":5,"tick":0,"type":"ActorShown","actor":"x9","gen":1,"look":"Paloma01","pos":[-24.96,10.9,6.96],"yaw":180,"motion":"Hover","prop":"None"}
{"v":1,"round":1,"seq":6,"tick":6,"type":"QueueJoined","actor":"q7","gen":1,"station":"Quiosco","slot":1}
{"v":1,"round":1,"seq":7,"tick":8,"type":"QueueLeft","actor":"m4","gen":1,"station":"Quiosco","to":[-28.24,0,6.96],"endTick":46}
{"v":1,"round":1,"seq":8,"tick":12,"type":"QueueAdvanced","actor":"q7","gen":1,"station":"Quiosco","slot":0,"yaw":0,"endTick":54,"to":[-26.6,0,7.61]}
{"v":1,"round":1,"seq":9,"tick":60,"type":"ActionStarted","actor":"q7","gen":1,"action":"a1","station":"Quiosco","slot":0,"clip":"BuyPaper","contactTick":93}
{"v":1,"round":1,"seq":10,"tick":92,"type":"ActionCancelled","actor":"q7","gen":1,"action":"a1","station":"Quiosco","prop":"None","released":true}
{"v":1,"round":1,"seq":11,"tick":110,"type":"QueueJoined","actor":"q7","gen":1,"station":"Quiosco","slot":0}
{"v":1,"round":1,"seq":12,"tick":120,"type":"ActionStarted","actor":"q7","gen":1,"action":"a2","station":"Quiosco","slot":0,"clip":"BuyPaper","contactTick":153}
{"v":1,"round":1,"seq":13,"tick":153,"type":"PaperTransferred","actor":"q7","gen":1,"action":"a2","prop":"FoldedPaper","hand":"LeftHand"}
{"v":1,"round":1,"seq":14,"tick":154,"type":"QueueLeft","actor":"q7","gen":1,"action":"a2","station":"Quiosco","to":[-24.96,0,6.96],"endTick":192}
{"v":1,"round":1,"seq":15,"tick":450,"type":"CoverWarning","roll":"NW","deploy":"SW","switchTick":600}
{"v":1,"round":1,"seq":16,"tick":600,"type":"CoverSwitched","roll":"NW","deploy":"SW"}
{"v":1,"round":1,"seq":17,"tick":630,"type":"DiveReleased","actor":"x9","gen":1,"action":"d1","origin":[-24.96,10.9,6.96],"direction":[0,-1,0],"speed":18}
{"v":1,"round":1,"seq":18,"tick":645,"type":"Impact","actor":"x9","gen":1,"action":"d1","target":"q7","targetGen":1,"point":[-24.96,1.9,6.96]}
{"v":1,"round":1,"seq":19,"tick":645,"type":"Result","winner":"Pigeons","reason":"LastHumanEliminated","mistakes":0}
{"v":1,"round":1,"seq":20,"tick":690,"type":"Reset"}
{"v":1,"round":2,"seq":1,"tick":0,"type":"LobbySnapshot","seats":2,"ready":2,"pigeons":1,"lengthTicks":5400,"limit":1}
{"v":1,"round":2,"seq":2,"tick":0,"type":"RoundStarted","endTick":5400,"deployed":["NW","NC","NE","SC"]}
{"v":1,"round":2,"seq":3,"tick":0,"type":"ActorShown","actor":"b2","gen":1,"look":"Paloma01","pos":[-24.96,10.9,6.96],"yaw":180,"motion":"Hover","prop":"None"}
{"v":1,"round":2,"seq":4,"tick":0,"type":"ActorShown","actor":"w5","gen":1,"look":"AlbaAnimated","pos":[-26.69,0,5.96],"yaw":0,"motion":"Idle","prop":"None"}
```

**owner.jsonl**

```jsonl
{"v":1,"round":1,"seq":1,"tick":0,"type":"RoleBound","actor":"q7","gen":1,"role":"Human","tasks":["Quiosco"]}
{"v":1,"round":1,"seq":2,"tick":6,"type":"QueueAccepted","actor":"q7","gen":1,"cause":6,"slot":1}
{"v":1,"round":1,"seq":3,"tick":110,"type":"QueueAccepted","actor":"q7","gen":1,"cause":11,"slot":0}
{"v":1,"round":1,"seq":4,"tick":153,"type":"TaskCredited","actor":"q7","gen":1,"action":"a2","cause":13,"completed":1,"required":1}
{"v":1,"round":1,"seq":5,"tick":645,"type":"Recap","cause":19,"completed":1,"required":1,"survived":false}
{"v":1,"round":2,"seq":1,"tick":0,"type":"RoleBound","actor":"b2","gen":1,"role":"Pigeon"}
```

</details>

### Playback and acceptance

Implement these commands in the proposed `replay.py`. They should run from the repository root with Python alone. Stream the selected rows to stdout in playback order. Add a `stream` field on output so owner mode can distinguish both sequences. Public mode must never open the owner file. With `--round`, replay only that round. `--through-tick` includes the given tick and requires `--round`. Without either filter, play every round in order.

```powershell
python tools/steam_playtest/replay.py --view public --round 1 --through-tick 93
python tools/steam_playtest/replay.py --view owner --round 1 --through-tick 153
python tools/steam_playtest/replay.py --view public
```

On a temporary UI stage, bind `look` to the existing prefab, advance using `tick / 30` and dispatch rows as their time is crossed. UI can step the same file by hand. No shared scene edit is needed. A second playback starts empty. Reject unknown versions, reordered or duplicate keys, a stale generation, an orphan credit or a private field in a public row. Report the first bad file, row and reason, then exit nonzero before dispatching invalid input.

Add automated tests for 24 public rows, 30 combined rows and identical public output across views. Assert zero transfers through tick 152, one at 153, one private credit retained at 154 and no old binding or credit in round 2. Inject a duplicate transfer and a private field into separate test copies. Both must fail. Inject a missing checkpoint and excess position drift into the A3 comparator too.

## A3 Compare two real processes

Extend the stock test in place. Keep observed traces separate from the scripted replay, even when they use the same event names. A passing replay verifies the sample data alone.

1. **Opt in.** Add `--baseline` for two local players and optional `--crowd-seed 40` to `verify.py run`. Forward them to each diagnostic process. Preserve the existing `--seed` for UDP impairment only. Keep the ordinary, impaired, partition and private Steam paths unchanged. Reject unsupported flag combinations clearly.
2. **Seed before scene load.** Guard on `-plazaCheck` and the new mode. Use `RuntimeInitializeOnLoadMethod` with `BeforeSceneLoad`. Adapt [CrowdCheck.Configure](../../tools/plaza_crowds/CrowdCheck.cs) to set the in-memory `CrowdSettings.seed` before `PlazaCrowd.Enter`, retaining the preset population. Omit the override for the first run. Record base seed and scene build index because `Populate` adds them. Keep the preset asset clean. The old [three-map preparation](../../tools/plaza_crowds/prepare.py) assumes a base without crowds. Reuse its observation ideas only.
3. **Observe both sides.** Take the first sample in `PlazaCheck.Install` just after `AddComponent`, before the first crowd update. The existing `Start` coroutine waits two frames before it begins checks. Sample again at the existing joined, spawned, moved, settled, lobby, redrawn, departure and rejoined barriers. Add a short human walk with `Drive(direction, 0, false)` and a stop alongside the existing `Move` run and bird flight. Check displacement, airborne state and landing on both peers. Take the settled sample before `Voice` teleports players. Confirm the original agreement checks still run, including the 25 cm maximum settled human drift.
4. **Prove rehosting.** After the host leaves, wait on both sides for Offline, zero avatars, no local player, no speaker or capture and the menu. Reuse the two running processes. Start a new host, signal readiness with a fresh barrier name, reconnect the guest and draw again. Require one room, two avatars, one local binding per peer and a new round ID. Update the verifier's expected draw count for this mode only (two original draws plus one new draw). End cleanly and enter solo. Use distinct barrier names for the second session, bounded waits and a clear failure stage.
5. **Compare after exit.** Write separate `host.jsonl` and `guest.jsonl` in the runner's per-run report directory. Each peer observes its own objects. Files may synchronise barriers only. Compare the traces in Python after both processes exit. Report the first mismatch, the two values and the last matching event.

### How to compare the traces

| Evidence | Compare | Interpretation |
| --- | --- | --- |
| Observed session | Attach build SHA, diagnostic snapshot, run ID and seed to the pair. Reserve round 0 for connection setup. Count draws 1, 2 and 3 across both sessions. Assign ordered checkpoint IDs from the script and emit only after observing the local condition. Once all avatars spawn, sort by `NetworkObjectId` in memory and assign the same opaque aliases by rank each draw. Keep the lookup local. | Match `(round, seq, actor, gen)` and event kind after the same applied checkpoint. Record local sample time separately. Missing checkpoints, mismatched draws, excess drift or surviving actors fail the run. |
| Observed crowd | Record enabled state, target and actual count, a look histogram, positions and actions of sample walkers, and each line's count and ordered looks. Assign local aliases at first sight and keep them stable through removal. | Compare the initial seeded distribution and first differing line or pose. Independent walkers have no shared network identity. Never match later walkers by list index or label a local alias a replicated actor. Report drift, even when both counts agree. |
| Scripted events | Repeat the same fixture twice. Compare ordered public IDs, generations, action IDs, ticks and payloads, then count private credit separately. | Require exact repeatability. Change the view and verify that filtering out the private stream yields identical public output. |

Use an allowlist for the report. Exclude Steam and lobby IDs, account names, connection mappings, invitation text, machine paths, credentials, microphone content and voice payloads. Keep raw player logs local. The existing diagnostic logs include identity and role details. Share only redacted extracts. Never feed owner rows into an observer's UI.

### Run after committing the changes

Repeat A1's repository, tooling and queued suite/build commands on the committed feature head. Then use a new detached directory and the executable returned by **that** request. These new options are implementation targets.

```powershell
python tools/steam_playtest/verify.py build Builds/A40Probe
# Wait for its queue request and replace the path with the returned executable.
$player = "<new diagnostic exe>"
python tools/steam_playtest/verify.py run $player --players 2
python tools/steam_playtest/verify.py run $player --players 2 --baseline
python tools/steam_playtest/verify.py run $player --players 2 --baseline --crowd-seed 40
python tools/steam_playtest/verify.py run $player --players 2 --baseline --crowd-seed 40
```

Keep the output of each attempt and report retries. Use distinct run IDs for the two seed 40 attempts. Diff the initial look and line ordering and the checkpoint IDs without requiring identical role shuffles or later motion. The queue takes snapshots of `Assets`, `Packages` and `ProjectSettings` only. Pair every snapshot with the full commit that supplied the tools. A regular player may reuse an earlier snapshot. Check that the diagnostic copy includes the new probe. A nonzero seed controls the initial distribution. Camera visibility, disabled guest controllers, player motion and frame timing can still diverge. Document those differences for #41.

## A4 Handoff and reviewer reproduction

### Separate local checks from live checks

- **One Windows PC now.** Run the clean player, queued suites, offline solo, synthetic audio, detached host/guest test and offline replay. The optional [single-account diagnostic](steam-multiplayer.md#check-steam-with-one-signed-in-account) exercises a private self-connection. Keep that build local.
- **Arrange now for [K](https://github.com/Kratso/DecGameJam/issues/58) and [L](https://github.com/Kratso/DecGameJam/issues/61).** Coordinate two consenting testers on separate Windows PCs with distinct Steam friend accounts, working microphones and the same regular build and privately configured App ID. Reserve a time and backup, confirm who hosts first and how to swap, and identify a fresh playtest group. Record anonymous PC labels, readiness, test owner, date and gaps. Leave missing arrangements open with a next action.
- **Run later on the integrated candidate.** Follow [N4–N6](multiplayer-mvp.md#network-and-hardware-tests) for invitations, ID fallback, host swap, real speech at 2/10/19 m, mute, device loss and cold start. Keep results from hardware separate from local simulations. No recordings.

### Evidence to attach

Use one row per attempt. Link short redacted extracts and paired captures from the draft PR. Keep binaries, generated traces and raw logs out of the repository.

| Check and build type | SHA / Unity / request / snapshot | Setup, seed, retries | Expected and observed | Status, evidence, owner and next step |
| --- | --- | --- | --- | --- |
| A1–A4, one case per row | Full source and fixture revision if different | Anonymous machine and transport | Include the first difference and how to reproduce it | Passed / pre-existing difference / failed / blocked / unverified |

### Reviewer checklist

- [ ] **A1** — Match the regular player to the starting main commit. Reproduce solo and one route from each height. Find the fitted-art inventory, layer 2 observation, test counts and any blocked paths.
- [ ] **A2** — Replay through ticks 92, 93, 152, 153 and 154. For q7, expect no early transfer, exactly one transfer at 153 and one owner-only credit. Confirm a clean reset and fresh round. Remove the owner input from a temporary copy and replay public events.
- [ ] **A3** — Rebuild the diagnostic from the pushed commit. Compare both process reports through rehost and solo, repeat seed 40 and locate the first crowd difference or measured agreement. Confirm the stock command still works.
- [ ] **A4** — Verify the live test arrangement, remaining gaps and ownership. Link the evidence on #40. Give #41 the paired traces, #42 the shopper and cancellation samples, #43 the route and model inventory and #44 the look, clip and hand timing.

Push the branch and update the [draft PR](../../.github/pull_request_template.md) with the exact commit, commands, results, shared assets, blockers and next action. Keep #40 open while required evidence is missing. Once A is accepted, #41–#44 can start together. Follow the [review workflow](../workflows/review-pr.md) for passing checks, resolved threads and fresh independent teammate approval on the latest commit. If the reviewer contributes a fix, the third teammate reviews. Squash-merge through GitHub.
