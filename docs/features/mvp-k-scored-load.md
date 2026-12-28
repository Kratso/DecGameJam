# Scored match load checks

Issue [#58](https://github.com/Kratso/DecGameJam/issues/58) · [K acceptance](multiplayer-mvp.md#k-integrate-and-profile)

## Goal

Check that every local player sees the same score and can play again without
seeing another player's private results. Establish a repeatable measurement
route before integrated acceptance.

## Dependencies and shared assets

Use the scored lifecycle merged in #83 and the detached NGO diagnostic build.
No shared Unity assets, production code, mark, recovery or #84 fixture edits.
Integrated K waits for #52, #53, #54, #55, #56 and #57 and a common candidate with #59.

## Phase 1 — Local scored load

Kratso with Codex owns new load scripts, tests and this document plus the
diagnostic entry points in verify.py and PlazaCheck.cs on feature/58-1-scored-load.

- Run two scored draws per session at 2, 3, 5, 8 and 12 seats, including
  11 humans with 74 neighbours and the inverse team split. Repeat with seeded
  35–85 ms one-way delay, 5% loss and reordering.
- Reject missing peers, divergent scores, leaked private state and stale draws.
  Measure host cadence, clock and position differences and silent UDP rates.
- Review by running repository and tooling tests, building the committed
  diagnostic via the queue and replaying representative cases within capacity.
  Report failures, sampling limits and unrun cases separately.

## Phase 2 — Integrated candidate

Gameplay and UI agree on a candidate and machines after prerequisites land.
Extend the fixtures for the complete crossing, events, failures and soak.
Reproduce T1–T6 and N1–N6 against the issue matrix and review the regular
Windows build on separate PCs with Steam friends and consenting speakers.
Attach paired evidence, hardware profiles and unresolved blockers before signoff.
