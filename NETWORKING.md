# El mercado network decisions

## Runtime baseline

- `ProjectSettings/ProjectVersion.txt` pins `m_EditorVersion: 6000.6.7f1`.
- `Packages/manifest.json` pins `"com.unity.netcode.gameobjects": "2.14.0"`,
  `"com.unity.test-framework": "1.8.0"` and the Steamworks.NET Git tag
  `#2025.165.0`. Netcode 3 requires a later Editor.
- `Packages/packages-lock.json` resolves `"com.unity.transport"` to
  `"version": "6.6.0"` with `"source": "builtin"` and Steamworks.NET to
  `"hash": "ea51b029a5dbcb47a99d3c1fac930b811672ed32"`.
- The queued Play Mode probe at `50d625c` plus the resolved packages and
  temporary test (request 61, snapshot `baa1d495e8`) reported
  `host=True, connected=True, registered=True, spawned=True, counter=42`.
  It registered a prefab through `NetworkManager.AddNetworkPrefab`, called
  `StartHost`, spawned its `NetworkObject` and read a `NetworkVariable<int>`.
  The probe was removed. This checkout has no live Pipeline Editor, so its
  audit and virtual-player commands are unavailable.

## Decisions for the playtest

The [design](docs/features/palomas.md) sets a limit of **12 players**.
This is a trusted friend group with existing GameObjects, CharacterControllers
and Animators. Use a listen server with Netcode for GameObjects. Steam hosts
the friends-only lobby and supplies peer identity and sockets. The checkout
needs no separate cloud account. The host can inspect traffic and influence
the simulation. This model is for playtesting with people you trust.

- `PlazaSession` owns the manager and uses a 30 Hz network tick.
  `SteamTransport` uses Steam networking sockets. Tests replace that transport
  with Unity Transport between standalone players.
- `PlazaRoom` maintains the roster and draw settings. The host validates
  eligibility, closes the lobby, shuffles teams and spawns one character per
  player. Stop the round before admitting someone new. A lost host ends the
  session. Rejoining starts with a new connection and no stored avatar.
- `PlazaAvatar` accepts its owner's movement intent and actions. Only the host
  runs the motors. `NetworkTransform` interpolates the birds and
  `NetworkAnimator` follows the host animator. A human's avatar is an invisible
  control object that only the host and its player receive.
  Camera, aiming preview and
  menus stay local. There is no rollback or prediction. A remote player
  feels network delay on movement and actions.
- `PlazaStreet` publishes every pedestrian, players and neighbours alike, from
  the host's only crowd. Guests run no crowd simulation online.
- `ProximityVoice` uses unreliable messages. The host validates and routes
  encoded speech using the positions from the simulation. The listener also
  checks distance and mute state before playback. No voice history or files
  are stored.

## What goes over the network

- The Steam lobby stores the original owner's ID in `hvp.host` and
  `humanos-palomas/8/ElMercado` in `hvp.game`. Increase `PlazaSession.Protocol`
  for incompatible wire or map changes. Steam invitations and lobby IDs share
  the same join path. A cancelled request finishes and leaves any abandoned
  lobby before the next request starts.
