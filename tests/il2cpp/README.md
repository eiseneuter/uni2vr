# IL2CPP checks

Run `tests\il2cpp\run.cmd` from a Windows command prompt with MSVC x86 and
x64 tools, Roslyn with C# 7.3 support and .NET Framework 4.8 installed.
The script locates Visual Studio with `vswhere`. All fixture binaries stay
under `build\abi`. Never package the fixture DLLs or copy them into a game.

The suite compiles the same camera wrappers twice. On x86, `Fn` matches
managed signatures against the runtime metadata and uses
`il2cpp_runtime_invoke`. Value arguments travel by address, references travel
directly and boxed returns are checked before copying. A failed invocation
retires that binding. The x64 tests exercise the existing managed invocation
path. The tests cover camera selection, transform and projection round trips,
high-bit texture pointers, bad metadata, invalid arguments and boxed results,
raw-call refusal, handle collection and AppDomain unload.

The Win32 test installs the production MinHook adapter on six local functions
in the synthetic GameAssembly. It checks duplicate-target rejection, the
first coroutine wait, the one-byte MoveNext result, force-layout suppression,
worker-thread isolation, callback order, a nested quit and original calls
after shutdown. Launcher tests verify the version and protection gates and
the architecture of both extracted IL2CPP assemblies.

## Callback contract

The Win32 adapter supports final and patch builds of Unity 2019.4 and 6000.0.
The generated static void callbacks have a trailing runtime method pointer
and the default Win32 C calling convention. The preceding arguments are an
IEnumerator reference and IntPtr for SetupCoroutine.InvokeMoveNext, a Camera
reference for the two camera events and none for canvas, force and quit.
These shapes were checked against synthetic IL2CPP output from 2019.4.31f1
and the generated player sources from 6000.0.64f1. In both versions
`MethodInfo` starts with `methodPointer`. Check the headers and generated
sources again before extending the version gates.

The startup check requires matching method metadata, distinct executable
targets inside GameAssembly, a known UI component and a synchronous first
wait. The owner thread stops admitting callbacks on quit, drains nested
managed calls, disables the hooks and then releases delegates and IL2CPP
handles. Native trampolines stay resident for in-flight originals. There is
no live unloading or reactivation within one process.

## Packaged player check

Use a disposable local Unity project with UGUI and Windows IL2CPP support.
Build a Win32 Direct3D 11 player named `UniProbe32.exe` with one main camera,
a lit asymmetric scene with objects at different depths and a MonoBehaviour
that calls `Application.Quit()` after about 20 seconds. Allow background
rendering. Disable engine stripping and use minimal managed stripping. For
this synthetic project, put the following in `Assets/link.xml` before building.

```xml
<linker>
  <assembly fullname="UnityEngine.CoreModule" preserve="all"/>
  <assembly fullname="UnityEngine.UIModule" preserve="all"/>
  <assembly fullname="UnityEngine.UI" preserve="all"/>
  <assembly fullname="UnityEngine.InputLegacyModule" preserve="all"/>
  <assembly fullname="mscorlib" preserve="all"/>
</linker>
```

Close existing launcher and test player sessions. From the Uni2VR source root
after building the launcher, run the following in PowerShell.

```powershell
.\tests\il2cpp\player.ps1 -Player C:\Fixtures\UniProbe32.exe
```

The script uses a fresh data folder, runs the normal launcher in simulation
and checks startup, active cameras, distinct eye captures and normal shutdown.
Use `-Launcher` to select another local build, or `-Logs` to verify an existing
test log directory. The native simulation writes eye captures every 300 frames.
A slow test machine may need a longer scene lifetime within the 40-second
timeout. This test passed on a synthetic 6000.0.64f1 player. It does not
exercise physical OpenXR hardware, third-party games or a 2019.4 player.
