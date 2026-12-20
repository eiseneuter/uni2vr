// Finds out whether a menu is open by looking for things that can be clicked. The mouse cursor alone is no proof:
// many games hide it as soon as they see a gamepad. UnityEngine.UI and NGUI are reached through reflection, not every game has them.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

#if UNITY43
using RectTransform = UnityEngine.Transform;
#endif
namespace GUVR
{
    static class UiProbe
    {
        public static bool sure /* the game itself has chosen one of its buttons although the mouse is locked: certainly a menu */, sleeping; public static bool menu;                       // something clickable is open
        public struct Target { public RectTransform r; public Camera cam; }
        public static readonly List<Target> world = new List<Target>();   // clickable things that hang in the 3D world
        public static int flat;                        // clickable things on the UI panel
        public struct Spot { public Rect r; public Component c; } public static readonly List<Spot> spots = new List<Spot>();   // the same with their places, 0..1 from the top left
        static void Flat(Camera cam, RectTransform r, Component c)
        {
            flat++; r.GetWorldCorners(corner); float x0 = 9, y0 = 9, x1 = -9, y1 = -9; for (int i = 0; i < 4; i++) { Vector3 s = cam.WorldToViewportPoint(corner[i]); x0 = Mathf.Min(x0, s.x); x1 = Mathf.Max(x1, s.x); y0 = Mathf.Min(y0, 1 - s.y); y1 = Mathf.Max(y1, 1 - s.y); } Spot p; p.r = new Rect(x0, y0, x1 - x0, y1 - y0); p.c = c; spots.Add(p);
        }
        static void Flat(List<Camera> cams, Component c)
        {
            flat++; foreach (Camera k in cams) { if (k == null || (k.cullingMask & (1 << c.gameObject.layer)) == 0) continue; Bounds b = c.GetComponent<Collider>().bounds; Vector3 a = k.WorldToViewportPoint(b.min), e = k.WorldToViewportPoint(b.max); Spot p; p.r = new Rect(Mathf.Min(a.x, e.x), 1 - Mathf.Max(a.y, e.y), Mathf.Abs(a.x - e.x), Mathf.Abs(a.y - e.y)); p.c = c; spots.Add(p); return; }
        }
        // the pointer is on or beside something clickable, or in the middle of a menu
        public static bool Near(Vector2 uv)
        {
            if (flat == 0) return false; if (spots.Count < flat) return true; const float my = .07f, mx = .04f; float x0 = 9, y0 = 9, x1 = -9, y1 = -9; foreach (Spot s in spots) { if (uv.x > s.r.xMin - mx && uv.x < s.r.xMax + mx && uv.y > s.r.yMin - my && uv.y < s.r.yMax + my) return true; x0 = Mathf.Min(x0, s.r.xMin); x1 = Mathf.Max(x1, s.r.xMax); y0 = Mathf.Min(y0, s.r.yMin); y1 = Mathf.Max(y1, s.r.yMax); }
            return flat > 2 && (x1 - x0) * (y1 - y0) < .5f && uv.x > x0 - mx && uv.x < x1 + mx && uv.y > y0 - my && uv.y < y1 + my;
        }
        // Gamepad way through a menu: the button under the pointer becomes the selected one
        static Type button; static MethodInfo select; public static Component ButtonAt(Vector2 uv)
        {
            if (sel == null || cur == null) return null; if (button == null) button = Rig.FindType("UnityEngine.UI.Button"); if (button == null) return null; Component best = null; float small = 9;
            foreach (Spot s in spots) if (s.c != null && s.r.Contains(uv) && s.r.width * s.r.height < small) { small = s.r.width * s.r.height; best = s.c; } return best != null && Ty.Is(button, Ty.Of(best)) ? best : null;
        }
        public static bool Pick(Component c)
        {
            object es = cur.GetValue(null, null); if (es == null || (es as UnityEngine.Object) == null) return false; GameObject now = picked == null ? null : picked.GetValue(es, null) as GameObject; if (now != null && now == c.gameObject) return true;
            if (select == null) foreach (MethodInfo m in sys.GetMethods(BindingFlags.Instance | BindingFlags.Public)) if (m.Name == "SetSelectedGameObject" && m.GetParameters().Length == 1) select = m; if (select == null) return false; select.Invoke(es, new object[] { c.gameObject }); return true;
        }
        static Type sel, ray, sys, ngui; static MethodInfo can; static PropertyInfo cur, picked; static int tries; static bool said;
        static readonly object[] none = new object[0]; static readonly Vector3[] corner = new Vector3[4];

