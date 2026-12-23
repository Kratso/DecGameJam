# December Jam collaboration rules

- Start at the repository root. Read README.md, the GitHub issue and its phased plan before editing. If the plan is missing, write it first. Claim the phase and shared Unity assets on its issue.
- Start from current origin/main on feature/<issue>-<phase>-<slug>. Keep one writer per phase branch and one active editor per shared scene, prefab, package manifest or project settings file. Record changes in scope or ownership on the issue before proceeding.
- Use the exact Unity version in ProjectSettings/ProjectVersion.txt. Preserve .meta files and GUIDs during moves. Keep package manifest and lock changes together. Keep local credentials, machine paths and generated files out of the repo.
- Use the procedures under docs/workflows. Run python tools/check_repository.py plus the phase checks. Record actual outcomes, including checks you could not run.
- Agents request local builds, tests, compile checks and Editor control through python tools/unity_queue.py, following docs/workflows/unity-queue.md. Do not start Unity directly.
- Before signing off, push your branch and update the draft PR with the exact commit, how to verify it, blockers, shared assets and the next action.
- Every change goes through a PR. Require all checks to pass, all threads resolved and one current GitHub approval from a teammate who did not implement the change. A different model can assist that teammate. If the reviewer implements a fix, ask the third teammate to review. After new commits, obtain a fresh approval. Squash-merge through GitHub. Direct pushes and force pushes to main are prohibited after the one-time repository bootstrap.
