import contextlib
import io
import os
import sqlite3
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import clean_up  # noqa: E402


class CleanUpTest(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(temporary.cleanup)
        self.base = Path(temporary.name).resolve()
        self.temp = self.base / "temp"
        self.temp.mkdir()
        environment = mock.patch.dict(os.environ, {
            "UNITY_QUEUE_HOME": str(self.base / "queue"),
            "GIT_CONFIG_GLOBAL": os.devnull,
            "GIT_AUTHOR_NAME": "Test", "GIT_AUTHOR_EMAIL": "test@example.com",
            "GIT_COMMITTER_NAME": "Test", "GIT_COMMITTER_EMAIL": "test@example.com",
        })
        environment.start()
        self.addCleanup(environment.stop)
        folder = mock.patch.object(clean_up.tempfile, "gettempdir", return_value=str(self.temp))
        folder.start()
        self.addCleanup(folder.stop)
        self.git(self.base, "init", "-q", "--bare", "-b", "main", "origin.git")
        self.git(self.base, "clone", "-q", "origin.git", "game")
        self.root = self.base / "game"
        self.git(self.root, "checkout", "-q", "-B", "main")
        (self.root / ".gitignore").write_text("Builds/\nTemp/\n")
        (self.root / "Check.cs").write_text("check\n")
        self.commit(self.root)
        self.git(self.root, "push", "-q", "origin", "main")

    def git(self, folder, *args):
        subprocess.run(["git", *args], cwd=folder, check=True, capture_output=True)

    def commit(self, folder):
        self.git(folder, "add", ".")
        self.git(folder, "commit", "-q", "-m", "Change")

    def checkout(self, name="Builds/Review", *args):
        path = self.root / name
        self.git(self.root, "worktree", "add", *(args or ["--detach"]), str(path))
        return path

    def item(self, path):
        return next(i for i in clean_up.find_leftovers(self.root) if i.path == path)

    def remove(self, *paths, reviewed=False):
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            return clean_up.command_remove(self.root, paths, reviewed)

    def test_merged_checkout_is_removed_with_its_git_record(self):
        path = self.checkout()
        self.assertEqual(self.item(path).verdict, "ready")
        self.assertEqual(self.remove(path), 0)
        self.assertFalse(path.exists())
        self.assertEqual(len(clean_up.list_worktrees(self.root)), 1)

    def test_copied_check_scripts_do_not_count_as_changes(self):
        path = self.checkout()
        (path / "Copy.cs").write_text("check\n")
        self.assertEqual(self.item(path).verdict, "ready")

    def test_uncommitted_changes_need_a_review(self):
        path = self.checkout()
        (path / "Check.cs").write_text("edited\n")
        (path / "Ñew idea.cs").write_text("work\n")
        item = self.item(path)
        self.assertEqual(item.verdict, "review")
        self.assertIn("Check.cs, Ñew idea.cs", item.notes[0])
        self.assertEqual(self.remove(path), 1)
        self.assertTrue(path.exists())
        self.assertEqual(self.remove(path, reviewed=True), 0)
        self.assertFalse(path.exists())

    def test_commits_only_on_this_pc_are_never_removed(self):
        path = self.checkout("Builds/Work", "-b", "work")
        (path / "New.cs").write_text("work\n")
        self.commit(path)
        self.assertEqual(self.item(path).verdict, "keep")
        self.assertEqual(self.remove(path, reviewed=True), 1)
        self.assertTrue(path.exists())
        self.git(path, "push", "-q", "origin", "work")
        self.assertEqual(self.item(path).verdict, "review")

    def test_squash_merged_branch_is_ready(self):
        path = self.checkout("Builds/Work", "-b", "work")
        for text in ("one\n", "two\n"):
            (path / "New.cs").write_text(text)
            self.commit(path)
        self.git(self.root, "merge", "-q", "--squash", "work")
        self.commit(self.root)
        self.git(self.root, "push", "-q", "origin", "main")
        self.assertEqual(self.item(path).verdict, "ready")

    def test_nested_checkouts_and_outputs_protect_the_outer_one(self):
        outer = self.checkout("../outer")
        outer = outer.resolve()
        inner = self.checkout("../outer/Builds/Inner").resolve()
        self.assertEqual(self.item(outer).verdict, "keep")
        self.assertEqual(self.remove(outer, reviewed=True), 1)
        (outer / "Builds/proof.png").write_text("picture")
        self.assertEqual(self.remove(outer, inner), 1)
        self.assertFalse(inner.exists())
        self.assertIn("Builds/proof.png", self.item(outer).notes[0])
        self.assertEqual(self.remove(outer, reviewed=True), 0)

    def test_checkouts_in_use_are_kept(self):
        self.assertEqual(self.item(self.root).verdict, "keep")
        locked, unity, codex, queued = map(self.checkout, ("Builds/A", "Builds/B", "Builds/C", "Builds/D"))
        self.git(self.root, "worktree", "lock", str(locked))
        (unity / "Temp").mkdir()
        (unity / "Temp/UnityLockfile").touch()
        (self.root / ".git/worktrees/C/codex-thread.json").touch()
        with contextlib.closing(sqlite3.connect(clean_up.queue_home() / "queue.db")) as db:
            db.execute("CREATE TABLE requests (project TEXT, state TEXT)")
            db.execute("INSERT INTO requests VALUES (?, 'queued')", (str(queued),))
            db.commit()
        for path in (locked, unity, codex, queued):
            self.assertEqual(self.item(path).verdict, "keep", path)
            self.assertEqual(self.remove(path, reviewed=True), 1)

    def test_only_builds_and_known_reports_can_be_deleted(self):
        art = self.root / "Arte"
        art.mkdir()
        other = self.temp / "someone-else"
        other.mkdir()
        self.assertEqual(self.remove(art, other, self.base, reviewed=True), 1)
        self.assertTrue(art.exists() and other.exists())
        build, report = self.root / "Builds/Old", self.temp / "plaza-check-abc"
        for folder in (build, report):
            folder.mkdir(parents=True)
            (folder / "log.txt").write_text("log")
            (folder / "log.txt").chmod(0o444)
        self.assertEqual(self.remove(build, report), 1)
        self.assertEqual(self.remove(build, report, reviewed=True), 0)
        self.assertFalse(build.exists() or report.exists())

    def test_list_deletes_nothing(self):
        path = self.checkout()
        output = io.StringIO()
        with contextlib.redirect_stdout(output):
            clean_up.command_list(self.root)
        self.assertIn("READY", output.getvalue())
        self.assertTrue(path.exists())


if __name__ == "__main__":
    unittest.main()
