import tempfile
import unittest
from pathlib import Path

from validate_user_site import validate_presentation, validate_presentation_sources, validate_repository_references, validate_markdown_tables, fixture_content_hashes, source_identities, validate_readme, validate_site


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

    def test_dependency_and_cache_sources_do_not_become_documentation_pages(self):
        source = self.root / "user-documentation"
        source.mkdir()
        (source / "index.md").write_text("# Home")
        (self.root / "README.md").write_text("# ALS")
        before = validate_presentation(self.root, self.site, "/als", "main")
        directories = (
            "vendor/bundle/ruby/3.3.0/gems/example-gem-1.0/docs",
            "node_modules/example-package", "_site/generated", ".jekyll-cache/output",
            ".sass-cache", ".bundle", "__pycache__", "build/output", "dist/site",
            "bundle/ruby/3.3.0/gems/example", "script/helpers", "lib", "bin",
        )
        for directory in directories:
            folder = source / directory
            folder.mkdir(parents=True)
            (folder / "README.md").write_text(
                "Third party\n| Key | Value |\n|---|---|\n| zero | 0 |\n"
                "https://github.com/philosowaffle/ambientweather-local-server\n"
            )
            (folder / "settings.yml").write_text("repository: philosowaffle/ambientweather-local-server")
        with self.subTest(check="tables"):
            self.assertEqual(validate_markdown_tables(source, self.site, "/als"), [])
        with self.subTest(check="repository audit"):
            self.assertEqual(validate_presentation_sources(self.root), [])
        with self.subTest(check="presentation pages"):
            self.assertEqual(validate_presentation(self.root, self.site, "/als", "main"), before)

    def test_authored_pages_tables_and_template_links_remain_checked(self):
        source = self.root / "user-documentation"
        (source / "reference").mkdir(parents=True)
        (source / "_includes").mkdir()
        (self.root / "README.md").write_text("# ALS")
        page = source / "reference" / "measurements.md"
        page.write_text("Intro\n| Key | Value |\n|---|---|\n| zero | 0 |\n")
        (source / "_includes" / "custom.html").write_text("https://github.com/philosowaffle/ambientweather-local-server")
        errors = validate_presentation(self.root, self.site, "/als", "main")
        self.assertTrue(any("presentation page missing: reference/measurements.md" in e for e in errors))
        self.assertTrue(any("_includes/custom.html" in e for e in errors))
        errors = validate_markdown_tables(source, self.site, "/als")
        self.assertTrue(any("blank line" in e for e in errors))
        self.assertTrue(any("table page missing" in e for e in errors))

    def test_dependency_output_is_rejected_without_excluding_native_theme_assets(self):
        native = self.site / "assets/js/vendor"
        native.mkdir(parents=True)
        (native / "lunr.min.js").write_text("// synthetic theme asset")
        self.assertEqual(validate_site(self.site, "/als", self.engineering), [])
        for relative in ("vendor/bundle/ruby/3.3.0/gems/example/README.md", "node_modules/example/index.js", ".jekyll-cache/entry", "_site/index.html"):
            output = self.site / relative
            output.parent.mkdir(parents=True, exist_ok=True)
            output.write_text("dependency or build content")
            with self.subTest(path=relative):
                self.assertTrue(any("non-documentation output" in e and relative in e for e in validate_site(self.site, "/als", self.engineering)))

    def test_repository_audit_limits_upstream_to_explicit_attribution(self):
        upstream = "https://github.com/philosowaffle/ambientweather-local-server"
        attribution = "The original [Ambient Weather Local Server](" + upstream + ") project."
        self.assertEqual(validate_repository_references(attribution, True), [])
        for text in ("[Downloads](" + upstream + "/releases)", "repository: philosowaffle/ambientweather-local-server", '<a href="' + upstream + '">Edit</a>'):
            with self.subTest(text=text):
                self.assertTrue(validate_repository_references(text, True))
        self.assertTrue(validate_repository_references(attribution))
        self.assertEqual(validate_repository_references("https://github.com/just-the-docs/just-the-docs"), [])

    def test_presentation_requires_branch_and_exact_source_edit_paths(self):
        source = self.root / "user-documentation"
        source.mkdir()
        (source / "index.md").write_text("# Introduction")
        (self.root / "README.md").write_text("# ALS")
        for branch in ("main", "develop"):
            expected = "https://github.com/texasbobs/ambientweather-local-server/edit/" + branch + "/user-documentation/index.md"
            (self.site / "index.html").write_text('<title>Introduction | Ambient Weather Local Server</title><a id="edit-this-page" href="' + expected + '">Edit</a>')
            errors = validate_presentation(self.root, self.site, "/als", branch)
            self.assertFalse(any("incorrect edit link" in e for e in errors), errors)
            other = "develop" if branch == "main" else "main"
            self.assertTrue(any("incorrect edit link" in e for e in validate_presentation(self.root, self.site, "/als", other)))
            (self.site / "index.html").write_text('<a id="edit-this-page" href="' + expected.replace('/user-documentation/', '/docs/') + '">Edit</a>')
            self.assertTrue(any("incorrect edit link" in e for e in validate_presentation(self.root, self.site, "/als", branch)))

    def test_presentation_detects_missing_search_appearance_and_metadata_leak(self):
        source = self.root / "user-documentation"
        source.mkdir()
        (source / "index.md").write_text("# Introduction")
        (self.root / "README.md").write_text("# ALS")
        (self.site / "assets" / "metadata.json").write_text('{"url":"https://github.com/philosowaffle/ambientweather-local-server"}')
        errors = validate_presentation(self.root, self.site, "/als", "main")
        for expected in ("search-input", "appearance-dark", "unintended upstream", "missing presentation asset"):
            self.assertTrue(any(expected in e for e in errors), errors)

    def test_valid_presentation_fixture_has_working_search_and_native_scheme_assets(self):
        source = self.root / "user-documentation"
        source.mkdir()
        (source / "index.md").write_text("# Introduction")
        (self.root / "README.md").write_text("# ALS")
        (self.site / "assets" / "css").mkdir()
        (self.site / "assets" / "js").mkdir()
        for name in ("just-the-docs-default.css", "just-the-docs-dark.css"):
            (self.site / "assets" / "css" / name).write_text("body {}")
        for name in ("appearance.js", "just-the-docs.js"):
            (self.site / "assets" / "js" / name).write_text("// script")
        (self.site / "assets" / "js" / "search-data.json").write_text('{"0":{"title":"Introduction"}}')
        (self.site / "index.html").write_text(
            '<title>Introduction | Ambient Weather Local Server</title><div id="main-header"></div>'
            '<input id="search-input"><div id="search-results"></div>'
            '<button id="appearance-light" type="button" aria-pressed="true">Light</button>'
            '<button id="appearance-dark" type="button" aria-pressed="false">Dark</button>'
            '<a id="edit-this-page" href="https://github.com/texasbobs/ambientweather-local-server/edit/main/user-documentation/index.md">Edit</a>'
        )
        self.assertEqual(validate_presentation(self.root, self.site, "/als", "main"), [])
        (self.site / "assets" / "js" / "search-data.json").write_text('{}')
        self.assertIn("empty search index", validate_presentation(self.root, self.site, "/als", "main"))

    def test_actual_public_sources_follow_repository_policy(self):
        self.assertEqual(validate_presentation_sources(Path(__file__).resolve().parent.parent), [])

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
