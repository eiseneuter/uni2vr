using System;
using System.IO;
using System.Text;

namespace GUVR.App
{
    static class CompatibilityTests
    {
        const ushort X86 = 0x014c;
        const ushort X64 = 0x8664;

        static int Main(string[] args)
        {
            string root = Path.Combine(args[0], "fixtures-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Classifies(root, "mono-x86", X86, false, true);
                Classifies(root, "mono-x64", X64, false, true);
                Classifies(root, "il2cpp-x86", X86, true, false);
                Classifies(root, "il2cpp-x64", X64, true, true);
                BlocksAntiCheat(root);
                ReadsLegacyVersion(root);
                HandlesIncompleteFiles(root);
                Console.WriteLine("Compatibility tests passed.");
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        static void Classifies(string root, string name, ushort machine, bool il2cpp, bool supported)
        {
            string exe = Fixture(root, name, machine);
            if (il2cpp)
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exe), "GameAssembly.dll"), new byte[0]);

            Game game = Game.FromExe(exe);
            Check(game != null, name + " recognized");
            Check(game.X64 == (machine == X64), name + " architecture");
            Check(game.Il2Cpp == il2cpp, name + " scripting backend");
            Check(game.Ok == supported, name + " compatibility");
            Check(game.Unity == "2021.3.19f1", name + " version in FromExe");
            Check(Game.UnityOf(exe) == "2021.3.19f1", name + " version in UnityOf");
        }

        static void BlocksAntiCheat(string root)
        {
            foreach (bool il2cpp in new[] { false, true })
            foreach (string marker in new[] { "EasyAntiCheat", "BattlEye", "EasyAntiCheat_EOS" })
            {
                string exe = Fixture(root, marker + (il2cpp ? "-il2cpp" : "-mono"), X64);
                if (il2cpp) File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exe), "GameAssembly.dll"), new byte[0]);
                Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(exe), marker));

                Game game = Game.FromExe(exe);
                Check(game != null && game.Il2Cpp == il2cpp && game.AntiCheat && !game.Ok, marker + " blocks compatibility");
                Check(game.State == "anti-cheat, blocked", marker + " reports blocked state");
            }
        }

        static void ReadsLegacyVersion(string root)
        {
            string exe = Fixture(root, "legacy", X86, "Data", "mainData", "4.7.2f1");
            Game game = Game.FromExe(exe);
            Check(game != null && game.Unity == "4.7.2f1", "FromExe reads legacy Data/mainData");
            Check(Game.UnityOf(exe) == "4.7.2f1", "UnityOf reads legacy Data/mainData");
        }

        static void HandlesIncompleteFiles(string root)
        {
            string missingExe = Fixture(root, "missing-exe", X64);
            File.Delete(missingExe);
            Check(Game.FromExe(missingExe) == null, "FromExe rejects missing executable");
            Check(Game.UnityOf(missingExe) == null, "UnityOf rejects missing executable");

            string missingHead = Fixture(root, "missing-header", X64);
            File.Delete(Path.Combine(NamedData(missingHead), "globalgamemanagers"));
            Check(Game.FromExe(missingHead) == null, "FromExe rejects missing Unity header");
            Check(Game.UnityOf(missingHead) == null, "UnityOf rejects missing Unity header");

            string truncatedExe = Fixture(root, "truncated-exe", X64);
            using (FileStream stream = File.OpenWrite(truncatedExe))
                stream.SetLength(stream.Length - 1);
            Check(Game.FromExe(truncatedExe) == null, "FromExe rejects truncated PE machine field");
            Check(Game.UnityOf(truncatedExe) == "2021.3.19f1", "UnityOf reads data beside truncated executable");

            string truncatedHead = Fixture(root, "truncated-header", X64, null, "globalgamemanagers", "2021.3.");
            Game game = Game.FromExe(truncatedHead);
            Check(game != null && game.Unity == "?", "FromExe reports unknown truncated Unity version");
            Check(Game.UnityOf(truncatedHead) == null, "UnityOf reports missing truncated Unity version");
        }

        static string Fixture(string root, string name, ushort machine, string dataDirectory = null,
            string header = "globalgamemanagers", string version = "2021.3.19f1")
        {
            string directory = Path.Combine(root, name);
            Directory.CreateDirectory(directory);
            string exe = Path.Combine(directory, "fixture.exe");
            // Header fields only. There is no optional header, section table, or executable code.
            using (var writer = new BinaryWriter(File.Create(exe)))
            {
                writer.Write((ushort)0x5a4d);
                writer.BaseStream.Position = 0x3c;
                writer.Write(0x40);
                writer.Write(0x00004550);
                writer.Write(machine);
            }

            string data = dataDirectory == null ? NamedData(exe) : Path.Combine(directory, dataDirectory);
            Directory.CreateDirectory(data);
            File.WriteAllBytes(Path.Combine(data, header), Encoding.ASCII.GetBytes("\0" + version + "\0"));
            return exe;
        }

        static string NamedData(string exe)
        {
            return Path.Combine(Path.GetDirectoryName(exe), Path.GetFileNameWithoutExtension(exe) + "_Data");
        }

        static void Check(bool condition, string description)
        {
            if (!condition)
                throw new InvalidOperationException(description);
        }
    }

    // Games.cs also contains store and process helpers. Fail if the tests reach their app dependencies.
    static class Engine
    {
        public static void Log(string message) { throw new InvalidOperationException(message); }
    }

    static class Lang
    {
        public static string T(string message) { throw new InvalidOperationException(message); }
    }

    static class Shops
    {
        public static string Publisher(string publisher) { throw new InvalidOperationException(publisher); }
    }
}
