// Unity's own functions, without Unity's C# in front of them. Games that strip their code keep the native part of Unity complete, but drop the C# wrappers they do not use
// themselves (Golden Light: Camera.Render, Graphics.Blit, GL.IssuePluginEvent ...). Mono finds a native function by the name of class and method alone, so these
// declarations reach the same functions. GUVR uses them only when Unity's C# is missing. Names and parameters as in Unity 2019 to 2022.
// Objects go in as object: Unity reads the native object behind them itself. This assembly references nothing but mscorlib.
using System;
using System.Runtime.CompilerServices;

namespace UnityEngine
{
    public static class Camera
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Render(object self);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void ResetAspect(object self);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int get_actualRenderingPath(object self);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern bool get_useOcclusionCulling(object self);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_useOcclusionCulling(object self, bool on);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int GetAllCamerasCount();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int GetAllCamerasImpl(object cameras);
    }
    public static class Graphics
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Blit2(object source, object dest);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Blit4_Injected(object source, object dest, ref Pair scale, ref Pair offset);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Internal_BlitMaterial5(object source, object dest, object mat, int pass, bool setRT);
    }
    public struct Pair { public float x, y; }
    public static class GL
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void GLIssuePluginEvent(IntPtr callback, int id);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void Vertex3(float x, float y, float z);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern bool get_sRGBWrite();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_sRGBWrite(bool on);
    }
    public static class GUI
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_depth(int d);
    }
    public static class QualitySettings
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int get_anisotropicFiltering();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_anisotropicFiltering(int v);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern float get_lodBias();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_lodBias(float v);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int get_shadowProjection();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_shadowProjection(int v);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int get_vSyncCount();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_vSyncCount(int v);
    }
    public static class Application
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern int get_targetFrameRate();
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern void set_targetFrameRate(int v);
    }
    public static class Input
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern bool get_anyKeyDown();
    }
    public static class Renderer
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern bool get_isVisible(object self);
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern object GetSharedMaterialArray(object self);
    }
    public static class GameObject
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern string get_tag(object self);
    }
    public static class ImageConversion
    {
        [MethodImpl(MethodImplOptions.InternalCall)] public static extern byte[] EncodeToPNG(object tex);
    }
}
