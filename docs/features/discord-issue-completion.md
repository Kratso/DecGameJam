# Discord issue completion

Issue [#2](https://github.com/Kratso/DecGameJam/issues/2).

## Phase 1 — Notify on completed issues

- Scope: GitHub Actions, the shared completion procedure and skill entry points.
- An issue closed as completed posts its number, title and link to Discord.
- An issue closed as not planned or duplicate produces no message.
- The webhook is read from the repository secret. Issue titles cannot trigger mentions.
- Verify using the [completion procedure](../workflows/complete-issue.md).

## Phase 2 — Fix the refused request

Issue: [#13](https://github.com/Kratso/DecGameJam/issues/13)

- Owner: Kratso (Claude)
- The first real run got HTTP 403 with the webhook secret set. The likely cause is
  Python's default User-Agent, so the workflow now sends its own.
- Verify the request against a local server. After merge, complete an issue and confirm
  that the run succeeds and one message appears in Discord.
- If the run still gets 403, replace the webhook in the repository secret.
