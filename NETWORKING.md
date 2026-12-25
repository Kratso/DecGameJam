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
  runs the motors. `NetworkTransform` interpolates the result and
  `NetworkAnimator` follows the host animator. Camera, aiming preview and
  menus stay local. There is no rollback or prediction. A remote player
  feels network delay on movement and actions.
- `ProximityVoice` uses unreliable messages. The host validates and routes
  encoded speech using the positions from the simulation. The listener also
  checks distance and mute state before playback. No voice history or files
  are stored.

See [the playtest plan](docs/features/steam-multiplayer.md) for reproduction.
