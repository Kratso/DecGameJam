# December Jam

Install the exact Unity Editor version in ProjectSettings/ProjectVersion.txt via Unity Hub. Clone with your own GitHub account and add the checkout to Unity Hub. Start Codex, Claude Code or Antigravity from the checkout root. The team's rules live in [AGENTS.md](AGENTS.md).

Open Assets/Rehearsal/Smoke.unity and press Play. Confirm the Game view has a lit cube and the Console has no errors. In File → Build Profiles, select Windows, make sure Smoke is included and build to Builds/. Launch the executable and check the same view. For Windows builds on another OS, install the applicable Unity build module.

Install Python 3 and run the same repository check as GitHub Actions:

    python tools/check_repository.py

This check validates tracked Unity metadata and repository conventions. Run the Unity acceptance checks separately. Use the Editor if your agent's Unity integration is unavailable. Follow the [team rehearsal](docs/rehearsal.md) before the jam.

## GitHub setup

Apply [the main branch ruleset](.github/main-ruleset.json) after the first `Repository checks` run passes. In GitHub, open Settings → Rules → Rulesets and import the JSON. Enable squash merging and automatic branch deletion in repository settings, then invite the other two contributors with write access. Verify the review and CI gates using the rehearsal.
