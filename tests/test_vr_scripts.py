"""VR ownership/rollback checks: fixtures only, never touch Steam or the network."""
import copy
import importlib.util
import json
from pathlib import Path
import tempfile
from types import SimpleNamespace
import subprocess
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location(
    "planetbase_vr_manager",
    Path(__file__).resolve().parents[1] / "vr/scripts/manage.py",
)
vr = importlib.util.module_from_spec(spec)
spec.loader.exec_module(vr)


class VrInstallTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="planetbase vr fixture ")
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.game = self.root / "game with spaces"
        self.game.mkdir()
        self.source = self.root / "PlanetbaseVR.dll"
        self.source.write_bytes(b"separate vr plugin")
        self.relative = "BepInEx/plugins/PlanetbaseVR/PlanetbaseVR.dll"
        self.files = {self.relative: self.source}
        self.record = vr.load_record(self.game)
        self.paths = {"game": self.game}
        closed = patch.object(vr, "assert_closed")
        closed.start()
        self.addCleanup(closed.stop)

    def test_independent_repeated_install_remove(self):
        tweaks = self.game / "BepInEx/plugins/PlanetbaseTweaks.dll"
        tweaks.parent.mkdir(parents=True)
        tweaks.write_bytes(b"original tweaks")
        save = self.game / "Saves/player.sav"
        save.parent.mkdir()
        save.write_bytes(b"player")
        for _ in range(2):
            vr.deploy(self.game, self.files, vr.load_record(self.game))
        self.assertEqual((self.game / self.relative).read_bytes(), self.source.read_bytes())
        vr.uninstall(self.paths)
        self.assertFalse((self.game / self.relative).exists())
        self.assertEqual(tweaks.read_bytes(), b"original tweaks")
        self.assertEqual(save.read_bytes(), b"player")
        self.assertFalse((self.game / vr.RECORD).exists())

    def test_unrecorded_destination_is_preserved(self):
        target = self.game / self.relative
        target.parent.mkdir(parents=True)
        target.write_bytes(b"someone else")
        with self.assertRaisesRegex(RuntimeError, "Unrecorded"):
            vr.deploy(self.game, self.files, self.record)
        self.assertEqual(target.read_bytes(), b"someone else")
        self.assertFalse((self.game / vr.RECORD).exists())

    def test_modified_plugin_blocks_update_and_is_kept_on_remove(self):
        vr.deploy(self.game, self.files, self.record)
        target = self.game / self.relative
        target.write_bytes(b"user edit")
        record = vr.load_record(self.game)
        with self.assertRaisesRegex(RuntimeError, "modified"):
            vr.deploy(self.game, self.files, record)
        vr.uninstall(self.paths)
        self.assertEqual(target.read_bytes(), b"user edit")
        self.assertIn(self.relative, vr.load_record(self.game)["files"])

    def test_modified_native_dependency_is_kept(self):
        relative = "Planetbase_Data/Plugins/openvr_api.dll"
        vr.deploy(self.game, {relative: self.source}, self.record)
        (self.game / relative).write_bytes(b"modified native plugin")
        vr.uninstall(self.paths)
        self.assertEqual((self.game / relative).read_bytes(), b"modified native plugin")
        self.assertIn(relative, vr.load_record(self.game)["files"])

    def test_missing_record_does_not_remove_anything(self):
        target = self.game / self.relative
        target.parent.mkdir(parents=True)
        target.write_bytes(b"unowned")
        vr.uninstall(self.paths)
        self.assertTrue(target.exists())

    def test_copy_failure_rolls_back_plugin_native_and_record(self):
        vr.deploy(self.game, self.files, self.record)
        old_record = (self.game / vr.RECORD).read_bytes()
        self.source.write_bytes(b"new version")
        native = "Planetbase_Data/Plugins/openvr_api.dll"
        actual_copy = vr.shutil.copyfileobj
        count = 0

        def copy_then_fail(src, dst):
            nonlocal count
            count += 1
            actual_copy(src, dst)
            if count == 2:
                raise OSError("simulated disk failure")

        with patch.object(vr.shutil, "copyfileobj", side_effect=copy_then_fail):
            with self.assertRaisesRegex(OSError, "disk failure"):
                vr.deploy(self.game, {**self.files, native: self.source}, vr.load_record(self.game))
        self.assertEqual((self.game / self.relative).read_bytes(), b"separate vr plugin")
        self.assertFalse((self.game / native).exists())
        self.assertEqual((self.game / vr.RECORD).read_bytes(), old_record)

    def test_shared_loader_ownership_retained_for_other_mods(self):
        loader = "BepInEx/core/BepInEx.dll"
        vr.deploy(self.game, self.files, self.record, {loader: self.source})
        other = self.game / "BepInEx/plugins/Other.dll"
        other.write_bytes(b"other mod")
        vr.uninstall(self.paths)
        self.assertTrue((self.game / loader).exists())
        self.assertIn(loader, vr.load_record(self.game)["loader"])
        other.unlink()
        vr.uninstall(self.paths)
        self.assertFalse((self.game / loader).exists())
        self.assertFalse((self.game / vr.RECORD).exists())

    def test_modified_loader_retains_ownership_record(self):
        loader = "BepInEx/core/BepInEx.dll"
        vr.deploy(self.game, self.files, self.record, {loader: self.source})
        (self.game / loader).write_bytes(b"custom loader")
        vr.uninstall(self.paths)
        self.assertEqual((self.game / loader).read_bytes(), b"custom loader")
        self.assertIn(loader, vr.load_record(self.game)["loader"])

    def test_traversal_and_symlink_records_are_rejected(self):
        for relative in ("../player.sav", "/tmp/unowned", "BepInEx/../../../player.sav"):
            with self.subTest(relative=relative), self.assertRaisesRegex(RuntimeError, "Unsafe"):
                vr.safe_path(self.game, relative)
        (self.game / "external").symlink_to(self.root, target_is_directory=True)
        with self.assertRaisesRegex(RuntimeError, "Unsafe"):
            vr.safe_path(self.game, "external/source.dll")

    def test_cross_platform_record_is_rejected(self):
        record = copy.deepcopy(self.record)
        record["platform"] = "nt" if vr.os.name != "nt" else "posix"
        vr.save_record(self.game, record)
        with self.assertRaisesRegex(RuntimeError, "different platform"):
            vr.load_record(self.game)

    def test_payload_is_separate_and_all_dependencies_are_locked(self):
        payload = vr.payload(self.source)
        self.assertIn(self.relative, payload)
        self.assertNotIn("BepInEx/plugins/PlanetbaseTweaks.dll", payload)
        lock = json.loads((vr.VR / "dependencies.json").read_text())
        for item in lock:
            self.assertEqual(len(item["sha256"]), 64)
            self.assertNotIn("/HEAD/", item["url"])
            self.assertNotIn("/main/", item["url"])

    def test_actions_resolve_for_each_controller(self):
        assets = vr.VR / "assets"
        manifest = json.loads((assets / "actions.json").read_text())
        names = {action["name"]: action["type"] for action in manifest["actions"]}
        for item in manifest["default_bindings"]:
            binding = json.loads((assets / item["binding_url"]).read_text())
            outputs = []
            for source in binding["bindings"]["/actions/planetbase"]["sources"]:
                outputs += [data["output"] for data in source["inputs"].values()]
            outputs += [pose["output"] for pose in binding["bindings"]["/actions/planetbase"]["poses"]]
            self.assertEqual(set(outputs), set(names), binding["controller_type"])
        subsystem = json.loads((assets / "UnitySubsystemsManifest.json").read_text())
        self.assertFalse(subsystem["inputs"][0]["disablesLegacyInput"])

    def test_vr_launch_uses_dxvk_without_mutating_steam_options(self):
        vr.deploy(self.game, self.files, self.record)
        proton = self.root / "Proton 11.0"
        runtime = proton.parent / "SteamLinuxRuntime_sniper/run"
        runtime.parent.mkdir()
        runtime.touch()
        paths = {"game": self.game, "proton": proton, "steam": self.root / "steam",
                 "compat": self.root / "compat"}
        original = {"PROTON_USE_WINED3D": "1", "STEAM_COMPAT_CONFIG": "wined3d,wined3d11,keep"}
        with patch.dict(vr.os.environ, original), patch.object(vr.subprocess, "Popen") as start, \
                patch.object(vr, "BUILD", self.root / "build"):
            vr.launch(paths)
            command = start.call_args.args[0]
            env = start.call_args.kwargs["env"]
            self.assertEqual(env["PROTON_USE_WINED3D"], "0")
            self.assertEqual(env["PROTON_USE_WOW64"], "1")
            self.assertEqual(env["STEAM_COMPAT_CONFIG"], "keep")
            self.assertEqual(env["PLANETBASE_VR_SESSION"], "1")
            self.assertEqual(vr.os.environ["PROTON_USE_WINED3D"], "1")
            self.assertEqual(command[:2], [str(runtime), "--"])
            self.assertEqual(command[-1], str(self.game / "Planetbase.exe"))

    def test_windows_discovery_surfaces_powershell_error(self):
        details = ("More than one Planetbase installation was found:\n"
                   "C:\\Steam\\steamapps\\common\\Planetbase\nD:\\Steam\\steamapps\\common\\Planetbase")
        result = subprocess.CompletedProcess(["powershell.exe"], 1, "", details + "\n")
        # Replace this module's os reference, not the process-wide os.name;
        # pathlib must continue to use the test host's real filesystem.
        with patch.object(vr, "os", SimpleNamespace(name="nt", environ={})), \
                patch.object(vr.subprocess, "run", return_value=result):
            with self.assertRaises(RuntimeError) as caught:
                vr.discover()
        self.assertIn(details, str(caught.exception))
        self.assertNotIn("returned non-zero exit status", str(caught.exception))

    def test_windows_discovery_reports_stdout_fallback_and_empty_error(self):
        for stdout, expected in (("PowerShell discovery failure", "PowerShell discovery failure"),
                                 ("", "PowerShell exited with code 1 without an error message.")):
            with self.subTest(stdout=stdout), \
                    patch.object(vr, "os", SimpleNamespace(name="nt", environ={})), \
                    patch.object(vr.subprocess, "run",
                                 return_value=subprocess.CompletedProcess([], 1, stdout, "")):
                with self.assertRaisesRegex(RuntimeError, expected):
                    vr.discover()

    def test_windows_discovery_parses_clean_json_and_forwards_explicit_game(self):
        output = "\ufeff" + json.dumps({"game": str(self.game), "compiler": "C:\\Windows\\csc.exe"})
        with patch.object(vr, "os", SimpleNamespace(name="nt", environ={})), \
                patch.object(vr.subprocess, "run",
                             return_value=subprocess.CompletedProcess([], 0, output, "")) as run:
            paths = vr.discover(str(self.game))
        self.assertEqual(paths["game"], self.game)
        self.assertEqual(run.call_args.kwargs["env"]["PLANETBASE_DIR"], str(self.game))
        self.assertEqual(run.call_args.kwargs["encoding"], "utf-8")


if __name__ == "__main__":
    unittest.main()
