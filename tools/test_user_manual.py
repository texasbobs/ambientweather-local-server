"""Coverage regression for the comprehensive user manual (standard library only)."""
from pathlib import Path
import json
import re
import unittest
from validate_user_site import authored_sources, documentation_pages

ROOT = Path(__file__).resolve().parent.parent
USER = ROOT / 'user-documentation'

class UserManualTests(unittest.TestCase):
    def test_nine_sections_and_no_unreviewed_empty_landings(self):
        expected = ['Introduction', 'Getting Started', 'Installation', 'Weather Station Setup', 'Configuration', 'Integrations', 'Administration', 'Reference', 'Downloads and Examples']
        sections = {}
        for page in documentation_pages(USER):
            text = page.read_text()
            front = text.split('---', 2)[1]
            if not re.search(r'^parent:', front, re.M):
                title = re.search(r'^title: (.+)$', front, re.M).group(1)
                order = int(re.search(r'^nav_order: (\d+)$', front, re.M).group(1))
                self.assertNotIn(order, sections)
                sections[order] = title
                self.assertGreater(len(text.split('---', 2)[2].split()), 25, page.name)
        self.assertEqual([sections[n] for n in sorted(sections)], expected)

    def test_downloads_and_embedded_json_are_well_formed(self):
        downloads = list((USER / 'examples').glob('*.json'))
        self.assertGreaterEqual(len(downloads), 8)
        for file in downloads:
            self.assertIsInstance(json.loads(file.read_text()), dict, file.name)
        for file in documentation_pages(USER):
            for block in re.findall(r'```json\n(.*?)\n```', file.read_text(), re.S):
                self.assertIsInstance(json.loads(block), dict, file.name)

    def test_every_catalog_field_has_an_exact_or_channel_pattern_row(self):
        text = (USER / 'reference/measurements.md').read_text()
        documented = set()
        for row in text.splitlines():
            if not row.startswith('| '): continue
            columns = [part.strip() for part in row.strip('|').split('|')]
            if len(columns) != 5: continue
            key, _, _, _, channels = columns
            if re.fullmatch(r'\d+–\d+', channels):
                low, high = map(int, channels.split('–'))
                documented.update(key.replace('N', str(n)) for n in range(low, high + 1))
            else: documented.add(key)
        fields = set(re.findall(r'public static readonly FieldKey<[^>]+> (\w+) =', (ROOT / 'src/Core/Weather/Fields.cs').read_text()))
        self.assertFalse(fields - documented, sorted(fields - documented))

    def test_deployment_example_uses_versioned_image_without_build_or_secrets(self):
        compose = (USER / 'examples/docker-compose.yaml').read_text()
        self.assertIn('image: ghcr.io/texasbobs/ambientweather-local-server:1.0.0-preview.1', compose)
        self.assertNotIn('build:', compose)
        self.assertNotIn(':latest', compose)
        self.assertIn(':/app/configuration.local.json:ro', compose)
        self.assertIn('als-data:/app/data', compose)
        self.assertIn('als-output:/app/output', compose)

    def test_configuration_reference_keeps_compact_grouped_tables(self):
        page = (USER / 'configuration/json.md').read_text()
        self.assertEqual(page.count('| Exact key | Type and default | Purpose and constraints |'), 6)
        self.assertEqual(page.count('{: .configuration-settings }'), 6)
        self.assertEqual(len(re.findall(r'^\| `[^`]+` \|', page, re.M)), 45)
        css = (USER / '_sass/custom/custom.scss').read_text()
        self.assertIn('overflow-wrap: anywhere', css)
        self.assertIn('@media (max-width: 40rem)', css)

    def test_native_executable_and_synthetic_request_examples(self):
        guide = (USER / 'getting-started.md').read_text()
        self.assertIn('./als', guide)
        self.assertIn(r'.\als.exe', guide)
        self.assertIn('date -u', guide)
        self.assertIn('Get-Date', guide)
        self.assertIn('curl.exe --fail-with-body', guide)
        self.assertEqual(guide.count('--data-urlencode'), 8)
        self.assertNotIn('python -c', guide)

if __name__ == '__main__':
    unittest.main()
