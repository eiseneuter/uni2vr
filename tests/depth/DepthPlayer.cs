using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GUVR
{
    static class Native { public static void guvr_log(string msg) { Debug.Log(msg); } }
    static class Cfg { public static bool B(string key, bool value) { return value; } }
    static class Entry { public static bool Dx11 = false; public static object D3D12 = new object(); }
    static class Quality { public static bool OwnPipeline = false; }
    static class Bare
    {
        public static void Render(Camera c) { c.Render(); }
        public static bool SrgbWrite { get { return GL.sRGBWrite; } set { GL.sRGBWrite = value; } }
    }
    static class DepthPlayer
    {
#if UNITY_EDITOR
        // Run only inside a disposable, empty built-in pipeline test project.
        public static void Build()
        {
            if (!UnityEditor.AssetDatabase.IsValidFolder("Assets/Resources"))
                UnityEditor.AssetDatabase.CreateFolder("Assets", "Resources");
            if (!Resources.Load<Material>("DepthTest"))
                UnityEditor.AssetDatabase.CreateAsset(new Material(Shader.Find("Unlit/Texture")), "Assets/Resources/DepthTest.mat");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/DepthTest.unity");
            var report = UnityEditor.BuildPipeline.BuildPlayer(new[] { "Assets/DepthTest.unity" }, "Player/DepthTest.exe",
                UnityEditor.BuildTarget.StandaloneWindows64, UnityEditor.BuildOptions.None);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) UnityEditor.EditorApplication.Exit(1);
        }
#endif
        static void CheckCamera(Texture2D read)
        {
            var camera = new GameObject("Depth test camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.allowHDR = camera.allowMSAA = false;
            camera.renderingPath = RenderingPath.Forward;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 100;
            var quad = new GameObject("Plane at four metres");
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-1, -1, 4), new Vector3(-1, 1, 4), new Vector3(1, 1, 4), new Vector3(1, -1, 4) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            quad.AddComponent<MeshFilter>().sharedMesh = mesh;
            quad.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("DepthTest");
            var rt = new RenderTexture(read.width, read.height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            camera.targetTexture = rt;
            camera.Render();
            Vector4 clip = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * new Vector4(0, 0, -4, 1);
            camera.targetTexture = null;
            Depth12.Witness(13, 0, rt, rt.GetNativeTexturePtr(), rt.GetNativeDepthBufferPtr(), SystemInfo.usesReversedZBuffer);
            RenderTexture.active = Depth12.Stage(13, 0, rt);
            if (!RenderTexture.active) throw new Exception("missing camera depth");
            read.ReadPixels(new Rect(0, 0, read.width, read.height), 0, 0);
            RenderTexture.active = null;
            float z = read.GetPixel(read.width / 2, read.height / 2).r;
            if (!(Mathf.Abs(z - clip.z / clip.w) < .000001f)) throw new Exception("camera depth mismatch " + z);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(quad);
            UnityEngine.Object.Destroy(mesh);
            UnityEngine.Object.Destroy(camera.gameObject);
        }

        [RuntimeInitializeOnLoadMethod]
        static void Run()
        {
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12) throw new Exception("requires D3D12");
                const int w = 127, h = 67;
                Texture2D read = new Texture2D(w, h, TextureFormat.RFloat, false, true);
                for (int eye = 0; eye < 2; ++eye)
                {
                    RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                    rt.Create();
                    RenderTexture.active = rt;
                    float clear = eye == 0 ? .324576f : .218976f;
                    GL.Clear(true, true, Color.black, clear);
                    GL.Viewport(new Rect(0, 0, 63, 33));
                    GL.Clear(true, true, Color.white, 1 - clear);
                    GL.Viewport(new Rect(0, 0, w, h));
                    RenderTexture.active = null;
                    Depth12.Witness(12, eye, rt, rt.GetNativeTexturePtr(), rt.GetNativeDepthBufferPtr(), SystemInfo.usesReversedZBuffer);
                    if (Depth12.Stage(11, eye, rt) != null) throw new Exception("stale token");
                    var result = Depth12.Stage(12, eye, rt);
                    if (!result || RenderTexture.active != null || rt.filterMode != FilterMode.Bilinear) throw new Exception("export failed or state leaked");
                    if (Depth12.Stage(12, eye, rt) != null) throw new Exception("duplicate consumption");
                    RenderTexture.active = result;
                    read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    RenderTexture.active = null;
                    for (int y = 0; y < h; ++y)
                        for (int x = 0; x < w; ++x)
                        {
                            float expected = x < 63 && y < 33 ? 1 - clear : clear;
                            if (SystemInfo.usesReversedZBuffer) expected = 1 - expected;
                            if (!(Mathf.Abs(read.GetPixel(x, y).r - expected) < .000001f)) throw new Exception("raw Z mismatch at " + x + "," + y + " got " + read.GetPixel(x, y).r);
                        }
                    UnityEngine.Object.Destroy(rt);
                }
                CheckCamera(read);
                Depth12.Reset();
                UnityEngine.Object.Destroy(read);
                Debug.Log("PASS D3D12 stereo raw eye depth");
                Application.Quit(0);
            }
            catch (Exception ex) { Debug.LogException(ex); Application.Quit(1); }
        }
    }
}
