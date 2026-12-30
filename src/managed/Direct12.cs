using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    // Keep the Unity 4/5 compile references. Ty resolves public APIs in the actual player
    // on both Mono and IL2CPP. A stripped API disables this route before borrowing images.
    sealed class Direct12
    {
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr guvr_surface12(int token, int index, int width, int height);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern void guvr_layers12(int token, int mask, int menu, float[] quads, float[] more, IntPtr left, IntPtr right);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        public static extern void guvr_submit12(int token, int complete);

        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern int guvr_mirror_ready12(int token);
        readonly MethodInfo external, copy, createFence;
        readonly PropertyInfo passed;
        readonly object[] fenceArgs;
        readonly object rgba;
        object rfloat;
        bool depthWarning;
        // Eye and panel pairs each share a resolve surface. Their resolutions differ.
        readonly Texture2D[] targets = new Texture2D[6];
        readonly IntPtr[] pointers = new IntPtr[6];
        readonly RenderTexture[] stages = new RenderTexture[2];
        object fence;
        int pending, started;
        bool panelWarning, mirrorWarning;
        Texture2D mirror;

        static Type Require(string name)
        {
            Type t = Ty.Find("UnityEngine." + name);
            if (t == null) throw new NotSupportedException(name);
            return t;
        }

        public Direct12()
        {
            Type graphics = Require("Graphics"), texture = Require("Texture"), format = Require("TextureFormat");
            Type kind = Require("Rendering.GraphicsFenceType"), flags = Require("Rendering.SynchronisationStageFlags");
            PropertyInfo support = Require("SystemInfo").GetProperty("supportsGraphicsFence");
            PropertyInfo copies = Require("SystemInfo").GetProperty("copyTextureSupport");
            if (support == null || !(bool)support.GetValue(null, null) || copies == null ||
                (Convert.ToInt32(copies.GetValue(null, null)) & Convert.ToInt32(Ty.Parse(copies.PropertyType, "RTToTexture"))) == 0)
                throw new NotSupportedException("Graphics fences or GPU RenderTexture copies unavailable");
            external = Require("Texture2D").GetMethod("CreateExternalTexture",
                new Type[] { typeof(int), typeof(int), format, typeof(bool), typeof(bool), typeof(IntPtr) });
            copy = graphics.GetMethod("CopyTexture", new Type[] { texture, texture });
            createFence = graphics.GetMethod("CreateGraphicsFence", new Type[] { kind, flags });
            passed = Require("Rendering.GraphicsFence").GetProperty("passed");
            if (external == null || copy == null || createFence == null || passed == null)
                throw new NotSupportedException("Unity external texture, copy or fence API stripped");
            fenceArgs = new object[] { Ty.Parse(kind, "AsyncQueueSynchronisation"), Ty.Parse(flags, "AllGPUOperations") };
            rgba = Ty.Parse(format, "RGBA32");
        }

        public void Reset()
        {
            Depth12.Reset();
            if (mirror != null) UnityEngine.Object.Destroy(mirror);
            mirror = null;
            for (int i = 0; i < targets.Length; ++i) {
                if (targets[i] != null) UnityEngine.Object.Destroy(targets[i]);
                targets[i] = null;
                pointers[i] = IntPtr.Zero;
            }
            for (int i = 0; i < stages.Length; ++i) {
                if (stages[i] == null) continue;
                stages[i].Release();
                UnityEngine.Object.Destroy(stages[i]);
                stages[i] = null;
            }
        }

        void Transfer(int token, int index, RenderTexture source)
        {
            int w = source.width, h = source.height;
            IntPtr address = guvr_surface12(token, index, w, h);
            if (address == IntPtr.Zero) throw new InvalidOperationException("D3D12 surface " + index);
            if (targets[index] == null || pointers[index] != address ||
                    targets[index].width != w || targets[index].height != h) {
                if (targets[index] != null) UnityEngine.Object.Destroy(targets[index]);
                targets[index] = null;
                if (index >= 4 && rfloat == null) rfloat = Ty.Parse(Require("TextureFormat"), "RFloat");
                Texture2D texture = (Texture2D)external.Invoke(null, new object[] { w, h, index >= 4 ? rfloat : rgba, false, index >= 4, address });
                if (texture == null || texture.GetNativeTexturePtr() != address) {
                    if (texture != null) UnityEngine.Object.Destroy(texture);
                    throw new InvalidOperationException("D3D12 external texture identity");
                }
                targets[index] = texture;
                pointers[index] = address;
                texture.hideFlags = HideFlags.HideAndDontSave;
            }
            if (index >= 4) {
                copy.Invoke(null, new object[] { source, targets[index] });
                return;
            }
            int pair = index / 2;
            RenderTexture stage = stages[pair];
            if (stage == null || stage.width != w || stage.height != h) {
                if (stage != null) { stage.Release(); UnityEngine.Object.Destroy(stage); }
                stage = stages[pair] = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                stage.hideFlags = HideFlags.HideAndDontSave;
            }
            if (!stage.IsCreated()) stage.Create();
            if (!stage.IsCreated()) throw new InvalidOperationException("D3D12 staging render texture");
            // Resolve only. The compositor owns scaling, projection and the single Y flip.
            Bare.Blit(source, stage);
            RenderTexture.active = null;
            copy.Invoke(null, new object[] { stage, targets[index] });
        }

        // Unity reads the last completed mirror before its next producer
        // fence. The compositor may overwrite it only after that fence.
        public bool ReadMirror(int token, RenderTexture to)
        {
            try {
                int w = to.width, h = to.height;
                IntPtr address = guvr_surface12(token, 6, w, h);
                if (address == IntPtr.Zero) return false;
                if (mirror == null || mirror.GetNativeTexturePtr() != address) {
                    if (mirror != null) UnityEngine.Object.Destroy(mirror);
                    mirror = (Texture2D)external.Invoke(null, new object[] { w, h, rgba, false, false, address });
                    if (mirror == null || mirror.GetNativeTexturePtr() != address) return false;
                    mirror.hideFlags = HideFlags.HideAndDontSave;
                }
                if (guvr_mirror_ready12(token) == 0) return false;
                bool srgb = Bare.SrgbWrite;
                try {
                    Bare.SrgbWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                    Bare.Blit(mirror, to);
                    return true;
                } finally { Bare.SrgbWrite = srgb; RenderTexture.active = null; }
            } catch (Exception e) {
                if (!mirrorWarning) Native.guvr_log("D3D12 mirror unavailable: " + e.Message);
                mirrorWarning = true;
                return false;
            }
        }

        public void Copy(int token, RenderTexture[] eyes, RenderTexture black, RenderTexture white,
                         bool menu, float[] quads, float[] more)
        {
            if (eyes == null) { guvr_submit12(token, 0); return; }
            try {
                bool srgb = Bare.SrgbWrite;
                try {
                    Bare.SrgbWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                    Transfer(token, 0, eyes[0]);
                    Transfer(token, 1, eyes[1]);
                    int mask = 3;
                    if (black != null && white != null) {
                        try {
                            Transfer(token, 2, black);
                            Transfer(token, 3, white);
                            mask |= 12;
                        } catch (Exception e) {
                            if (!panelWarning) Native.guvr_log("D3D12 HUD unavailable: " + e.Message);
                            panelWarning = true;
                        }
                    }
                    IntPtr left = IntPtr.Zero, right = IntPtr.Zero;
                    try {
                        for (int i = 0; i < 2; ++i) {
                            RenderTexture z = Depth12.Stage(token, i, eyes[i]);
                            if (z == null) break;
                            Transfer(token, 4 + i, z);
                            if (i == 1) {
                                left = eyes[0].GetNativeTexturePtr();
                                right = eyes[1].GetNativeTexturePtr();
                                mask |= 48;
                            }
                        }
                    } catch (Exception e) {
                        if (!depthWarning) Native.guvr_log("D3D12 depth unavailable: " + e.Message);
                        depthWarning = true;
                    }
                    guvr_layers12(token, mask, menu ? 1 : 0, quads, more, left, right);
                    fence = createFence.Invoke(null, fenceArgs);
                    pending = token;
                    started = Environment.TickCount;
                } finally { Bare.SrgbWrite = srgb; RenderTexture.active = null; }
            } catch (Exception e) { Fail(token, e); }
        }

        // Poll at the next end of frame, never spin on a command the render thread
        // may still be recording. No second prediction until the same ticket ends.
        public bool Finish()
        {
            if (pending == 0) return true;
            int token = pending;
            try {
                if (!(bool)passed.GetValue(fence, null)) {
                    if (unchecked(Environment.TickCount - started) < 2000) return false;
                    throw new TimeoutException("D3D12 Unity fence");
                }
                pending = 0;
                fence = null;
                guvr_submit12(token, 1);
                return true;
            } catch (Exception e) { Fail(token, e); return false; }
        }

        void Fail(int token, Exception e)
        {
            Native.guvr_log("D3D12 handoff failed: " + e);
            pending = 0;
            guvr_submit12(token, -1);
        }
    }
}
