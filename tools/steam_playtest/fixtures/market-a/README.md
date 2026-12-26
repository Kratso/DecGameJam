# El mercado · replay seed 40

Use Python 3.9+ from the repository root. No Unity, host, Steam, audio device or
third-party packages are needed. Seed 40 selects this **authored** v1 timeline.
It is independent of the player diagnostics, role shuffle and UDP loss seed.

```powershell
python tools/steam_playtest/replay.py --view public --round 1 --through-tick 93
python tools/steam_playtest/replay.py --view owner --round 1 --through-tick 153
python tools/steam_playtest/replay.py --view public
```

The runner validates the complete selected input before writing UTF-8 JSON Lines.
Public is the default and reads only [public.jsonl](public.jsonl). Send that file
alone to an observer. The owner demonstration also reads [owner.jsonl](owner.jsonl).
Each output row adds `stream`. Expect 24 public rows or 30 combined. The optional
round filter starts at 1. The inclusive tick filter requires a round.

## On a temporary stage

1. Start empty. Use `(round, stream, seq)` for deduplication. Each stream counts
   from 1 without gaps per round. Consume rows in output order through
   `floor(seconds * 30)` at any frame rate. Apply all public changes at a tick
   before owner feedback. Private `cause` refers to a public sequence that tick.
2. Key a visible body by `(round, actor, gen)`. A new generation replaces the
   old body. Map `AlbaAnimated` to [this shopper](../../../../Assets/Characters/Neighbours/AlbaAnimated.prefab)
   for **both q7 and m4**. Map `Paloma01` to [this bird](../../../../Assets/Characters/Paloma01/Paloma01Animated.prefab).
   Positions are world XYZ in metres, north +Z, yaw in degrees about +Y. Use
   in-place animation. Interpolate from the current position at `tick` to
   `to` at `endTick`, then stop. Use the same movement blend for both shoppers.
3. At Quiosco, m4 leaves at 8. Move q7 from slot 1 to service by 54. Start
   [BuyPaper](../../../../Assets/Characters/Human01/Animations/BuyPaper.anim)
   at the action's `tick`. Track each attempt by its own `action`. Show the
   lifting prop using [ErrandProps](../../../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandProps.cs).
   Use the row's `contactTick` for alignment and dispatch the transfer only on
   `PaperTransferred`. Never schedule a reward from a clip or the clock.
4. Cancel a1 at 92. Release the ticket, hide the unfinished prop and stop the clip.
   At 93 there is no handoff. Rejoin at 110 and start a2 at 120. At 152 there
   is still no transfer. At 153 put FoldedPaper in LeftHand, with **one** credit
   in the owner view only. Leaving at 154 keeps that credit and play continues.
5. At 450 warn about NW and SW. At 600 swap them together. At 630 release the
   dive at 18 m/s and at 645 show one neutral impact and freeze on the result.
   Keep the recap private. On Reset (690) clear actors, props, cues, tickets,
   actions, role, progress, capture and clock. Round 2 starts at tick 0 with
   fresh IDs and the owner's new bird binding. Repeat playback from empty.

The kiosk marker faces +Z at (−26.6, 0, 7.2). [Slot 0](../../../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandLine.cs)
is 0.41 m forward. Trial contact uses the end of the 41–52% lift at speed 1,
`ceil(2.1 s × 0.52 × 30 Hz) = 33` ticks after start. UI should confirm the
blend into the carry pose after transfer. [The detached stage](https://github.com/Kratso/DecGameJam/pull/63#issuecomment-8092961038)
matched the grip at +33 ticks. Use the rolled NW state for the example dive.
Today's fixed canvas intersects this path at tick 643, before the scripted
impact at 645. These events, timings and abbreviated second round are test
inputs. They define no live rules or wire format.
