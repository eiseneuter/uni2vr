# OpenXR depth checks

Run `tests\depth\run.cmd` from a Visual Studio C++ developer prompt (x86 or x64).
Without a configured compiler the script locates Visual Studio and selects x64.
It uses the Windows SDK shader compiler and .NET Framework C# compiler. It does
not start Unity or load an OpenXR runtime. The motion test creates D3D11 and D3D12
WARP software devices and reads back the actual motion and depth pixels.
It verifies distinct object motion per eye, changes in Z, vertical orientation,
normal and reversed depth, tracking versus game movement, a smaller SpaceWarp
buffer, a missing right image and runtime rejection. The OpenXR calls use
scripted responses throughout.

The camera script exercises the managed capture and passes its packed record to
a test DLL. It checks the default-off setting and round-trips a full event token.
The native suite uses the shared coordinator and scripted XR calls to check
late depth publication alongside gaze and visibility, stale callback rejection,
portal fallback, paired projection chains, format selection, shader compilation
and motion history. The failure scripts check the 1 ms depth wait and 1 ms
cleanup wait, retirement after three consecutive failed depth attempts, and
single submission on runtime rejection. They also verify that session loss
and failed retirement still require a restart.

## Standalone Unity D3D12 depth check

Use an empty, disposable Unity 6 built-in pipeline project on Windows. Copy
`tests/depth/DepthPlayer.cs`, `src/managed/Depth12.cs`, `src/managed/EyeDepth.cs`
and `src/managed/Ty.cs` into its `Assets` folder. From that project directory,
run the Unity Editor with `-batchmode -projectPath . -executeMethod GUVR.DepthPlayer.Build -quit`.
This creates a test scene and material and builds a Windows player. Run
`Player\DepthTest.exe -batchmode -force-d3d12 -logFile depth.log` and check for
`PASS D3D12 stereo raw eye depth`.

The player checks both 127×67 images pixel by pixel, the depth of a plane
four units from a forward camera, state restoration and ticket reuse.
The production exporter first verifies a synthetic 8×8 depth pattern once
per session. It uses Unity's built-in copy material with the depth subelement
bound explicitly. The player test ends at the RFloat staging texture, before
the external texture copy, queue synchronization and OpenXR submission.

## Live validation still needed

Depth defaults to off. For a controlled test, set `SubmitDepth=1`,
`ReticleShow=never` and `AimBeam=0` in the game profile before startup.
Pairs with a reticle or laser stay color-only because those draws leave the
world depth unchanged. Use a D3D11 or D3D12 built-in forward camera with HDR off, one
non-MSAA world target per eye, no command buffers or image effects, no temporal
jitter and matching source and output dimensions. Use 100% resolution and
fully tracked views. A custom portal projection stays color-only. The Unity build must expose
[GetNativeDepthBufferPtr](https://docs.unity3d.com/jp/current/ScriptReference/RenderTexture.GetNativeDepthBufferPtr.html),
the reversed-Z flag and the camera inspection methods. The runtime must expose
[composition depth](https://registry.khronos.org/OpenXR/specs/1.0/man/html/XrCompositionLayerDepthInfoKHR.html)
and a usable D32 or D24 swapchain. Unsupported pairs stay color-only.

Check for the first accepted depth pair in the log. Confirm vertical alignment
and near/far values against asymmetric geometry at measured distances at two
world scales. Verify both eyes after resize, recenter and session restart.
Inspect performance separately because fetching current Unity pointers can
synchronize the render thread. Offline compilation cannot establish image
contents, compositor behavior or timing on a device.

## Experimental SpaceWarp

In the game profile under **Display / View**, turn on **Submit Depth**, then
**SpaceWarp (Experimental)**. Use 100% scale, dynamic resolution off, plain
SMAA or AA off, crosshair set to Never and the aim beam off. Restart the
game after changing either submission setting. Equivalent profile values are

```ini
SubmitDepth=1
ExperimentalSpaceWarp=1
ResolutionScale=1
ResolutionAuto=0
AntiAliasing=none
ReticleShow=never
AimBeam=0
```

All the depth requirements above still apply. The Windows OpenXR runtime must
also advertise [XR_FB_space_warp](https://registry.khronos.org/OpenXR/specs/1.1/man/html/XrCompositionLayerSpaceWarpInfoFB.html),
supply recommended dimensions and allow signed RGBA16F motion swapchains.
Support on a standalone headset does not establish support through a PC
runtime. No particular headset/runtime combination has been verified here.

Look for `experimental SpaceWarp negotiated` in the log, then
`first stereo frame accepted with experimental SpaceWarp`. The latter means
the runtime accepted the layer. Use the runtime's compositor statistics to
check whether it actually synthesizes frames and changes cadence. The existing
OpenXR frame loop leaves [pacing](https://developers.meta.com/vr/documentation/native/android/mobile-openxr-frames/)
to the runtime and never inserts a second prediction, artificial delay or
forced frame-rate cap.

The first eligible frame seeds each eye's GPU history. On consecutive frames,
the shader reprojects the current depth through both measured camera poses.
It estimates independent movement by comparing color patches and depth near
that prediction in the previous eye image. The search covers up to seven
motion pixels on each axis. Low-confidence regions retain camera reprojection.
The output is current minus previous NDC in RGB, including the D3D depth
difference. Both motion and the dedicated FB depth use the recommended
dimensions. The KHR depth stays full size. The measured camera transform with
the tracked eye pose removed supplies the [application-space delta](https://developers.meta.com/vr/documentation/native/android/mobile-asw/).

This image-based estimate lacks exact previous object transforms. Fast objects,
repeated textures, transparency, reflections, disocclusion and animated lighting
can cause errors. The shader also adds GPU work and stores two RGB plus depth
images per eye. Compare moving objects with a still camera, tracked movement
with a still world, and game locomotion without head movement. Check both eyes
for edge distortion and measure frame timing with the feature on and off.

Focus loss, missing depth, recentering, invalid poses, large jumps, camera
changes, gaps over 100 ms and changing projection or world scale interrupt
motion history. Missing or failed motion writes leave the depth path available.
A rejected frame with SpaceWarp disables it for the session. Disable
`ExperimentalSpaceWarp` and restart to retain depth alone, or disable
`SubmitDepth` and restart for ordinary color submission.
