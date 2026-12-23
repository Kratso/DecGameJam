# Share Unity between sessions

Every agent uses this queue for builds, tests, compile checks and Editor control. Do not
start a second Unity process yourself. One queue serves every clone and worktree on the
PC. A person working by hand in their own Editor does not need it.

Run the commands from your checkout. If your agent is sandboxed, ask for permission to run
`python tools/unity_queue.py` outside the sandbox: it writes to `.decgamejam-queue` in the
user's home folder and starts Unity.

## Builds, tests and compile checks

1. Finish a coherent change first, then ask once for everything you need. Requests with
   the same files are bundled, so ask for them together:

       python tools/unity_queue.py compile --agent claude
       python tools/unity_queue.py test --agent claude --filter "Birds;Humans.Walk"
       python tools/unity_queue.py test --agent claude --mode playmode
       python tools/unity_queue.py build --agent claude

   Each command saves your files as they are, uncommitted work included, and returns a
   request number. You can keep editing. Skip `compile` when you also ask for tests or a
   build, unless you want that answer by itself.
2. Do other work, then collect each result:

       python tools/unity_queue.py wait 12

   It waits up to 90 seconds. Use `--seconds` to fit your tool's time limit, and repeat it
   on exit code 4. Never send the request again because a wait ended.
3. Report the source and snapshot that the result names. If you edited files after the
   request, the result does not cover those edits.

| Exit code | Meaning | What to do |
|---|---|---|
| 0 | Passed, or queued if you did not wait | Continue |
| 1 | Compile, test or build failure | Fix the code, then make a new request |
| 2 | Wrong command or checkout state | Read the message |
| 3 | Unity or the queue had a problem | Read the message and log. Do not loop |
| 4 | Not finished yet | Wait again |
| 5 | Cancelled, replaced or expired | Use the newer request, or ask again |

An unchanged snapshot reuses its earlier result. Add `--fresh` only to investigate a flaky
test or a changed PC setup. A newer request for the same work from the same checkout
replaces an older one that is still queued. Copy a build out of the printed folder if you
need to keep it, because only the last 20 runs are kept.

## Editor control

Only one session drives an Editor at a time. Ask the person first if the Editor is theirs
or is in Play Mode. The commands go through the Unity CLI to the Editor that has your
checkout open, so it needs the `com.unity.pipeline` package and an open Editor.

Put a sequence in one file, with one command per line, and use one turn for all of it. The
queue takes the turn, stops at the first failure and gives the turn back:

    python tools/unity_queue.py editor run --agent codex --file steps.txt

For a single command, put it after `--`. When you must look at a result before the next
step, hold the turn yourself:

    python tools/unity_queue.py editor acquire --agent codex
    python tools/unity_queue.py editor run --token TOKEN -- editor.playmode start
    python tools/unity_queue.py editor release --token TOKEN

Leave Play Mode before you release. A turn ends after five minutes without a command.
Editor commands act on your live checkout, so save scenes before asking for a build.

## Managing the queue

- `status` shows who is waiting, for what, and who has the Editor.
- `cancel 12` cancels your request. A shared run continues for the others.
- `pause` and `resume` are for the person at the PC. Agents use them only when asked.

## Setup and limits

- Install Python 3.9 or later, Git and the pinned Editor. The queue finds Editors that
  Unity Hub installed. Otherwise set `UNITY_EDITOR_PATH` to the Unity executable.
- The first request imports the project into the queue's own checkout, which takes longer
  and uses disk space for a second Library. To move it to another drive, set
  `UNITY_QUEUE_HOME` for your user account, so that every agent sees the same value.
- `build` makes a Windows build from the scenes in Build Settings. Use `--profile` with a
  build profile asset, or `--target`, for anything else.
- Snapshots contain only Assets, Packages and ProjectSettings. Git LFS files are not
  supported yet.
