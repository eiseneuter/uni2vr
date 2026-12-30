#!/usr/bin/env python3
"""Start the normal Uni2VR window with Steam's Proton and game prefix."""

import argparse
import os
from pathlib import Path, PureWindowsPath
import platform
import shlex
import struct
import sys


def windows_arch(exe):
    """Read the PE machine and optional header, independently of the host CPU."""
    if exe.suffix.lower() != ".exe" or not exe.is_file():
        raise ValueError(f"Expected a Windows executable at {exe}")
    with exe.open("rb") as stream:
        header = stream.read(64)
        if len(header) == 64 and header[:2] == b"MZ":
            offset = struct.unpack_from("<I", header, 60)[0]
            stream.seek(offset)
            pe = stream.read(26)
            if len(pe) == 26 and pe[:4] == b"PE\0\0":
                machine, flags, magic = struct.unpack_from("<H16xHH", pe, 4)
                if flags & 2 and not flags & 0x2000:
                    return {(0x8664, 0x20B): "x64", (0x14C, 0x10B): "x86",
                            (0xAA64, 0x20B): "ARM64"}.get((machine, magic), "unknown")
    raise ValueError(f"Invalid Windows executable header in {exe}")


def desktop(files, env):
    binaries = files / "bin"
    wow = files / "bin-wow64"
    if env.get("PROTON_USE_WOW64") == "1" or not (binaries / "wine").is_file():
        binaries = wow
    return "Linux / SteamOS x86-64", binaries, 62  # EM_X86_64


def frame(files, env):
    if env.get("PROTON_USE_ARM64", "1") != "1":
        raise ValueError("This Steam Frame route requires ARM64 Proton enabled in Steam")
    binaries = files / "bin-arm64"
    if not binaries.is_dir():
        binaries = files / "bin"
    return "Linux ARM64 / Steam Frame (requires x64 translation)", binaries, 183  # EM_AARCH64


def host_route(machine, proton, env):
    provider = {"x86_64": desktop, "amd64": desktop,
                "aarch64": frame, "arm64": frame}.get(machine.lower())
    if provider is None:
        raise ValueError(f"Unsupported Linux host {machine}")
    # Check Steam's chosen tool. Never launch Wine directly or guess a translator.
    host, binaries, expected = provider(proton.parent / "files", env)
    server = binaries / "wineserver"
    for binary in (binaries / "wine", server):
        if not binary.is_file() or not os.access(binary, os.X_OK):
            raise ValueError(f"Missing executable {binary}")
    with server.open("rb") as stream:
        elf = stream.read(20)
    if len(elf) != 20 or elf[:6] != b"\x7fELF\x02\x01":
        raise ValueError(f"Expected a 64-bit little-endian ELF at {server}")
    if struct.unpack_from("<H", elf, 18)[0] != expected:
        raise ValueError(f"Proton architecture mismatch for {host} at {server}")
    return host, binaries


def steam_prefix(env):
    data = Path(env.get("STEAM_COMPAT_DATA_PATH", ""))
    if not data.is_absolute():
        raise ValueError("Run through Steam with an absolute STEAM_COMPAT_DATA_PATH")
    prefix = data / "pfx"
    if "WINEPREFIX" in env and Path(env["WINEPREFIX"]).resolve() != prefix.resolve():
        raise ValueError("WINEPREFIX conflicts with Steam's game prefix")
    if "UNI2VR_DATA" in env:
        raise ValueError("Unset the UNI2VR_DATA test override to use the game's prefix")
    registry = prefix / "system.reg"
    if not registry.is_file() or not (prefix / "drive_c").is_dir():
        raise ValueError("Start the game normally in Proton once, then quit it")
    with registry.open("rb") as stream:
        if b"#arch=win64" not in stream.read(4096).splitlines():
            raise ValueError("Uni2VR.exe needs an existing win64 prefix")
    return prefix


def check_game(game, env):
    install = Path(env.get("STEAM_COMPAT_INSTALL_PATH") or game.parent).resolve()
    if install not in game.parents:
        raise ValueError("Steam game executable is outside STEAM_COMPAT_INSTALL_PATH")
    files = {item.name.lower() for item in game.parent.iterdir()}
    blocked = {"easyanticheat", "easyanticheat_eos", "battleye"}
    if blocked.intersection(files) or (install != game.parent and
                                       any(p.name.lower() in blocked for p in install.iterdir())):
        raise ValueError("Protected game detected. Remove the Uni2VR launch option")
    data = game.parent / (game.stem + "_Data")
    if not data.is_dir():
        data = game.parent / "Data"
    if not any((data / name).is_file() for name in ("globalgamemanagers", "mainData", "data.unity3d")):
        raise ValueError("Expected a Unity player with a data file in its matching data folder")
    arch = windows_arch(game)
    if arch not in ("x64", "x86") or (arch == "x86" and "gameassembly.dll" in files):
        raise ValueError(f"Unsupported Windows game architecture or backend ({arch})")
    return install, arch, "IL2CPP" if "gameassembly.dll" in files else "Mono candidate"


