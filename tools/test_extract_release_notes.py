"""Focused checks for selecting approved versioned changelog sections."""

import unittest

from extract_release_notes import extract_release_notes


class ExtractReleaseNotesTests(unittest.TestCase):
    def test_selects_only_requested_version_and_accepts_v_tag(self):
        changelog = """# Changelog

## [Unreleased]

Draft text.

## [1.2.0]

Reviewed historical notes.

## [1.1.0]

Older historical notes.
"""
        self.assertEqual(extract_release_notes(changelog, "v1.2.0"), "Reviewed historical notes.\n")

    def test_rejects_unreleased_and_missing_version(self):
        with self.assertRaises(ValueError):
            extract_release_notes("## [Unreleased]\n\nDraft.\n", "Unreleased")
        with self.assertRaises(ValueError):
            extract_release_notes("## [1.0.0]\n\nNotes.\n", "1.2.0")

    def test_rejects_duplicate_or_empty_sections(self):
        with self.assertRaises(ValueError):
            extract_release_notes("## [1.2.0]\n\nOne.\n## [1.2.0]\n\nTwo.\n", "1.2.0")
        with self.assertRaises(ValueError):
            extract_release_notes("## [1.2.0]\n\n## [1.1.0]\n\nOlder.\n", "1.2.0")


if __name__ == "__main__":
    unittest.main()
