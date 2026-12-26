# Humanos vs Palomas multiplayer MVP

[Issue #37](https://github.com/Kratso/DecGameJam/issues/37) · [Base design](palomas.md) · [Source baseline aa60105](https://github.com/Kratso/DecGameJam/tree/aa601057580ab0bdfee456f4e82e7252f0b0a21e)

## Documentation phase

### Goal

Give the team a plan for one complete, replayable Steam match in El mercado. Implementation, playtesting and release are future work.

### Dependencies and shared assets

The design, movement, art, crowds, maps and Steam playtests are the inputs. This phase only changes this plan and the README link. It reserves no Unity assets, package files or settings.

### Phase 1 Multiplayer production plan

- **Owner.** Kratso (Codex) on `feature/37-1-multiplayer-mvp` for [issue #37](https://github.com/Kratso/DecGameJam/issues/37).
- **Expected files.** `docs/features/multiplayer-mvp.md` and `README.md`.
- **Acceptance.** A teammate can distinguish existing work from proposals, follow both roles through a rematch, cost the first playable slice and find an observable check for every release requirement.
- **Verification.** Run `python tools/check_repository.py`, check links and images, and trace the example round, roster limits, delivery dependencies and test cases. The gameplay checks describe future evidence.
- **Reviewer reproduction.** Open the plan from the README. Follow the market route from both views. Change the outcome to a last-human hit, an innocent at the limit and a timeout. Find who builds the shared queue, who makes the warning legible and how a second PC tests both.
