# Pre-jam rehearsal

1. Invite both teammates with write access. Each person clones on their own PC, opens the pinned Editor, runs Smoke and builds it. Record the OS, client/version, editor version, commit and results on the rehearsal issue.
2. Start a fresh session in each agent. Ask it to state planning, branch and review rules and open one native project skill. Confirm that the rules about direct pushes and independent approvals are applied.
3. Use docs/features/rehearsal-light.md as the issue's plan. A implements and pushes a draft. B later reproduces from just the issue and PR. C reviews independently.
4. From an unapproved PR, confirm GitHub reports required review. On the rehearsal branch, commit a temporary file under Assets without a tracked .meta. Confirm Repository checks fails, then remove the temporary file and confirm the check passes. Approve, push a harmless follow-up commit, then confirm approval is dismissed. Reapprove the final diff. To test direct pushes, attempt a real nonempty push only after confirming protection is active.
5. On two disposable branches change the same Lamp prefab property differently. Resolve in Unity, check Inspector references and confirm behaviour; leave the conflict experiment off main.
6. Merge the reviewed rehearsal. Build from fresh main and run it on a second PC.