        static void Find()
        {
            if (tries > 20 || (sel != null && ngui != null)) return; tries++;
            if (sel == null && (sel = Rig.FindType("UnityEngine.UI.Selectable")) != null)
            {
                can = sel.GetMethod("IsInteractable", Type.EmptyTypes); ray = Rig.FindType("UnityEngine.UI.GraphicRaycaster"); sys = Rig.FindType("UnityEngine.EventSystems.EventSystem");
                if (sys != null) { cur = sys.GetProperty("current"); picked = sys.GetProperty("currentSelectedGameObject"); }
            }
            if (ngui == null) { Type t = Rig.FindType("UIButton"); if (t != null && Ty.Is(typeof(MonoBehaviour), t)) ngui = t; }
        }
        static bool Shown(Component c)
        {
            foreach (CanvasGroup g in c.GetComponentsInParent<CanvasGroup>()) { if (g.alpha < .05f || !g.interactable || !g.blocksRaycasts) return false; if (g.ignoreParentGroups) break; } return true;
        }
        static bool OnScreen(Camera cam, RectTransform r)
        {
            r.GetWorldCorners(corner); Vector3 m = (corner[0] + corner[2]) / 2; if ((corner[0] - corner[2]).sqrMagnitude < 1e-8f) return false; Vector3 s = cam.WorldToViewportPoint(m); return (s.z > 0 || cam.orthographic /* canvases may lie right on the plane of a UI camera */) && s.x > 0 && s.x < 1 && s.y > 0 && s.y < 1;
        }
        static Camera Cam(Canvas root, RectTransform r, Camera main) { if (root.worldCamera != null) return root.worldCamera; if (Rig.I != null && Rig.I.OnScreen && root.renderMode == RenderMode.ScreenSpaceOverlay) return Rig.I.Overlay; if (main != null && (main.cullingMask & (1 << r.gameObject.layer)) != 0 && OnScreen(main, r)) return main; Camera c = Rig.I == null ? null : Rig.I.Showing(r.gameObject.layer); return c != null ? c : main; }
        // Buttons the game built itself: anything drawn on a canvas that takes a click (IPointerClickHandler and the like).
        // everything the UI draws, and where it is
        public static List<Component> Drawn() { List<Component> l = new List<Component>(); if (graphic == null) graphic = Rig.FindType("UnityEngine.UI.Graphic"); if (graphic != null) foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(graphic)) { Behaviour b = (Behaviour)o; if (Live.Is(b)) l.Add(b); } return l; }
        public static bool Place(Component c, out Vector2 uv)
        {
            uv = Vector2.zero; RectTransform r = c.transform as RectTransform; Canvas root = c.GetComponentInParent<Canvas>(); if (r == null || root == null || !root.enabled) return false; for (Transform q = root.transform.parent; q != null; q = q.parent) { Canvas k = q.GetComponent<Canvas>(); if (k != null) root = k; }
            Camera cam = Cam(root, r, Rig.I == null ? null : Rig.I.Main); if (cam == null) return false; Vector3 s = cam.WorldToViewportPoint(r.position); uv = new Vector2(s.x, 1 - s.y); return s.z > 0 || cam.orthographic;
        }
        static Type graphic, click, down; static PropertyInfo hit; static bool noOwn; static readonly Dictionary<Type, bool> takes = new Dictionary<Type, bool>();
        static bool Takes(GameObject g)
        {
            foreach (MonoBehaviour b in g.GetComponents<MonoBehaviour>()) { if (b == null || !b.enabled) continue; Type t = Ty.Of(b); bool y; if (!takes.TryGetValue(t, out y)) { y = !sel.IsAssignableFrom(t) && t.Name != "ScrollRect" && (click.IsAssignableFrom(t) || down.IsAssignableFrom(t)); takes[t] = y; } if (y) return true; } return false;
        }
        static void Own(Camera overlay, List<Camera> uiCams, Camera main)
        {
            if (noOwn) return; if (click == null) { graphic = Rig.FindType("UnityEngine.UI.Graphic"); click = Rig.FindType("UnityEngine.EventSystems.IPointerClickHandler"); down = Rig.FindType("UnityEngine.EventSystems.IPointerDownHandler"); if (graphic == null || click == null || down == null) { noOwn = true; return; } hit = graphic.GetProperty("raycastTarget"); }
            Dictionary<int, bool> done = new Dictionary<int, bool>();
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(graphic))
            {
                Behaviour b = (Behaviour)o; RectTransform r = b.transform as RectTransform; if (r == null || !b.enabled || (hit != null && !(bool)hit.GetValue(o, null))) continue; Transform at = b.transform; for (int up = 0; at != null && up < 4 && !Takes(at.gameObject); up++) at = at.parent; if (at == null || !Takes(at.gameObject) || done.ContainsKey(at.GetInstanceID())) continue;
                if (!Shown(b)) continue; Canvas c = b.GetComponentInParent<Canvas>(); if (c == null || !c.enabled || (ray != null && b.GetComponentInParent(ray) == null)) continue; Canvas root = c; for (Transform q = c.transform.parent; q != null; q = q.parent) { Canvas k = q.GetComponent<Canvas>(); if (k != null) root = k; }
                Camera cam = Cam(root, r, main); if (cam == null || !OnScreen(cam, r)) continue; done[at.GetInstanceID()] = true;
                if (cam == overlay || uiCams.Contains(cam)) Flat(cam, r, b); else { Target t; t.r = r; t.cam = cam; world.Add(t); }
            }
        }
        static Type widget; static PropertyInfo alpha;
        static bool Lit(Component c, List<Camera> cams)
        {
            if (widget == null) { widget = Rig.FindType("UIWidget"); if (widget == null) return false; alpha = widget.GetProperty("finalAlpha") ?? widget.GetProperty("alpha"); } bool seen = false;
            foreach (Component w in c.GetComponentsInChildren(widget)) { Behaviour b = w as Behaviour; if (b != null && b.enabled && (alpha == null || (float)alpha.GetValue(w, null) > .1f)) seen = true; } if (!seen) return false;
            foreach (Camera k in cams) { if (k == null || (k.cullingMask & (1 << c.gameObject.layer)) == 0) continue; Vector3 s = k.WorldToViewportPoint(c.transform.position); if (s.x > 0 && s.x < 1 && s.y > 0 && s.y < 1) return true; } return false;
        }
        // NGUI: is one of its buttons the selected one? With a gamepad in use the game may leave the mouse locked in its menus.
        static bool nguiAsked; static PropertyInfo nguiSel; static FieldInfo nguiSelF; static bool NguiPick()
        {
            if (ngui == null) return false; if (!nguiAsked) { nguiAsked = true; Type t = Rig.FindType("UICamera"); if (t != null) { nguiSel = t.GetProperty("selectedObject"); if (nguiSel == null) nguiSelF = t.GetField("selectedObject"); } }
            try { GameObject g = (nguiSel != null ? nguiSel.GetValue(null, null) : nguiSelF != null ? nguiSelF.GetValue(null) : null) as GameObject; if (g == null || !g.activeInHierarchy) return false; Behaviour b = g.GetComponent(ngui) as Behaviour; return b != null && b.enabled; } catch (Exception) { nguiSel = null; nguiSelF = null; return false; }
        }
        // NGUI itself sends a ray through its camera; whatever collider it meets gets the click. Many games hang scripts of their own on those colliders instead of UIButton.
        static Type nguiCam; static bool camAsked; static readonly List<Camera> rays = new List<Camera>();
        static void Rays(List<Camera> uiCams)
        {
            rays.Clear(); if (!camAsked) { camAsked = true; nguiCam = Rig.FindType("UICamera"); } if (nguiCam == null) return;
            foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(nguiCam)) { Behaviour b = o as Behaviour; Camera k = b == null || !b.enabled ? null : b.GetComponent<Camera>(); if (k != null && uiCams.Contains(k)) rays.Add(k); }
        }
        public static bool Touch(Vector2 uv)
        {
            if (Mouse.Locked) return false; foreach (Camera k in rays)
            {
                if (k == null || !k.gameObject.activeInHierarchy) continue; Vector3 a = k.ViewportToWorldPoint(new Vector3(uv.x, 1 - uv.y, k.nearClipPlane)), e = k.ViewportToWorldPoint(new Vector3(uv.x, 1 - uv.y, k.farClipPlane)), d = e - a; float m = d.magnitude; if (m < 1e-4f) continue;
                RaycastHit h; if (Physics.Raycast(a, d / m, out h, m, k.cullingMask)) return true;
            }
            return false;
        }
        // uiCams: cameras whose picture lands on the UI panel
        public static void Scan(Camera overlay, List<Camera> uiCams, Camera main)
        {
            Find(); world.Clear(); spots.Clear(); rays.Clear(); flat = 0; bool chosen = false, stays = false;
            // The normal state while playing: mouse locked and no button selected. Then nothing can count as a menu, and the search through all objects is not needed.
            if (Mouse.Locked) { object e0 = cur == null ? null : cur.GetValue(null, null); GameObject p0 = e0 == null || (e0 as UnityEngine.Object) == null || picked == null ? null : picked.GetValue(e0, null) as GameObject; if (p0 == null || !p0.activeInHierarchy) { if (NguiPick()) chosen = sure = true; else if (menu && !sleeping) stays = true; /* see below */ else { menu = sleeping = sure = false; return; } } }
            if (sel != null)
            {
                object es = cur == null ? null : cur.GetValue(null, null); GameObject pick = es == null || (es as UnityEngine.Object) == null || picked == null ? null : picked.GetValue(es, null) as GameObject;
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(sel))
                {
                    Behaviour b = (Behaviour)o; RectTransform r = b.transform as RectTransform; if (!Live.Is(b) || r == null || !(bool)can.Invoke(b, none) || !Shown(b)) continue;
                    Canvas c = b.GetComponentInParent<Canvas>(); if (c == null || !c.enabled) continue; if (ray != null && b.GetComponentInParent(ray) == null) continue; Canvas root = c; for (Transform q = c.transform.parent; q != null; q = q.parent) { Canvas k = q.GetComponent<Canvas>(); if (k != null) root = k; }
                    Camera cam = Cam(root, r, main); if (cam == null || !OnScreen(cam, r)) continue;
                    if (cam == overlay || uiCams.Contains(cam)) Flat(cam, r, b); else { Target t; t.r = r; t.cam = cam; world.Add(t); } if (b.gameObject == pick) chosen = true;
                }
            }
            if (sel != null && flat + world.Count < 2 && !Mouse.Locked) Own(overlay, uiCams, main);
            // NGUI menus often switch their buttons' colliders off while a gamepad is in use: still a menu as long as the buttons can be seen
            int asleep = 0; if (ngui != null) foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(ngui)) { Behaviour b = (Behaviour)o; Collider k = b.GetComponent<Collider>(); if (!Live.Is(b) || k == null) continue; if (k.enabled) Flat(uiCams, b); else if (Lit(b, uiCams)) asleep++; } sleeping = flat == 0 && asleep > 1; if (sleeping) flat = asleep;
            Rays(uiCams);
            // while the mouse is locked for looking around, only a selected button counts: some games keep buttons in the HUD
            // A menu stays one when the game locks the mouse in it, as many do the moment a gamepad button is pressed: its buttons are still there, only the pointer would be gone.
            bool m = chosen || (flat + world.Count > 1 && (!Mouse.Locked || stays)); if (m && !said) { said = true; Native.guvr_log("menu found by its buttons: " + flat + " on the panel, " + world.Count + " in the world"); } menu = m; if (!m) sure = false;
        }
    }

    // The cursor API differs between Unity 4 and 5
    static class Mouse
    {
        static bool freed, hooked, told; public static bool Desk;   // our menu is open on the monitor
#if UNITY4
        public static bool Locked { get { return Screen.lockCursor; } }
        public static bool Visible { get { return Screen.showCursor; } }
        static void Lock(bool on) { Screen.lockCursor = on; }
#else
        public static bool Locked { get { return Cursor.lockState == CursorLockMode.Locked; } }
        public static bool Visible { get { return Cursor.visible; } }
        static void Lock(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; }
#endif
        // a locked cursor cannot point at anything
        public static void Free() { if ((freed && hooked) || !Locked) return; if (Native.guvr_cursor_free(1) == 0) Lock(false); else hooked = true; if (!told) Native.guvr_log("mouse unlocked for the pointer"); told = freed = true; }
        static bool toldBack; public static void Restore() { if (!freed) return; freed = false; if (!toldBack) { toldBack = true; Native.guvr_log("mouse given back to the game"); } if (hooked) Native.guvr_cursor_free(0); else if (!Visible) Lock(true); }
    }
}
