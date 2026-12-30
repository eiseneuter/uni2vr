"""Offline fixtures only. Run with python3 -B -m unittest discover -s linux."""

from contextlib import redirect_stderr, redirect_stdout
from io import StringIO
import json
import os
from pathlib import Path, PurePosixPath
import shlex
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

import uni2vr


def write_pe(path, cpu=0x8664):
    image = bytearray(512)
    image[:2] = b"MZ"
    struct.pack_into("<I", image, 60, 128)
    struct.pack_into("<4sHH12xHHH", image, 128, b"PE\0\0", cpu, 1, 240, 2,
                     0x10B if cpu == 0x14C else 0x20B)
    path.write_bytes(image)


class SteamLaunch(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory(dir=Path(__file__).resolve().parent)
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.proton = self.root / "Proton 10" / "proton"
        self.server = self.proton.parent / "files/bin/wineserver"
        self.server.parent.mkdir(parents=True)
        self.proton.touch()
        self.proton.chmod(0o755)
        self.write_server(62)
        self.prefix = self.root / "compatdata/421/pfx"
        (self.prefix / "drive_c").mkdir(parents=True)
        (self.prefix / "system.reg").write_bytes(b"WINE REGISTRY Version 2\n#arch=win64\n")
        self.env = {"STEAM_COMPAT_DATA_PATH": str(self.prefix.parent),
                    "STEAM_COMPAT_INSTALL_PATH": str(self.root / "Game"),
                    "WINEPREFIX": str(self.prefix), "SteamAppId": "421",
                    "XR_RUNTIME_JSON": "keep this value", "CUSTOM": "private-value"}
        self.game = self.root / "Game/Play Me.exe"
        self.data = self.game.parent / "Play Me_Data"
        self.data.mkdir(parents=True)
        (self.data / "globalgamemanagers").write_bytes(b"2022.3.1f1")
        # Windows cannot create Wine drive names. Exercise real links on Linux.
        if os.name == "nt":
            mapping = patch.object(uni2vr, "wine_drives", return_value=[("D:", self.root)])
            mapping.start()
            self.addCleanup(mapping.stop)
        else:
            devices = self.prefix / "dosdevices"
            devices.mkdir()
            (devices / "d:").symlink_to(self.root, target_is_directory=True)
            (devices / "z:").symlink_to("/", target_is_directory=True)
        self.payload = self.root / "My launcher's $files & tools" / "Uni2VR.exe"
        self.payload.parent.mkdir()
        write_pe(self.payload)
        write_pe(self.game)
        self.command = [str(self.proton), "waitforexitandrun", str(self.game)]

    @property
    def gui(self):
        return [str(self.payload), "--same-prefix", r"D:\Game\Play Me.exe"]

    def write_server(self, cpu):
        wine = self.server.with_name("wine")
        wine.touch()
        wine.chmod(0o755)
        self.server.write_bytes(struct.pack("<6s12xH", b"\x7fELF\x02\x01", cpu))
        self.server.chmod(0o755)

    def invoke(self, *args, machine="x86_64", runner=None):
        out = StringIO()
        with patch.object(sys, "platform", "linux"), patch.object(uni2vr.platform, "machine", return_value=machine), \
                patch.dict(os.environ, self.env, clear=True), patch.object(os, "execv", side_effect=runner) as execute, \
                redirect_stdout(out), redirect_stderr(out):
            before = dict(os.environ)
            status = uni2vr.main([*args, "--payload", str(self.payload), "--", *self.command])
            self.assertEqual(dict(os.environ), before)
        return status, out.getvalue(), execute

    def refused(self, reason, **kwargs):
        status, output, execute = self.invoke(**kwargs)
        self.assertEqual(status, 1, output)
        self.assertIn(reason, output)
        execute.assert_not_called()

    def test_dry_run_is_read_only(self):
        def snapshot():
            return {p: p.read_bytes() if p.is_file() else None for p in self.root.rglob("*")}

        before = snapshot()
        for mode in ("--dry-run", "--inspect"):
            status, output, execute = self.invoke(mode)
            self.assertEqual(status, 0, output)
            execute.assert_not_called()
            self.assertEqual(shlex.split(output.splitlines()[-1]), self.command[:-1] + self.gui)
            self.assertIn("x64, Mono candidate", output)
            self.assertIn("OpenXR are unverified", output)
            self.assertNotIn("private-value", output)
        self.assertEqual(snapshot(), before)

    def test_steam_chain_and_environment_reach_stub_runner(self):
        stub = self.root / "fake steam.py"
        stub.write_text("import json, os, sys\n"
                        "print(json.dumps([sys.argv[1:], os.environ['SteamAppId'], "
                        "os.environ['XR_RUNTIME_JSON'], os.environ['WINEPREFIX'], os.getcwd()]))\n"
                        "sys.exit(23)\n", encoding="ascii")
        self.command[:0] = [sys.executable, "-I", "-B", str(stub), "reaper", "SteamLaunch",
                            "AppId=421", "--", "SteamLinuxRuntime_sniper/_v2-entry-point",
                            "--verb=waitforexitandrun", "--"]
        # Run a real stub in place of execv so the test runner survives.
        original = os.environ.copy()

        def run(path, argv):
            self.assertEqual(path, sys.executable)
            child = subprocess.run(argv, env={**original, **os.environ}, capture_output=True, text=True)
            self.assertEqual(child.returncode, 23, child.stderr)
            self.assertEqual(json.loads(child.stdout), [self.command[4:-1] + self.gui,
                             "421", "keep this value", str(self.prefix), os.getcwd()])

        _, _, execute = self.invoke(runner=run)
        execute.assert_called_once_with(sys.executable, self.command[:-1] + self.gui)

    def test_frame_uses_windows_x64_with_arm64_server(self):
        self.write_server(183)
        self.command[1] = "run"
        (self.game.parent / "GameAssembly.dll").touch()
        for host in ("aarch64", "arm64"):
            status, output, execute = self.invoke("--inspect", machine=host)
            self.assertEqual(status, 0, output)
            self.assertIn("Steam Frame", output)
            self.assertIn("x64, IL2CPP", output)
            execute.assert_not_called()
        self.refused("architecture mismatch")

    def test_combined_proton_selects_the_host_binaries(self):
        files = self.proton.parent / "files"
        self.server = files / "bin-arm64/wineserver"
        self.server.parent.mkdir()
        self.write_server(183)
        self.assertIn("bin-arm64", self.invoke("--inspect", machine="aarch64")[1])
        self.env["PROTON_USE_ARM64"] = "0"
        self.refused("ARM64 Proton", machine="aarch64")
        self.server = files / "bin-wow64/wineserver"
        self.server.parent.mkdir()
        self.write_server(62)
        self.assertNotIn("bin-wow64", self.invoke("--inspect")[1])
        self.env["PROTON_USE_WOW64"] = "1"
        self.assertIn("bin-wow64", self.invoke("--inspect")[1])

    def test_wow64_selection_never_falls_back(self):
        self.env["PROTON_USE_WOW64"] = "1"
        self.refused("bin-wow64")
        del self.env["PROTON_USE_WOW64"]
        self.server.with_name("wine").unlink()
        self.refused("bin-wow64")
        self.server = self.proton.parent / "files/bin-wow64/wineserver"
        self.server.parent.mkdir()
        self.write_server(62)
        status, output, _ = self.invoke("--inspect")
        self.assertEqual(status, 0, output)
        self.assertIn("bin-wow64", output)
        self.server.with_name("wine").unlink()
        self.refused("wine")

    def test_frame_requires_its_own_wine(self):
        self.server = self.proton.parent / "files/bin-arm64/wineserver"
        self.server.parent.mkdir()
        self.write_server(183)
        self.server.with_name("wine").unlink()
        self.refused("bin-arm64", machine="arm64")

    def test_prefix_specific_mapping(self):
        drives = [("Z:", self.root / "Elsewhere"), ("S:", self.root), ("G:", self.game.parent)]
        with patch.object(uni2vr, "wine_drives", return_value=drives):
            status, output, _ = self.invoke("--inspect")
            self.assertEqual(status, 0, output)
            self.assertEqual(shlex.split(output.splitlines()[-1])[-2:], ["--same-prefix", r"G:\Play Me.exe"])
            drives.pop()
            self.assertEqual(uni2vr.windows_path(self.prefix, self.game), r"S:\Game\Play Me.exe")
            drives.pop()
            self.refused("No Wine drive")

    def test_linux_path_as_one_windows_argument(self):
        root = PurePosixPath("/mnt/Steam Library")
        game = root / "steamapps/common/O'Brien & Co/Play Me.exe"
        with patch.object(uni2vr, "wine_drives", return_value=[("S:", root), ("Z:", PurePosixPath("/"))]):
            self.assertEqual(uni2vr.windows_path(self.prefix, game), r"S:\steamapps\common\O'Brien & Co\Play Me.exe")
            for folder in ("alias:stream", "trailing.", r"one\two"):
                with self.assertRaisesRegex(ValueError, "Windows path"):
                    uni2vr.windows_path(self.prefix, root / folder / "Play Me.exe")

    def test_data_follows_windows_precedence(self):
        (self.data / "globalgamemanagers").unlink()
        self.refused("Unity player")
        generic = self.game.parent / "Data"
        generic.mkdir()
        (generic / "mainData").touch()
        self.refused("Unity player")
        self.data.rmdir()
        for name in ("mainData", "data.unity3d", "globalgamemanagers"):
            head = generic / name
            head.touch()
            status, output, _ = self.invoke("--inspect")
            self.assertEqual(status, 0, output)
            head.unlink()
        (generic / "data.unity3d").mkdir()
        self.refused("Unity player")

    def test_wrong_game(self):
        self.env["STEAM_COMPAT_INSTALL_PATH"] = str(self.root / "Elsewhere")
        self.refused("outside STEAM_COMPAT_INSTALL_PATH")
        del self.env["STEAM_COMPAT_INSTALL_PATH"]
        (self.data / "globalgamemanagers").unlink()
        self.data.rmdir()
        self.refused("Unity player")

    def test_prefix_inside_game_is_refused(self):
        data = self.game.parent / "compatdata"
        (data / "pfx/drive_c").mkdir(parents=True)
        (data / "pfx/system.reg").write_bytes(b"#arch=win64\n")
        self.env["STEAM_COMPAT_DATA_PATH"] = str(data)
        del self.env["WINEPREFIX"]
        self.refused("outside the game")

    def test_missing_or_wrong_runtime(self):
        self.refused("Unsupported Linux", machine="riscv64")
        self.refused("architecture mismatch", machine="aarch64")
        self.server.write_bytes(b"broken")
        self.refused("ELF")
        self.server.unlink()
        self.refused("wineserver")
        self.proton.unlink()
        self.refused("executable Proton")

    def test_wrong_prefix(self):
        self.env["WINEPREFIX"] = str(self.root)
        self.refused("conflicts")
        del self.env["WINEPREFIX"]
        (self.prefix / "system.reg").write_bytes(b"#arch=win32\n")
        self.refused("win64")
        (self.prefix / "system.reg").unlink()
        self.refused("normally")
        del self.env["STEAM_COMPAT_DATA_PATH"]
        self.refused("STEAM_COMPAT_DATA_PATH")

    def test_protected_game_and_redirected_data(self):
        self.env["UNI2VR_DATA"] = str(self.game.parent)
        self.refused("UNI2VR_DATA")
        del self.env["UNI2VR_DATA"]
        for name in ("EasyAntiCheat", "battleye", "EASYANTICHEAT_EOS"):
            marker = self.game.parent / name
            marker.mkdir()
            self.refused("Protected game")
            marker.rmdir()
        self.payload = self.game.parent / "Uni2VR.exe"
        write_pe(self.payload)
        self.refused("outside the game")

    def test_protected_install_above_player(self):
        self.env["STEAM_COMPAT_INSTALL_PATH"] = str(self.root)
        (self.root / "EasyAntiCheat").mkdir()
        self.refused("Protected game")

    def test_guest_architecture_is_independent(self):
        write_pe(self.game, 0x14C)
        self.assertIn("x86, Mono candidate", self.invoke("--inspect")[1])
        (self.game.parent / "gameassembly.dll").touch()
        self.refused("Unsupported Windows game")
        write_pe(self.game, 0xAA64)
        self.refused("ARM64")
        write_pe(self.game)
        write_pe(self.payload, 0x14C)
        self.refused("x64 Windows")
        self.payload.write_bytes(b"MZ")
        self.refused("Invalid Windows")
        self.payload.unlink()
        self.refused("Expected a Windows")

    def test_unsupported_argv_and_exec_failure(self):
        status, output, execute = self.invoke(runner=PermissionError("Permission denied"))
        self.assertEqual(status, 1)
        self.assertIn("Permission denied", output)
        execute.assert_called_once()
        self.command.append("--sim")
        self.refused("cannot forward")
        self.command = self.command[:2]
        self.refused("%command%")
        self.command = [str(self.proton), "destroyprefix", str(self.game)]
        self.refused("%command%")
        self.command = []
        self.refused("%command%")


if __name__ == "__main__":
    unittest.main()
