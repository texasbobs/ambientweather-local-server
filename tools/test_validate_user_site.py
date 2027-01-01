import tempfile
import unittest
from pathlib import Path

from validate_user_site import validate_markdown_tables, fixture_content_hashes, source_identities, validate_readme, validate_site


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
            '<html><nav><a href="/als/start/">Start</a></nav><h1>Home</h1>'
            '<a href="/als/start/#ready">Get started</a><link href="/als/assets/site.css"></html>'
        )
        (self.site / "start").mkdir()
        (self.site / "start" / "index.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><h1 id="ready">Ready</h1>'
            '<img src="/als/assets/icon.svg"></html>'
        )
        for directory, title in (("configuration", "Configuration"), ("installation", "Install")):
            folder = self.site / directory
            folder.mkdir()
            (folder / "index.html").write_text(
                f'<html><nav><a href="/als/">Home</a></nav><h1>{title}</h1></html>'
            )
        self.project_docs = self.root / "project-docs"
        self.project_docs.mkdir()
        (self.project_docs / "index.md").write_text("# Project documentation\n")
        (self.project_docs / "RELEASE_REVIEW.md").write_text("# Release review\n")
        self.engineering = source_identities(self.project_docs)

    def tearDown(self):
        self.temp.cleanup()

    def test_rendered_tables_and_malformed_source_fixtures(self):
        source = self.root / "manual"
        source.mkdir()
        fixtures = (
            ("Intro\n\n| Key | Value |\n|---|---|\n| zero | 0 |\n", "<table><tr><td>0</td></tr></table>", None),
            ("Intro\n| Key | Value |\n|---|---|\n| zero | 0 |\n", "<p>| Key | Value | |---|---|</p>", "blank line"),
            ("Intro\n\n| Key | Value |\n|---|---|\n| zero |\n", "<table></table>", "inconsistent"),
            ("Intro\n\n| Key | Value |\n|---|---|\n| zero | 0 |\n", "<p>literal pipes</p>", "rendered table count"),
            ("```text\n| Key | Value |\n|---|---|\n```\n", "<pre>example</pre>", None),
        )
        for markdown, html, expected_error in fixtures:
            with self.subTest(markdown=markdown, html=html):
                (source / "index.md").write_text(markdown)
                (self.site / "index.html").write_text(html)
                errors = validate_markdown_tables(source, self.site, "/als")
                if expected_error:
                    self.assertTrue(any(expected_error in error for error in errors), errors)
                else:
                    self.assertEqual(errors, [])

    def test_validates_navigation_anchors_and_referenced_assets(self):
        self.assertEqual(validate_site(self.site, "/als", self.engineering), [])

    def test_user_index_pages_are_not_flagged_by_shared_index_filename(self):
        errors = validate_site(self.site, "/als", self.engineering)
        for relative in ("index.html", "configuration/index.html", "installation/index.html"):
            with self.subTest(page=relative):
                self.assertFalse(any(error.startswith(f"engineering record is present: {relative}") for error in errors))
        self.assertEqual(errors, [])

    def test_project_documentation_identity_is_detected_at_an_index_route(self):
        (self.site / "configuration" / "index.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><h1>Project documentation</h1></html>'
        )
        errors = validate_site(self.site, "/als", self.engineering)
        self.assertTrue(any("configuration/index.html" in error and "project-docs/index.md" in error for error in errors))

    def test_reports_missing_internal_anchor(self):
        (self.site / "index.html").write_text(
            '<html><nav><a href="/als/start/">Start</a></nav>'
            '<a href="/als/start/#missing">Broken</a></html>'
        )
        self.assertTrue(any("missing anchor" in error for error in validate_site(self.site, "/als", self.engineering)))

    def test_reports_missing_referenced_asset(self):
        (self.site / "start" / "index.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><img src="/als/assets/missing.png"></html>'
        )
        self.assertTrue(any("broken link or asset" in error for error in validate_site(self.site, "/als", self.engineering)))

    def test_rejects_engineering_records_and_fixtures(self):
        (self.site / "release_review.html").write_text(
            '<html><nav><a href="/als/">Home</a></nav><h1>Release review</h1></html>'
        )
        (self.site / "project-docs").mkdir()
        (self.site / "project-docs" / "engineering.html").write_text("<html></html>")
        source_fixtures = self.project_docs / "fixtures" / "runtime"
        source_fixtures.mkdir(parents=True)
        (source_fixtures / "observations.jsonl").write_bytes(b"sanitized synthetic fixture")
        fixture = self.site / "download.dat"
        fixture.write_bytes(b"sanitized synthetic fixture")
        errors = validate_site(
            self.site,
            "/als",
            self.engineering,
            fixture_content_hashes(self.project_docs),
        )
        self.assertTrue(any("engineering record" in error for error in errors))
        self.assertTrue(any("project-docs/" in error for error in errors))
        self.assertTrue(any("test fixture content" in error for error in errors))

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
