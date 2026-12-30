# Clean up leftovers

Issue: [#100](https://github.com/Kratso/DecGameJam/issues/100)

## Goal

Review runs leave checkouts of about 500 MB or more, builds, reports and pictures on each
PC. Any teammate or agent can list them and remove the ones that are no longer needed,
without losing work. Out of scope: automatic deletion, branches and files on GitHub.

## Dependencies and shared assets

No Unity assets, packages or project settings. Phase 1 edits
docs/workflows/complete-issue.md. It needs Python 3.9 and Git, like the Unity queue.

## Phase 1 — Tool and skill

- Owner: Kratso (Claude)
- Expected files: tools/clean_up.py, tools/tests/test_clean_up.py,
  docs/workflows/clean-up.md and the clean-up skill in .agents and .claude.
- Acceptance criteria:
  - Listing deletes nothing and gives a reason for every item that is not ready.
  - Commits that are only on this PC, open checkouts and queued work are never removed.
  - Uncommitted files and builds go only after a person has agreed.
  - Nothing outside checkouts, `Builds/` and the known report folders can be removed.
- Automated verification: `python -m unittest discover -s tools/tests -p test_clean_up.py`
  on Linux and Windows.
- Reviewer reproduction steps: run `python tools/clean_up.py list` on a PC with old test
  checkouts and compare the groups with what you know is in use. Make a detached checkout
  with `git worktree add --detach Builds/CleanUpTry origin/main`, remove it with the tool
  and check that `git worktree list` no longer shows it.
