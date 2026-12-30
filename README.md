# Uni2VR

**Play flat Unity games in VR.** Uni2VR is a universal VR mod for Unity games on Windows. It runs as a single program next to the game: pick a game, press *Start in VR*, put on the headset. Nothing is copied into the game folder and no game file is changed.

> [!TIP]
> ### Get profiles and tips on the website: [www.uni2vr.workers.dev](https://www.uni2vr.workers.dev)
>
> Look there first, before you set up a game yourself:
>
> - **[Profiles](https://www.uni2vr.workers.dev/#games)**: ready-made settings for many games, with ratings and known problems. Download one, press *Import* in Uni2VR, play.
> - **[Help](https://www.uni2vr.workers.dev/#guide)**: getting started, controls, more FPS, solving problems.
> - **[Community](https://www.uni2vr.workers.dev/#community)**: questions and tips for each game, threads and a live chat.
> - **[Upload your own profile](https://www.uni2vr.workers.dev/#upload)** and help others. No login needed.

![Uni2VR app](images/app.png)

## Features

- **Flat Unity games**: Mono games from Unity 4.3 on and 64-bit IL2CPP games, Direct3D 11 and Direct3D 9. Direct3D 12 games are switched to Direct3D 11. Not every game works; rate how a game runs and note its problems under Diagnosis.
- **Stereo rendering through OpenXR**, with dynamic resolution, SMAA / SMAA Temporal and sharpening. For more FPS: foveated rendering (NVIDIA GTX 16 and RTX), occlusion culling, reduced shadows, skipping the unseen edge. The FPS display shows whether CPU or GPU is the limit.
- **First person view** for third-person games, world scale (measured automatically), lock horizon, head bobbing off, automatic re-centering while you play.
- **Motion controls**: aim with the hand or the head, the weapon follows the main hand, a crosshair where the shot lands, walk in head direction, snap or smooth turning.
- **Touch controllers act as a gamepad**, freely mappable; keyboard and mouse mapping for games without gamepad support; hotkeys: button combinations that switch options or press any gamepad button while held (like the UEVR Custom Combo Mapper).
- **HUD and menus on a curved panel** that follows your view or stays in the room. In menus the controller is the mouse.
- **Disturbing effects off**: motion blur, depth of field, film grain, chromatic aberration, vignette, camera shake and more.
- **Profiles per game**, import/export, favorites, rating and known problems. Share them on the website: [www.uni2vr.workers.dev](https://www.uni2vr.workers.dev).
- **In-game menu** in VR (hold both sticks for 0.3 s, on the controllers or a gamepad) and on the monitor (Ins opens, Del closes).
- 14 languages: English, German, French, Italian, Spanish, Polish, Romanian, Russian, Portuguese, Turkish, Japanese, Korean, Chinese (simplified and traditional).

In-game menu:

![In-game menu: display and view](images/menu-display.png)
![In-game menu: weapon and crosshair](images/menu-weapon.png)
![In-game menu: controls](images/menu-controls.png)

## Use

1. Download `Uni2VR.exe` from the [latest release](https://github.com/eiseneuter/uni2vr/releases/latest). No installation.
2. Connect the headset. Uni2VR uses the active OpenXR runtime (for example Meta/Oculus or SteamVR). Developed and tested with Meta Quest Touch controllers.
3. Start Uni2VR, pick the game and press **Start in VR**, or start the game normally: with *Auto Switch to VR* on, Uni2VR detects it and switches it to VR. A game that is not in the list yet can be added with **Choose EXE**.

Settings, profiles and logs live in `%LOCALAPPDATA%\Uni2VR`. The `bin` folder there is only the unpacked runtime and is recreated on every start.

Uni2VR stays out of games with anti-cheat protection and of games with their own VR support.

## Build

Requirements: Windows, Visual Studio Build Tools (C++ and the .NET Framework 4.x C# compiler).

```
build.cmd <Managed folder of a Unity 5+ game> <Managed folder of a Unity 4.6 game> <Managed folder of a Unity 4.3 game>
```

The Unity `Managed` folders are only used as compile references and are not part of this repository. The result is `build\Uni2VR.exe`, a single file that carries all parts.

## Offline regression tests

Run `tests\run.cmd` from the repository root on Windows. The bindings suite uses the installed .NET Framework 4.x C# compiler to compile production `Bindings.cs` with an in-memory configuration fixture. The compatibility suite uses Visual Studio Roslyn (located through `vswhere`) to compile production `Games.cs` and test architecture, scripting backend, anti-cheat blocking, and Unity version detection with temporary synthetic files. It reports a skip when that compiler is unavailable. The suites require no downloads, game install, Unity, or headset. The application's `--sim` mode still runs a game and simulates headset input.

The runner discovers `tests\<feature>\run.cmd` scripts and exits nonzero if any suite fails. Keep offline test sources under `tests\`, outside the production build's source globs.

## Third-party code

- [MinHook](https://github.com/TsudaKageyu/minhook) – BSD 2-Clause
- [SMAA](https://github.com/iryoku/smaa) – MIT
- [OpenXR SDK](https://github.com/KhronosGroup/OpenXR-SDK) headers and loader – Apache 2.0, with [JsonCpp](https://github.com/open-source-parsers/jsoncpp) – MIT

Full texts: [third_party/LICENSES.txt](third_party/LICENSES.txt)

## Author

Uni2VR is made and maintained by **Eisen** ([@eiseneuter](https://github.com/eiseneuter)), who is its author and holds the rights to it.

[eisenvibe.vercel.app](https://eisenvibe.vercel.app) – YouTube [@vr.injektor](https://youtube.com/@vr.injektor), [@DictvmDub](https://youtube.com/@DictvmDub)

## Contributions

By submitting a change (pull request, patch or code in an issue), you allow the author, Eisen, to use, change and publish it in Uni2VR under this license and under any other license, also commercially. This permission is permanent, worldwide and free of charge. Only submit what you wrote yourself or are allowed to pass on.

## License

[PolyForm Noncommercial 1.0.0](LICENSE), © 2026 Eisen. The source code is public, but this is not an open source license:

- Private and other noncommercial use, changes and sharing are allowed. Pass on the license and the line "Required Notice" with it.
- Videos, streams and reviews are allowed, also when they earn money.
- Selling Uni2VR or using it commercially, for example in a VR arcade, needs permission.

Version 1.16 was published under the MIT License and stays under it.
