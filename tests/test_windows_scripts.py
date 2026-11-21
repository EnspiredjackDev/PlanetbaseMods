"""Run the Windows script fixtures if PowerShell is available on the test host."""

import os
from pathlib import Path
import shutil
import subprocess
import unittest


PROJECT = Path(__file__).resolve().parents[1]
POWERSHELL = shutil.which("pwsh") or (
    shutil.which("powershell.exe") if os.name == "nt" else None
)


class WindowsScriptTests(unittest.TestCase):
    @unittest.skipUnless(POWERSHELL, "PowerShell is required for Windows script fixtures")
    def test_windows_scripts_in_disposable_fixture(self):
        result = subprocess.run(
            [
                POWERSHELL, "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                str(PROJECT / "tests/windows_scripts.Tests.ps1"),
            ],
            cwd=PROJECT.parent, text=True, capture_output=True, timeout=120,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn("Windows script fixture checks: 22 passed.", result.stdout)


if __name__ == "__main__":
    unittest.main()
