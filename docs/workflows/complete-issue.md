# Complete an issue

1. Confirm the issue's acceptance checks passed and its PR was independently approved and merged. Record verification in the PR or issue.
2. Use `Closes #NN` on a PR that completes the entire issue so GitHub closes it on merge into the default branch. For work without a PR, or if GitHub left it open after merge, close it as **Completed**. Leave partially delivered issues open.
3. The **Notify Discord of completed issues** workflow posts the issue number, title and link. Check its run when delivery needs confirmation. Keep delivery in GitHub Actions so multiple agents do not send the same message.
4. [Clean up](clean-up.md) the checkouts, builds and reports that the issue left on your PC.

## Set up the webhook

In the repository's **Settings → Secrets and variables → Actions**, create a repository secret named `DISCORD_ISSUE_WEBHOOK_URL` using the Discord webhook URL. Keep the value out of Git and issue comments.

Once the workflow is on the default branch, close a disposable issue as **Completed** and check for one message and a successful Actions run. Close a separate disposable issue as **Not planned** and confirm the notification job is skipped. Use Actions reruns after a failed delivery only after checking whether Discord already received the message.
