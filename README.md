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

- **Flat Unity games**: Mono games from Unity 4.3 on and 64-bit IL2CPP games, Direct3D 11 and Direct3D 9. Newer games use Direct3D 11 by default. An experimental Direct3D 12 mode supports stereo rendering, the in-headset menu and post effects. Not every game works; rate how a game runs and note its problems under Diagnosis.
- **Stereo rendering through OpenXR**, with dynamic resolution, SMAA / SMAA Temporal and sharpening. For more FPS: foveated rendering (NVIDIA VRS on Direct3D 11 or supported Unity 6.1+ Mono games on Direct3D 12), occlusion culling, reduced shadows, skipping the unseen edge. The FPS display shows whether CPU or GPU is the limit.
- **[Experimental SpaceWarp](tests/depth/README.md#experimental-spacewarp)** estimates per-eye motion on compatible OpenXR setups using D3D11 or D3D12. In *Display / View*, enable *Submit Depth* and *SpaceWarp (Experimental)* before starting the game. Both default to off. Hardware validation is pending.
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

## 32-bit IL2CPP

Use **Choose EXE** or **Start in VR** as usual. Uni2VR automatically selects the 32-bit runtime for Windows players built with Unity 2019.4 or 6000.0 (final and patch releases). Use Direct3D 11 and an OpenXR runtime with 32-bit support.

The game must expose the IL2CPP runtime API and retain the required camera, rendering, UI and coroutine methods. If startup fails, the per-game log under `%LOCALAPPDATA%\Uni2VR\logs` identifies the missing method or failed check. Games that strip these methods cannot use this path. Direct Unity input, cursor and culling hooks are unavailable on 32-bit IL2CPP. Windows input and XInput remain available.

The [player test](tests/il2cpp/README.md) covers a Unity 6000.0 Win32 player in headset simulation. Physical headset operation and the Unity 2019.4 player path still need testing.

## Use

1. Download `Uni2VR.exe` from the [latest release](https://github.com/eiseneuter/uni2vr/releases/latest). No installation.
2. Connect the headset. Uni2VR uses the active OpenXR runtime (for example Meta/Oculus or SteamVR). Developed and tested with Meta Quest Touch controllers.
3. Start Uni2VR, pick the game and press **Start in VR**, or start the game normally: with *Auto Switch to VR* on, Uni2VR detects it and switches it to VR. A game that is not in the list yet can be added with **Choose EXE**.

Settings, profiles and logs live in `%LOCALAPPDATA%\Uni2VR`. The `bin` folder there is only the unpacked runtime and is recreated on every start.

Uni2VR stays out of games with anti-cheat protection and of games with their own VR support.

Linux and SteamOS users can try the separate [experimental Steam / Proton launcher](linux/README.md). Use the matching Windows build with `--same-prefix` support. It preselects the game's EXE and starts it directly in the game's prefix. Only offline launcher tests have run. Headset output and Steam Frame compatibility are unverified.

## Direct3D 12 preview

1. Close the game. Select its profile in Uni2VR and enable **Direct3D 12 (experimental)** in the **View** section of **Display / View**. You can also set `Dx12=1` in the game profile.
2. Connect the headset and press **Start in VR**. The launcher requests `-force-d3d12` for Unity 2018 and newer on direct launches. For games launched through another storefront, use the same argument in that storefront if needed.
3. Check the game log in `%LOCALAPPDATA%\Uni2VR\logs` for `D3D12 using a dedicated direct queue` and `first stereo frame submitted`. A game that selects Direct3D 11 still uses the existing Direct3D 11 provider.

The player needs Unity's external texture, GPU copy and graphics fence APIs. The headset and game must use the same GPU. OpenXR needs D3D12 support and an RGBA8 or BGRA8 sRGB swapchain. Native OpenVR is also available with the optional SteamVR package. Try **Show FPS**, the settings menu or **Stereo Portal**. Waiting for Unity's GPU work can add latency. Turn the option off and restart the game to restore the default. [Validation and technical details](tests/d3d12/README.md).

## Build

Requirements: Windows, Visual Studio Build Tools (C++ and the .NET Framework 4.x C# compiler).

```
build.cmd <Managed folder of a Unity 5+ game> <Managed folder of a Unity 4.6 game> <Managed folder of a Unity 4.3 game>
```

The Unity `Managed` folders are only used as compile references and are not part of this repository. The result is `build\Uni2VR.exe`, a single file that carries all parts.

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