- The [SteamNetworkingSockets](https://partner.steamgames.com/doc/api/ISteamNetworkingSockets)
  listener uses virtual port 31. Its host-side transport ID is the authenticated
  Steam ID. A pending socket waits up to 1.5 s for the Steam membership update.
  Both socket admission and NGO approval check the lobby. The guest connects to
  the lobby owner only. Reliable messages use Steam's reliable ordering. A one-byte
  transport header distinguishes ordinary traffic from sequenced datagrams,
  which add a wrapping 16-bit sequence. Voice has its own sequence.
- A guest receives one room, every bird and its own human as network objects.
  The host holds **13** at capacity. Other humans reach a guest only as
  anonymous pedestrians in the street messages. Menus, microphones, voice sources, cameras and markers
  stay local. The host chooses roles and reserves rooftop spots for approaches.
  A leaving guest ends the draw. There is no late spawn into a running round.
- `PlazaRoom` carries the ready seats, the allowed mistakes and the public state of a
  scored match: its stage, the end of the clock in server time, mistakes and result.
  Each avatar carries a private score with the owner's errands that only its owner receives. `LiveRound` exists on
  the host alone and resolves dives before the walkers step in the same tick.
- The host steps online walkers, queues, guided trips and human motors together
  inside the NGO **30 Hz** tick, then publishes the street. Flight and solo
  movement still run per frame.
  Owners send directions at up to 30 Hz, with reliable actions for jump,
  perch, dive and interaction. A direction expires after six ticks (200 ms).
  The host checks ownership, draw, sequence and age separately for directions
  and actions. It rejects directions over 15 ticks old, actions over 60 ticks
  old and timestamps over six ticks ahead of server time.
  Stopping on pause uses the movement channel and a reliable copy with the
  same sequence. Old packets cannot restart movement. The applied velocity
  still decelerates at the motor's normal rate. Use full-precision
  positions, unreliable transform deltas and 50 ms interpolation smoothing.
- Allow a **provisional per-guest budget of 32 KiB/s up and 160 KiB/s down**
  for this desktop playtest. Eleven simultaneous talkers account for up to
  93,500 bytes/s of application voice payload at the receiver before NGO and
  transport headers. Host upload scales with the number of nearby listeners.
  This is a planning allowance for the current plaza. Profile again with real
  Steam relay traffic before increasing player counts or adding NPC replication.

### The shared street

`hvp.street.v3` starts with a kind, a 16-bit round and a 32-bit network tick.
The host sends everything except Bound. It ignores the tick in that acknowledgement.

| Message | Delivery | Content |
| --- | --- | --- |
| Begin, Show, Change | Reliable, ordered | Each 22-byte record holds ID, generation, position, heading, look, held pose, gesture, gesture count, action start tick, kiosk place, clip and clip time |
| Bound, Play | Reliable, ordered | Header only |
| Hide, End | Reliable, ordered | ID and generation, or nothing |
| Motion, 30 Hz | Unreliable, sequenced | Three full records in rotation and 8 bytes for each body: ID, generation, X and Z in 2 mm steps, heading |

- Each guest validates the whole Begin, creates its street and resolves its own body
  before sending Bound. The host waits for all guests, then sends Play and enables
  the simulation and local controls. A 20-second timeout returns everyone to the
  lobby. Closing the draw also discards pending acknowledgements and bindings.
- IDs are shuffled for every round and go to players and neighbours alike. A body that
  leaves gives up its ID. The number's next use has a higher generation. Records
  travel in ID order.
- 85 pedestrians are the most a draw can produce, with eleven humans. Motion then
  takes 755 bytes per tick, below NGO's 1,296-byte limit for one
  packet, and about 22 KiB/s per guest.
- Guests play everything back 100 ms after the host's tick, so gestures, exits and steps
  stay in order. They ignore old rounds, old generations and overtaken packets. The
  rotating records give a retransmitted action 400 ms beyond the normal display
  delay, then repair a missed hold or prop without triggering a gesture. A
  reliable event is identified by round, tick, kind, ID and generation. A guest
  remembers the last generation after removal until the draw ends.
- Height comes from the same map on each computer. Papers and letters
  follow the animation, as in solo play.
- The [kiosk](docs/features/mvp-c-kiosk.md) place is public for every customer. Zero means
  outside the line and one through four give the current order. A ticket number stays
  private to its holder and the host. A reliable interaction carries the requested activity.
  The host checks it again and owns the transfer at the start tick plus 33. Only the owner
  receives the visit, refusals, life state and completed task.
- Living pigeons share their [marks](docs/features/mvp-f-pursuit.md#phase-5--mark-and-zoom-in-live-matches).
  Every tick the host sends each pigeon an unreliable list with a slot, a position and the ticks left for a
  last-seen spot, six bytes per mark. It never names the pedestrian. Humans receive no such message. A click
  sends the anonymous ID of a visible pedestrian, and the host checks it from the bird's own eyes.
- `CheckObjectVisibility` limits a human's object to the host and its player. It uses
  `SpawnWithOwnership` because NGO shows an object from `SpawnAsPlayerObject` to everybody.
  The errand list, the trip and the player's own pedestrian ID are variables on that object.
- The host knows every role. See [the shared crowd](docs/features/mvp-b-shared-crowd.md) for rules and limits.

### Proximity voice

The default recording device opens only on a fresh V press during focused
play. Unity supplies a looping one-second microphone clip. Capture reads
sample frames, mixes down channels and resamples to 48 kHz mono. It drops
stale input after a hitch. Release, focus loss, overlay, pause, disconnect
and avatar removal end capture. Playback mutes are independent of transmission.

One [Opus VOIP encoder](https://opus-codec.org/docs/opus_api-1.6/group__opus__encoder.html)
serves each talk burst at a 24 kbit/s target. Each unreliable `hvp.voice.v2`
message from a guest carries a 2-byte sequence and one 20 ms frame of 1–160
bytes. The host takes the speaker from the connection, bounds the packet and rate (eight-frame burst, 52 frames/s refill),
checks mono and duration, and forwards the compressed frame only to other
avatars less than 18 m away. A listener checks the server, current avatar,
range and mutes again. The forwarded message adds the 8-byte client ID for
the roster and a position in centimetres. It never names a pedestrian. Players
who have left by a street neither send nor receive speech. This is proximity routing by a trusted host.
The host can inspect incoming packets even when outside hearing range.

Each audible avatar has an eight-slot reordering buffer with 40 ms of initial
delay and a separate [decoder](https://opus-codec.org/docs/opus_api-1.6/group__opus__decoder.html).
Use Opus concealment for up to two missing frames, then skip to queued speech
or fall silent. A new burst resets the decoder. The mixer uses camera-relative
stereo panning and avatar-to-avatar distance, with full volume through 3 m
then a linear fade. Audio stays in memory. Silent sources expire after 350 ms.

### Windows codec and package provenance

The voice implementation calls libopus directly. The unmodified x64 DLL at
`Assets/Plugins/x86_64/opus.dll` came from `shared/win-x64/native/opus.dll` in
[libopus 1.6.1.4](https://www.nuget.org/packages/libopus/1.6.1.4). The native
runtime reports `libopus 1.6.1`. Its importer targets the Windows x64 Editor
and standalone player. Other builds need their own compatible native plug-in.

To verify a fresh download, use `dotnet nuget verify --all libopus.1.6.1.4.nupkg`
and `Get-FileHash` for the package and extracted DLL. The NuGet.org signature
and the following SHA-256 digests were checked.

| File | SHA-256 |
| --- | --- |
| Package | `6D01DF89CCF5903BDDDFADFA2F780F20324C67442313D496A86F00C6EA2A05A8` |
| DLL | `1B7EB801A17E37BFC4023369E0BE10A5FCEC51358302DAB5754B0487807E96C2` |

Preserve the existing DLL metadata and include the
[third-party notices](Assets/StreamingAssets/ThirdPartyNotices.txt) with the
player. Steamworks.NET supplies `steam_api64.dll`. The app needs no Unity cloud
project or external voice service.

For API verification, see the installed NGO package's
`Runtime/Core/NetworkManager.cs`, `Runtime/Core/NetworkObject.cs`,
`Runtime/Transports/NetworkTransport.cs`, `Runtime/Components/NetworkTransform.cs`,
`Runtime/Components/NetworkAnimator.cs` and `Runtime/Messaging/CustomMessageManager.cs`.
Steamworks.NET declares its socket and lobby calls in
`Runtime/autogen/isteamnetworkingsockets.cs` and `Runtime/autogen/isteammatchmaking.cs`.
See [the playtest plan](docs/features/steam-multiplayer.md) for reproduction.

## Verification record

The requests below cover the version before the shared street. Current results are on
[#63](https://github.com/Kratso/DecGameJam/pull/63).

Unity 6000.6.7f1, commit `41d47d65b65d1176d30e8d51f05aece2193a944d`.
The shared queue reported snapshot `8ba35b3ef0` for the regular player.

| Request | Result |
| --- | --- |
| 112 | 12/12 Edit Mode tests, including native Opus, packet loss, panning, input validation and prefab references |
| 113 | 5/5 Play Mode tests, including 22 start poses, busy roofs, microphone state with a fake device, solo play and rehosting |
| 114 | Windows x64 player built, opened the scene and exited normally at 1280 × 720 without an App ID file and 1600 × 900 with a development ID |
| 115 | Private Steam check, snapshot `33d18b7c4c`, one account and two managers in the same process |
| 116 | Standalone group check, snapshot `82a6c892db`, 2 direct players and 3 and 12 players via the UDP impairment tool |

The two-player run reported `isConnectedClient=True localClientId=0` and
`isConnectedClient=True localClientId=1`. Both logs showed
`roles=0=H,1=P` followed by `roles=0=P,1=H`. After the guest left and
rejoined, it had client ID 2. Initial RTT was 44 ms. With three players
and impairment it was 149 and 133 ms at the host.

All 12 players also completed a run with 35–85 ms one-way delay and 1,152
dropped datagrams. The host saw 11 jumps, flight, dive, recovery, landing
and a return to a roof. The pigeon received 11 nearby voices, zero when
muted, 10 after muting one peer and zero when distant. Forged and malformed
messages were silent. Both team draws agreed, the guest rejoined with ID 12
and every process returned to solo after host exit. The largest settled
human position difference was 1 cm. Peak **offered UDP payload** per guest
in one-second windows was 7.1 KiB/s up and 67.1 KiB/s down. This measures
the local Unity Transport test, including synthetic voice. Steam relay
overhead, real speech and other machines can change those figures.

The private Steam player reported `P2P connection, approval and roster`,
`bidirectional Opus`, `mute follows Steam identity` and `STEAM PASS`.
Only the detached fixture permits the owner's connection to itself. It also
verified cancellation, retry, rejection while locked, reopening and exit.

Request 117 on `e307d11` added a test-only network cut, snapshot `9a1f8b799c`.
The 3- and 12-player runs lost all traffic during a third round with active
voice. Each host recovered its lobby, each guest returned to the menu and
all voice sources stopped. The same player passed a normal two-player run.

Still needed for live acceptance are invitations between distinct accounts,
connectivity across machines and a conversation through real microphones.
No Steam production App ID was supplied.
