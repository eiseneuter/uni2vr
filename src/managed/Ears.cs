// Sound from where it is in the room: the game's listener turns only with its camera, so it gets a twin at the player's head.
using System;
using System.Reflection;
using UnityEngine;

#if UNITY43
using RectTransform = UnityEngine.Transform;
#endif
namespace GUVR
{
    static class Live { public static bool Is(Behaviour b) { return b.enabled && b.gameObject.activeInHierarchy; }   // isActiveAndEnabled, which Unity before 4.6 does not know
#if UNITY43
        public static Rect Area(RectTransform t) { return new Rect(0, 0, 0, 0); }
#else
        public static Rect Area(RectTransform t) { return t.rect; }
#endif
    }
    static class Ears
    {
        static GameObject go; static AudioListener mine, theirs; static Type studio, legacy; static bool looked, told; static Behaviour fmod, fmodMine; static Transform old;
        static void Say(string s) { if (told) return; told = true; Native.guvr_log("sound: " + s); }
        static void Back()
        {
            if (mine != null) mine.enabled = false; if (theirs != null) theirs.enabled = true; theirs = null;
            if (fmodMine != null) fmodMine.enabled = false; if (fmod != null) fmod.enabled = true; fmod = null; old = null;
        }
        static bool Filtered(Component c)
        {
            foreach (Behaviour b in c.GetComponents<Behaviour>()) { if (b == null) continue; string n = Ty.Of(b).Name; if (n.StartsWith("Audio") && n.EndsWith("Filter")) return true; }
            foreach (MonoBehaviour b in c.GetComponents<MonoBehaviour>()) if (b != null && Ty.Of(b).GetMethod("OnAudioFilterRead", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null) return true; return false;
        }
        static void Make() { if (go != null) return; go = new GameObject("GUVR ears"); UnityEngine.Object.DontDestroyOnLoad(go); go.hideFlags = HideFlags.HideAndDontSave; }
        public static void Scan()
        {
            if (!Cfg.B("HeadEars", true)) { Back(); return; } if (!looked) { looked = true; studio = Rig.FindType("FMODUnity.StudioListener"); legacy = Rig.FindType("FMOD_Listener"); }
            AudioListener found = null; foreach (AudioListener l in UnityEngine.Object.FindObjectsOfType<AudioListener>()) if (l != mine && Live.Is(l)) found = l;
            if (found != null && !Filtered(found)) { Make(); if (mine == null) mine = go.AddComponent<AudioListener>(); theirs = found; theirs.enabled = false; mine.enabled = true; Say("heard from the head instead of " + found.name); }
            else if (found == null && mine != null && mine.enabled && (theirs == null || !theirs.gameObject.activeInHierarchy)) { mine.enabled = theirs == null; }
            if (studio != null)
            {
                Behaviour f = null; foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(studio)) { Behaviour b = (Behaviour)o; if ((fmodMine == null || b != fmodMine) && Live.Is(b)) f = b; }
                if (f != null) { Make(); if (fmodMine == null) fmodMine = (Behaviour)go.AddComponent(studio); foreach (string n in new[] { "ListenerNumber", "attenuationObject" }) { FieldInfo x = studio.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (x != null) x.SetValue(fmodMine, x.GetValue(f)); } fmod = f; f.enabled = false; fmodMine.enabled = true; told = false; Say("FMOD heard from the head instead of " + f.name); }
            }
            if (legacy != null && old == null) foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(legacy)) { Component c = (Component)o; if (c.GetComponent<Camera>() == null && c.transform.childCount == 0) { old = c.transform; Say("the game's own listener turns with the head: " + c.name); } }
        }
        // cam: where the game has its camera, or the eyes of the figure. head: what the player moved away from there. eyes: the view sits in the figure, whatever the game listens from
        public static void Place(Vector3 cam, Vector3 head, Quaternion turn, bool eyes)
        {
            if (cam == Vector3.zero) return; if (old != null) old.rotation = turn; if (go == null) return; Transform t = theirs != null ? theirs.transform : fmod != null ? fmod.transform : null; go.transform.position = (eyes || t == null ? cam : t.position) + head; go.transform.rotation = turn;
        }
    }
}
