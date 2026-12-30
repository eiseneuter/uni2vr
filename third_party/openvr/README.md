# Native OpenVR (experimental)

OpenXR remains the default. The SteamVR option uses the same Unity callbacks, frame coordinator and D3D11 renderer. It requires a SteamVR installation that supports the interfaces in Valve's [pinned SDK](https://github.com/ValveSoftware/openvr/tree/0924064316de3effbcd1acf1e309182a2deb1c05).

## Build an optional package

The header and [Valve notice](LICENSE) are included here. Loader binaries stay under the ignored build directory. From the repository root, use a Windows command prompt with the normal [build prerequisites](../../README.md#build).

~~~bat
powershell.exe -NoProfile -ExecutionPolicy Bypass -File third_party\openvr\restore.ps1 -Download
set UNI2VR_PACKAGE_OPENVR=1
build.cmd "<Unity 5+ Managed>" "<Unity 4.6 Managed>" "<Unity 4.3 Managed>"
~~~

For an offline build, replace the first command with the following. The cache must contain the pinned win64 DLL at its root and the win32 DLL in its win32 subdirectory, both named openvr_api.dll.

~~~bat
powershell.exe -NoProfile -ExecutionPolicy Bypass -File third_party\openvr\restore.ps1 -Source "<SDK cache>"
~~~

The restore script checks SHA-256 for the header and both DLLs. The optional package build rechecks these files without network access. The launcher extracts each loader as uni2vr_openvr.dll beside its matching core and installs licenses/Valve-OpenVR.txt. Keep that notice with binary redistributions. An ordinary build needs no download and omits both OpenVR loaders.

## Select the runtime

Set UNI2VR_RUNTIME=openvr in the **game process environment** before it starts. For a game started directly by the launcher, start the packaged launcher from this prompt.

~~~bat
set UNI2VR_RUNTIME=openvr
build\Uni2VR.exe
~~~

A game started by another client inherits that client's environment. An already running game cannot inherit this change. Clear the variable and restart the game for OpenXR. The choice is fixed at core initialization. Simulation takes priority. The core still imports the OpenXR loader, but only the selected runtime initializes a scene or session. An unavailable OpenVR runtime is retried without starting OpenXR. A runtime quit request ends the OpenVR session.

## Coverage

Run **tests\openvr\run.cmd** from the repository root with Visual Studio C++ x86 and x64 tools installed. This builds and runs both fake compositor tests offline. **tests\frame\run.cmd** covers the coordinator and OpenXR recovery. Neither test starts SteamVR, loads a game, or requires a headset.

The provider uses seated tracking, one render pose prediction, the full eye transforms and asymmetric projections. The existing renderer can draw a larger symmetric field of view. Submission bounds select the native frustum from each image. Timestamps use compositor prediction ID deltas and the configured display period, relative to this session.

The first version uses SteamVR legacy controller bindings. Device pose supplies both aim and grip. Axis 0, trigger, digital grip, A, application menu and short haptic pulses depend on the controller's legacy mapping. There is no action manifest, independent aim offset or complete Touch button mapping. HUD, menu and FPS use optional overlays. A failed overlay does not invalidate accepted stereo. D3D9 uses the existing D3D11 bridge. No D3D12 path is added.

Only offline behavior and native compilation have been checked. Verify actual headset projection, color, focus transitions, controller mappings, overlay alignment, frame pacing and shutdown on hardware before release.
