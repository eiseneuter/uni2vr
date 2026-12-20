# Uni2VR

**Play flat Unity games in VR.** Uni2VR is a universal VR mod for Unity games on Windows. It runs as a single program next to the game: pick a game, press *Start in VR*, put on the headset. Nothing is copied into the game folder and no game file is changed.

![Uni2VR app](images/app.png)

## Features

- **Flat Unity games**: Mono games from Unity 4.3 on and 64-bit IL2CPP games, Direct3D 11 and Direct3D 9. Not every game works; the profile list lets you rate how playable each one is.
- **Stereo rendering through OpenXR**, with dynamic resolution, SMAA / SMAA Temporal / Supersampling and sharpening.
- **First person view** for third-person games, world scale (measured automatically), lock horizon, head bobbing off.
- **Motion controls**: aim with the hand or the head, the weapon follows the main hand, a crosshair where the shot lands, walk in head direction, snap or smooth turning.
- **Touch controllers act as a gamepad**, freely mappable; keyboard and mouse mapping for games without gamepad support; hotkeys: button combinations that switch options or press any gamepad button while held (like the UEVR Custom Combo Mapper).
- **HUD and menus on a curved panel** that follows your view or stays in the room. In menus the controller is the mouse.
- **Disturbing effects off**: motion blur, depth of field, film grain, chromatic aberration, vignette, camera shake and more.
- **Profiles per game**, import/export, favorites and your own playability rating.
- **In-game menu** in VR (hold both sticks for 0.5 s) and on the monitor (Home key).
- 14 languages: English, German, French, Italian, Spanish, Polish, Romanian, Russian, Portuguese, Turkish, Japanese, Korean, Chinese (simplified and traditional).

![In-game menu: display and view](images/menu-display.png)
![In-game menu: weapon and crosshair](images/menu-weapon.png)
![In-game menu: controls](images/menu-controls.png)

## Use

1. Download `Uni2VR.exe` from the [latest release](https://github.com/eiseneuter/uni2vr/releases/latest). No installation.
2. Connect the headset. Uni2VR uses the active OpenXR runtime (for example Meta/Oculus or SteamVR). Developed and tested with Meta Quest Touch controllers.
3. Start Uni2VR, pick the game and press **Start in VR**, or start the game normally: with *Auto Switch to VR* on, Uni2VR detects it and switches it to VR.

Settings, profiles and logs live in `%LOCALAPPDATA%\Uni2VR`. The `bin` folder there is only the unpacked runtime and is recreated on every start.

Uni2VR stays out of games with anti-cheat protection and of games with their own VR support.

## Build

Requirements: Windows, Visual Studio Build Tools (C++ and the .NET Framework 4.x C# compiler).

```
build.cmd <Managed folder of a Unity 5+ game> <Managed folder of a Unity 4.6 game> <Managed folder of a Unity 4.3 game>
```

The Unity `Managed` folders are only used as compile references and are not part of this repository. The result is `build\Uni2VR.exe`, a single file that carries all parts.

## Third-party code

- [MinHook](https://github.com/TsudaKageyu/minhook) – BSD 2-Clause
- [SMAA](https://github.com/iryoku/smaa) – MIT
- [OpenXR SDK](https://github.com/KhronosGroup/OpenXR-SDK) headers and loader – Apache 2.0

## Developer

Eisen – [eisenvibe.vercel.app](https://eisenvibe.vercel.app) – [YouTube @vr.injektor](https://youtube.com/@vr.injektor)

MIT License, © 2026 Eisen
