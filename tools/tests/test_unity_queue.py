import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path
from unittest import mock

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import unity_queue as queue  # noqa: E402

TOOL = HERE.parent / "unity_queue.py"


def write_launcher(path, script):
    """Make a Python script callable as a single executable."""
    if os.name == "nt":
        path = path.with_suffix(".cmd")
        path.write_text(f'@"{sys.executable}" "{script}" %*\n')
    else:
        path.write_text(f'#!/bin/sh\nexec "{sys.executable}" "{script}" "$@"\n')
        path.chmod(0o755)
    return path


class QueueTest(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(temporary.cleanup)
        self.base = Path(temporary.name).resolve()
        self.journal = self.base / "journal"
        editor = write_launcher(self.base / "unity-editor", HERE / "fake_unity.py")
        self.environment({
            "UNITY_QUEUE_HOME": str(self.base / "queue home"),
            "UNITY_EDITOR_PATH": str(editor),
            "FAKE_UNITY_JOURNAL": str(self.journal),
            "FAKE_UNITY_SECONDS": "0",
        })
        self.first = self.make_project("first")
        self.db = queue.connect()
        self.addCleanup(self.db.close)

    def environment(self, values):
        patch = mock.patch.dict(os.environ, values)
        patch.start()
        self.addCleanup(patch.stop)

    def make_project(self, name, script="class Game {}"):
        root = self.base / name
        for folder in ("Assets", "Packages", "ProjectSettings", "docs"):
            (root / folder).mkdir(parents=True)
        (root / ".gitignore").write_text("[Ll]ibrary/\n")
        (root / "docs/notes.md").write_text(name)
        (root / "Assets/Game.cs").write_text(script)
        (root / "Packages/manifest.json").write_text(
            '{"dependencies": {"com.unity.test-framework": "1.0.0"}}'
        )
        (root / "ProjectSettings/ProjectVersion.txt").write_text(
            "m_EditorVersion: 6000.6.7f1\n"
        )
        self.git(root, "init", "-q")
        self.git(root, "add", "-A")
        self.git(root, "commit", "-qm", "Start")
        return root

    def git(self, root, *args):
        return subprocess.run(
            ["git", "-c", "user.name=Test", "-c", "user.email=test@example.com", *args],
            cwd=root, check=True, capture_output=True, text=True,
        ).stdout

    def ask(self, *args, project=None):
        """Queue a request without starting a worker, and return its number."""
        output = io.StringIO()
        with mock.patch.object(queue, "spawn_worker"):
            with contextlib.redirect_stdout(output):
                code = queue.main(
                    [*args, "--json", "--project", str(project or self.first)]
                )
        self.assertEqual(code, queue.OK)
        return json.loads(output.getvalue())["request"]

    def drain(self):
        with queue.worker_lock() as mine:
            self.assertTrue(mine)
            queue.drain(self.db, idle=0)

    def state(self, number):
        return queue.get_request(self.db, number)["state"]

    def result(self, number):
        return json.loads(queue.get_request(self.db, number)["result"])

    def events(self, kind="start"):
        if not self.journal.exists():
            return []
        rows = map(json.loads, self.journal.read_text(encoding="utf-8").splitlines())
        return [row for row in rows if row["event"] == kind]

    def tool(self, *args, project=None):
        process = subprocess.Popen(
            [sys.executable, str(TOOL), *args], cwd=project or self.first,
            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
            env={**os.environ, "UNITY_QUEUE_IDLE": "0"},
        )

        def stop():
            process.kill()
            process.communicate()

        self.addCleanup(stop)
        return process

    def wait_until(self, condition):
        deadline = time.time() + 30
        while not condition():
            self.assertLess(time.time(), deadline, "Timed out")
            time.sleep(0.1)


class BundlingTest(QueueTest):
    def test_equal_files_share_one_build_across_checkouts(self):
        second = self.make_project("second")
        numbers = [self.ask("build"), self.ask("build", project=second)]
        self.drain()
        self.assertEqual([self.state(n) for n in numbers], ["passed", "passed"])
        self.assertEqual(len(self.events()), 1)
        self.assertEqual(self.result(numbers[0]), self.result(numbers[1]))

    def test_different_files_never_share_a_result(self):
        second = self.make_project("second", "class Other {}")
        numbers = [self.ask("build"), self.ask("build", project=second)]
        self.drain()
        built = [Path(self.result(n)["build"]).read_text() for n in numbers]
        self.assertEqual(built, ["class Game {}", "class Other {}"])

    def test_filters_share_a_launch_but_not_failures(self):
        land = self.ask("test", "--filter", "Birds.Land")
        walk = self.ask("test", "--filter", "Humans")
        self.drain()
        self.assertEqual(len(self.events()), 1)
        self.assertEqual(self.state(land), "failed")
        self.assertEqual(self.state(walk), "passed")
        self.assertEqual(self.result(land)["errors"], ["Birds.Land"])

    def test_full_run_answers_filters_and_compile(self):
        numbers = [
            self.ask("compile"), self.ask("test", "--filter", "Birds.Fly"),
            self.ask("test"), self.ask("test", "--filter", "!Birds.Land"),
        ]
        self.drain()
        self.assertEqual(len(self.events()), 1)
        self.assertEqual(
            [self.state(n) for n in numbers], ["passed", "passed", "failed", "passed"]
        )

    def test_modes_do_not_share(self):
        self.ask("test")
        self.ask("test", "--mode", "playmode")
        self.drain()
        self.assertEqual(len(self.events()), 2)

    def test_filter_without_tests_fails(self):
        number = self.ask("test", "--filter", "Missing")
        self.drain()
        self.assertEqual(self.state(number), "failed")

    def test_compile_errors_answer_the_whole_bundle(self):
        (self.first / "Assets/Game.cs").write_text("BROKEN")
        numbers = [self.ask("test"), self.ask("compile"), self.ask("build")]
        self.drain()
        self.assertEqual(len(self.events()), 1)
        self.assertEqual({self.state(n) for n in numbers}, {"failed"})
        self.assertIn("CS1002", self.result(numbers[2])["errors"][0])

    def test_player_only_error_does_not_fail_compile(self):
        (self.first / "Assets/Game.cs").write_text("PLAYER_ONLY")
        build, check = self.ask("build"), self.ask("compile")
        self.drain()
        self.assertEqual(self.state(build), "failed")
        self.assertEqual(self.state(check), "passed")

    def test_history_is_reused_unless_fresh(self):
        self.ask("compile")
        self.drain()
        again = self.ask("compile")
        self.drain()
        self.assertEqual(self.state(again), "passed")
        self.assertEqual(len(self.events()), 1)
        self.ask("compile", "--fresh")
        self.drain()
        self.assertEqual(len(self.events()), 2)

    def test_unity_problems_are_not_reused(self):
        (self.first / "Assets/Game.cs").write_text("UNLICENSED")
        for _ in range(2):
            number = self.ask("compile")
            self.drain()
            self.assertEqual(self.state(number), "error")
        self.assertEqual(len(self.events()), 2)

    def test_same_snapshot_goes_before_a_switch(self):
        second = self.make_project("second", "class Other {}")
        self.ask("build")
        self.ask("build", project=second)
        self.ask("test")
        self.drain()
        scripts = [event["script"] for event in self.events()]
        self.assertEqual(scripts, ["class Game {}", "class Game {}", "class Other {}"])


class SnapshotTest(QueueTest):
    def test_request_keeps_uncommitted_files_and_leaves_checkout_alone(self):
        (self.first / "Assets/Game.cs").write_text("class Edited {}")
        (self.first / "Assets/New.cs").write_text("class New {}")
        self.git(self.first, "add", "Assets/New.cs")
        before = self.git(self.first, "status", "--porcelain")
        number = self.ask("build")
        (self.first / "Assets/Game.cs").write_text("class Later {}")
        self.drain()
        self.assertEqual(
            Path(self.result(number)["build"]).read_text(), "class Edited {}"
        )
        (self.first / "Assets/Game.cs").write_text("class Edited {}")
        self.assertEqual(self.git(self.first, "status", "--porcelain"), before)
        self.assertFalse((self.first / "Library").exists())

    def test_runner_keeps_library_and_drops_other_changes(self):
        self.ask("compile")
        self.drain()
        (self.first / "Assets/Game.cs").unlink()
        (self.first / "Assets/Moved.cs").write_text("x")
        number = self.ask("compile")
        runner = queue.checkout_snapshot(queue.get_request(self.db, number))
        self.assertTrue((runner / "Library/warm").exists())
        self.assertFalse((runner / "Assets/Generated.txt").exists())
        self.assertFalse((runner / "Assets/Game.cs").exists())
        self.assertIn("test-framework", (runner / "Packages/manifest.json").read_text())

    def test_files_outside_unity_folders_do_not_matter(self):
        self.ask("compile")
        (self.first / "docs/notes.md").write_text("changed")
        (self.first / "huge.zip").write_text("untracked")
        self.ask("compile")
        trees = self.db.execute("SELECT DISTINCT tree FROM requests").fetchall()
        self.assertEqual(len(trees), 1)

    def test_newer_request_replaces_a_queued_one(self):
        old = self.ask("build")
        (self.first / "Assets/Game.cs").write_text("class Newer {}")
        new = self.ask("build")
        self.drain()
        self.assertEqual([self.state(old), self.state(new)], ["superseded", "passed"])

    def test_works_from_a_linked_worktree(self):
        linked = self.base / "linked"
        self.git(self.first, "worktree", "add", "-q", str(linked))
        numbers = [self.ask("build"), self.ask("build", project=linked)]
        self.drain()
        self.assertEqual([self.state(n) for n in numbers], ["passed", "passed"])
        self.assertEqual(len(self.events()), 1)


class WorkerTest(QueueTest):
    def test_parallel_sessions_never_overlap(self):
        self.environment({"FAKE_UNITY_SECONDS": "0.5"})
        projects = [self.first] + [
            self.make_project(f"p{n}", f"class P{n} {{}}") for n in range(3)
        ]
        sessions = [
            self.tool("build", "--wait", "60", project=project) for project in projects
        ]
        for session in sessions:
            output, _ = session.communicate(timeout=90)
            self.assertEqual(session.returncode, queue.OK, output)
        kinds = [
            json.loads(line)["event"]
            for line in self.journal.read_text(encoding="utf-8").splitlines()
        ]
        self.assertEqual(kinds, ["start", "end"] * 4)

    def test_killed_worker_loses_nothing(self):
        self.environment({"FAKE_UNITY_SECONDS": "60"})
        number = self.ask("compile")
        worker = self.tool("worker")
        self.wait_until(self.events)
        self.wait_until(lambda: self.db.execute(
            "SELECT 1 FROM runs WHERE identity IS NOT NULL"
        ).fetchone())
        worker.kill()
        worker.wait()
        run = self.db.execute("SELECT * FROM runs").fetchone()
        self.assertEqual(queue.process_identity(run["pid"]), run["identity"])
        os.environ["FAKE_UNITY_SECONDS"] = "0"
        self.drain()
        self.wait_until(lambda: queue.process_identity(run["pid"]) is None)
        self.assertEqual(self.state(number), "passed")
        self.assertEqual(len(self.events("end")), 1)

    def test_timeout_stops_unity(self):
        self.environment({"FAKE_UNITY_SECONDS": "60"})
        number = self.ask("compile", "--timeout", "1")
        self.drain()
        self.assertEqual(self.state(number), "error")
        self.assertIn("stopped after", self.result(number)["message"])

    def test_cancel_stops_unity_only_when_nobody_else_waits(self):
        self.environment({"FAKE_UNITY_SECONDS": "3"})
        numbers = [self.ask("compile"), self.ask("compile")]
        worker = self.tool("worker")
        self.wait_until(self.events)
        self.assertEqual(self.tool("cancel", str(numbers[0])).wait(), queue.OK)
        worker.communicate(timeout=60)
        self.assertEqual(self.state(numbers[0]), "cancelled")
        self.assertEqual(self.state(numbers[1]), "passed")

        os.environ["FAKE_UNITY_SECONDS"] = "60"
        alone = self.ask("compile", "--fresh")
        worker = self.tool("worker")
        self.wait_until(lambda: len(self.events()) == 2)
        self.assertEqual(self.tool("cancel", str(alone)).wait(), queue.OK)
        worker.communicate(timeout=30)
        self.assertEqual(len(self.events("end")), 1)

    def test_pause_holds_work_until_resume(self):
        with contextlib.redirect_stdout(io.StringIO()):
            queue.main(["pause"])
            number = self.ask("compile")
            self.drain()
            self.assertEqual(self.state(number), "queued")
            with mock.patch.object(queue, "spawn_worker") as spawn:
                queue.main(["resume"])
            spawn.assert_called_once()
        self.drain()
        self.assertEqual(self.state(number), "passed")

    def test_old_runs_are_removed(self):
        with mock.patch.object(queue, "KEEP_RUNS", 1):
            for _ in range(3):
                number = self.ask("build", "--fresh")
                self.drain()
        folders = list((queue.queue_home() / "runs").iterdir())
        self.assertEqual(len(folders), 1)
        self.assertTrue(Path(self.result(number)["build"]).exists())


class EditorTurnTest(QueueTest):
    def setUp(self):
        super().setUp()
        tools = self.base / "bin"
        tools.mkdir()
        script = tools / "cli.py"
        script.write_text(
            "import os, sys\n"
            "open(os.environ['CLI_LOG'], 'a').write(' '.join(sys.argv[1:]) + '\\n')\n"
            "sys.exit('fail' in sys.argv)\n"
        )
        write_launcher(tools / "unity", script)
        self.log = self.base / "cli.log"
        self.environment({
            "PATH": str(tools) + os.pathsep + os.environ["PATH"],
            "CLI_LOG": str(self.log),
        })

    def editor(self, *args):
        output = io.StringIO()
        if args[0] != "release":
            args = (args[0], "--project", str(self.first), *args[1:])
        with contextlib.redirect_stdout(output), contextlib.redirect_stderr(output):
            code = queue.main(["editor", *args])
        return code, output.getvalue()

    def acquire(self, *args):
        code, output = self.editor("acquire", "--wait", "0", *args)
        return code, output.split("oken")[1].split()[-1 if code else 1]

    def test_one_holder_and_first_come_first_served(self):
        code, first = self.acquire()
        self.assertEqual(code, queue.OK)
        code, second = self.acquire()
        self.assertEqual(code, queue.WAITING)
        code, third = self.acquire()
        self.assertEqual(self.editor("release", "--token", first)[0], queue.OK)
        self.assertEqual(self.acquire("--token", third)[0], queue.WAITING)
        self.assertEqual(self.acquire("--token", second)[0], queue.OK)

    def test_abandoned_turn_expires(self):
        _, first = self.acquire("--ttl", "0.1")
        time.sleep(0.3)
        self.assertEqual(self.acquire()[0], queue.OK)
        code, _ = self.editor("run", "--token", first, "--", "editor", "status")
        self.assertEqual(code, queue.DROPPED)
        self.assertFalse(self.log.exists())

    def test_file_runs_in_one_turn_and_stops_at_a_failure(self):
        steps = self.base / "steps.txt"
        steps.write_text("# check\neditor status\nfail now\nnever runs\n")
        code, _ = self.editor("run", "--file", str(steps))
        self.assertEqual(code, queue.FAILED)
        lines = self.log.read_text().splitlines()
        self.assertEqual(len(lines), 2)
        self.assertEqual(lines[0], f"command --project-path {self.first} editor status")
        self.assertEqual(self.acquire()[0], queue.OK)

    def test_run_waits_for_the_holder(self):
        self.acquire()
        code, _ = self.editor("run", "--wait", "0", "--", "editor", "status")
        self.assertEqual(code, queue.WAITING)
        self.assertFalse(self.log.exists())


if __name__ == "__main__":
    unittest.main()
