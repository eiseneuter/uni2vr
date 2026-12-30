// Public API stand-ins for an offline scheduling test. No Unity or GPU required.
using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace UnityEngine.Experimental.Rendering {
    public enum TextureCreationFlags { None }
    public enum GraphicsFormat { R8_UInt }
}
namespace UnityEngine.Rendering {
    public enum TextureDimension { Tex2D }
    public enum CameraEvent { BeforeForwardOpaque, AfterForwardOpaque }
    public enum ShadingRateCombinerStage { Fragment }
    public enum ShadingRateCombiner { Keep, Override }
    public enum ShadingRateFragmentSize { FragmentSize1x1, FragmentSize2x2, FragmentSize4x4 }
    public static class GraphicsSettings { public static object currentRenderPipeline { get; set; } }
    public static class ShadingRateInfo {
        public static bool supportsPerImageTile { get; set; } = true;
        public static GraphicsFormat graphicsFormat => GraphicsFormat.R8_UInt;
        public static Size imageTileSize => new Size();
        public static ShadingRateFragmentSize[] availableFragmentSizes => new[] { ShadingRateFragmentSize.FragmentSize1x1, ShadingRateFragmentSize.FragmentSize2x2 };
        public static byte QueryNativeValue(ShadingRateFragmentSize rate) => (byte)((int)rate*5);
    }
    public struct Size { public int x => 16; public int y => 16; }
    public static class ShadingRateImage {
        public static RenderTextureDescriptor GetRenderTextureDescriptor(int w, int h, int d, TextureDimension dim)
            => new RenderTextureDescriptor { width = w, height = h };
    }
    public struct RenderTargetIdentifier {
        public Texture texture;
        public RenderTargetIdentifier(Texture value) { texture = value; }
    }
    public class CommandBuffer : IDisposable {
        public Texture image;
        public ShadingRateCombiner combiner;
        public void SetShadingRateImage(in RenderTargetIdentifier id) { image = id.texture; }
        public void SetShadingRateCombiner(ShadingRateCombinerStage stage, ShadingRateCombiner mode) { combiner = mode; }
        public void Clear() { image = null; combiner = ShadingRateCombiner.Keep; }
        public void Dispose() { Clear(); }
    }
}
namespace UnityEngine {
    public enum RenderingPath { Forward, DeferredShading }
    public enum HideFlags { HideAndDontSave }
    [Flags] public enum Support { Basic = 1, TextureToRT = 2 }
    public static class SystemInfo {
        public static bool supportsVariableRateShading => true;
        public static Support copyTextureSupport => Support.Basic | Support.TextureToRT;
    }
    public class Object { public static void Destroy(Object target) {} }
    public class Texture : Object {
        public HideFlags hideFlags;
        public int width, height;
        public byte rate;
        public GraphicsFormat graphicsFormat => GraphicsFormat.R8_UInt;
    }
    public class Texture2D : Texture {
        public Texture2D(int w, int h, GraphicsFormat f, int m, TextureCreationFlags flags) { width = w; height = h; }
        public void LoadRawTextureData(byte[] data) { rate = data[0]; }
        public void Apply(bool mips, bool discard) {}
    }
    public struct RenderTextureDescriptor { public int width, height; }
    public class RenderTexture : Texture {
        public int antiAliasing = 1;
        public bool enableShadingRate => true;
        public RenderTexture(RenderTextureDescriptor desc) { width = desc.width; height = desc.height; }
        public void Create() {}
        public bool IsCreated() => true;
    }
    public static class Graphics {
        public static int copies;
        public static Texture bound;
        public static void CopyTexture(Texture src, Texture dst) { ++copies; dst.rate = src.rate; }
        public static void ExecuteCommandBuffer(CommandBuffer buffer) {
            if ((buffer.image != null) != (buffer.combiner == ShadingRateCombiner.Override)) throw new Exception("invalid state");
            bound = buffer.image;
        }
    }
    public class Camera {
        public RenderTexture targetTexture;
        public CommandBuffer before, after;
        public bool abort, reject;
        public RenderingPath path;
        public int commandBufferCount => (before != null ? 1 : 0) + (after != null ? 1 : 0);
        public void AddCommandBuffer(CameraEvent evt, CommandBuffer command) {
            if (evt == CameraEvent.AfterForwardOpaque) after = command;
            else if (reject || after == null) throw new Exception("begin rejected");
            else before = command;
        }
        public void RemoveCommandBuffer(CameraEvent evt, CommandBuffer command) {
            if (before == command) before = null;
            if (after == command) after = null;
        }
    }
}
namespace GUVR {
    class EyeDepth {
        public interface Scene {
            void Render(UnityEngine.Camera camera, UnityEngine.RenderTexture to, int token, int index);
            int Owned(UnityEngine.Camera camera);
        }
    }
    static class Native { public static void guvr_log(string message) { Console.WriteLine(message); } }
    static class Bare {
        public static RenderingPath ActualPath(Camera camera) => camera.path;
        public static int draws, rate;
        public static void Render(Camera camera) {
            if (camera.before != null) Graphics.ExecuteCommandBuffer(camera.before);
            ++draws;
            rate = Graphics.bound == null ? -1 : Graphics.bound.rate;
            if (camera.abort) throw new OperationCanceledException();
            if (camera.after != null) Graphics.ExecuteCommandBuffer(camera.after);
            if (Graphics.bound != null) throw new Exception("overlay shaded");
        }
    }
    static class Scope {
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)] static extern int features();
        static void Check(bool ok) { if (!ok) throw new Exception("scope contract"); }
        public static void Main() {
            ShadingRateInfo.supportsPerImageTile = false;
            Check(SceneRates12.TryCreate() == null);
            ShadingRateInfo.supportsPerImageTile = true;
            var target = new RenderTexture(new RenderTextureDescriptor { width = 321, height = 257 });
            var camera = new Camera { targetTexture = target };
            using (var scope = SceneRates12.TryCreate()) {
                Check(scope != null);
                Action<int,int,int> draw = (id, eye, rate) => {
                    int before = Bare.draws;
                    try { scope.Render(camera, target, id, eye); }
                    catch (OperationCanceledException) { Check(camera.abort); }
                    Check(camera.commandBufferCount == 0 && Graphics.bound == null && Bare.draws == before+1 && Bare.rate == rate);
                };
                draw(299, 0, -1);
                draw(300, 0, 0); draw(300, 1, 5); scope.FinishPair();
                Check(features() == 1 && Graphics.copies == 2);
                draw(300, 1, 5); Check(Graphics.copies == 2);
                camera.abort = true; draw(300, 0, 0); camera.abort = false;
                scope.FinishPair(); Check(features() == 0);
                camera.path = RenderingPath.DeferredShading; draw(300, 0, -1);
                camera.path = RenderingPath.Forward; target.antiAliasing = 2; draw(300, 0, -1);
                target.antiAliasing = 1; GraphicsSettings.currentRenderPipeline = new object(); draw(300, 0, -1);
                GraphicsSettings.currentRenderPipeline = null; camera.reject = true; draw(300, 0, -1);
                camera.reject = false; draw(300, 0, -1);
            }
            Check(features() == 0);
            Console.WriteLine("D3D12 scene VRS command scope passed.");
        }
    }
}
