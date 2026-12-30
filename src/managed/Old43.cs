#if UNITY43
// Unity before 4.6 has no canvases at all. With these empty types the rest of the mod needs no second version: nothing of them is ever found.
using System;
using UnityEngine;

namespace GUVR
{
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public class Canvas : MonoBehaviour
    {
        public delegate void WillRenderCanvases(); public static event WillRenderCanvases willRenderCanvases; public static void Tell() { if (willRenderCanvases != null) willRenderCanvases(); }
        public RenderMode renderMode; public Camera worldCamera; public float planeDistance, scaleFactor; public int sortingOrder, sortingLayerID; public bool isRootCanvas, pixelPerfect, overrideSorting; public static void ForceUpdateCanvases() { }
    }
    // the clock that goes on while the game is paused
    static class Time
    {
        static int frame = -1; static float at, last; static void Tick() { int f = UnityEngine.Time.frameCount; if (f == frame) return; frame = f; last = at; at = UnityEngine.Time.realtimeSinceStartup; if (last == 0) last = at - .016f; }
        public static float timeSinceLevelLoad { get { return UnityEngine.Time.timeSinceLevelLoad; } }
        public static float unscaledTime { get { Tick(); return at; } } public static float unscaledDeltaTime { get { Tick(); return Mathf.Clamp(at - last, 0, .33f); } } public static float deltaTime { get { return UnityEngine.Time.deltaTime; } } public static float time { get { return UnityEngine.Time.time; } }
        public static float fixedTime { get { return UnityEngine.Time.fixedTime; } } public static float fixedDeltaTime { get { return UnityEngine.Time.fixedDeltaTime; } }
        public static float timeScale { get { return UnityEngine.Time.timeScale; } set { UnityEngine.Time.timeScale = value; } } public static int captureFramerate { get { return UnityEngine.Time.captureFramerate; } set { UnityEngine.Time.captureFramerate = value; } } public static int frameCount { get { return UnityEngine.Time.frameCount; } } public static float realtimeSinceStartup { get { return UnityEngine.Time.realtimeSinceStartup; } }
    }
    static class Newer
    {
        public static void GetWorldCorners(this Transform t, Vector3[] c) { }
        public static T GetComponentInParent<T>(this Component c) where T : Component { for (Transform t = c.transform; t != null; t = t.parent) { T r = t.GetComponent<T>(); if (r != null) return r; } return null; }
        public static Component GetComponentInParent(this Component c, Type k) { for (Transform t = c.transform; t != null; t = t.parent) { Component r = t.GetComponent(k); if (r != null) return r; } return null; }
        public static T[] GetComponentsInParent<T>(this Component c) where T : Component { System.Collections.Generic.List<T> l = new System.Collections.Generic.List<T>(); for (Transform t = c.transform; t != null; t = t.parent) l.AddRange(t.GetComponents<T>()); return l.ToArray(); }
        public static void SetParent(this Transform t, Transform p, bool stay) { if (stay) { t.parent = p; return; } Vector3 lp = t.localPosition, ls = t.localScale; Quaternion lr = t.localRotation; t.parent = p; t.localPosition = lp; t.localRotation = lr; t.localScale = ls; }
        public static int GetSiblingIndex(this Transform t) { return 0; } public static void SetSiblingIndex(this Transform t, int i) { }
    }
    public class CanvasGroup : MonoBehaviour { public bool interactable, blocksRaycasts, ignoreParentGroups; public float alpha; }
    public class CanvasRenderer : MonoBehaviour { public float GetAlpha() { return 0; } public void SetAlpha(float a) { } public Color GetColor() { return Color.white; } public void SetColor(Color c) { } }
}
#endif
