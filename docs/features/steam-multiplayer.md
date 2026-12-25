# Play El mercado with friends

[Issue #31](https://github.com/Kratso/DecGameJam/issues/31) · [Game design](palomas.md)

## Goal

Play the movement prototype with up to 12 friends through Steam. The host chooses
the number of pigeons. Everyone gets a random role and a third-person character.
Players on either team can hear each other up close by holding a talk key. Solo
exploration still works without Steam or a microphone.

This test covers one plaza. Errands, attacks that score hits, NPCs, changing
maps together, ranked play, persistent rooms and host migration are out of scope.

## Dependencies and shared assets

- Start from main at `9d39e84` in Unity 6000.6.7f1. Use the existing starts and
  perches through `MarketLayout`. Keep scenes, character art and settings intact.
- Bring [the movement work](https://github.com/Kratso/DecGameJam/pull/27) at
  `7eddca5` forward with its original metadata. It merged into the animation
  branch after the animation PR reached main. Keep the detached wooden tour
  and the source branches untouched.
- Claim the player prefabs, team selector and controls, new network and voice
  assets, and the package manifest and lock together. Use Steam for lobbies,
  peer identity and connectivity, Netcode for GameObjects for the player session,
  and a game-owned voice path using Opus. Keep local Steam configuration out of Git.

## Phase 1 — A shared plaza with proximity chat

Kratso (Codex) owns `feature/31-1-steam-plaza`. This is one mergeable playtest.
Changes live in `Assets/HumanosVsPalomas`, dependencies, tests, tools and docs.

### Acceptance

- Host a friends-only Steam lobby. Join by invite or lobby ID. Check membership,
  game version and capacity. Show connection errors and allow retry or solo play.
- The host draws valid teams for 2–12 players. Replicate starts, movement and
  animation for humans and pigeons. Each player drives their own camera.
  Handle leaving, a lost host and a new draw without stale players or voice.
- Only capture while the player opts to talk. Encode mono voice with Opus,
  pass bounded packets unreliably, validate the sender, limit forwarding by
  avatar distance and play with directional attenuation. Support muting.
  Keep play usable when input or the codec is unavailable.

### Verification and reviewer steps

1. Run `python tools/check_repository.py` and the feature checks. Use the
   [shared Unity queue](../workflows/unity-queue.md) for all Unity work.
2. Build Windows x64, launch two processes and verify both sides of joining,
   the draw, motion, loss, range, muting, leaving and restarting. Use synthetic
   voice input to check the codec without accessing a microphone.
3. With two Steam accounts, invite a friend to the same build. Try invalid
   counts and a valid draw. Walk and fly together, speak near and far, mute,
   release the talk key, leave and host again. Test offline startup too.
   Record the exact builds, queue snapshots and any remaining hardware or
   account checks on the draft PR.
