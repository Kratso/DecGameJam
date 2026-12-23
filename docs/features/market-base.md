# Humanos vs. Palomas — Unity foundation

Issue [#11](https://github.com/Kratso/DecGameJam/issues/11)

## Goal

Give the team an editable, lit layout of [El mercado](planos/plaza-2.png)
for the [first playtest](palomas.md). Controls, interactions, NPCs, networking
and final art belong to later work.

## Dependencies and shared assets

Use the existing Unity 6000.6.7f1 project and built-in packages. Keep the
rehearsal assets intact. Reserve Assets/HumanosVsPalomas, ProjectSettings
and README for this phase.

## Phase 1 — Market foundation

- Owner is Kratso on `feature/11-1-market-base`.
- Add the market scene, modular prefabs, materials and scene references.
  Configure product and build settings and document getting started.
- Fit six covered groups around an open crossing on a 100 × 70 m plaza.
  Expose the four errand points, human starts and rooftop pigeon perches.
- Run `python tools/check_repository.py` after staging. Open ElMercado in
  the pinned Editor, check the Console, scene references and colliders, then
  build and launch Windows x64.
- To review, follow the README from a fresh clone. Compare the overview to
  the plan, inspect the market references and confirm the player starts on
  the same view. Smoke should remain independently openable.
