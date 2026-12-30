using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using GUVR;
using UnityEngine;

public sealed unsafe class AbiTests : MarshalByRefObject
{
    const string Fixture = "GameAssembly";
    const CallingConvention Cd = CallingConvention.Cdecl;
    [DllImport(Fixture, CallingConvention = Cd)] static extern void fixture_fault(int fault);
    [DllImport(Fixture, CallingConvention = Cd)] static extern int fixture_invokes();
    [DllImport(Fixture, CallingConvention = Cd)] static extern int fixture_handles();
    [DllImport(Fixture, CallingConvention = Cd)] static extern IntPtr fixture_array();
    [DllImport(Fixture, CallingConvention = Cd)] static extern void fixture_register(Host.Moment end, Host.OfCamera camera);
    [DllImport(Fixture, CallingConvention = Cd)] static extern int fixture_frame();

    [DllImport(Fixture, CallingConvention = Cd)] static extern IntPtr fixture_methods([Out] IntPtr[] methods);
    [DllImport(Fixture, CallingConvention = Cd)] static extern int fixture_step(int quit);

    static void FrameHost(Camera camera)
    {
        var methods = new IntPtr[6];
        IntPtr enumerator = fixture_methods(methods);
        int frames = 0, layouts = 0, cameras = 0, leaves = 0;
        bool valid = true, inside = false;
        Host.Moment end = () =>
        {
            inside = true;
            if (++frames == 64) fixture_step(1); // nested shutdown during a managed callback
            inside = false;
        };
        Host.Moment layout = () => ++layouts;
        Host.OfCamera on = (c,r) => { valid &= c == camera.ptr && r == (cameras++ & 1); };
        Host.Moment leave = () => { valid &= !inside; ++leaves; };

        IntPtr[] bad = (IntPtr[])methods.Clone();
        bad[2] = bad[1];
        Check(Host.guvr_il2cpp_hooks32(bad, enumerator, end, layout, on, leave) == 0, "aliased targets");
        Check(Host.guvr_il2cpp_hooks32(methods, enumerator, end, layout, on, leave) == 1, "Win32 hook installation");
        Check(Host.guvr_il2cpp_started32() == 0 && fixture_step(0) == 15 && Host.guvr_il2cpp_started32() == 1, "first wait");
        Check(frames == 0 && layouts == 1 && cameras == 2, "first frame and forced layout");
        var worker = new System.Threading.Thread(() => fixture_step(0));
        worker.Start();
        worker.Join();
        GC.Collect();
        for (int i = 0; i < 63; ++i) Check(fixture_step(0) == 15, "Win32 dispatch");
        Check(frames == 63 && layouts == 64 && cameras == 128 && leaves == 0, "owner-thread callbacks only");
        Check(fixture_step(0) == 31 && fixture_step(0) == 31 && fixture_step(1) == 31, "original methods after stop");
        Check(Host.guvr_il2cpp_started32() == 0 && valid && frames == 64 && layouts == 64 && cameras == 128 && leaves == 1, "drained shutdown");
        GC.KeepAlive(end); GC.KeepAlive(layout); GC.KeepAlive(on); GC.KeepAlive(leave);
    }

