# El Mercado audio · #56 phase 2

[Plan](multiplayer-mvp.md#voice-and-mixing) · [J2 scope](https://github.com/Kratso/DecGameJam/issues/56#issuecomment-8199920250)

## Phase 2 · Clarity and placement

Build on #90 at 761b23d. Keep the 13 original sources and their identifiers. Check loudness, transients, tails and stereo before adjusting levels. Give music a clear place, locate the world and ambience around the listener, keep close movement legible and leave space for speech and dives. Route existing audio to separate buses, exercise the controls, listen to the result and measure the built player. Verify settings, role changes, source limits and menu state through the Unity queue. Check the combined local market and movement player separately. Unwritten effects, captions and two-PC sign-off remain on #56.

## Listening controls

Choose Sonido in the menu or press F8. In solo play the controls pause, while the
mix continues from the player's position. Move the sliders or focus one and use
the arrow keys. F8, Tab or Escape returns to the previous menu or the solo player.
Use Backspace or Restablecer mezcla to return to the marks. A standalone player
saves values locally on close. Play Mode uses the reference balance and does not
write to player preferences. This page never enables voice. In a network game
open it from the menu, where push-to-talk is already stopped.

## Routing

`Resources/Market.mixer` holds the reference snapshot. The 80% marks are unity
trim on that snapshot, not equal source gains. Zero sets the selected strip to
−80 dB. Maximum adds about 3 dB to that strip.

| Group | Children | Behaviour |
| --- | --- | --- |
| Master | Music, Voice, Ambience, World, Threats, UI | General output. Threats and UI are reserved for later cues. |
| Music | | Original stereo score. Pause with the menu and resume at the same bar. |
| Ambience | Crowd, Coast | Three offset market voices under one gain budget. Height thins and softens them. A diffuse wind and directional surf come forward above roofs and near the shore. Gulls call from the seaward side. |
| World | Footsteps, Wings, Props | Two personal and four shared foot sources, one personal and two nearby wing sources, one ceramic detail at the nearest café table. Older blockout scenes fall back to two shop fronts. |
| Voice | | Existing proximity audio through its own gain. Voice position, transport, permission and mute handling stay with the voice system. |

Distance uses the displayed character. Direction uses the orbiting listener, so
moving the camera in past a wall will not boost a footstep. Contacts follow the
two heel plants per Ground cycle. Neighbour sounds use the same path for a player
and a pedestrian, with no network message or identity. Close sounds have priority.
Between characters, a solid obstacle reduces level and rolls off the high end.
A committed dive within 20 m briefly lowers the bed, music and less important
footsteps. Nearby speech also leaves more room in the mix. Neither duck is a
gameplay warning by itself.

## Source ledger

Phase one is [#90 at 761b23d](https://github.com/Kratso/DecGameJam/pull/90).
All thirteen files retain their paths, GUIDs and 48 kHz rate. The four stereo
files are unchanged. `SolDePlaza` is the project's original instrumental, edited
for a 72 s streaming loop. `Wind`, `Waves` and `Crowd` have independent baked
two-second loop crossfades. The nine mono PCM files use the same takes with the
following new edits.

| File | In and out on the original (seconds) | Treatment |
| --- | --- | --- |
| Step0–3 | .073–.363, .064–.410, .133–.443, .081–.402 | Paving walk. Trim lead-in and tail, high-pass 113 Hz, control low mids and lift the shoe contact. |
| Step4–5 | .113–.365, .104–.382 | Running. High-pass 108 Hz, slightly stronger attack. |
| Wings | .190–1.354 | Reduce low flutter and the brittle upper edge. Keep the end of the wing beat. |
| Cups | .061–.885 | Restrain the porcelain transients, finish the ring with an 80 ms fade. |
| Gull | .120–1.360 | Soften the call near 1.94 and 3.89 kHz. Leave a long taper. |

Generated for Humanos vs. Palomas with OpenAI Sound. Suggested credit
“Sol de Plaza and market effects · Humanos vs. Palomas team with OpenAI Sound”.
No third-party sample library. The reference song is neither sampled nor
shipped. Review applicable generation terms before release.

## Check the result

Run the PlayMode filter `MarketAudio` via [the queue](../workflows/unity-queue.md).
In ElMercado listen for a quiet lobby, then walk, run, stop and turn the camera
past a neighbour. Walk past the café and away from the tables. Compare chatter
at centre with the same spot above the rooftops. Fly towards the sea and inland.
Aim, let go into a dive and wait for recovery. Check a full 72 s cycle and a
menu return. Adjust, mute and restore each family, restart the player and
verify the saved settings. On two PCs check simultaneous voices, mute, a close
dive and disconnect before sign-off. Keep #56 open for further cues, accessible
equivalents and the two-computer listening pass.