def wine_drives(prefix):
    for drive in (prefix / "dosdevices").glob("[a-zA-Z]:"):
        if drive.is_symlink() and drive.is_dir():
            yield drive.name.upper(), drive.resolve(strict=True)


def windows_path(prefix, game):
    # Use the most specific mapping in this prefix. Z: need not point at /.
    drives = sorted(wine_drives(prefix), key=lambda pair: (-len(pair[1].parts), pair[0]))
    for letter, root in drives:
        if root not in game.parents:
            continue
        parts = game.relative_to(root).parts
        if any(part.endswith((" ", ".")) or any(c in '\\:*?"<>|' or ord(c) < 32 for c in part)
               for part in parts):
            raise ValueError("Game path cannot be represented as a Windows path")
        return str(PureWindowsPath(letter + "\\", *parts))
    raise ValueError("No Wine drive in this prefix maps to the game EXE")


def plan(command, payload, env, machine):
    # Keep the entire Steam chain, including reaper, the runtime and its verb.
    # Only accept an unambiguous, direct player launch. Never forward game
    # options as Uni2VR switches or silently discard required arguments.
    indices = [i for i, arg in enumerate(command[:-1])
               if Path(arg).name == "proton" and command[i + 1] in ("run", "waitforexitandrun")]
    if len(indices) != 1 or len(command) < indices[0] + 3:
        raise ValueError("Expected Steam's %command% with proton run or waitforexitandrun and a game EXE")
    index = indices[0]
    if len(command) != index + 3:
        raise ValueError("The Uni2VR window cannot forward game arguments. Remove this launch option")
    proton = Path(command[index])
    if not proton.is_absolute() or not proton.is_file() or not os.access(proton, os.X_OK):
        raise ValueError(f"Expected an absolute executable Proton path, got {proton}")
    entry = Path(command[0])
    if not entry.is_absolute() or not entry.is_file() or not os.access(entry, os.X_OK):
        raise ValueError("Expected an executable Steam entry point with an absolute path")
    host, binaries = host_route(machine, proton, env)
    prefix = steam_prefix(env)
    game = Path(command[-1]).resolve()
    install, arch, backend = check_game(game, env)
    payload = payload.resolve()
    for path in (payload, prefix.parent, prefix, prefix / "drive_c"):
        location = path.resolve()
        if install == location or install in location.parents:
            raise ValueError("Keep Uni2VR and the Proton prefix outside the game directory")
    if windows_arch(payload) != "x64":
        raise ValueError("Use the x64 Windows Uni2VR.exe release")
    target = windows_path(prefix, game)
    bridge = prefix / "drive_c/windows/system32/wineopenxr.dll"
    print(f"Host: {host}\nProton: {proton}\nBinaries: {binaries}\nPrefix: {prefix}\n"
          f"Prefix wineopenxr.dll: {'found' if bridge.is_file() else 'not found'}\n"
          f"Windows payload: {payload} (x64)\nGame: {game} -> {target} ({arch}, {backend})\n"
          "Discovery only. Windows execution, graphics, translation and OpenXR are unverified.",
          flush=True)
    return command[:-1] + [str(payload), "--same-prefix", target]


def main(argv):
    parser = argparse.ArgumentParser(
        description=__doc__, usage="%(prog)s [--dry-run] --payload /path/Uni2VR.exe -- %%command%%")
    parser.add_argument("--payload", required=True, type=Path, help="Windows Uni2VR.exe outside the game")
    parser.add_argument("--inspect", "--dry-run", action="store_true",
                        help="check the host, prefix and executables and print the command without launching")
    parser.add_argument("command", nargs=argparse.REMAINDER)
    args = parser.parse_args(argv)
    if sys.platform != "linux":
        parser.error("Use this launcher on Linux or SteamOS")
    if args.command[:1] != ["--"]:
        parser.error("Put -- before Steam's %command%")
    try:
        command = plan(args.command[1:], args.payload, os.environ, platform.machine())
        if args.inspect:
            print(shlex.join(command))
            return 0
        # Hand the same PID, environment, current directory, signals and exit
        # status back to Steam. No sidecar, temporary files or prefix-wide kill.
        os.execv(command[0], command)
    except (OSError, ValueError) as error:
        print(f"Uni2VR: {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
