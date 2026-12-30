using System;
using System.Collections.Generic;

namespace GUVR
{
    static class Cfg
    {
        static readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public static readonly Dictionary<string, string> inherited = new Dictionary<string, string>();

        public static string S(string key, string fallback)
        {
            string value;
            return values.TryGetValue(key, out value) || inherited.TryGetValue(key, out value) ? value : fallback;
        }

        public static bool B(string key, bool fallback)
        {
            string value = S(key, fallback ? "1" : "0");
            return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public static void Put(string key, string value)
        {
            if (value == null)
                values.Remove(key);
            else
                values[key] = value;
        }

        public static void Clear()
        {
            values.Clear();
            inherited.Clear();
        }
    }

    static class BindingsTests
    {
        static void Equal<T>(T expected, T actual, string description)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException(string.Format(
                    "{0}: expected [{1}], got [{2}]", description, expected, actual));
        }

        static void GamepadAssignmentRestoresPreviousHolder()
        {
            Cfg.Put("Remap", "1");
            Equal("X", Bind.PadFor(Bind.PB), "B defaults to X");
            Equal("B", Bind.PadFor(Bind.PX), "X defaults to B");
            Equal("X", Bind.Assign("MapA", "B", Cfg.Put), "Conflicting row label");
            Equal("B", Bind.PadFor(Bind.PA), "New assignment");
            Equal("none", Bind.PadFor(Bind.PX), "Displaced default");
            Equal("Y", Bind.Assign("MapA", "Y", Cfg.Put), "Next assignment displaces Y");
            Equal("B", Bind.PadFor(Bind.PX), "Previous holder is restored");
            Equal("none", Bind.PadFor(Bind.PY), "Current holder is displaced");
            Equal<string>(null, Bind.Assign("MapA", null, Cfg.Put), "Reset has no conflict");
            Equal("Y", Bind.PadFor(Bind.PY), "Reset restores displaced holder");
            Equal("A", Bind.PadFor(Bind.PA), "Reset restores A default");
        }

        static void LegacyKeyboardConflictKeepsExplicitBinding()
        {
            Cfg.Put("KeyMap", "true");
            Cfg.inherited["KeyLSUp"] = "Q";
            Cfg.Put("KeyLSUp", "sPaCe");
            Equal(true, Bind.Settle(Cfg.Put), "Legacy conflict is resolved");
            Equal(32, Bind.KeyFor(Bind.PCount), "Explicit stick binding wins case-insensitively");
            Equal(0, Bind.KeyFor(Bind.PA), "Conflicting default is cleared");
            Equal(Bind.MouseDir, Bind.KeyFor(Bind.PCount + 4), "First mouse direction is retained");
            Equal(Bind.MouseDir, Bind.KeyFor(Bind.PCount + 5), "Mouse direction can be shared");
            Equal(false, Bind.Settle(Cfg.Put), "Settling again makes no changes");
            Bind.Rest(1, Cfg.Put);
            Equal(32, Bind.KeyFor(Bind.PA), "Restore default Space binding");
            Equal((int)'W', Bind.KeyFor(Bind.PCount), "Restore default stick binding");
        }

        public static int Main()
        {
            try
            {
                GamepadAssignmentRestoresPreviousHolder();
                Console.WriteLine("PASS GamepadAssignmentRestoresPreviousHolder");
                Cfg.Clear();
                LegacyKeyboardConflictKeepsExplicitBinding();
                Console.WriteLine("PASS LegacyKeyboardConflictKeepsExplicitBinding");
                return 0;
            }
            catch (InvalidOperationException error)
            {
                Console.Error.WriteLine("FAIL " + error.Message);
                return 1;
            }
        }
    }
}
