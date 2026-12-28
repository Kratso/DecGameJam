# El mercado · Speech during a round

[Gameplay #57](https://github.com/Kratso/DecGameJam/issues/57) · [Phase J](multiplayer-mvp.md#j-complete-audio-and-voice) · [Claim and phase plan](https://github.com/Kratso/DecGameJam/issues/57#issuecomment-8157636825)

## Goal

Only a living player in an active draw can start speaking. After a menu,
overlay or lost focus, require a new V press. Hearing may continue in the
menu. Neither recorded input nor playing speech follows an eliminated player
into the results or the next draw.

## Dependencies and shared assets

Use [D's match rules](mvp-d-round.md), [the existing Opus path](../../NETWORKING.md)
and [the voice rules](multiplayer-mvp.md#rules-for-proximity-chat). Test an
opt-in binding with synthetic input while #47 and #48 remain open. No shared
Unity assets held. No changes to the live controls, protocol, mixer, UI,
packages, game settings, scene or prefabs. Keep all samples in memory.

## Phase 1 — Gate speech by draw and clear it at the right moment

Kratso with Codex owns `feature/57-1-round-voice`. The scope is a draw
lifecycle under `Runtime/Voice`, a read-only listening check in
`MatchRound`, voice cleanup and Edit Mode and Play Mode tests.

- Use the authenticated seat and draw. Check both ends of a route. Reject
  self, unknown, dead, stale and pre-start requests. A flight penalty alone
  does not take speech away.
- Use the current microphone reader with a synthetic device. Only a fresh
  press starts a burst. Release, lost focus, menu and overlay close the input
  and release the encoder. Returning with V held cannot restart it.
- Stop a defeated player's speech in both directions on the impact, even
  with other people still playing. Silence the defeated source for everyone
  else. Clear capture, playback and pending state on end or departure,
  without waiting for another Update. Preserve lobby mute preferences.
- Check normal and aborted draws, reversed roles, stale input and disposal.
  Verify the existing microphone and Opus suite, and launch the regular
  Windows player without any test-only entry point.

### Binding the round

After `Begin`, the host can call `ForDraw(match, device)` once per deal.
Supply the host's current `MatchRound`, update its menu state and call
`RoundVoice.Tick` once per local input update. The binding replaces the
usual V poll and detaches on disposal. A guest needs only the public draw
number via `FollowDraw`. Both sides of the isolated test use the same
draw-specific message name, so delayed speech from the old draw has no
handler. The existing room keeps its original channel and packet layout.

The host derives seats from connections. Use `StopFollowing(draw)` on a
guest's own elimination or result event once D is wired. It rejects later
traffic until the next draw. An old end event cannot stop the new draw.
No guest receives the host ledger. Test devices supply synthetic samples.

### Reviewer reproduction steps

1. Run `python tools/check_repository.py` and `python -m unittest discover -s tools/tests`.
2. Through the [queue](../workflows/unity-queue.md) with Unity 6000.6.7f1 run
   `python tools/unity_queue.py test --mode editmode --filter RoundVoice --agent reviewer`.
   Repeat in Play Mode with `--mode playmode`. Collect each result with
   `python tools/unity_queue.py wait <request> --json`.
3. Repeat both modes without a filter. Run
   `python tools/unity_queue.py build --target windows64 --agent reviewer`
   and check that the ordinary game opens. No microphone is needed.

## Phase 2 — Proximity, mute and errors

A separate branch from main checks both range filters, account mutes,
reconnection, device failures and synthetic network traffic. Check both
heads together in a detached checkout. After D, use the final host
lifecycle and owner events for live input. Test the real overlay, devices
and both roles with consenting players on two Windows PCs for N5.
