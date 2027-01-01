"""Regression checks for the protected GitHub Pages deployment workflow."""

from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parent.parent
WORKFLOW = ROOT / ".github/workflows/jekyll-gh-pages.yml"

# This immutable upstream composite-action revision contains the pinned
# actions/upload-artifact v4.6.2 dependency. The previous upload-pages-artifact
# v3 revision referenced upload-artifact@v4 without a full SHA.
PAGES_ARTIFACT_ACTION = (
    "actions/upload-pages-artifact@7b1f4a764d45c48632c6b24a0339c27f5614fb0b"
)
PAGES_ARTIFACT_INTERNAL_UPLOAD_PIN = (
    "actions/upload-artifact@ea165f8d65b6e75b540449e92b4886f43607fa02"
)


class PagesWorkflowTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = WORKFLOW.read_text(encoding="utf-8")

    def test_all_workflow_action_references_are_full_sha_pinned(self):
        refs = re.findall(r"^\s+uses:\s*([^\s#]+)", self.text, re.MULTILINE)
        self.assertGreater(len(refs), 0)
        for ref in refs:
            with self.subTest(action=ref):
                self.assertRegex(ref, r"@[0-9a-f]{40}$")

    def test_pages_artifact_composite_revision_has_approved_pinned_dependency(self):
        self.assertIn(f"uses: {PAGES_ARTIFACT_ACTION}", self.text)
        self.assertIn(PAGES_ARTIFACT_INTERNAL_UPLOAD_PIN, self.text)
        self.assertNotIn("actions/upload-pages-artifact@56afc609e74202658d3ffba0e8f6dda462b719fa", self.text)

    def test_privacy_and_generated_site_checks_precede_pages_artifact_upload(self):
        steps = [
            "Run privacy tests and current-tree scan",
            "Test generated-site validator",
            "Test Pages workflow action pins and deployment gates",
            "Validate navigation, links, assets, and public-content boundary",
            "Upload validated Pages artifact",
        ]
        positions = [self.text.index(f"name: {name}") for name in steps]
        self.assertEqual(positions, sorted(positions))
        self.assertIn("tools/validate_user_site.py", self.text)

    def test_preview_edit_links_follow_selected_branch_without_banner(self):
        self.assertIn("edit_branch=develop", self.text)
        self.assertIn("edit_branch=main", self.text)
        self.assertIn('--edit-branch "$EDIT_BRANCH"', self.text)
        config = (ROOT / "user-documentation/_config.preview.yml").read_text()
        self.assertIn("gh_edit_branch: develop", config)
        self.assertNotIn("show_development_notice", config)
        self.assertFalse((ROOT / "user-documentation/_includes/header_custom.html").exists())
        validation = (ROOT / ".github/workflows/user-docs-validation.yml").read_text()
        self.assertIn("--config _config.yml,_config.preview.yml", validation)
        self.assertIn("--edit-branch develop", validation)

    def test_manual_develop_deployment_stays_gated_and_scoped(self):
        self.assertIn("workflow_dispatch:", self.text)
        self.assertIn("branches: [main]", self.text)
        condition = "github.ref == 'refs/heads/main' || (github.ref == 'refs/heads/develop' && github.event_name == 'workflow_dispatch')"
        self.assertEqual(self.text.count(condition), 2)
        self.assertIn("needs: build", self.text)
        self.assertIn("name: github-pages", self.text)
        self.assertIn("pages: write\n      id-token: write", self.text)
        self.assertNotIn("packages: write", self.text)


if __name__ == "__main__":
    unittest.main()
