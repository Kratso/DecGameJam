# El mercado · Windows baseline and replay results

26 December 2026 · Mechanics and gameplay · [#40](https://github.com/Kratso/DecGameJam/issues/40) · [MVP A](multiplayer-mvp.md#a-establish-the-baseline) · [Implementation plan](https://github.com/Kratso/DecGameJam/blob/93f275bbc57d14fa6e1c973974784e35e0b77ddc/docs/features/mvp-a-baseline.md)

> These measurements describe commit `b4de332`, before the [shared crowd](mvp-b-shared-crowd.md). Online there are no
> independent crowds any more, and the `--baseline` check now requires both players to show the same street.

**Both processes agreed on 16 checkpoints across three draws and a host restart.** Even with seed 40,
walker poses differed by join. Two-PC verification and a physical no-device run remain open.

[Windows builds and street/roof views](https://github.com/Kratso/DecGameJam/pull/63#issuecomment-8092851960) · [Shopper frames](https://github.com/Kratso/DecGameJam/pull/63#issuecomment-8092961038) · [Attempt log and disposable probes](https://github.com/Kratso/DecGameJam/pull/63#issuecomment-8092991645) · [Latest tested commit, checks and paired reports](https://github.com/Kratso/DecGameJam/pull/63)

## A1 · Regular player

Started at [main `d89da01a4a980ae77ee006b257cc7d99d2408099`](https://github.com/Kratso/DecGameJam/tree/d89da01a4a980ae77ee006b257cc7d99d2408099).
PC A ran Unity **6000.6.7f1** (b22767f04f04), Windows x64. Requests 139–141 shared source
snapshot `7fa86d97f90bfe9854b83a44edcc6baf67c4a38c`. The complete build was preserved before any probe.

| Request | What ran | Outcome |
| --- | --- | --- |
| 139 | Regular launch and cold relaunch from the build directory | D3D12 and input initialized twice. Nonfatal warning 0x80004002. Normal close, then harness stop on the hidden relaunch. |
| 140 | [Edit Mode](../../Assets/HumanosVsPalomas/Tests/Editor) · room limits, identity, inputs, prefab registration and voice | 12 discovered, 12 passed, 0 skipped, failed or inconclusive |
| 141 | [Play Mode](../../Assets/HumanosVsPalomas/Tests/PlayMode) · starts, solo, fake microphone, roof and single-process rehost | 5 discovered, 5 passed, 0 skipped, failed or inconclusive |
| 142 | Stock detached two-process check, preset, local Unity Transport | Both passed, no retries, 0 cm settled human difference. Guest rejoined a surviving host. |
| 143 | Detached Edit Mode harness for Editor checks and contact audit | 4/4 passed. Used reflection for layout, animation and neighbours. Three maps, 26 human and 24 pigeon clips, 12 rigs. |

**Explore solo.** The regular build contained Steam and Opus runtimes and notices. There was no App ID
override. Steam was running with six audio inputs available. Physical keyboard and no-device tests remain
unverified. In disposable builds 144–145 both routes ran without Steam and Opus libraries. Steam failed
gracefully and capture stayed off. Request 152 supplied simulated
legacy keys and an empty microphone device list with Steam unavailable and Opus present. Two cold processes
started with 40 and 37 moving walkers. **1**, WASD, Shift, look, **2**, Space, Tab twice and repeated **1**
worked, cycling all four starts. W covered 1.31 m and Shift+W 2.75 m in one second each. V opened no device.

### Active systems

- [TeamTest](../../Assets/HumanosVsPalomas/Runtime/TeamTest.cs) loads from Resources with the menu and local Human/Pigeon prefabs. Camera pivot/distance is 1.5/3.5 m for humans and 0.35/1.8 m for birds. Walk/run targets are 1.4/2.85 m/s. Flight reaches 9 m/s with a 13 m ceiling. Dives use 18 m/s, 40 m range and 3 s miss recovery.
- [PlazaSession](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaSession.cs) uses NGO at 30 Hz, protocol 1 and 2–12 seats. Resources include PlazaRoom, OnlineHuman and OnlinePigeon. [PlazaRoom](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaRoom.cs) shuffles independently of crowd seeding. Each connection gets a player object, local controls and a camera. Only the host simulates motors. Guest character controllers are disabled. [PlazaAvatar](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs) exposes ownership and team information.
- [PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs) runs locally on scene load. Twelve looks, four configured humans and zero seed/fixed population give 36–46 initially, even with two connections. Visibility, controller state, routes and frame time can differ per peer. No disabled crowd or “No clear approach” error surfaced. Only walkers can join [ErrandLine](../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandLine.cs). Player errands, shared crowds, changing cover and hit scoring are still absent.

### Street and roof audit

[ElMercado](../../Assets/HumanosVsPalomas/Scenes/ElMercado.unity) is the only enabled scene, index 0. North is +Z. The 100 × 70 m map has six CoveredStalls,
one ElMercadoDressing and four starts, perches and errand markers each. The 30 Hz seed 40 survey
used real motors and camera renders without HUD. It began with 42 walkers. All eight street entrances
and their fallbacks passed the path grid check. Entrances are at (±12.7, ±38.2) and (±53.2, ±12.7)
outside the player bounds. Queue fronts, approaches and side exits had ground support.

| Stop | Service X,Z m · facing | Entrance X,Z | Exit −1 / +1 X,Z | Initial / capacity · second reached front |
| --- | --- | --- | --- | --- |
| Quiosco | −26.60, 7.61 · +Z | −26.60, 1.88 | −28.24, 6.96 / −24.96, 6.96 | 4/4 · 5.87 s |
| Buzón | 12.80, 22.80 · +Z | 12.80, 18.42 | 11.16, 22.26 / 14.44, 22.26 | 3/3 · 5.10 s |
| Banco | 12.80, −11.55 · −Z | 12.80, −8.71 | 14.44, −11.31 / 11.16, −11.31 | 2/2 · 12.33 s |
| Escaparate | 35.00, −26.80 · −Z | 35.00, −22.72 | 36.64, −26.56 / 33.36, −26.56 | 2/3 · 9.67 s |

From (±38, 0) the human walked to the crossing. From (0, −26) heading +Z the jacket/rail stopped
the controller at (0, −18.75). From (0, 26) heading −Z it hit the crate/counter at (0, 17.90).
Both held for 1.13 s initially and defeated eight small sidesteps on each of two runs. Continuing
southwest from the latter toward Paper caught the post/counter at (−6.19, 17.89) then boxes near
(−22.04, 6.46), three 1.13 s holds per run before recovery. **Use the west aisle** via (−11, ±25),
(−11, 0), then (0, 0). Both aisle runs reached all four stops and both exits each.
From each perch at Y 8.25, fly the four stops in table order. All 16 legs cleared from
(−11, 29), (44, 9), (11, −29) and (−44, 9).

**Art.** Nested prefab references and mesh inspection identified four of the [31 wooden models](wooden-plazas.md) on this map. All 31 sources exist. The scene audit counted 1,978 primitive meshes and 56 fitted pieces.
The player reported no unsupported material among 2,034 enabled mesh renderers.

| Status | Models |
| --- | --- |
| Fitted | ArcadeTrim ×44, Bench ×2, PlaneTree ×4, StallJoinery ×6 |
| Present as blockouts | AppleCrate, BreadCrate, CafeSet, ClockTower, ClothesRack, CrateStack, FlowerBucket, FlowerCart, FlowerPlanter, LampPost, LitterBin, Mailbox, NewspaperBox, Newsstand, OrangeCrate, ParkedCar, ParkedCarRed, Payphone, PearCrate, SandwichBoard, ShopWindow |
| Unused here | AwningFrame, CentralBlockTrim, Fountain, GalleryFrame, Garden, WideFrame |

The kiosk header is blank, the post is a red block, the bench is fitted and the window is grey.
None of the four task names is readable on a sign. Rack centres are (−26.6, 18.2), (26.6, 18.2) and (0, −18.2)
under static canvas at Y 3.66. The kiosk canvas at 3.45 and window awning at 3.23 obscure the fronts
from above. Mailbox and bench are exposed. A low side view still shows the kiosk handoff.

**Collision.** The saved scene has 811 layer 0 collider objects. Walker capsules (1.75 m high,
radius 0.28 m) and boundary helpers use layer 2. From (−26.60, 0.86, 6.72) along +Z a 0.12 m
all-layer cast reached a walker at 0.49 m. [Sweep](../../Assets/HumanosVsPalomas/Runtime/Sweep.cs)
skipped it and reached the counter at 1.46 m. It also skipped the east limit from (48, 1, 0) along +X.
On two attempts a human controller moving +Z from 6.51 stopped at 7.03 against a stationary walker at 7.61.

## A2 · Public replay and private consequences

[Fixture, playback contract and staging steps](../../tools/steam_playtest/fixtures/market-a/README.md)
were [published early](https://github.com/Kratso/DecGameJam/issues/40#issuecomment-8092286771).
Run from the root with Python alone.

```powershell
python tools/steam_playtest/replay.py --view public --round 1 --through-tick 93
python tools/steam_playtest/replay.py --view owner --round 1 --through-tick 153
python tools/steam_playtest/replay.py --view public
python -m unittest discover -s tools/tests -p test_market_baseline.py -v
```

Ten replay and six comparison tests passed. Replays matched exactly across repeats, including the
24 public rows within the 30 combined rows. Public mode also passed with the owner file removed.
At 30 Hz, cancel a1 at 92. No transfer at 93 or 152. At 153 transfer a2 once with one owner-only
credit linked to public seq 13. Leaving at 154 retains it. Reset at 690 clears state before round 2.

Detached check 157 consumed public output only. Two AlbaAnimated bodies matched the actual queue poses.
BuyPaper lasts 2.1 s at speed 1. The end of the 41–52% lift puts FoldedPaper within 0.01 mm of the
left-hand socket at +33 ticks. UI should confirm the blend from lift to carry. The example rolls NW at 600.
Today's static canvas blocks the downward dive from (−24.96, 10.9, 6.96) after 7.443 m, equivalent
to tick 643. The scripted 645 impact demonstrates playback only.

## A3 · Rebuild and compare

Use a **new destination** from committed HEAD. The diagnostic builder injects only the probes and
their metadata into a detached checkout. Follow [queue instructions](../workflows/unity-queue.md).
For every request run `python tools/unity_queue.py wait N --json` until terminal, repeating the same
wait on exit 4. Use the diagnostic request's returned executable from this checkout.

```powershell
python tools/check_repository.py
python -m unittest discover -s tools/tests -v
python tools/unity_queue.py build --target windows64 --agent codex
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex
python tools/steam_playtest/verify.py build Builds/A40Review
# Collect the queue results, then substitute the diagnostic build path.
$player = "<returned diagnostic executable>"
python tools/steam_playtest/verify.py run $player --players 2
python tools/steam_playtest/verify.py run $player --players 2 --baseline
python tools/steam_playtest/verify.py run $player --baseline --crowd-seed 40
python tools/steam_playtest/verify.py run $player --baseline --crowd-seed 40
python tools/steam_playtest/verify.py compare "<first seeded report folder>" "<second seeded report folder>"
```

Each baseline run prints its report folder. Share only `pair.json`, `host.jsonl`, `guest.jsonl` and
the successful `comparison.json`. Keep raw logs private. Pair the full tools commit with the queue
snapshot since the queue hashes only Assets, Packages and ProjectSettings. Preset seed 0 stays random.
`--crowd-seed` changes the in-memory preset before scene load. The effective seed is 40 + scene index 0.
`--seed` governs UDP impairment only.

| Draw | Observed checkpoints in sequence order |
| --- | --- |
| 0 | initial before the first crowd update, joined |
| 1 | spawned, walked and stopped, flying, moved after landing, settled before voice, lobby |
| 2 | redrawn, departure, rejoined, offline, rehosted |
| 3 | fresh-draw, offline-again, solo |

The peers exchange gameplay over NGO and use files only for barriers. Match `(round, seq, kind, actor, gen)`.
Actors use rank within each draw. Local sample times and walker aliases are independent. Compare
crowd poses as multisets and lines in service order. A draw must have one room, two avatars and one local
binding per peer. Both shutdowns require no room, avatars, local player, speaker or capture and an open menu.

At [`1820cf239310a80409ed86b47fe14815aa3c022b`](https://github.com/Kratso/DecGameJam/commit/1820cf239310a80409ed86b47fe14815aa3c022b),
request 153 reused 150, snapshot `d29099a83001ed2959c38e28b8700d1265cd9f05`. All four two-process checks
passed with zero retries. The unseeded run began **36 vs 44**. Both seed 40 runs began with **42**,
Paper Nico/Iris/Bruno/Rosa, Post Paco/Ines/Hugo, Bench Leo/Alba and Window Dani/Violeta.
At join the first unmatched walking Alba samples had Z 409 vs 406 cm and 409 vs 404 cm.
In `e846ba46d0f9` Window at fresh draw held Violeta/Leo vs Leo. In `b6636a819db7`
Nico counts were 3 vs 4 at rehost. All initial distributions and session keys repeated.

Request 149 sampled landing too early and failed three times with 32.6–57 cm bird drift.
From 150 the probe keeps that sample and waits 650 ms before checking settled positions.
In requests 150 and 153 the peers agreed within 1 cm against the 25 cm limit. The ordinary 3-player impaired and partition cases
and 12-player impaired case passed. Opus checks use synthetic frames. The private Steam diagnostic
built separately in request 154. Live Steam remains unverified.

**Windows test environment.** Repository checks passed. An empty inherited Git value disappeared
between queue tests, causing 25 errors on main and the branch. For `missing config value GIT_CONFIG_VALUE_0`,
run each verbose ID from `tools/tests` with `python -m unittest test_unity_queue.ClassName.test_name`.
All 26 existing cases passed separately. All 42 tests passed together with inherited
`GIT_CONFIG_*` entries omitted only from the test child. No system or repository settings changed.

## A4 · Handoff

All four issues depend on acceptance of #40. Use these inputs to prepare in parallel.

| Issue | Owner and next action |
| --- | --- |
| [#41](https://github.com/Kratso/DecGameJam/issues/41) | Gameplay takes the paired traces and independent crowd divergence. Own the host simulation, clock, private bindings and replicated IDs. Never promote local walker aliases to wire IDs. |
| [#42](https://github.com/Kratso/DecGameJam/issues/42) | UI stages q7 and m4 with the same Alba look, gait and shadows. Confirm cancel, lift and leave blends. Preserve the network root. |
| [#43](https://github.com/Kratso/DecGameJam/issues/43) | Environment uses the route table, both views, rack poses, canvas hits and 31-model inventory on a review variant. Recheck clearance before fitting. |
| [#44](https://github.com/Kratso/DecGameJam/issues/44) | Character art takes Human01RoundHands, the 26/24 clip checks and +33 trial. Check grip, stow and interruption on separate garment variants. |

**Hardware pending** · [Coordination on #40](https://github.com/Kratso/DecGameJam/issues/40#issuecomment-8092090667).
Gameplay owns the date and confirmations for [K](https://github.com/Kratso/DecGameJam/issues/58) and
[L](https://github.com/Kratso/DecGameJam/issues/61). PC A has local Windows results only. PC B, two consenting
Steam friends with working microphones, a date and a fresh uncoached group remain unconfirmed.
Proposed slots are 18:00 and 20:00 UTC on the first shared candidate day. Neither is booked.

Use the same extracted regular build and privately configured App ID. A hosts, then B. Follow
[N4–N6](multiplayer-mvp.md#network-and-hardware-tests) for invite and ID fallback, both roles and redraw,
speech at 2/10/19 m and 10 m vertically, turning, mute, rejoin, focus loss, unplug and retry.
Repeat cold with Steam offline, no mic, missing optional voice dependency and no overlay.
Record anonymous outcomes only. No account or lobby identifiers, configuration values or recordings.
