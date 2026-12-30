# El mercado · Matching shoppers

[Issue #42](https://github.com/Kratso/DecGameJam/issues/42) · [Phase B](multiplayer-mvp.md#b-run-the-crowd-once)

## Goal

From the street or a rooftop, a silent player and a neighbour wearing the same
outfit should look alike when moving, stopping and waiting at the kiosk.

## Dependencies and shared assets

[A's seed 40 replay](../../tools/steam_playtest/fixtures/market-a) supplies two
Alba shoppers. The [shared street](mvp-b-shared-crowd.md) and [kiosk](mvp-c-kiosk.md)
already supply movement, gestures and paper state. Reuse the twelve existing
visual variants. Keep the network root, controller, colliders, clips, materials
and scene intact. Contact timing and private prompts belong to #46.

## Phase 1 — A shared look and stride

- Owner: Kratso (Codex), `feature/42-1-matching-shoppers`.
- Files: pedestrian presentation in Runtime, tests, detached reference capture
  and this guide. No shared Unity assets reserved.
- Acceptance: the same look uses the same rig, mesh, materials, shadows, hands
  and props. Only the visible body renders. Actual travel drives idle through
  run in solo, on the host and on a guest. A blocked body settles to idle.
- Verification: run the character and neighbour checks, both queued suites and
  the two-process street check. Compare the same two shoppers at low and high
  frame rates from pavement and perch. Swap control and repeat.
- Reviewer: compare the paired views before checking who is controlled. Watch
  the feet, turn, queue stop, cancel and exit. On two PCs repeat the kiosk
  visit as a human and as a silent pigeon, then exchange roles.

## Phase 2 — The same props on the host

After [#96](https://github.com/Kratso/DecGameJam/pull/96), the host's own
screen shows players with the original newspaper, letter and crumbs and
neighbours with the market's. The host keeps player bodies under the network
session, outside the market scene that supplies the new props.

- Owner: Kratso (Claude), `claude/project-thread-7kdsyx`.
- Files: `ErrandProps`, `PlazaAvatar.Dress`, `KioskTests` and this guide. No
  shared Unity assets, protocol or timing changes.
- Acceptance: a hosted player and a neighbour use the same meshes for the folded
  and open newspaper, letter and crumbs. Guests, solo play and the comparison
  plazas keep their current props.
- Verification: `python tools/check_repository.py`, then the queued Play Mode
  suite, including `AHostedShopperHoldsTheSamePropsAsTheNeighbours`.
- Reviewer: host a match, buy and read a paper beside a neighbour, then post a
  letter and feed the birds. Compare the props on the host's screen.

## What other features can reuse

Use the existing [AlbaAnimated](../../Assets/Characters/Neighbours/AlbaAnimated.prefab)
variant for both shoppers. Its current index in the PlazaCrowd cast is **0**.
Keep the Human01RoundHands avatar, NeighbourEnamel, in-place controller and
original shadow settings. A separate player skin would give away the shopper.

[PedestrianVisual](../../Assets/HumanosVsPalomas/Runtime/Crowds/PedestrianVisual.cs)
places each body on the pavement and feeds horizontal velocity into Ground.
The Speed blend reaches 0 at rest, 1 at 0.93 m/s and 2 at 2.85 m/s, with
80 ms damping. Guests measure interpolated travel. The host staggers the
opening cycle and keeps the hands animated while the shopper carries paper
after the line releases them. A stale on-screen kiosk offer cannot admit a
controller outside the line's reach.

For #46, keep contact at the trial **33 ticks** until hand alignment is
approved. The [kiosk event table](mvp-c-kiosk.md#for-ui-46) describes the live
flags. Only a private grant can update the task row.

## Reproduce the paired views

Run the [queue](../workflows/unity-queue.md) from a clean checkout of this
commit. Keep the optional camera script out of the regular Windows build.

```powershell
python tools/check_repository.py
python tools/unity_queue.py test --mode editmode --agent reviewer
python tools/unity_queue.py test --mode playmode --agent reviewer
python tools/unity_queue.py build --target windows64 --agent reviewer
python tools/steam_playtest/verify.py build Builds/StreetCheck --agent reviewer
git worktree add --detach Builds/ShopperReference HEAD
Copy-Item tools/steam_playtest/ShopperStage.cs,tools/steam_playtest/ShopperStage.cs.meta Builds/ShopperReference/Assets/HumanosVsPalomas/Runtime/
Push-Location Builds/ShopperReference
python tools/unity_queue.py build --target windows64 --agent reviewer
Pop-Location
```

Collect each request with `python tools/unity_queue.py wait N --json`.
On exit code 4, wait again. Use the **StreetCheck** executable for
`python tools/steam_playtest/verify.py run <player> --baseline --crowd-seed 40`
and repeat with `--players 3 --impaired` in place of the baseline flags.

In the pinned Editor, run **Humanos vs Palomas → Check character animations**
and **Check market neighbours**. Expect 26 human and 24 pigeon clips, plus 12
neighbours tested against all 26 human clips. Agents use the queue.

Set `$referenceRequest` to the **ShopperReference** request number in
PowerShell 7. Start in a fresh output directory for each run. Allow about
2.8 GB for the eight raw streams. Keep outputs in ignored Builds folders.

```powershell
$player = (python tools/unity_queue.py wait $referenceRequest --json | ConvertFrom-Json).build
$events = Join-Path (Resolve-Path Builds) 'public.jsonl'
python tools/steam_playtest/replay.py --view public --round 1 | Set-Content -Encoding utf8 $events
foreach ($rate in 24,120) {
    foreach ($suffix in 'original','swap') {
        $dir = New-Item -ItemType Directory "Builds/$rate-$suffix"
        $log = Join-Path $dir.FullName 'reference.log'
        $options = @('-screen-fullscreen','0','-logFile',('"{0}"' -f $log),'-shoppers',('"{0}"' -f $events),$rate)
        if ($suffix -eq 'swap') { $options += '-swap' }
        $process = Start-Process $player -ArgumentList $options -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(90000)) {
            $process.Kill()
            throw 'Capture timed out'
        }
        if (!(Select-String -Quiet 'SHOPPERS PASS' $log)) { throw "Check $log" }
    }
}
```

Each run writes seven seconds of `street.rgba` and `roof.rgba` at 24 output
frames per second. Inspect either with FFmpeg from its output directory.

```powershell
ffmpeg -f rawvideo -pixel_format rgba -video_size 960x540 -framerate 24 -i street.rgba -vf vflip -pix_fmt yuv420p street.mp4
```

Compare original and swapped files **within each rate and view**. In the
original, q7 uses the player body. In the swap, m4 does. Both runs replay
identical public paths and set fixed starting phases. This isolates appearance,
turns, shadows and props. The authored cancellation and transfer use direct
clip changes. Use the Play Mode and process tests for actual movement, queue
interrupts, contact and guest interpolation. The staged views cannot establish
whether another person can pick out a live player.
