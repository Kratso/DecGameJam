# Shared queue for Unity builds, tests and Editor control

Issue: [#9](https://github.com/Kratso/DecGameJam/issues/9)

## Goal

Several agent sessions (Claude, Codex, Antigravity or any other) can work on one PC
without each starting its own Unity. They send requests to one local queue, which runs
one batch job at a time, shares results and hands out turns with the Editor.

Out of scope: running jobs on another PC or in the cloud, merging different branches
into one build, and Steam uploads.

## How it works

- `tools/unity_queue.py` is one Python file with no dependencies. Any agent that can run
  a command can use it. The skills only point to docs/workflows/unity-queue.md.
- The queue lives in the user's home folder, so every clone and worktree on the PC
  shares it. A background worker starts on demand and stops when the queue is empty.
- Each request saves a snapshot of Assets, Packages and ProjectSettings, including
  uncommitted work. The agent can keep editing, and the result names the exact snapshot.
- Snapshots run in a separate checkout owned by the queue. It keeps one warm Library, and
  an Editor open on the developer's own checkout does not block it.
- Requests with identical files are bundled: duplicates run once, test filters for the
  same mode share one launch, and a build or test run also answers a compile check.
  Requests with different files are never merged, because the result would describe code
  that nobody has.

## Dependencies and shared assets

- Builds, tests and compile checks need only the pinned Editor and Git.
- Editor control needs the Unity CLI and the `com.unity.pipeline` package (Phase 2).
- Tests need `com.unity.test-framework` in Packages/manifest.json (Phase 2).
- Phase 1 changes AGENTS.md, docs/workflows/verify-unity.md and the Repository workflow.
  It changes no Unity assets, packages or project settings.

## Phase 1 — Queue, bundling and skill

- Owner: Kratso (Claude)
- Expected files: tools/unity_queue.py, tools/tests/, docs/workflows/unity-queue.md, the
  unity-queue skill in .agents and .claude, plus the three shared files above.
- Acceptance criteria:
  - Two sessions never run two batch Unity processes at once.
  - Equal snapshots share one run, and different snapshots never share a result.
  - A failed test reaches only the requests whose filter includes it.
  - A killed worker loses no request and never leaves two Unity processes running.
  - Only one session holds the Editor at a time, and an abandoned turn expires.
- Automated verification: `python -m unittest discover -s tools/tests` on Linux and
  Windows, with a stand-in for Unity.
- Reviewer reproduction steps: on a PC with the pinned Editor, run
  `python tools/unity_queue.py build --wait 540` from two worktrees of the same commit
  and confirm one run serves both. Launch the resulting executable.

## Phase 2 — Unity packages

- Owner: unclaimed
- Expected files: Packages/manifest.json and Packages/packages-lock.json. Claim both.
- Acceptance criteria: one Edit Mode and one Play Mode test pass through the queue, and
  `editor run -- editor status` reaches an open Editor.
- Verification: on a PC with the pinned Editor, install the two packages above, run both
  test modes and take the Editor's turn from two sessions.
- Reviewer reproduction steps: repeat the verification on a second PC.
