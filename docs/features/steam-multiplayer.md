# Play El mercado with friends

[Issue #31](https://github.com/Kratso/DecGameJam/issues/31) · [Game design](palomas.md)

## Goal

Play the movement prototype with 2–12 people through Steam, including the host. The host chooses
the number of pigeons. Everyone gets a random role and a third-person character.
Players on either team can hear each other up close by holding a talk key. Solo
exploration still works without Steam or a microphone.

This test covers one plaza. Errands, attacks that score hits, NPCs, changing
maps together, ranked play, persistent rooms and host migration are out of scope.

## Start a Steam playtest

1. Use the same Windows x64 build and App ID on both PCs. Sign in to two
   different Steam accounts that are friends. The host should stay in the game.
2. Launch from Steam with the project's App ID. For a direct local launch,
   put a plain text file named `steam_appid.txt` next to `DecGameJam.exe`.
   It should contain only the numeric development App ID. Start the player
   from its own directory. Keep the file out of Git and remove it from any
   Steam depot. See [Valve's setup instructions](https://partner.steamgames.com/doc/sdk/api).
   No project ID is stored here. The local verification used
   [Valve's shared Spacewar example ID 480](https://partner.steamgames.com/doc/sdk/api/example).
   On that ID, launch both players first and use **Copy ID** to avoid relying
   on Steam launching the right executable from an invitation.
3. Choose **Host a lobby** and **Invite friends**. Accept the invite in Steam,
   or copy the number with **Copy ID** and paste it into **Join with a lobby ID**.
   Press **Join**. The number identifies the lobby and differs from the App ID.
   The owner, map and protocol must match. Steam must admit the guest to the lobby.
4. Choose the pigeon count with **−** and **+**, leaving at least one human.
   **Draw teams** locks the lobby and starts the round. Each player gets a
   random role and a private camera. See the [movement controls](player-movement.md).
5. Hold **V** in the game to use the default microphone. Both teams hear you.
   Sound fades from 3 m to silence at 18 m, including height differences.
   Release **V** to stop. Opening the menu, losing focus, entering the Steam
   overlay or leaving the round also stops capture. Press again to resume.
6. Press **M** to mute incoming voices. **Tab** or **Esc** opens the roster,
   where each other player has a mute button. A mute follows that Steam account
   across team changes and reconnects in the same lobby. Muting playback leaves
   push-to-talk available.
7. The host can **End round**, change teams and draw again. A guest departure
   also returns everyone to the lobby. If the host leaves, start a new lobby.
   To practise offline, choose **Explore solo**. It uses no microphone.

### Troubleshooting

- If the overlay is unavailable, join by lobby ID. For launch invites, configure
  the correct game executable in Steamworks. The client handles both
  [Steam invitation callbacks and `+connect_lobby`](https://partner.steamgames.com/doc/features/multiplayer/matchmaking).
- A full lobby or an active round rejects new players, and the menu says which.
  Ask the host to end the round first. **Could not join** can mean that the
  host left or that one of you has an older build. If the roster changed, the host may need to reduce the pigeon count.
- For a microphone warning, check the default Windows input device and desktop
  microphone access, then press V again. **Voice unavailable** means the local
  codec could not start. Check `DecGameJam_Data/Plugins/x86_64/opus.dll`.
- Only play with people you trust. An ordinary listener receives nearby voice.
  The host processes all incoming voice packets before deciding who is in range.
  The game does not record conversations.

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

### Reproduce the checks

From the repository root on Windows, use a committed feature checkout with
Unity 6000.6.7f1 and Windows build support installed. Run the normal checks
first. Use `python tools/unity_queue.py wait N` for each returned number.

```powershell
python tools/check_repository.py
python -m unittest discover -s tools/tests
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex
python tools/unity_queue.py build --agent codex
```

Only the regular build is for playing with others. The two optional checks
below each create a **new detached worktree at HEAD** and request their own
instrumented player through the same queue. Use a fresh destination each time.
Replace the example executable paths with the paths from their respective
queue results. These players are local diagnostics.

#### Simulate a group without Steam

```powershell
python tools/steam_playtest/verify.py build Builds/GroupQA
# Wait for the build request before using the returned player.
python tools/steam_playtest/verify.py run "<group test exe>" --players 2
python tools/steam_playtest/verify.py run "<group test exe>" --players 3 --impaired
python tools/steam_playtest/verify.py run "<group test exe>" --players 12 --impaired
python tools/steam_playtest/verify.py run "<group test exe>" --players 3 --partition
python tools/steam_playtest/verify.py run "<group test exe>" --street --seed 41
python tools/steam_playtest/verify.py run "<group test exe>" --kiosk --seed 45
```

The [T3 kiosk check](mvp-c-kiosk.md#reproduce-the-gameplay-checks) runs two impaired loopback
processes and compares the host ledger, owner receipts and public transfer times.

The T6 `--street` case uses two loopback players and the impaired UDP relay. Only this
test sets the population to eight and picks four looks twice. It holds the baseline,
aborts before and after releasing control, then compares a street player with a perched
bird across two forced departures and natural replacements. The fixture rotates the
unused IDs so the next arrival reuses the departed ID. Check `street.json` and the
paired `T6` and `PLAZA street` lines for the event IDs, fields, heading, position,
packet gaps and return to solo. Neither player reads the other player's record.

The runner starts independent processes on loopback. Use `--address` with
a local private IPv4 address to bind to that adapter instead. Each process
runs the same NGO session, motors and Opus path as the playable build, with
Unity Transport in place of Steam sockets. Files synchronize test stages only.
The optional UDP forwarder delays each direction by 35–85 ms and drops about
5% of datagrams. Change `--seed` to vary the pattern. Timing also affects which
packets are lost. The harness will retry a failed admission once and report
the retry count. Reports include RTT, peak UDP payload per guest, role
agreement, animation, movement, settled position error, voice filtering and
teardown. Every player must also show the same pedestrians within 3 cm while
the host stands still, and one human leaves by a street and returns. Use `--partition` to cut all traffic during a third round with
active voice. The host should get an empty lobby, guests should return to
the menu and no voice should remain. This checks play across processes on
one machine.

#### Check Steam with one signed-in account

```powershell
python tools/steam_playtest/verify.py build Builds/SteamQA --steam
# Wait for this separate build. Supply the numeric development App ID.
python tools/steam_playtest/verify.py steam "<private test exe>" --app-id 480
```

The test copy uses a private lobby and accepts only its owner as a loopback
peer. The ordinary player uses a friends-only lobby and rejects connections
from its own account. The tool writes the App ID to a temporary copy of the
test build. Steam may display the corresponding app as running. No invites
are sent. The test cancels and retries a host request, verifies metadata,
rejects entry while locked, then connects a second NGO manager with
`ConnectP2P`. It checks movement, two-way synthetic voice, a mute across
reconnection and shutdown. It cannot verify delivery of an invitation, a
remote Steam relay, two different user identities or microphone hardware.

For live acceptance, use the regular player on two PCs, move apart until both
listeners fall silent, swap speakers, turn the camera to check direction and
try the controls above. Include a lost connection and rejoin. Report the build,
who hosted and where behavior differed. Do not include private lobby IDs,
Steam IDs or voice recordings.
