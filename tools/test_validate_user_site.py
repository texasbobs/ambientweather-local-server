import tempfile
import unittest
from pathlib import Path

from validate_user_site import validate_readme, validate_site


class UserSiteValidationTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.site = self.root / "site"
        self.site.mkdir()
        (self.site / "assets").mkdir()
        (self.site / "assets" / "site.css").write_text('@import "extra.css"; body { background-image: url(icon.svg); }')
        (self.site / "assets" / "icon.svg").write_text("<svg></svg>")
        (self.site / "assets" / "extra.css").write_text("body { color: black; }")
        (self.site / "index.html").write_text(
            '<html><nav><a href="/als/start/">Start</a></nav>'
            '<a href="/als/start/#ready">Get started</a><link href="/als/assets/site.css"></html>'
        )
        (self.site / "start").mkdir()
        (self.site / "start" / "index.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><h1 id="ready">Ready</h1>'
            '<img src="/als/assets/icon.svg"></html>'
        )

    def tearDown(self):
        self.temp.cleanup()

    def test_validates_navigation_anchors_and_referenced_assets(self):
        self.assertEqual(validate_site(self.site, "/als"), [])

    def test_reports_missing_internal_anchor(self):
        (self.site / "index.html").write_text(
            '<html><nav><a href="/als/start/">Start</a></nav>'
            '<a href="/als/start/#missing">Broken</a></html>'
        )
        self.assertTrue(any("missing anchor" in error for error in validate_site(self.site, "/als")))

    def test_reports_missing_referenced_asset(self):
        (self.site / "start" / "index.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><img src="/als/assets/missing.png"></html>'
        )
        self.assertTrue(any("broken link or asset" in error for error in validate_site(self.site, "/als")))

    def test_rejects_engineering_records_and_fixtures(self):
        (self.site / "PHASE9_COMPLETION.html").write_text("<html></html>")
        (self.site / "fixtures").mkdir()
        (self.site / "fixtures" / "observations.jsonl").write_text("{}")
        errors = validate_site(self.site, "/als", {"phase9_completion.html"})
        self.assertTrue(any("engineering record" in error for error in errors))
        self.assertTrue(any("fixture" in error for error in errors))

    def test_checks_readme_repo_links_and_generated_user_routes(self):
        repo = self.root / "repo"
        (repo / "user-documentation").mkdir(parents=True)
        (repo / "project-docs").mkdir()
        (repo / "user-documentation" / "index.md").write_text("# Home")
        (repo / "project-docs" / "RELEASE_REVIEW.md").write_text("# Review")
        readme = repo / "README.md"
        readme.write_text(
            "[Manual](user-documentation/index.md)\n"
            "[Release review](project-docs/RELEASE_REVIEW.md)\n"
        )
        self.assertEqual(validate_readme(readme, repo, self.site, "/als"), [])

    def test_reports_unresolved_readme_target(self):
        repo = self.root / "repo"
        repo.mkdir()
        readme = repo / "README.md"
        readme.write_text("[Missing](user-documentation/missing.md)\n")
        self.assertTrue(any("does not resolve" in error for error in validate_readme(readme, repo, self.site, "/als")))


if __name__ == "__main__":
    unittest.main()
