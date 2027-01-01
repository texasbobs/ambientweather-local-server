import unittest
import hashlib
import json
from pathlib import Path
import struct
import sys
import tempfile
from unittest import mock
import subprocess
import signal

import run


class DistributionRunnerTests(unittest.TestCase):
    def test_native_runner_architectures(self):
        run.verify_runner("win-x64", "Windows", "AMD64")
        run.verify_runner("linux-x64", "Linux", "x86_64")
        run.verify_runner("linux-arm64", "Linux", "aarch64")
        with self.assertRaises(RuntimeError):
            run.verify_runner("linux-arm64", "Linux", "x86_64")

    def test_checks_pe_architecture(self):
        pe = bytearray(0x80)
        pe[:2] = b"MZ"
        struct.pack_into("<I", pe, 0x3C, 0x40)
        pe[0x40:0x44] = b"PE\0\0"
        struct.pack_into("<H", pe, 0x44, 0x8664)
        run.verify_binary_header(bytes(pe), "win-x64")
        with self.assertRaises(RuntimeError):
            run.verify_binary_header(bytes(pe), "linux-x64")

    def test_checks_elf_architecture(self):
        elf = bytearray(20)
        elf[:6] = b"\x7fELF\x02\x01"
        struct.pack_into("<H", elf, 18, 183)
        run.verify_binary_header(bytes(elf), "linux-arm64")
        with self.assertRaises(RuntimeError):
            run.verify_binary_header(bytes(elf), "linux-x64")

    def test_rejects_unsafe_package_paths(self):
        self.assertEqual(run.safe_member_name("folder/file.dll"), "folder/file.dll")
        for path in ("../file", "/absolute/file", "folder/../file"):
            with self.subTest(path=path), self.assertRaises(RuntimeError):
                run.safe_member_name(path)

    def test_reads_expected_build_version(self):
        with tempfile.TemporaryDirectory() as temp:
            repo = Path(temp)
            (repo / "src").mkdir()
            (repo / "src/Directory.Build.props").write_text(
                "<Project><PropertyGroup><Version Condition=\"'$(Version)' == ''\">1.2.3-dev</Version>"
                "</PropertyGroup></Project>", encoding="utf-8")
            self.assertEqual(run.app_version(repo), "1.2.3-dev")

    def test_retains_versioned_package_checksum_and_complete_file_manifest(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            publish = root / "publish"
            publish.mkdir()
            (publish / "Api.dll").write_bytes(b"api")
            (publish / "runtime").mkdir()
            (publish / "runtime/hostfxr.dll").write_bytes(b"runtime")
            package = root / "als-win-x64.zip"
            package.write_bytes(b"package")
            output = root / "artifacts"

            retained, checksum, manifest_path = run.retain_package(
                package, publish, output, "win-x64", "1.2.3-rc.1", "abc123")

            self.assertEqual(retained.name, "als-win-x64-1.2.3-rc.1.zip")
            self.assertEqual(checksum.read_text(encoding="ascii"),
                             f"{hashlib.sha256(b'package').hexdigest()}  {retained.name}\n")
            manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
            self.assertEqual(manifest["sourceRevision"], "abc123")
            self.assertEqual(manifest["releaseVersion"], "1.2.3-rc.1")
            self.assertEqual(manifest["archiveSha256"], hashlib.sha256(b"package").hexdigest())
            self.assertEqual({entry["path"] for entry in manifest["files"]},
                             {"Api.dll", "runtime/hostfxr.dll"})
            self.assertEqual(manifest["fileCount"], 2)
            with self.assertRaises(RuntimeError):
                run.retain_package(package, publish, output, "win-x64", "1.2.3-rc.1", "abc123")

    @unittest.skipUnless(sys.platform.startswith("linux"), "Linux SIGTERM behavior")
    def test_graceful_shutdown_uses_sigterm_and_is_bounded(self):
        process = mock.Mock()
        process.poll.return_value = None
        process.wait.return_value = 0
        run.stop_process(process, "linux-x64")
        process.send_signal.assert_called_once_with(signal.SIGTERM)
        process.wait.assert_called_once_with(timeout=12)

    @unittest.skipUnless(sys.platform.startswith("linux"), "Linux SIGTERM behavior")
    def test_shutdown_timeout_invokes_force_cleanup(self):
        process = mock.Mock()
        process.poll.return_value = None
        process.wait.side_effect = subprocess.TimeoutExpired("Api", 12)
        with mock.patch.object(run, "force_cleanup") as cleanup:
            with self.assertRaises(RuntimeError):
                run.stop_process(process, "linux-x64")
            cleanup.assert_called_once_with(process, "linux-x64")

    @unittest.skipUnless(sys.platform.startswith("linux"), "Linux process-group cleanup")
    def test_force_cleanup_kills_and_reaps_linux_process_group(self):
        process = mock.Mock()
        process.pid = 731
        process.poll.side_effect = [None, 0]
        process.wait.return_value = -signal.SIGKILL
        with mock.patch.object(run.os, "killpg") as killpg:
            run.force_cleanup(process, "linux-x64")
        killpg.assert_called_once_with(731, signal.SIGKILL)
        process.wait.assert_called_once_with(timeout=5)

    @unittest.skipUnless(sys.platform == "win32", "Windows console control event")
    def test_graceful_shutdown_uses_ctrl_break_and_is_bounded(self):
        process = mock.Mock()
        process.poll.return_value = None
        process.wait.return_value = 0
        run.stop_process(process, "win-x64")
        process.send_signal.assert_called_once_with(signal.CTRL_BREAK_EVENT)
        process.wait.assert_called_once_with(timeout=12)

    @unittest.skipUnless(sys.platform == "win32", "Windows process-tree cleanup")
    def test_force_cleanup_terminates_and_reaps_windows_process_tree(self):
        process = mock.Mock()
        process.pid = 731
        process.poll.side_effect = [None, 0]
        process.wait.return_value = 0
        with mock.patch.object(run.subprocess, "run") as taskkill:
            run.force_cleanup(process, "win-x64")
        taskkill.assert_called_once_with(
            ["taskkill", "/PID", "731", "/T", "/F"],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            timeout=5,
            check=False,
        )
        process.wait.assert_called_once_with(timeout=5)


if __name__ == "__main__":
    unittest.main()
