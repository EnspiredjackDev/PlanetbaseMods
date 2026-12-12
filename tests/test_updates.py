"""Real Git pull/update checks with local remotes and disposable install stubs."""

import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import textwrap
import unittest


PROJECT = Path(__file__).resolve().parents[1]
POWERSHELL = shutil.which("pwsh") or shutil.which("powershell.exe")


class UpdateChecks:
    windows = False

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="planetbase updater ")
        self.addCleanup(self.temp.cleanup)
        self.base = Path(self.temp.name)
        self.project = self.base / "checkout with spaces"
        self.project.mkdir()
        self.remote = self.base / "remote.git"
        self.publisher = self.base / "publisher"
        self.game = self.base / "game with spaces"
        self.game.mkdir()
        (self.game / "Planetbase.exe").touch()
        self.plugin = self.game / "BepInEx/plugins/PlanetbaseTweaks.dll"
        self.marker = self.game / "BepInEx/.planetbase-tweaks-install"
        self.env = dict(os.environ, PLANETBASE_DIR=str(self.game), UPDATE_TEST_STATE=str(self.base))
        # Keep all fixture Git configuration and hooks independent of the host.
        self.env.update(GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1",
                        GIT_TERMINAL_PROMPT="0", GIT_AUTHOR_NAME="Fixture",
                        GIT_AUTHOR_EMAIL="fixture@example.invalid",
                        GIT_COMMITTER_NAME="Fixture", GIT_COMMITTER_EMAIL="fixture@example.invalid")
        self.env.pop("GIT_DIR", None)
        self.env.pop("GIT_WORK_TREE", None)
        self.env.pop("CSC_PATH", None)
        scripts = self.project / "scripts"
        scripts.mkdir()
        for name in ("update.sh", "update.ps1", "windows-common.ps1", "steam-common.sh"):
            shutil.copy2(PROJECT / "scripts" / name, scripts / name)
        shutil.copy2(PROJECT / "update.sh", self.project / "update.sh")
        # Windows API boundaries only; Git, hashing and update logic stay real.
        with (scripts / "windows-common.ps1").open("a") as stream:
            stream.write(textwrap.dedent("""
                function Assert-Windows {}
                function Get-Process {
                    param([string]$Name, [int]$Id, $ErrorAction)
                    if ($Name -eq 'Planetbase') {
                        if (Test-Path (Join-Path $env:UPDATE_TEST_STATE 'running')) {
                            [pscustomobject]@{ Name = 'Planetbase' }
                        }
                    } else { Microsoft.PowerShell.Management\\Get-Process -Id $Id }
                }
                """))
        fake_bin = self.base / "bin"
        fake_bin.mkdir()
        fake_pgrep = fake_bin / "pgrep"
        fake_pgrep.write_text('#!/usr/bin/env bash\n[[ -f "$UPDATE_TEST_STATE/running" ]]\n')
        fake_pgrep.chmod(0o755)
        self.env["PATH"] = str(fake_bin) + os.pathsep + os.environ["PATH"]
        (self.project / "version.txt").write_text("v1")
        (self.project / ".gitignore").write_text("/build/\n")
        self.write_installers(self.project, "installer-v1")
        self.git("init", "--bare", str(self.remote), cwd=self.base)
        self.git("init", "-b", "main")
        self.git("add", ".")
        self.git("commit", "-m", "Initial fixture")
        self.git("remote", "add", "origin", str(self.remote))
        self.git("push", "-u", "origin", "main")
        self.git("clone", "-b", "main", str(self.remote), str(self.publisher), cwd=self.base)

    def git(self, *args, cwd=None, check=True):
        return subprocess.run(["git", *args], cwd=cwd or self.project, env=self.env,
                              text=True, capture_output=True, check=check).stdout.strip()

    def write_installers(self, project, label):
        (project / "install.sh").write_text(textwrap.dedent(f"""\
            #!/usr/bin/env bash
            set -euo pipefail
            [[ ! -f "$UPDATE_TEST_STATE/fail" ]] || exit 1
            project_dir="$(cd -- "$(dirname -- "${{BASH_SOURCE[0]}}")" && pwd)"
            mkdir -p "$PLANETBASE_DIR/BepInEx/plugins"
            plugin="$PLANETBASE_DIR/BepInEx/plugins/PlanetbaseTweaks.dll"
            cat "$project_dir/version.txt" > "$plugin"
            echo -n " {label}" >> "$plugin"
            printf 'plugin_hash=%s\\n' "$(sha256sum "$plugin" | cut -d ' ' -f 1)" > "$PLANETBASE_DIR/BepInEx/.planetbase-tweaks-install"
            echo installed >> "$UPDATE_TEST_STATE/installs"
            """))
        (project / "scripts/install.ps1").write_text(textwrap.dedent(f"""\
            param([string]$GameDir, [ValidateNotNullOrEmpty()][string]$CompilerPath)
            $ErrorActionPreference = 'Stop'
            if (Test-Path (Join-Path $env:UPDATE_TEST_STATE 'fail')) {{ exit 1 }}
            $arguments = @{{ compiler_bound = $PSBoundParameters.ContainsKey('CompilerPath'); compiler = $CompilerPath }}
            [IO.File]::WriteAllText((Join-Path $env:UPDATE_TEST_STATE 'installer-arguments.json'),
                ($arguments | ConvertTo-Json -Compress))
            $plugin = Join-Path $GameDir 'BepInEx/plugins/PlanetbaseTweaks.dll'
            $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $plugin)
            $version = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'version.txt'))
            [IO.File]::WriteAllText($plugin, "$version {label}")
            $hash = (Get-FileHash -LiteralPath $plugin -Algorithm SHA256).Hash.ToLowerInvariant()
            [IO.File]::WriteAllText((Join-Path $GameDir 'BepInEx/.planetbase-tweaks-install'), "platform=windows`nplugin_hash=$hash`n")
            Add-Content -LiteralPath (Join-Path $env:UPDATE_TEST_STATE 'installs') -Value 'installed'
            """))

    def update(self, success=True, compiler=None):
        command = ([POWERSHELL, "-NoProfile", "-File", str(self.project / "scripts/update.ps1")]
                   if self.windows else ["bash", str(self.project / "update.sh")])
        if compiler is not None:
            command += ["-CompilerPath", compiler]
        result = subprocess.run(command, cwd=self.base, env=self.env,
                                text=True, capture_output=True, timeout=30)
        self.assertEqual(result.returncode == 0, success, result.stdout + result.stderr)
        return result.stdout + result.stderr

    def publish(self, version="v2"):
        (self.publisher / "version.txt").write_text(version)
        self.write_installers(self.publisher, "installer-v2")
        with (self.publisher / "scripts/update.sh").open("a") as stream:
            stream.write("\n# A self-update changes this file's length too.\n")
        self.git("add", ".", cwd=self.publisher)
        self.git("commit", "-m", version, cwd=self.publisher)
        self.git("push", cwd=self.publisher)
        return self.git("rev-parse", "HEAD", cwd=self.publisher)

    def install_count(self):
        path = self.base / "installs"
        return len(path.read_text().splitlines()) if path.exists() else 0

    def test_first_run_installs_then_unchanged_run_skips(self):
        (self.project / "build").mkdir()
        (self.project / "build/ignored.dll").touch()
        self.update()
        self.assertEqual(self.plugin.read_text(), "v1 installer-v1")
        self.assertIn("source_revision=" + self.git("rev-parse", "HEAD"), self.marker.read_text())
        before = self.plugin.stat().st_mtime_ns
        self.assertIn("already up to date", self.update())
        self.assertEqual(self.install_count(), 1)
        self.assertEqual(self.plugin.stat().st_mtime_ns, before)

    def test_pull_uses_new_installer_and_records_installed_hash(self):
        self.update()
        revision = self.publish()
        self.update()
        self.assertEqual(self.git("rev-parse", "HEAD"), revision)
        self.assertEqual(self.plugin.read_text(), "v2 installer-v2")
        self.assertIn("source_revision=" + revision, self.marker.read_text())
        self.assertIn(hashlib.sha256(self.plugin.read_bytes()).hexdigest(), self.marker.read_text())
        self.assertEqual(self.install_count(), 2)

    def test_retry_after_failed_install_with_no_further_commits(self):
        self.update()
        old_marker = self.marker.read_bytes()
        self.publish()
        (self.base / "fail").touch()
        self.assertIn("retry", self.update(success=False))
        self.assertEqual(self.plugin.read_text(), "v1 installer-v1")
        self.assertEqual(self.marker.read_bytes(), old_marker)
        (self.base / "fail").unlink()
        self.update()
        self.assertEqual(self.plugin.read_text(), "v2 installer-v2")

    def test_local_edits_and_untracked_files_block_pull(self):
        before = self.git("rev-parse", "HEAD")
        self.publish()
        for path in (self.project / "version.txt", self.project / "untracked.txt"):
            path.write_text("keep this")
            self.assertIn("Commit or stash", self.update(success=False))
            self.assertEqual(path.read_text(), "keep this")
            self.assertEqual(self.git("rev-parse", "HEAD"), before)
            if path.name == "version.txt":
                self.git("add", str(path))
                self.assertIn("Commit or stash", self.update(success=False))
                self.git("reset", "HEAD", str(path))
                self.git("restore", str(path))
            else:
                path.unlink()
        self.assertEqual(self.install_count(), 0)

    def test_running_game_blocks_pull(self):
        before = self.git("rev-parse", "HEAD")
        self.publish()
        (self.base / "running").touch()
        self.assertIn("Close Planetbase", self.update(success=False))
        self.assertEqual(self.git("rev-parse", "HEAD"), before)
        self.assertEqual(self.install_count(), 0)

    def test_divergence_never_merges_or_installs(self):
        self.publish()
        (self.project / "local.txt").write_text("local commit")
        self.git("add", ".")
        self.git("commit", "-m", "Local branch")
        before = self.git("rev-parse", "HEAD")
        self.update(success=False)
        self.assertEqual(self.git("rev-parse", "HEAD"), before)
        self.assertEqual(self.install_count(), 0)

    def test_fetch_failure_does_not_install(self):
        self.git("remote", "set-url", "origin", str(self.base / "missing.git"))
        self.update(success=False)
        self.assertEqual(self.install_count(), 0)

    def test_detached_missing_upstream_and_zip_are_rejected(self):
        before = self.git("rev-parse", "HEAD")
        self.git("checkout", "--detach")
        self.update(success=False)
        self.git("checkout", "main")
        self.git("branch", "--unset-upstream")
        self.update(success=False)
        shutil.rmtree(self.project / ".git")
        self.update(success=False)
        self.assertEqual(self.install_count(), 0)
        self.assertEqual(len(before), 40)

    def test_manual_pull_and_manual_install_are_recovered(self):
        self.update()
        revision = self.publish()
        self.git("pull", "--ff-only")
        self.update()
        self.assertIn("source_revision=" + revision, self.marker.read_text())
        # A manual install rewrites the receipt, so the updater synchronizes it.
        self.marker.write_text("platform=windows\nplugin_hash=" +
                               hashlib.sha256(self.plugin.read_bytes()).hexdigest() + "\n")
        self.update()
        self.assertEqual(self.install_count(), 3)

    def test_missing_plugin_triggers_install_even_at_same_revision(self):
        self.update()
        self.plugin.unlink()
        self.update()
        self.assertEqual(self.install_count(), 2)

    def test_update_discovers_manifest_library_without_game_override(self):
        root = self.base / "Steam client"
        library = self.base / "another drive/Steam Library"
        actual = library / "steamapps/common/Planetbase renamed"
        actual.parent.mkdir(parents=True)
        self.game.rename(actual)
        self.game = actual
        self.plugin = actual / "BepInEx/plugins/PlanetbaseTweaks.dll"
        self.marker = actual / "BepInEx/.planetbase-tweaks-install"
        (root / "steamapps").mkdir(parents=True)
        escaped = str(library).replace("\\", "\\\\")
        (root / "steamapps/libraryfolders.vdf").write_text(
            f'"libraryfolders" {{ "1" {{ "path" "{escaped}" }} }}\n'
        )
        (library / "steamapps/appmanifest_403190.acf").write_text(
            '"AppState" { "appid" "403190" "installdir" "Planetbase renamed" }\n'
        )
        self.env.pop("PLANETBASE_DIR")
        self.env["STEAM_DIR"] = str(root)
        self.assertIn(str(actual), self.update())
        self.assertTrue(self.plugin.exists())
        self.assertIn("already up to date", self.update())
        self.publish()
        self.update()
        self.assertEqual(self.plugin.read_text(), "v2 installer-v2")


