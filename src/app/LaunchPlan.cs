using System;
using System.IO;

namespace GUVR.App
{
    // Decide before opening any URL or starting a process.
    sealed class LaunchPlan
    {
        public string Url, Error;
        public Game Player;

        public static string Problem(Game g)
        {
            if (g == null) return Lang.T("This is not a Unity game.");
            if (g.AntiCheat) return Lang.T("The game has anti-cheat protection. Uni2VR stays out so your account does not get banned.");
            return g.Ok ? null : Lang.T("The game is a 32-bit IL2CPP program. Uni2VR does not support that.");
        }

        public static Game PrefixGame(string exe)
        {
            if (string.IsNullOrEmpty(exe) || exe.Length < 4 || exe[1] != ':' || exe[2] != '\\' ||
                !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exe) ||
                Path.GetFullPath(exe) != exe || Store.Is(exe)) return null;
            return Game.FromRunning(exe);
        }

        public static LaunchPlan For(string exe, string app, string store, bool plain, bool force11, Game prefixGame)
        {
            if (prefixGame != null)
            {
                // Steam already started this prefix. Never reopen the launch option, follow a
                // shop ID or override Steam's inherited environment with a saved profile ID.
                Game player = exe == prefixGame.Exe && prefixGame.Ok && !Store.Is(exe) ? Game.FromExe(exe) : null;
                string error = Problem(player);
                return error == null ? new LaunchPlan { Player = player } : new LaunchPlan { Error = error };
            }

            // Older Unity players need graphics arguments from the first frame. Otherwise
            // keep the normal Windows store route, including the player's launch options.
            string epic = app == "" && store == "" ? Epic.LinkOf(exe) : "";
            Game first = app == "" && epic == "" || plain ? null : Game.FromExe(exe);
            bool direct = first != null && (first.Unity.StartsWith("4.") || first.Unity.StartsWith("5.") ||
                first.Unity.StartsWith("2017.") || app != "" && (Engine.Use12(first) || force11 && Engine.Newer(first)));
            if (app != "" && !direct) return new LaunchPlan { Url = "steam://rungameid/" + app };
            if (epic != "" && !direct) return new LaunchPlan { Url = epic };
            Game g = first ?? Game.FromExe(exe);
            if (g == null) return new LaunchPlan { Error = Problem(null) };
            if (app != "") g.AppId = app;
            g.StoreApp = store;
            return new LaunchPlan { Player = g };
        }
    }
}
