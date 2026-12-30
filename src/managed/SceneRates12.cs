#if !IL2CPP && !UNITY4
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace GUVR
{
    // Unity 6000.1+ Mono. Keep the older compile references. The IL2CPP
    // reflection adapter cannot construct these value types and by-ref calls.
    sealed class SceneRates12 : IDisposable, EyeDepth.Scene
    {
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern int guvr_scene_rates12(int token, int eye, int width, int height, int tile,
            uint palette, [Out] byte[] data, int count, int refresh);
        [DllImport("guvr_core", CallingConvention = CallingConvention.Cdecl)]
        static extern void guvr_scene_features12(int ready);

        sealed class Eye : IDisposable
        {
            public RenderTexture image;
            public Texture2D upload;
            public byte[] data;
            public bool uploaded;
            public IDisposable begin;
            public void Dispose()
            {
                if (begin != null) begin.Dispose();
                if (image != null) UnityEngine.Object.Destroy(image);
                if (upload != null) UnityEngine.Object.Destroy(upload);
                begin = null; image = null; upload = null; data = null; uploaded = false;
            }
        }

        readonly Eye[] eyes = { new Eye(), new Eye() };
        readonly Type command;
        readonly ConstructorInfo texture, image, identifier;
        readonly MethodInfo descriptor, load, copy, bind, combine, add, remove, execute, clear;
        readonly PropertyInfo pipeline, bufferCount, format, shading;
        readonly object tex2D, flags, pixelFormat, fragment, replace, before, after;
        readonly int tile;
        readonly uint palette;
        readonly IDisposable end;
        int drawn;
        bool failed;

        static Type Find(string name)
        {
            Type type = Ty.Find("UnityEngine." + name);
            if (type == null) throw new NotSupportedException(name);
            return type;
        }

        static object Get(Type type, string name)
        {
            return type.GetProperty(name).GetValue(null, null);
        }

        public static SceneRates12 TryCreate()
        {
            try { return new SceneRates12(); }
            catch (Exception e) {
                Native.guvr_log("D3D12 scene VRS unavailable: " + e.Message);
                return null;
            }
        }

        SceneRates12()
        {
            Type info = Find("Rendering.ShadingRateInfo");
            pipeline = Find("Rendering.GraphicsSettings").GetProperty("currentRenderPipeline");
            if (pipeline.GetValue(null, null) != null || !(bool)Get(typeof(SystemInfo), "supportsVariableRateShading")
                || !(bool)Get(info, "supportsPerImageTile")) throw new NotSupportedException("Built-in image VRS");
            object copies = Get(typeof(SystemInfo), "copyTextureSupport");
            int required = (int)Enum.Parse(copies.GetType(), "Basic, TextureToRT");
            if ((Convert.ToInt32(copies) & required) != required) throw new NotSupportedException("Texture to RT copy");
            pixelFormat = Get(info, "graphicsFormat");
            object size = Get(info, "imageTileSize");
            tile = (int)size.GetType().GetProperty("x").GetValue(size, null);
            if ((tile != 8 && tile != 16 && tile != 32) || tile != (int)size.GetType().GetProperty("y").GetValue(size, null)
                || pixelFormat.ToString() != "R8_UInt") throw new NotSupportedException("VRS format or tile size");

            Array sizes = (Array)Get(info, "availableFragmentSizes");
            Type rate = Find("Rendering.ShadingRateFragmentSize");
            MethodInfo native = info.GetMethod("QueryNativeValue", new Type[] { rate });
            object full = Ty.Parse(rate, "FragmentSize1x1"), half = Ty.Parse(rate, "FragmentSize2x2");
            object coarse = Ty.Parse(rate, "FragmentSize4x4");
            if (Array.IndexOf(sizes, full) < 0 || Array.IndexOf(sizes, half) < 0) throw new NotSupportedException("VRS 2x2");
            if (Array.IndexOf(sizes, coarse) < 0) coarse = half;
            palette = (uint)(byte)native.Invoke(null, new object[] { full })
                | (uint)(byte)native.Invoke(null, new object[] { half }) << 8
                | (uint)(byte)native.Invoke(null, new object[] { coarse }) << 16;

            Type dim = Find("Rendering.TextureDimension"), creation = Find("Experimental.Rendering.TextureCreationFlags");
            flags = Ty.Parse(creation, "None"); tex2D = Ty.Parse(dim, "Tex2D");
            descriptor = Find("Rendering.ShadingRateImage").GetMethod("GetRenderTextureDescriptor",
                new Type[] { typeof(int), typeof(int), typeof(int), dim });
            image = typeof(RenderTexture).GetConstructor(new Type[] { Find("RenderTextureDescriptor") });
            texture = typeof(Texture2D).GetConstructor(new Type[] { typeof(int), typeof(int), pixelFormat.GetType(), typeof(int), creation });
            format = typeof(Texture).GetProperty("graphicsFormat");
            shading = typeof(RenderTexture).GetProperty("enableShadingRate");
            load = typeof(Texture2D).GetMethod("LoadRawTextureData", new Type[] { typeof(byte[]) });
            copy = typeof(Graphics).GetMethod("CopyTexture", new Type[] { typeof(Texture), typeof(Texture) });

            command = Find("Rendering.CommandBuffer");
            Type target = Find("Rendering.RenderTargetIdentifier"), evt = Find("Rendering.CameraEvent");
            Type stage = Find("Rendering.ShadingRateCombinerStage"), mode = Find("Rendering.ShadingRateCombiner");
            identifier = target.GetConstructor(new Type[] { typeof(Texture) });
            bind = command.GetMethod("SetShadingRateImage", new Type[] { target.MakeByRefType() });
            combine = command.GetMethod("SetShadingRateCombiner", new Type[] { stage, mode });
            fragment = Ty.Parse(stage, "Fragment"); replace = Ty.Parse(mode, "Override");
            before = Ty.Parse(evt, "BeforeForwardOpaque"); after = Ty.Parse(evt, "AfterForwardOpaque");
            add = typeof(Camera).GetMethod("AddCommandBuffer", new Type[] { evt, command });
            remove = typeof(Camera).GetMethod("RemoveCommandBuffer", new Type[] { evt, command });
            clear = command.GetMethod("Clear", Type.EmptyTypes);
            bufferCount = typeof(Camera).GetProperty("commandBufferCount");
            execute = typeof(Graphics).GetMethod("ExecuteCommandBuffer", new Type[] { command });
            if (descriptor == null || image == null || texture == null || format == null || shading == null ||
                load == null || copy == null || identifier == null || bind == null || combine == null ||
                add == null || remove == null || bufferCount == null || execute == null || clear == null)
                throw new NotSupportedException("stripped VRS API");
            // Restore just the two states changed below. A null texture is
            // Unity's invalid RenderTargetIdentifier (no shading rate image).
            end = Commands(null, Ty.Parse(mode, "Keep"));
        }

        IDisposable Commands(RenderTexture target, object combiner)
        {
            IDisposable buffer = (IDisposable)Activator.CreateInstance(command);
            try {
                object id = identifier.Invoke(new object[] { target });
                bind.Invoke(buffer, new object[] { id });
                combine.Invoke(buffer, new object[] { fragment, combiner });
                return buffer;
            } catch { buffer.Dispose(); throw; }
        }

        bool Prepare(Camera camera, RenderTexture to, int token, int index)
        {
            if (failed || pipeline.GetValue(null, null) != null || Bare.ActualPath(camera) != RenderingPath.Forward ||
                (int)bufferCount.GetValue(camera, null) != 0 || camera.targetTexture != to || to.antiAliasing != 1 ||
                to.width < 64 || to.height < 64 || to.width > 16384 || to.height > 16384) return false;
            Eye e = eyes[index];
            int w = (to.width + tile - 1) / tile, h = (to.height + tile - 1) / tile;
            bool refresh = e.image == null || !e.image.IsCreated() || e.image.width != w || e.image.height != h;
            if (refresh) {
                e.Dispose();
                // GetRenderTextureDescriptor expects tile counts, not pixel counts.
                object desc = descriptor.Invoke(null, new object[] { w, h, 1, tex2D });
                e.image = (RenderTexture)image.Invoke(new object[] { desc });
                e.image.hideFlags = HideFlags.HideAndDontSave;
                e.image.Create();
                e.upload = (Texture2D)texture.Invoke(new object[] { w, h, pixelFormat, 1, flags });
                e.upload.hideFlags = HideFlags.HideAndDontSave;
                if (!e.image.IsCreated() || !(bool)shading.GetValue(e.image, null) ||
                    !pixelFormat.Equals(format.GetValue(e.image, null)) || !pixelFormat.Equals(format.GetValue(e.upload, null)) ||
                    e.image.width != w || e.image.height != h) throw new NotSupportedException("VRS texture allocation");
                e.data = new byte[w * h];
                e.begin = Commands(e.image, replace);
            }
            int result = guvr_scene_rates12(token, index, to.width, to.height, tile, palette, e.data, e.data.Length, e.uploaded ? 0 : 1);
            if (result == 0) return false;
            if (result == 2) {
                load.Invoke(e.upload, new object[] { e.data });
                e.upload.Apply(false, false);
                copy.Invoke(null, new object[] { e.upload, e.image });
                e.uploaded = true;
            }
            return true;
        }

        void Disable(Exception error)
        {
            if (!failed) Native.guvr_log("D3D12 scene VRS disabled: " + error.Message);
            failed = true;
        }

        Camera armedCamera;
        public int Owned(Camera camera) { return camera == armedCamera ? 2 : 0; }
        public void Render(Camera camera, RenderTexture to, int token, int index)
        {
            bool installing = false, armed = false;
            try {
                if (Prepare(camera, to, token, index)) {
                    // Install the restore first. An incomplete bracket never draws.
                    installing = true;
                    add.Invoke(camera, new object[] { after, end });
                    add.Invoke(camera, new object[] { before, eyes[index].begin });
                    armed = true;
                }
            } catch (Exception error) { Disable(error); }
            if (!armed) {
                if (installing) Detach(camera, index);
                Bare.Render(camera);
                return;
            }
            try {
                armedCamera = camera;
                Bare.Render(camera);
                drawn |= 1 << index;
            } finally {
                armedCamera = null;
                Detach(camera, index);
                // A camera can abort before AfterForwardOpaque.
                try { execute.Invoke(null, new object[] { end }); }
                catch (Exception error) { Disable(error); }
            }
        }

        void Detach(Camera camera, int index)
        {
            try {
                if (eyes[index].begin != null) remove.Invoke(camera, new object[] { before, eyes[index].begin });
            } catch (Exception error) {
                Disable(error);
                // If removal failed, leave the restore installed and neutralize
                // the setup commands before any later render of this camera.
                try { clear.Invoke(eyes[index].begin, null); } catch (Exception) {}
                return;
            }
            try { remove.Invoke(camera, new object[] { after, end }); }
            catch (Exception error) { Disable(error); }
        }

        public void FinishPair()
        {
            guvr_scene_features12(!failed && drawn == 3 ? 1 : 0);
            drawn = 0;
        }

        public void Dispose()
        {
            guvr_scene_features12(0);
            foreach (Eye eye in eyes) eye.Dispose();
            end.Dispose();
        }
    }
}
#endif
