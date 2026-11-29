"""Exercise script routing and ownership with fake Proton in temporary directories.

Run: python3 -m unittest discover -s tests -v
No game files, Wine registry, Steam process, or network are used.
"""

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import textwrap
import unittest


PROJECT = Path(__file__).resolve().parents[1]
PLUGIN_BYTES = b"fixture plugin compiled by fake Proton"


class ScriptTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="planetbase scripts ")
        self.addCleanup(self.temp.cleanup)
        self.base = Path(self.temp.name)
        self.project = self.base / "project with spaces"
        self.project.mkdir()
        shutil.copytree(PROJECT / "scripts", self.project / "scripts")
        for name in ("build.sh", "install.sh", "uninstall.sh", "update.sh"):
            shutil.copy2(PROJECT / name, self.project / name)
        source = self.project / "src/PlanetbaseTweaks"
        (source / "Features/NewFeature").mkdir(parents=True)
        (source / "Plugin.cs").write_text("// fixture entry point\n")
        (source / "Features/NewFeature/Feature.cs").write_text("// nested source\n")
        (self.project / "tests").mkdir()
        (self.project / "tests/Excluded.cs").write_text("// must not be compiled\n")
        self.steam = self.base / "steam library"
        self.game = self.steam / "steamapps/common/Planetbase"
        self.proton = self.steam / "steamapps/common/Proton 11.0"
        self.compat = self.steam / "steamapps/compatdata/403190"
        (self.compat / "pfx").mkdir(parents=True)
        self.core = self.game / "BepInEx/core/BepInEx.dll"
        self.core.parent.mkdir(parents=True)
        self.core.write_bytes(b"fixture loader")
        self.proxy = self.game / "winhttp.dll"
        self.proxy.write_bytes(b"fixture proxy")
        (self.game / "Planetbase.exe").touch()
        (self.game / "BepInEx/plugins").mkdir()
        self.plugin = self.game / "BepInEx/plugins/PlanetbaseTweaks.dll"
        self.marker = self.game / "BepInEx/.planetbase-tweaks-install"
        self.registry = self.compat / "winhttp-override"

        # Use fixture checksums only in the temporary installer copy.
        installer = self.project / "scripts/install.sh"
        content = installer.read_text()
        for key, path in (("loader_hash", self.core), ("proxy_hash", self.proxy)):
            start = content.index(f'{key}="') + len(key) + 2
            end = content.index('"', start)
            content = content[:start] + hashlib.sha256(path.read_bytes()).hexdigest() + content[end:]
        installer.write_text(content)
        mcs = self.proton / "files/share/wine/mono/fixture/lib/mono/4.5/mcs.exe"
        mcs.parent.mkdir(parents=True)
        mcs.touch()
        fake_proton = self.proton / "proton"
        fake_proton.write_text(textwrap.dedent("""\
            #!/usr/bin/env python3
            import json
            import os
            from pathlib import Path
            import sys

            args = sys.argv[1:]
            compat = Path(os.environ["STEAM_COMPAT_DATA_PATH"])
            registry = compat / "winhttp-override"
            if args[1] == "reg.exe":
                action = args[2]
                if action == "query":
                    if not registry.exists():
                        sys.exit(1)
                    print("winhttp    REG_SZ    native,builtin")
                elif action == "add":
                    registry.write_text("native,builtin")
                elif action == "delete":
                    registry.unlink()
                else:
                    sys.exit(2)
            else:
                (compat / "compiler-args.json").write_text(json.dumps(args))
                output = next(arg[5:] for arg in args if arg.startswith("-out:"))
                output = Path(output[2:].replace("\\\\", "/"))
                output.write_bytes(b"fixture plugin compiled by fake Proton")
            """))
        fake_proton.chmod(0o755)
        fake_bin = self.base / "bin"
        fake_bin.mkdir()
        pgrep = fake_bin / "pgrep"
        pgrep.write_text("#!/usr/bin/env bash\nexit 1\n")
        pgrep.chmod(0o755)
        self.env = {
            key: value for key, value in os.environ.items()
            if key not in ("STEAM_DIR", "PLANETBASE_DIR", "PROTON_DIR", "COMPAT_DIR")
        }
        fixture_home = self.base / "home"
        fixture_home.mkdir()
        self.env.update(STEAM_DIR=str(self.steam), HOME=str(fixture_home),
                        XDG_DATA_HOME=str(fixture_home / ".local/share"),
                        PATH=f"{fake_bin}:{os.environ['PATH']}")

    def run_script(self, name, expected=0):
        result = subprocess.run(
            [str(self.project / name)], cwd=self.base, env=self.env,
            text=True, capture_output=True,
        )
        self.assertEqual(result.returncode, expected, result.stdout + result.stderr)
        return result.stdout + result.stderr

    def write_manifest(self, game=None, app_id="403190", install_name=None):
        game = game or self.game
        (game.parent.parent / "appmanifest_403190.acf").write_text(
            f'"AppState" {{ "appid" "{app_id}" "installdir" "{install_name or game.name}" }}\n'
        )

    def rename_game(self):
        original = self.game
        self.game = original.with_name("Planetbase custom name")
        original.rename(self.game)
        for attribute in ("core", "proxy", "plugin", "marker"):
            setattr(self, attribute, self.game / getattr(self, attribute).relative_to(original))

    def use_automatic_library(self, legacy=False):
        self.env.pop("STEAM_DIR")
        root = Path(self.env["XDG_DATA_HOME"]) / "Steam"
        folder = root / ("config" if legacy else "steamapps")
        folder.mkdir(parents=True)
        library = str(self.steam).replace("\\", "\\\\")
        entry = f'"1" "{library}"' if legacy else f'"1" {{ "path" "{library}" }}'
        (folder / "libraryfolders.vdf").write_text(f'"libraryfolders" {{ {entry} }}\n')
        return root

    def record_loader_ownership(self):
        self.marker.write_text("owned_loader=yes\nowned_override=no\n")
        manifest = self.game / "BepInEx/.planetbase-tweaks-files"
        manifest.write_text("".join(
            f"{hashlib.sha256(path.read_bytes()).hexdigest()}  {path.relative_to(self.game)}\n"
            for path in (self.core, self.proxy)
        ))

    def test_build_from_other_directory_discovers_nested_sources(self):
        self.run_script("build.sh")
        self.assertEqual((self.project / "build/PlanetbaseTweaks.dll").read_bytes(), PLUGIN_BYTES)
        args = json.loads((self.compat / "compiler-args.json").read_text())
        sources = [arg for arg in args if arg.endswith(".cs")]
        self.assertEqual(len(sources), 2)
        self.assertEqual(sources, sorted(sources))
        self.assertTrue(any("NewFeature" in arg for arg in sources))
        self.assertFalse(any("Excluded" in arg for arg in sources))

    def test_repeated_install_and_uninstall_preserve_preexisting_loader(self):
        self.run_script("install.sh")
        self.assertEqual(self.plugin.read_bytes(), PLUGIN_BYTES)
        self.assertIn(hashlib.sha256(PLUGIN_BYTES).hexdigest(), self.marker.read_text())
        self.assertTrue(self.registry.exists())
        self.run_script("install.sh")
        self.run_script("uninstall.sh")
        self.assertFalse(self.plugin.exists())
        self.assertFalse(self.registry.exists())
        self.assertTrue(self.core.exists())
        self.assertTrue(self.proxy.exists())
        self.assertFalse(self.marker.exists())
        self.assertIn("No install record", self.run_script("uninstall.sh"))

    def test_auto_discovery_uses_manifest_in_external_library_for_install_and_remove(self):
        self.rename_game()
        self.write_manifest()
        self.use_automatic_library()
        self.assertIn(str(self.game), self.run_script("install.sh"))
        self.assertEqual(self.plugin.read_bytes(), PLUGIN_BYTES)
        self.assertTrue((self.compat / "compiler-args.json").exists())
        self.run_script("uninstall.sh")
        self.assertFalse(self.plugin.exists())
        self.assertFalse(self.registry.exists())

    def test_legacy_library_format_in_config_directory(self):
        self.rename_game()
        self.write_manifest()
        self.use_automatic_library(legacy=True)
        self.run_script("install.sh")
        self.assertTrue(self.plugin.exists())

    def test_steam_symlinks_are_deduplicated_without_overrides(self):
        self.env.pop("STEAM_DIR")
        steam_home = Path(self.env["HOME"]) / ".steam"
        steam_home.mkdir()
        (steam_home / "steam").symlink_to(self.steam, target_is_directory=True)
        (steam_home / "root").symlink_to(self.steam, target_is_directory=True)
        self.write_manifest()
        self.run_script("install.sh")
        self.run_script("uninstall.sh")
        self.assertFalse(self.plugin.exists())

    def test_flatpak_steam_location(self):
        self.env.pop("STEAM_DIR")
        root = Path(self.env["HOME"]) / ".var/app/com.valvesoftware.Steam/.local/share/Steam"
        root.parent.mkdir(parents=True)
        root.symlink_to(self.steam, target_is_directory=True)
        self.run_script("install.sh")
        self.assertTrue(self.plugin.exists())

    def test_stale_library_and_manifest_fall_back_to_existing_game(self):
        root = self.use_automatic_library()
        vdf = root / "steamapps/libraryfolders.vdf"
        with vdf.open("a") as stream:
            stream.write(f'"path" "{self.base / "unplugged drive"}"\n')
        self.write_manifest(install_name="missing folder")
        self.run_script("install.sh")
        self.assertTrue(self.plugin.exists())

    def test_manifest_is_preferred_over_unregistered_old_copy(self):
        original = self.game
        self.rename_game()
        self.write_manifest()
        original.mkdir()
        (original / "Planetbase.exe").touch()
        self.use_automatic_library()
        self.run_script("install.sh")
        self.assertTrue(self.plugin.exists())
        self.assertFalse((original / "BepInEx").exists())

    def test_multiple_registered_games_are_rejected_before_changes(self):
        self.write_manifest()
        other = self.base / "second library/steamapps/common/Planetbase"
        other.mkdir(parents=True)
        (other / "Planetbase.exe").touch()
        self.write_manifest(other)
        root = self.use_automatic_library()
        with (root / "steamapps/libraryfolders.vdf").open("a") as stream:
            stream.write(f'"path" "{other.parents[2]}"\n')
        self.assertIn("More than one", self.run_script("install.sh", expected=1))
        self.assertFalse(self.plugin.exists())
        self.env["PLANETBASE_DIR"] = str(self.game)
        self.run_script("install.sh")
        self.assertTrue(self.plugin.exists())

    def test_missing_game_and_invalid_explicit_override_fail_clearly(self):
        self.env.pop("STEAM_DIR")
        self.assertIn("was not found in Steam", self.run_script("install.sh", expected=1))
        self.env["STEAM_DIR"] = str(self.steam)
        self.env["PLANETBASE_DIR"] = str(self.base / "missing game")
        self.assertIn("Planetbase.exe was not found", self.run_script("uninstall.sh", expected=1))
        self.assertTrue(self.core.exists())

    def test_invalid_manifest_paths_and_wrong_app_ids_are_ignored(self):
        self.rename_game()
        self.use_automatic_library()
        for install_name in ("../outside", "..\\outside", str(self.game), ".."):
            with self.subTest(install_name=install_name):
                self.write_manifest(install_name=install_name)
                self.assertIn("was not found in Steam", self.run_script("install.sh", expected=1))
        self.write_manifest(app_id="123")
        self.assertIn("was not found in Steam", self.run_script("install.sh", expected=1))
        self.assertFalse(self.plugin.exists())

    def test_uninstall_owned_loader_keeps_logs_and_config(self):
        self.record_loader_ownership()
        config = self.game / "BepInEx/config/player.cfg"
        config.parent.mkdir()
        config.write_text("keep this")
        log = self.game / "BepInEx/LogOutput.log"
        log.write_text("keep diagnostics")
        self.run_script("install.sh")
        self.run_script("uninstall.sh")
        self.assertFalse(self.core.exists())
        self.assertFalse(self.proxy.exists())
        self.assertFalse(self.registry.exists())
        self.assertEqual(config.read_text(), "keep this")
        self.assertEqual(log.read_text(), "keep diagnostics")

    def test_other_plugin_preserves_owned_loader_and_override(self):
        self.record_loader_ownership()
        self.run_script("install.sh")
        other = self.plugin.parent / "OtherMod.dll"
        other.write_bytes(b"unrelated mod")
        self.run_script("uninstall.sh")
        self.assertFalse(self.plugin.exists())
        self.assertEqual(other.read_bytes(), b"unrelated mod")
        self.assertTrue(self.core.exists())
        self.assertTrue(self.proxy.exists())
        self.assertTrue(self.registry.exists())

    def test_modified_plugin_is_protected(self):
        self.run_script("install.sh")
        self.plugin.write_bytes(b"modified by someone else")
        self.run_script("install.sh", expected=1)
        self.run_script("uninstall.sh")
        self.assertEqual(self.plugin.read_bytes(), b"modified by someone else")
        self.assertTrue(self.registry.exists())
        self.assertTrue(self.core.exists())

    def test_updater_uses_installer_ownership_and_protects_modified_plugin(self):
        self.rename_game()
        self.write_manifest()
        self.use_automatic_library()

        def git(*args):
            result = subprocess.run(
                ["git", "-c", "user.name=Fixture", "-c",
                 "user.email=fixture@example.invalid", *args],
                cwd=self.project, env=self.env, text=True, capture_output=True,
            )
            self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
            return result.stdout.strip()

        (self.project / ".gitignore").write_text("/build/\n")
        git("init", "-b", "main")
        git("add", ".")
        git("commit", "-m", "Installer fixture")
        remote = self.base / "local remote.git"
        git("init", "--bare", str(remote))
        git("remote", "add", "origin", str(remote))
        git("push", "-u", "origin", "main")
        self.run_script("update.sh")
        self.assertEqual(self.plugin.read_bytes(), PLUGIN_BYTES)
        self.assertIn("source_revision=" + git("rev-parse", "HEAD"), self.marker.read_text())
        self.assertIn(hashlib.sha256(PLUGIN_BYTES).hexdigest(), self.marker.read_text())
        self.assertIn("already up to date", self.run_script("update.sh"))
        self.plugin.write_bytes(b"modified by someone else")
        self.run_script("update.sh", expected=1)
        self.assertEqual(self.plugin.read_bytes(), b"modified by someone else")


if __name__ == "__main__":
    unittest.main()
