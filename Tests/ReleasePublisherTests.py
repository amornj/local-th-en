"""Release lookup tests without credentials or network access."""
import importlib.util
from pathlib import Path
import unittest
from unittest.mock import patch
import tempfile

spec = importlib.util.spec_from_file_location("publisher", Path(__file__).resolve().parents[1]/"scripts/publish-release.py")
publisher = importlib.util.module_from_spec(spec)
spec.loader.exec_module(publisher)


class ReleaseLookupTests(unittest.TestCase):
    def lookup(self, responses):
        github = publisher.GitHub.__new__(publisher.GitHub)
        routes = []
        def api(route):
            routes.append(route)
            return responses.pop(0)
        github.api = api
        return github, routes

    def test_public_release_uses_tag_lookup(self):
        release = {"id":1, "tag_name":"advance-v2.1.0", "draft":False}
        github, routes = self.lookup([release])
        self.assertEqual(github.find_release("advance-v2.1.0"), release)
        self.assertEqual(len(routes), 1)

    def test_existing_draft_without_tag_is_reused(self):
        draft = {"id":2, "tag_name":"advance-v2.1.0", "draft":True}
        github, routes = self.lookup([None, [draft]])
        self.assertEqual(github.find_release("advance-v2.1.0"), draft)
        self.assertEqual(routes[-1], "releases?per_page=100&page=1")

    def test_draft_lookup_checks_later_pages(self):
        other = {"id":3, "tag_name":"other", "draft":True}
        draft = {"id":4, "tag_name":"advance-v2.1.0", "draft":True}
        github, routes = self.lookup([None, [other]*100, [draft]])
        self.assertEqual(github.find_release("advance-v2.1.0"), draft)
        self.assertEqual(routes[-1], "releases?per_page=100&page=2")

    def test_missing_release_can_be_created(self):
        github, _ = self.lookup([None, []])
        self.assertIsNone(github.find_release("advance-v2.1.0"))

    def test_ambiguous_drafts_are_rejected(self):
        draft = {"tag_name":"advance-v2.1.0", "draft":True}
        github, _ = self.lookup([None, [dict(draft, id=5), dict(draft, id=6)]])
        with self.assertRaisesRegex(RuntimeError, "Multiple drafts"):
            github.find_release("advance-v2.1.0")

    def test_resuming_and_publishing_explicitly_preserve_the_requested_tag(self):
        class FakeGitHub:
            def __init__(self):
                self.release = {"id":7, "tag_name":"advance-v2.1.0", "draft":True, "assets":[], "html_url":"https://example.test/release"}
                self.updates = []
            def find_release(self, tag):
                return dict(self.release)
            def api(self, route, data=None, method=None):
                self.updates.append(data)
                self.release.update(data)
                return dict(self.release)
            def upload(self, release, path):
                pass
        github = FakeGitHub()
        commit = "a"*40
        with tempfile.TemporaryDirectory() as directory:
            notes = Path(directory)/"notes.md"; notes.write_text("Release notes")
            asset = Path(directory)/"asset.zip"; asset.write_bytes(b"fixture")
            args = ["publisher", "--tag", "advance-v2.1.0", "--commit", commit, "--notes", str(notes), "--asset", str(asset)]
            with patch.object(publisher, "GitHub", return_value=github), patch("sys.argv", args), patch("builtins.print"):
                publisher.main()
        self.assertEqual(len(github.updates), 2)
        for update in github.updates:
            self.assertEqual(update["tag_name"], "advance-v2.1.0")
            self.assertEqual(update["target_commitish"], commit)
        self.assertFalse(github.release["draft"])


if __name__ == "__main__":
    unittest.main()
