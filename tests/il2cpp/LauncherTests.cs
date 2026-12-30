using System;
using System.IO;
using System.Reflection;
using GUVR.App;

static class LauncherTests
{
    static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
    }

    static int Main()
    {
        try
        {
            Check(new Game { X64 = false, Il2Cpp = false }.Ok, "x86 Mono");
            Check(new Game { X64 = true, Il2Cpp = false }.Ok, "x64 Mono");
            Check(new Game { X64 = true, Il2Cpp = true }.Ok, "x64 IL2CPP");
            foreach (string version in new[] { "2019.4.31f1", "6000.0.64f1" })
            {
                Game g = new Game { X64 = false, Il2Cpp = true, Unity = version };
                Check(g.Ok, "supported x86 IL2CPP " + version);
                g.AntiCheat = true;
                Check(!g.Ok && g.State.Contains("blocked"), "protected game " + version);
            }
            foreach (string version in new[] { "?", "5.6.0f1", "2019.40.1f1", "6000.1.0f1" })
                Check(!new Game { X64 = false, Il2Cpp = true, Unity = version }.Ok, "unknown ABI " + version);

            // Exercise resource extraction alone. Engine.Init also touches user data and IPC.
            string bin = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "package-" + Guid.NewGuid().ToString("N"));
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(Engine).GetField("bin", flags).SetValue(null, bin);
            typeof(Engine).GetMethod("Unpack", flags).Invoke(null, null);
            string host = Path.Combine(bin, "x64", "GUVR.Il2Cpp.dll");
            Check(AssemblyName.GetAssemblyName(host).ProcessorArchitecture == ProcessorArchitecture.Amd64, "wrong host");
            string win32 = Path.Combine(bin, "x86", "GUVR.Il2Cpp.dll");
            Check(AssemblyName.GetAssemblyName(win32).ProcessorArchitecture == ProcessorArchitecture.X86, "wrong Win32 host");
            foreach (string arch in new[] { "x86", "x64" })
                Check(File.Exists(Path.Combine(bin, arch, "GUVR.Managed.dll")), "shared Mono resource " + arch);
            Console.WriteLine("PASS - launcher guards and IL2CPP resource extraction");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