@unittest.skipIf(os.name == "nt", "Linux/Proton shell updater")
class LinuxUpdateTests(UpdateChecks, unittest.TestCase):
    pass


@unittest.skipUnless(POWERSHELL, "PowerShell required for Windows updater checks")
class WindowsUpdateTests(UpdateChecks, unittest.TestCase):
    windows = True

    def installer_arguments(self):
        import json
        return json.loads((self.base / "installer-arguments.json").read_text())

    def test_default_compiler_parameter_is_omitted(self):
        self.update()
        arguments = self.installer_arguments()
        self.assertFalse(arguments["compiler_bound"])
        self.assertEqual(arguments["compiler"], "")

    def test_blank_compiler_environment_uses_default_discovery(self):
        self.env["CSC_PATH"] = ""
        self.update()
        self.assertFalse(self.installer_arguments()["compiler_bound"])

    def test_custom_compiler_environment_preserves_spaces(self):
        compiler = str(self.base / "custom compiler/.NET Framework/csc.exe")
        self.env["CSC_PATH"] = compiler
        self.update()
        arguments = self.installer_arguments()
        self.assertTrue(arguments["compiler_bound"])
        self.assertEqual(arguments["compiler"], compiler)

    def test_explicit_compiler_takes_precedence_over_environment(self):
        compiler = str(self.base / "explicit compiler/csc.exe")
        self.env["CSC_PATH"] = str(self.base / "other compiler/csc.exe")
        self.update(compiler=compiler)
        self.assertEqual(self.installer_arguments()["compiler"], compiler)


if __name__ == "__main__":
    unittest.main()
