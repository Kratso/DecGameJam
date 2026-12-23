# Discord notifications for new pull requests

Issue [#6](https://github.com/Kratso/DecGameJam/issues/6)

## Goal

Send one linked Discord message when a PR opens. Label drafts immediately.
Later edits, pushes, reopenings and review transitions do not trigger this workflow.

## Dependencies and shared assets

Reuse the DISCORD_ISSUE_WEBHOOK_URL repository secret independently of #3.
The workflow reads event metadata only.
No Unity assets, packages or project settings change.

## Phase 1 — Notify on opening

- Owner is Kratso (Codex).
- Files are this plan and .github/workflows/discord-pr-opened.yml.
- Both draft and regular openings show the PR number, title and link without mentions.
- Run python tools/check_repository.py and mock the webhook for both payloads.
- After merge, open a draft and a regular PR. Check the Actions runs and
  Discord links, then mark the draft ready and confirm there is no second post.

## Phase 2 — Start on pull requests again

Issue: [#19](https://github.com/Kratso/DecGameJam/issues/19)

- Owner is Kratso (Claude).
- GitHub blocks pull_request_target by default in public repositories, so the workflow
  uses pull_request. PRs from forks, and PRs that open with merge conflicts, are not
  announced.
- The request names its client, because Discord refused Python's default (#13).
- Verify the request against a local server. Opening the PR for this phase posts one
  real message.