    static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception(what);
    }

    static void Reject(Action call, Fn fn, string what)
    {
        try { call(); }
        catch (GameException)
        {
            Check(!fn.Ok && !fn.Managed, what + " still available");
            try { call(); }
            catch (MissingMethodException) { return; }
        }
        throw new Exception("expected rejection of " + what);
    }

    static void Failures(Camera camera)
    {
        int calls = fixture_invokes();
        Check(!new Fn("Camera", "Unknown", 0, "!get_main").Ok, "icall fallback");
        Check(!new Fn("Camera", "get_main", 1).Ok, "arity");
        foreach (int i in new[] { 1, 2, 3, 4, 8 })
        {
            fixture_fault(i);
            Check(!new Fn("Camera","set_fieldOfView",1).Ok, "metadata fault " + i);
        }
        fixture_fault(0);
        Fn set = new Fn("Camera","set_fieldOfView",1);
        Reject(() => set.V(camera, A.I(42)), set, "int as float");
        Fn get = new Fn("Camera","get_fieldOfView",0);
        Reject(() => get.I(camera), get, "float as int");
        Fn sparse = new Fn("Camera","get_fieldOfView",0);
        Reject(() => sparse.F(camera, b: A.I(42)), sparse, "argument gap");
        Fn text = new Fn("Camera","get_main",0);
        Reject(() => text.Text(), text, "camera as text");
        Fn obj = new Fn("Camera","set_targetTexture",1);
        Reject(() => obj.V(camera, A.O(camera)), obj, "wrong reference");
        Fn rot = new Fn("Transform","get_rotation",0);
        Transform tr = camera.transform;
        Reject(() => rot.S<Vector4>(tr), rot, "same-size wrong struct");
        Check(fixture_invokes() == calls + 1, "bad calls reached runtime_invoke");

        for (int i = 5; i <= 7; ++i)
        {
            fixture_fault(i);
            Fn bad = new Fn("Camera","get_projectionMatrix",0);
            Reject(() => bad.S<Matrix4x4>(camera), bad, "invocation fault " + i);
        }
        fixture_fault(0);
        Check(camera.fieldOfView == 67.25f, "other capabilities after failure");

        IntPtr z = IntPtr.Zero;
        Check(Host.guvr_il2cpp_hooks(z,z,z,z,z,z,null,null,null,z,null) == 0, "x86 hooks");
        try { Il.Raw(z, null, 0, false); }
        catch (GameException) { return; }
        throw new Exception("raw call allowed");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static void RoundTrip()
    {
        if (IntPtr.Size == 4) Check(Boot.Start("") == 2, "premature startup while engine is loading");
        Check(sizeof(Vector3) == 12 && sizeof(Quaternion) == 16 && sizeof(Matrix4x4) == 64, "managed layout");
        Camera camera = Camera.main;
        Check(camera && camera.ptr != IntPtr.Zero, "camera header");
        Camera[] cameras = Wrap.List<Camera>(fixture_array());
        Check(cameras.Length == 1 && cameras[0] == camera, "array head and reference stride");
        camera.fieldOfView = 67.25f;
        camera.orthographic = true;
        camera.cullingMask = unchecked((int)0xFF015533);
        Check(camera.fieldOfView == 67.25f && camera.orthographic && camera.cullingMask == unchecked((int)0xFF015533), "scalars");
        camera.orthographic = false;
        Check(!camera.orthographic, "bool width");
        Matrix4x4 matrix = Matrix4x4.zero;
        for (int i = 0; i < 16; ++i) matrix[i] = i - 5.5f;
        camera.projectionMatrix = matrix;
        Matrix4x4 projection = camera.projectionMatrix;
        for (int i = 0; i < 16; ++i) Check(projection[i] == matrix[i], "matrix element " + i);

        Transform tr = camera.transform;
        tr.position = new Vector3(-1.5f,2,3.25f);
        tr.rotation = new Quaternion(.5f,-.5f,.5f,-.5f);
        Vector3 p = tr.position;
        Quaternion q = tr.rotation;
        Check(p.x == -1.5f && p.y == 2 && p.z == 3.25f, "position");
        Check(q.x == .5f && q.y == -.5f && q.z == .5f && q.w == -.5f, "rotation");

        RenderTexture texture = camera.targetTexture;
        camera.targetTexture = null;
        Check(camera.targetTexture == null, "null texture");
        camera.targetTexture = texture;
        IntPtr expected = IntPtr.Size == 4 ? new IntPtr(unchecked((int)0xF1234567)) : new IntPtr(unchecked((long)0xFEDCBA9876543210UL));
        Check(camera.targetTexture == texture && texture.GetNativeTexturePtr() == expected, "texture pointer");

        int events = 0, frames = 0;
        bool valid = true;
        Host.Moment end = () => { ++frames; };
        Host.OfCamera on = (c,r) => { valid &= c == camera.ptr && r == (events++ & 1); };
        fixture_register(end, on);
        try
        {
            GC.Collect();
            for (int i = 0; i < 1024; ++i) Check(fixture_frame() == 1, "callback dispatch");
            Check(valid && frames == 1024 && events == 2048, "callback arguments");
        }
        finally
        {
            fixture_register(null, null);
            GC.KeepAlive(end);
            GC.KeepAlive(on);
        }
        if (IntPtr.Size == 4) { Failures(camera); FrameHost(camera); }
    }

    public void Run()
    {
        RoundTrip();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Il.Sweep();
        Check(fixture_handles() == 0, "outstanding handles");
    }

    public static int Main(string[] args)
    {
        try { TestDomain(args); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    static void TestDomain(string[] args)
    {
        Check(IntPtr.Size == int.Parse(args[0]), "wrong test architecture");
        Check(fixture_frame() == 0, "initial state");
        AppDomain domain = AppDomain.CreateDomain("Synthetic IL2CPP");
        try
        {
            Type t = typeof(AbiTests);
            ((AbiTests)domain.CreateInstanceAndUnwrap(t.Assembly.FullName, t.FullName)).Run();
        }
        finally { AppDomain.Unload(domain); }
        Check(fixture_frame() == 0 && fixture_handles() == 0, "fixture teardown");
        Console.WriteLine("PASS - {0}-bit IL2CPP synthetic ABI and AppDomain teardown", IntPtr.Size * 8);
    }
}
