# Rehearsal light switch

Prove that a second PC can import and run another teammate's serialized Unity changes.

## Phase 1 — Button and lamp prefab

Use Assets/Rehearsal/Smoke.unity and the Lamp prefab. Add a visible button wired to toggle the prefab instance's Light. The lamp begins on. Two clicks turn it off and back on. Record the scene and prefab on the issue before editing, and use your own branch.

Verification: open Smoke in Play Mode, click twice, verify both light transitions and check the Console. Inspect the event target in the Inspector and confirm prefab and script references survive a fresh clone. Make a Windows build and repeat the two-click check in the player.
