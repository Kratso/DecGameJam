# El Mercado audio · #56

[Plan](multiplayer-mvp.md#voice-and-mixing) · [J2 scope](https://github.com/Kratso/DecGameJam/issues/56#issuecomment-8199920250)

## Phase 2 · Clarity and placement

Build on #90 at 761b23d. Keep the 13 original sources and their identifiers. Check loudness, transients, tails and stereo before adjusting levels. Give music a clear place, locate the world and ambience around the listener, keep close movement legible and leave space for speech and dives. Route existing audio to separate buses, exercise the controls, listen to the result and measure the built player. Verify settings, role changes, source limits and menu state through the Unity queue. The [production market](market-integration.md) includes the J2 mix. The [full SFX pass](#j3-complete-action-sfx) remains open.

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

## J3 Complete action SFX

**Deferred** · [#56](https://github.com/Kratso/DecGameJam/issues/56) stays open. J2 supplies the current mix. Claim this pass separately with the audio and gameplay owners when production starts. Keep the approved score and spatial balance as the reference.

1. **Audit the library.** Map each of the [48 planned files](multiplayer-mvp.md#sound-asset-list) to an existing master, a new take or an explicit replacement. Document the event ID, action, contact time, emitter, audience, channel, priority, variations, cancellation and visible equivalent. The 13 J2 sources include music and ambience. Count only verified matches towards the 48.
2. **Finish world actions.** Cover market zones, steps and scuffs, purchase, unfolding and page turns, letter and slot, sitting, feeding, browsing, wardrobe and the four stall sounds. Use the same contacts for players, neighbours and decoys. Trigger the fabric warning five seconds before the switch. Check both sides of each [hand and seat contact](market-motion.md#contact-rules).
3. **Finish flight and danger.** Cover wing variants, glide, wind-up, launch, perch, landing, both committed dive rushes, pull-up, body, hard surface and canvas hits. Place sounds in 3D and give threats priority over distant repetition. A miss cannot play a hit. Identical victim sounds protect hidden roles.
4. **Finish private and round feedback.** Cover focus, accept, cancel, rejection, private task credit, bird-only marks, penalty, countdown, start, final warning and the three non-musical results. Bind feedback to the same event IDs as the HUD. Stop loops on interruption, role changes and teardown. Suppress duplicate events after network repair.
5. **Deliver and verify.** Supply original or cleared 48 kHz masters, mono positional effects, seamless loops, import settings and the source and credit ledger. Run event and reset tests via the Unity queue. On two PCs compare a real visit with a decoy, cancel on either side of contact, hear one paper fold remotely and keep the task tick private. Test several talkers, a crowded dive, a covered impact and a rematch on headphones and speakers. Verify time-critical cues with the volume at zero and captions enabled. Record the results and any outstanding cues on #56 before sign-off.
