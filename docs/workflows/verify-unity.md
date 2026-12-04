# Verify a Unity change

1. Run python tools/check_repository.py after staging all relevant assets and .meta files.
2. Open the project in the pinned Editor. Check the Console after import and inspect scene, prefab and Inspector references touched by the diff.
3. Run the feature's planned Editor checks. For gameplay changes, enter Play Mode and reproduce the behaviour. For build-facing changes, build and launch the target. Where a Unity Test Runner suite exists, run the relevant Edit Mode or Play Mode tests.
4. Record the exact commit, commands or Editor steps, results and any unverified checks on the PR.
