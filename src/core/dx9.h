// Games built for Direct3D 9 only. The headset wants Direct3D 11, so GUVR brings a device of its own, and the finished pictures go over in textures both can see. Included by core.cpp.
#include "copy9.h"
static ComPtr<IDirect3DDevice9> g_dev9; static ComPtr<IDirect3DDevice9Ex> g_dev9ex;
struct Over9 { int w = 0, h = 0; ComPtr<IDirect3DTexture9> to; ComPtr<IDirect3DSurface9> surf, mem; ComPtr<ID3D11Texture2D> t; }; static Over9 g_over[5]; static ComPtr<IDirect3DQuery9> g_q9;

static HRESULT Make9(Over9& o, int w, int h) {
    o = Over9(); o.w = w; o.h = h; HRESULT r;
    if (g_dev9ex) {
        HANDLE share = nullptr; if (FAILED(r = g_dev9->CreateTexture(w, h, 1, D3DUSAGE_RENDERTARGET, D3DFMT_A8R8G8B8, D3DPOOL_DEFAULT, &o.to, &share)) || FAILED(r = o.to->GetSurfaceLevel(0, &o.surf)) || FAILED(r = g_dev->OpenSharedResource(share, IID_PPV_ARGS(&o.t)))) { Log("shared picture %dx%d: 0x%08lx", w, h, r); g_dev9ex.Reset(); }
        else return S_OK;
    }
    // plain Direct3D 9 cannot share: the long way round through main memory
    static bool told = false; if (!told) { told = true; Log("pictures go through main memory, that costs speed"); } o = Over9(); o.w = w; o.h = h;
    if (FAILED(r = g_dev9->CreateOffscreenPlainSurface(w, h, D3DFMT_A8R8G8B8, D3DPOOL_SYSTEMMEM, &o.mem, nullptr))) { Log("picture in main memory: 0x%08lx", r); return r; }
    CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_B8G8R8A8_UNORM, w, h, 1, 1, D3D11_BIND_SHADER_RESOURCE); return g_dev->CreateTexture2D(&d, nullptr, &o.t);
}
// All pictures of a frame, on the thread that draws for the game
static void Cross9(uni2vr::Status& status, IDirect3DTexture9* const* in, ComPtr<ID3D11Texture2D>* out) {
    static int frames; static double all, wait; LARGE_INTEGER t0, t1, hz; QueryPerformanceCounter(&t0); struct Clock { LARGE_INTEGER& t0; LARGE_INTEGER t1, hz; ~Clock() { QueryPerformanceCounter(&t1); QueryPerformanceFrequency(&hz); all += (t1.QuadPart - t0.QuadPart) * 1000. / hz.QuadPart; if (++frames == 500 || frames == 5000) { Log("pictures over to Direct3D 11: %.1f ms, of that %.1f ms waiting and fetching", all / (frames == 500 ? 500 : 4500), wait / (frames == 500 ? 500 : 4500)); all = wait = 0; } } } clock{t0};
    Copies9 copies;
    for (int i = 0; i < 5; i++) {
        if (!in[i]) continue;
        D3DSURFACE_DESC d; ComPtr<IDirect3DSurface9> s; HRESULT r;
        if (FAILED(r = in[i]->GetLevelDesc(0, &d)) || FAILED(r = in[i]->GetSurfaceLevel(0, &s))) {
            status.Issue("D3D9 source", r, i); continue;
        }
        Over9& o = g_over[i];
        if ((o.w != (int)d.Width || o.h != (int)d.Height || !o.t) && FAILED(r = Make9(o, d.Width, d.Height))) {
            status.Issue("D3D9 allocation", r, i); continue;
        }
        if (o.surf) {
            r = g_dev9->StretchRect(s.Get(), nullptr, o.surf.Get(), nullptr, D3DTEXF_NONE);
        } else {
            D3DLOCKED_RECT l;
            if ((r = g_dev9->GetRenderTargetData(s.Get(), o.mem.Get())) == S_OK && (r = o.mem->LockRect(&l, nullptr, D3DLOCK_READONLY)) == S_OK) {
                QueryPerformanceCounter(&t1); QueryPerformanceFrequency(&hz); wait += (t1.QuadPart - t0.QuadPart) * 1000. / hz.QuadPart;
                g_ctx->UpdateSubresource(o.t.Get(), 0, nullptr, l.pBits, l.Pitch, 0);
                r = o.mem->UnlockRect();
            }
        }
        copies.Record(status, i, o.surf != nullptr, r);
        static bool told = false;
        if (FAILED(r) && !told) { told = true; Log("picture over to Direct3D 11: 0x%08lx, format %d", r, d.Format); }
    }
    copies.Publish(g_over, out, [&]{ return Wait9(status, g_dev9.Get(), g_q9, GetTickCount64); });
}
// tex: a texture of the game. True when it belongs to Direct3D 9 and a Direct3D 11 device stands ready next to it.
static bool Start9(void* tex, const LUID* gpu) {
    ComPtr<IDirect3DTexture9> t; if (FAILED(((IUnknown*)tex)->QueryInterface(IID_IDirect3DTexture9, (void**)t.GetAddressOf()))) return false; g_dev9.Reset(); g_dev9ex.Reset(); for (auto& o : g_over) o = Over9(); g_q9.Reset(); t->GetDevice(&g_dev9); if (!g_dev9) return false; g_dev9.As(&g_dev9ex);
    if (g_dev && g_vs) return true;
    ComPtr<IDXGIFactory1> f; ComPtr<IDXGIAdapter1> a, use; if (gpu && SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&f)))) for (UINT i = 0; f->EnumAdapters1(i, &a) == S_OK; i++) { DXGI_ADAPTER_DESC1 d; if (SUCCEEDED(a->GetDesc1(&d)) && !memcmp(&d.AdapterLuid, gpu, sizeof(LUID))) use = a; }
    D3D_FEATURE_LEVEL want[] = {D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0}; HRESULT r = D3D11CreateDevice(use.Get(), use ? D3D_DRIVER_TYPE_UNKNOWN : D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT, want, 2, D3D11_SDK_VERSION, &g_dev, nullptr, &g_ctx);
    Log("the game draws with Direct3D 9%s, own Direct3D 11 device: 0x%08lx", g_dev9ex ? "Ex" : "", r); return SUCCEEDED(r);
}
// The game ends: other threads are gone already, and letting go of these now would wait for one of them forever
static void Leave9() { g_dev9.Detach(); g_dev9ex.Detach(); g_q9.Detach(); for (auto& o : g_over) { o.to.Detach(); o.surf.Detach(); o.mem.Detach(); o.t.Detach(); } }
// Unity 4 has no call on its drawing thread. Its Present runs there.
typedef HRESULT(WINAPI* FPres9)(IDirect3DDevice9*, const RECT*, const RECT*, HWND, const RGNDATA*); typedef HRESULT(WINAPI* FPres9x)(IDirect3DDevice9*, const RECT*, const RECT*, HWND, const RGNDATA*, DWORD); typedef HRESULT(WINAPI* FPres9s)(IDirect3DSwapChain9*, const RECT*, const RECT*, HWND, const RGNDATA*, DWORD);
static FPres9 o_p9; static FPres9x o_p9x; static FPres9s o_p9s; static void Pending();
static HRESULT WINAPI h_p9(IDirect3DDevice9* d, const RECT* a, const RECT* b, HWND w, const RGNDATA* r) { Pending(); return o_p9(d, a, b, w, r); }
static HRESULT WINAPI h_p9x(IDirect3DDevice9* d, const RECT* a, const RECT* b, HWND w, const RGNDATA* r, DWORD f) { Pending(); return o_p9x(d, a, b, w, r, f); }
static HRESULT WINAPI h_p9s(IDirect3DSwapChain9* d, const RECT* a, const RECT* b, HWND w, const RGNDATA* r, DWORD f) { Pending(); return o_p9s(d, a, b, w, r, f); }
static bool HookPresent9() {
    auto hook = [](void* f, void* h, void** o) { return MH_CreateHook(f, h, o) == MH_OK && MH_EnableHook(f) == MH_OK; }; void** v = *(void***)g_dev9.Get(); bool ok = hook(v[17], (void*)h_p9, (void**)&o_p9); if (g_dev9ex) hook((*(void***)g_dev9ex.Get())[121], (void*)h_p9x, (void**)&o_p9x);
    ComPtr<IDirect3DSwapChain9> s; if (SUCCEEDED(g_dev9->GetSwapChain(0, &s))) ok |= hook((*(void***)s.Get())[3], (void*)h_p9s, (void**)&o_p9s); Log("Present hook (Direct3D 9): %s", ok ? "ok" : "failed"); return ok;
}

