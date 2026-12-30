# Clean up leftovers

Use this after a PR merges or an issue closes, when a disk is filling up, or when someone
asks. It covers one PC. Leftovers are detached test checkouts, builds, reports, and
pictures or recordings kept as evidence.

1. Finish first. Copy results that matter into the PR or issue, and any picture the docs
   need into `docs/features/`. A build is still needed while its playtest is pending.
2. List what is there, from the root of an up-to-date checkout. This deletes nothing:

       python tools/clean_up.py list

3. Decide by group:

   | Group | Meaning | What to do |
   |---|---|---|
   | READY | The work is in main and nothing was changed | Remove the ones from finished work |
   | REVIEW | Uncommitted files, a branch outside main, or files that Git does not have | Look inside, check the issue or PR, and ask the person |
   | KEEP | In use, or it has commits that are only on this PC | Leave it. The note says what to do first |

4. Remove by name. Add `--reviewed` only for REVIEW items that the person has agreed to
   delete after seeing the list. Deletion is permanent:

       python tools/clean_up.py remove PATH [PATH ...]
       python tools/clean_up.py remove --reviewed PATH [PATH ...]

5. Run `list` again. Report what was removed, the space freed and what you kept.

## Rules for agents

- Remove only what the person asked for or what your own task created. Other sessions and
  teammates may use the rest, so list it for the person instead.
- Do not delete these folders by hand when the tool refuses. Follow its note.
- Checkouts made by `tools/steam_playtest/verify.py build` show a few uncommitted files
  under `Runtime/Multiplayer` and `Runtime/Voice`. The script adds those test hooks. Check
  that the diff holds nothing else.
- If your agent is sandboxed, ask for permission to run the tool outside the sandbox.

## What it leaves alone

- The main checkout, art and other files outside `Builds/`, and all branches.
- The Unity queue, which keeps its own last 20 runs.
- Codex worktrees. Remove those in Codex.
- Files on GitHub, such as pictures attached to a PR.
