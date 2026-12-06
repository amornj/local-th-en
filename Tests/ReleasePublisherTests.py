"""Release lookup tests without credentials or network access."""
import importlib.util
from pathlib import Path
import unittest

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


if __name__ == "__main__":
    unittest.main()
