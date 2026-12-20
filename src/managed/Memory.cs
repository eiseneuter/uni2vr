// Some old games lose a whole video picture of memory per frame once they run on Direct3D 11 (Unity's MovieTexture), 200 MB a second in a menu.
// When memory runs away, endless background videos are stopped. The core ends the game as a last resort before the whole PC stands still.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GUVR
{
    static class MemoryGuard
    {
        static readonly Queue<float> mb = new Queue<float>(), at = new Queue<float>(); static bool searched; static Type movie; static PropertyInfo playing, loop; static MethodInfo pause; static float told;
        // Image effects that take a picture per frame and never give it back. Whatever existed while things were normal is left alone, so are the newest ones.
        static readonly Dictionary<string, HashSet<int>> normal = new Dictionary<string, HashSet<int>>(); static readonly Dictionary<string, int> before = new Dictionary<string, int>(); static readonly Dictionary<string, int> streak = new Dictionary<string, int>(); static float nextLook; static int removed;
        public static void Pictures()
        {
            if (Time.realtimeSinceStartup < nextLook) return; Dictionary<string, List<RenderTexture>> all = new Dictionary<string, List<RenderTexture>>();
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(typeof(RenderTexture)))
            {
                RenderTexture t = o as RenderTexture; if (t == null || (t.hideFlags & HideFlags.DontSave) == HideFlags.DontSave && Rig.Own(t)) continue;
                string k = t.width + "x" + t.height + " " + t.format + " " + t.depth; List<RenderTexture> l; if (!all.TryGetValue(k, out l)) all[k] = l = new List<RenderTexture>(); l.Add(t);
            }
            float wait = 1.5f; HashSet<int> used = null;
            foreach (KeyValuePair<string, List<RenderTexture>> g in all)
            {
                HashSet<int> keep; if (!normal.TryGetValue(g.Key, out keep)) normal[g.Key] = keep = new HashSet<int>(); int was; before.TryGetValue(g.Key, out was); before[g.Key] = g.Value.Count;
                if (g.Value.Count <= 24) { if (removed == 0) foreach (RenderTexture t in g.Value) keep.Add(t.GetInstanceID()); continue; }
                int s; streak.TryGetValue(g.Key, out s); if (s < 3) { streak[g.Key] = s = g.Value.Count >= was + 15 ? s + 1 : 0; if (s > 0) wait = Mathf.Min(wait, .4f); if (s < 3) continue; }   // more and more without end, not just many
                wait = .1f; if (g.Value.Count < 48) continue; g.Value.Sort(delegate(RenderTexture a, RenderTexture b) { return b.GetInstanceID().CompareTo(a.GetInstanceID()); });   // made while playing: the lower the number, the newer
                for (int i = 0; i < g.Value.Count - 24; i++) { RenderTexture t = g.Value[i]; if (used == null) { used = new HashSet<int>(); foreach (Camera c in Resources.FindObjectsOfTypeAll(typeof(Camera))) if (c.targetTexture != null) used.Add(c.targetTexture.GetInstanceID()); } if (keep.Contains(t.GetInstanceID()) || used.Contains(t.GetInstanceID()) || t == RenderTexture.active) continue; if (t.name.StartsWith("TempBuffer")) RenderTexture.ReleaseTemporary(t); /* still in Unity's own store: destroying it would crash the game */ else { t.Release(); UnityEngine.Object.Destroy(t); } if (removed++ == 0) Native.guvr_log("the game loses pictures (" + g.Key + "), they are cleaned up"); }
            }
            nextLook = Time.realtimeSinceStartup + wait;
        }
        public static void Check()   // every two seconds
        {
            float now = Time.realtimeSinceStartup, m = Native.guvr_memory(); mb.Enqueue(m); at.Enqueue(now); while (at.Count > 5) { at.Dequeue(); mb.Dequeue(); } if (at.Count < 5) return;
            float rate = (m - mb.Peek()) / Mathf.Max(1, now - at.Peek()), last = -1; foreach (float x in mb) { if (x < last) return; last = x; } if (rate < 60 || m < 1500) return;   // steady growth only, loading a level goes up and down
            if (now > told) { told = now + 20; Native.guvr_log("memory grows by " + (int)rate + " MB per second, now " + (int)m + " MB"); }
            if (!searched) { searched = true; movie = typeof(Texture).Assembly.GetType("UnityEngine.MovieTexture") ?? Rig.FindType("UnityEngine.MovieTexture"); if (movie != null) { playing = movie.GetProperty("isPlaying"); loop = movie.GetProperty("loop"); pause = movie.GetMethod("Pause"); } }
            if (movie == null || playing == null || loop == null || pause == null || !Cfg.B("MemoryGuard", true)) return;
            foreach (UnityEngine.Object o in Resources.FindObjectsOfTypeAll(movie)) if ((bool)playing.GetValue(o, null) && (bool)loop.GetValue(o, null)) { pause.Invoke(o, null); mb.Clear(); at.Clear(); Native.guvr_log("background video stopped, it loses memory: " + o.name); }
        }
    }
}
