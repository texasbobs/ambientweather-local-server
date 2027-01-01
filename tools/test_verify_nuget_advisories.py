import subprocess
import unittest
from unittest import mock

import verify_nuget_advisories as scan


class NuGetAdvisoryGateTests(unittest.TestCase):
    @mock.patch.object(scan.subprocess, "run")
    def test_clean_current_scan_passes(self, run):
        run.side_effect = [
            subprocess.CompletedProcess([], 0, "Restore complete.\n", ""),
            subprocess.CompletedProcess([], 0, "No vulnerable packages found.\n", ""),
        ]
        scan.verify(scan.Path("src/AmbientWeatherLocalServer.sln"))
        self.assertEqual(run.call_args.args[0][1:5],
                         ["list", "src/AmbientWeatherLocalServer.sln", "package", "--vulnerable"])

    @mock.patch.object(scan.subprocess, "run")
    def test_unavailable_advisory_data_fails_closed(self, run):
        run.return_value = subprocess.CompletedProcess([], 0, "warning NU1900: Unable to load the service index", "")
        with self.assertRaisesRegex(RuntimeError, "unavailable"):
            scan.verify(scan.Path("solution.sln"))

    @mock.patch.object(scan.subprocess, "run")
    def test_reported_vulnerability_fails(self, run):
        run.side_effect = [
            subprocess.CompletedProcess([], 0, "Restore complete.\n", ""),
            subprocess.CompletedProcess([], 0,
                "The given project has the following vulnerable packages: Example 1.0.0 HIGH", ""),
        ]
        with self.assertRaisesRegex(RuntimeError, "vulnerable packages"):
            scan.verify(scan.Path("solution.sln"))

    @mock.patch.object(scan.subprocess, "run")
    def test_scan_command_failure_fails(self, run):
        run.side_effect = [
            subprocess.CompletedProcess([], 0, "Restore complete.\n", ""),
            subprocess.CompletedProcess([], 1, "", "failed"),
        ]
        with self.assertRaisesRegex(RuntimeError, "command failed"):
            scan.verify(scan.Path("solution.sln"))


if __name__ == "__main__":
    unittest.main()
