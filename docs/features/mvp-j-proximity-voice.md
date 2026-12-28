# El mercado · Proximity, mutes and device recovery

[Gameplay #57](https://github.com/Kratso/DecGameJam/issues/57) · [Phase J](multiplayer-mvp.md#j-complete-audio-and-voice) · [Claim and phase plan](https://github.com/Kratso/DecGameJam/issues/57#issuecomment-8157636825)

## Goal

Players on either team hear nearby speech from the correct direction.
Incoming mutes take effect immediately without silencing the local microphone.
A missing device or codec leaves the game playable.

## Dependencies and shared assets

Use [the existing Opus path](../../NETWORKING.md) and [the voice rules](multiplayer-mvp.md#rules-for-proximity-chat).
Run the synthetic checks while #47 and #48 remain open. No shared Unity assets
held. No live input, message format, mixer, UI, scene, prefab, package or
settings changes. Only synthetic signals in memory. Report timing, levels,
packet counts and status transitions without saving audio or packet bytes.

## Phase 1 — Round permissions

The separate `feature/57-1-round-voice` branch controls who can speak and
listen through D's lifecycle. This branch builds directly from main and uses
the existing voice path. Verify the two changes together separately.

## Phase 2 — Proximity, mute and device recovery

Kratso with Codex owns `feature/57-2-proximity-voice`. Scope is voice
rules and device handling in `Runtime/Voice`, Edit Mode and Play Mode tests,
a detached Windows player under `tools/steam_playtest` and offline checks.

- Use only authenticated identities and host positions. Apply the 3 m
  full-volume and 18 m silent thresholds on both ends, including height.
  Check 2, 10 and 19 m, 10 m vertically and listener rotation.
- Mute all incoming speech or one account. Flush buffered audio on mute.
  Keep a mute across a redraw and a change of connection ID in the same
  lobby. Check an unrelated account using an old connection ID.
- Exercise missing, denied, interrupted and recovered input, codec failure,
  malformed traffic and bounded playback. Give a useful local status.
- Check nearby and distant listeners, mute, redraw and teardown over
  impaired Windows loopback. Keep the synthetic player separate from the
  standard build. Verify normal game startup as well.

### Reviewer reproduction steps

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. Through the [queue](../workflows/unity-queue.md) with Unity 6000.6.7f1 run
   `python tools/unity_queue.py test --mode editmode --agent reviewer`,
   repeat with `--mode playmode`, then run
   `python tools/unity_queue.py build --target windows64 --agent reviewer`.
   Use `python tools/unity_queue.py wait <request> --json` for each.
3. Use a fresh directory for `python tools/steam_playtest/verify.py build Builds/VoiceTrio`
   and collect the request through the queue. Then run
   `python tools/steam_playtest/verify.py run "<queued player>" --speech --seed 57`.
   Repeat with a different seed. No mic or Steam login is needed.
4. Read `speech.json` in the printed report directory. Each of three local
   Windows players observes 11 bursts under delay, loss and reordering.
   The test measures AudioSource gain, not sound pressure. Expect 1000
   thousandths at 2 m, 533 at 10 m vertically and horizontally, and no
   source at 19 m. The listener also moves out of range between packets.
   Muting all or one account must stop existing playback immediately.
   The guest returns on a different connection. Both its own mute and
   the other players' mutes of that guest must still work. Unmute and
   check both directions again before teardown. A temporary copy without
   Opus must give guidance, host a lobby and return to solo play.

### Fixture and status

Only the detached player compiles `VoiceCheck.cs`. For `--speech` on
loopback the host assigns synthetic accounts by join order. The last seat
leaves and returns last. The test substitutes these accounts and a fixed
lobby number at the roster boundary. It uses the normal encoder,
transport, recipient checks, speaker queues and mute store. It keeps no
speech or packet dumps. The regular player always takes account and lobby
IDs from the authenticated room and Steam. A connection-only mute expires
on disconnect. Account mutes are in memory until a different lobby opens.

UI can read `Voice.Status`, `Talking`, `Muted` and `IsMuted(clientId)`.
Retry a missing or interrupted mic with a fresh V press. A missing codec
leaves voice off and suggests checking the game installation. Mute acts
only on incoming speech.

## Live handoff

After #47 and #48, bind the final roster, controller and UI. For #58 repeat
the [N5 and N6 checks](multiplayer-mvp.md#network-and-hardware-tests) with
two different Steam accounts on two Windows PCs and consenting speakers.
Try actual overlay, focus loss, unplug and retry. Do not retain speech.
