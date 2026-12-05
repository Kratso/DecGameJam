# Discord issue completion

Issue [#2](https://github.com/Kratso/DecGameJam/issues/2).

## Phase 1 — Notify on completed issues

- Scope: GitHub Actions, the shared completion procedure and skill entry points.
- An issue closed as completed posts its number, title and link to Discord.
- An issue closed as not planned or duplicate produces no message.
- The webhook is read from the repository secret. Issue titles cannot trigger mentions.
- Verify using the [completion procedure](../workflows/complete-issue.md).