// ---- Plain Direct3D 9 cannot share pictures with the headset's device, only its extended variant ("Ex") can. If GUVR is there before the game creates its device, the game gets that one.
// The difference: "Ex" has no managed memory, where Direct3D keeps a copy of every texture. Those go to the graphics card, textures as writable ones.
static bool g_early9; typedef IDirect3D9*(WINAPI* FMake9)(UINT); typedef HRESULT(WINAPI* FDev9)(IDirect3D9*, UINT, D3DDEVTYPE, HWND, DWORD, D3DPRESENT_PARAMETERS*, IDirect3DDevice9**); static FMake9 o_make9; static FDev9 o_dev9;
typedef HRESULT(WINAPI* FTex9)(IDirect3DDevice9*, UINT, UINT, UINT, DWORD, D3DFORMAT, D3DPOOL, IDirect3DTexture9**, HANDLE*); typedef HRESULT(WINAPI* FVol9)(IDirect3DDevice9*, UINT, UINT, UINT, UINT, DWORD, D3DFORMAT, D3DPOOL, IDirect3DVolumeTexture9**, HANDLE*);
typedef HRESULT(WINAPI* FCub9)(IDirect3DDevice9*, UINT, UINT, DWORD, D3DFORMAT, D3DPOOL, IDirect3DCubeTexture9**, HANDLE*); typedef HRESULT(WINAPI* FVb9)(IDirect3DDevice9*, UINT, DWORD, DWORD, D3DPOOL, IDirect3DVertexBuffer9**, HANDLE*); typedef HRESULT(WINAPI* FIb9)(IDirect3DDevice9*, UINT, DWORD, D3DFORMAT, D3DPOOL, IDirect3DIndexBuffer9**, HANDLE*);
static FTex9 o_tex9; static FVol9 o_vol9; static FCub9 o_cub9; static FVb9 o_vb9; static FIb9 o_ib9; static std::atomic<int> g_bad9;
static HRESULT Bad9(HRESULT r, const char* what, DWORD use, int f) { if (FAILED(r) && g_bad9++ < 8) Log("Direct3D 9Ex: %s refused, 0x%08lx, usage %lx, format %d", what, r, use, f); return r; }
// Each of them takes a block of its own (64 KB), however small it is. Games that lose a tiny texture per picture never noticed it, now they run out of memory: counted here, MemoryGuard cleans up.
static std::atomic<int> g_tiny9; API int guvr_tiny9() { return g_tiny9; }
static HRESULT WINAPI h_tex9(IDirect3DDevice9* d, UINT w, UINT h, UINT l, DWORD u, D3DFORMAT f, D3DPOOL p, IDirect3DTexture9** o, HANDLE* s) { if (p != D3DPOOL_MANAGED) return o_tex9(d, w, h, l, u, f, p, o, s); if (w * h <= 4096) g_tiny9++; return Bad9(o_tex9(d, w, h, l, u | D3DUSAGE_DYNAMIC, f, D3DPOOL_DEFAULT, o, s), "texture", u, f); }
static HRESULT WINAPI h_vol9(IDirect3DDevice9* d, UINT w, UINT h, UINT e, UINT l, DWORD u, D3DFORMAT f, D3DPOOL p, IDirect3DVolumeTexture9** o, HANDLE* s) { if (p != D3DPOOL_MANAGED) return o_vol9(d, w, h, e, l, u, f, p, o, s); return Bad9(o_vol9(d, w, h, e, l, u | D3DUSAGE_DYNAMIC, f, D3DPOOL_DEFAULT, o, s), "volume texture", u, f); }
static HRESULT WINAPI h_cub9(IDirect3DDevice9* d, UINT w, UINT l, DWORD u, D3DFORMAT f, D3DPOOL p, IDirect3DCubeTexture9** o, HANDLE* s) { if (p != D3DPOOL_MANAGED) return o_cub9(d, w, l, u, f, p, o, s); return Bad9(o_cub9(d, w, l, u | D3DUSAGE_DYNAMIC, f, D3DPOOL_DEFAULT, o, s), "cube texture", u, f); }
static HRESULT WINAPI h_vb9(IDirect3DDevice9* d, UINT n, DWORD u, DWORD v, D3DPOOL p, IDirect3DVertexBuffer9** o, HANDLE* s) { if (p != D3DPOOL_MANAGED) return o_vb9(d, n, u, v, p, o, s); return Bad9(o_vb9(d, n, u, v, D3DPOOL_DEFAULT, o, s), "vertex buffer", u, 0); }
static HRESULT WINAPI h_ib9(IDirect3DDevice9* d, UINT n, DWORD u, D3DFORMAT f, D3DPOOL p, IDirect3DIndexBuffer9** o, HANDLE* s) { if (p != D3DPOOL_MANAGED) return o_ib9(d, n, u, f, p, o, s); return Bad9(o_ib9(d, n, u, f, D3DPOOL_DEFAULT, o, s), "index buffer", u, f); }
static HRESULT WINAPI h_dev9(IDirect3D9* q, UINT a, D3DDEVTYPE t, HWND w, DWORD fl, D3DPRESENT_PARAMETERS* pp, IDirect3DDevice9** out) {
    static bool inside; ComPtr<IDirect3D9Ex> x; ComPtr<IDirect3DDevice9Ex> dev; if (inside || !pp || !out || t != D3DDEVTYPE_HAL || FAILED(q->QueryInterface(IID_PPV_ARGS(&x)))) return o_dev9(q, a, t, w, fl, pp, out);
    D3DDISPLAYMODEEX m{sizeof m, pp->BackBufferWidth, pp->BackBufferHeight, pp->FullScreen_RefreshRateInHz, pp->BackBufferFormat, D3DSCANLINEORDERING_PROGRESSIVE}; D3DPRESENT_PARAMETERS keep = *pp; inside = true; HRESULT r = x->CreateDeviceEx(a, t, w, fl, pp, pp->Windowed ? nullptr : &m, &dev); inside = false;
    Log("the game gets a Direct3D 9Ex device: 0x%08lx, %dx%d%s", r, keep.BackBufferWidth, keep.BackBufferHeight, keep.Windowed ? "" : " fullscreen"); if (FAILED(r)) { *pp = keep; return o_dev9(q, a, t, w, fl, pp, out); }
    static bool done; if (!done) { done = true; void** v = *(void***)dev.Get(); auto hook = [&](int i, void* h, void** o) { if (MH_CreateHook(v[i], h, o) != MH_OK || MH_EnableHook(v[i]) != MH_OK) Log("Direct3D 9Ex hook %d failed", i); }; hook(23, (void*)h_tex9, (void**)&o_tex9); hook(24, (void*)h_vol9, (void**)&o_vol9); hook(25, (void*)h_cub9, (void**)&o_cub9); hook(26, (void*)h_vb9, (void**)&o_vb9); hook(27, (void*)h_ib9, (void**)&o_ib9); }
    *out = dev.Detach(); return D3D_OK;
}
static IDirect3D9* WINAPI h_make9(UINT sdk) {
    static auto ex = (HRESULT(WINAPI*)(UINT, IDirect3D9Ex**))GetProcAddress(GetModuleHandleW(L"d3d9.dll"), "Direct3DCreate9Ex"); IDirect3D9Ex* x = nullptr; if (!ex || FAILED(ex(sdk, &x))) return o_make9(sdk);
    static bool done; if (!done) { done = true; void* f = (*(void***)x)[16]; if (MH_CreateHook(f, (void*)h_dev9, (void**)&o_dev9) != MH_OK || MH_EnableHook(f) != MH_OK) { Log("Direct3D 9: no way to the device"); x->Release(); return o_make9(sdk); } } return x;
}
API int guvr_early9() {
    HMODULE m = LoadLibraryW(L"d3d9.dll"); void* f = m ? (void*)GetProcAddress(m, "Direct3DCreate9") : nullptr; if (!f) return 0; MH_Initialize(); g_early9 = MH_CreateHook(f, (void*)h_make9, (void**)&o_make9) == MH_OK && MH_EnableHook(f) == MH_OK; Log("here before the game's graphics: %s", g_early9 ? "ok" : "failed"); return 1;
}
API int guvr_was_early() { return g_early9; }
