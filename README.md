# Humanos vs. Palomas

**El mercado · Sol de azulejo** is the main scene. Start new work with the
[production assets and Blender sources](docs/features/market-integration.md).
The [multiplayer MVP plan](docs/features/multiplayer-mvp.md) tracks remaining
gameplay, sound and release work.

![Sol de azulejo](docs/features/mercado/sol/market.jpg)

Install the exact Unity Editor version in ProjectSettings/ProjectVersion.txt via Unity Hub. Clone with your own GitHub account and add the checkout to Unity Hub. Start Codex, Claude Code or Antigravity from the checkout root. The team's rules live in [AGENTS.md](AGENTS.md).

## Start in El mercado

1. Open the repository root with Unity **6000.6.7f1**. Open
   [ElMercado.unity](Assets/HumanosVsPalomas/Scenes/ElMercado.unity) and press Play.
   Choose **Explore solo**. Try **1** for a human or **2** for the pigeon.
   Press **E** at a queue or Space to take flight. **F8** opens the
   [sound controls](docs/features/market-audio.md). See the
   [interaction guide](docs/features/live-motion.md#what-a-player-can-try).
2. Run **Humanos vs Palomas → Check production market** to verify the saved
   scene and actor bindings. Use **Check map layout** in the open market
   to check references, ground support and clearance. See the Console.
3. In **File → Build Profiles**, use Windows x64 with ElMercado first on
   the global list and build to `Builds/`. The **Market Development** profile
   uses the same scene and adds offline **F6** animation review.

### Play with friends on Windows x64

Start Steam and launch the same build with the same App ID on both PCs. See the
[local App ID instructions](docs/features/steam-multiplayer.md#start-a-steam-playtest)
for builds run outside Steam. **Host a lobby**, then **Invite friends** or
**Copy ID**. The host chooses how many of the 2–12 players will be pigeons and
clicks **Draw teams**. Open the menu with Tab or Esc.

Hold **V** to talk. Both teams hear you within 18 m. **M** mutes incoming
voices. Use the menu to mute a single player. Solo play works offline.

### Develop against the scene

See the [game design](docs/features/palomas.md) and [fitted plan](docs/features/mercado/sol/layout.jpg).
The 100 × 70 m plaza is centered on the world origin. North is +Z, east is
+X and one unit is one meter. The crossing is open between two rows of
three groups of stalls. Use **Humanos vs Palomas → Edit market stall**.
The [stall kit](Assets/HumanosVsPalomas/Market/Prefabs/Stalls/) shares one frame
across the trades. Use [Live](Assets/Characters/Live/) for the current cast.
The earlier wooden environment and character models are legacy references.

Under `Assets/HumanosVsPalomas/`, keep game scripts in `Runtime/` and
editor tools in `Editor/`. Reference the scene's [MarketLayout](Assets/HumanosVsPalomas/Runtime/MarketLayout.cs)
for four human starts, four rooftop perches and the interaction poses for
Quiosco, Buzón, Banco and Escaparate. Each pose sits on its supporting
surface and faces the intended direction. Move an errand's parent to keep
the prop and its interaction pose together.

### Compare the other maps

Open [LaRotonda](Assets/HumanosVsPalomas/Scenes/LaRotonda.unity) or
[LasGemelas](Assets/HumanosVsPalomas/Scenes/LasGemelas.unity). They use the same
100 × 70 m plaza, `MarketLayout` component and check as El mercado. Neither is in the
build scene list yet. Decoration for each map is one prefab in `Prefabs/Dressing/`, so
props can change without locking the scene. See the [map plan](docs/features/map-layouts.md).

## Team rehearsal

Open [Smoke.unity](Assets/Rehearsal/Smoke.unity) separately and press Play.
Confirm the Game view has a lit cube and the Console has no errors. For the
rehearsal build, use a Windows build profile with **Override Global Scene List**
and only Smoke enabled. Keep the global scene list for El mercado.

Install Python 3 and run the same repository check as GitHub Actions.

    python tools/check_repository.py

This check validates tracked Unity metadata and repository conventions. Run Unity acceptance checks separately. Agents use the [shared queue](docs/workflows/unity-queue.md) for all Unity work. Follow the [team rehearsal](docs/rehearsal.md) before the jam.

## GitHub setup

Apply [the main branch ruleset](.github/main-ruleset.json) after the first `Repository checks` run passes. In GitHub, open Settings → Rules → Rulesets and import the JSON. Enable squash merging and automatic branch deletion in repository settings, then invite the other two contributors with write access. Verify the review and CI gates using the rehearsal.
