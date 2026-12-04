# Review a PR

1. Verify reviewer independence. Read the phase plan, diff and handoff, and identify the current PR head.
2. Review scope, behaviour, serialized references, .meta changes and packages/settings. Reproduce the acceptance checks from the branch. Keep review read-only.
3. Report blocking findings with locations or reproduction steps. If the author pushes fixes, review the new diff. If you implemented a fix, transfer approval to the third teammate.
4. The independent teammate submits GitHub approval after blockers are fixed. Merge only with passing checks and resolved conversations.
