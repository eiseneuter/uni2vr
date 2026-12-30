// GUVR core: XR sessions, poses and D3D11/D3D12 submission. Knows nothing about Unity itself.
#include <windows.h>
#include <dxgi1_4.h>
#include <d3d11_1.h>
#include <dxgi.h>
#include <d3dcompiler.h>
#include <psapi.h>
#include <stdio.h>
#include <math.h>
#include <vector>
#include <string>
#include <atomic>
#include <memory>
#include <thread>
#include <wrl/client.h>
#define XR_USE_PLATFORM_WIN32
#include "d3d12_graphics.h"
#define XR_USE_GRAPHICS_API_D3D12
#define XR_USE_GRAPHICS_API_D3D11
#include <openxr/openxr.h>
#include <openxr/openxr_platform.h>
#include "frame.h"
#include "xr_foveation.h"
#include "depth_d3d11.h"
#include "spacewarp_d3d11.h"
#include "scene_rates12.h"
#include "../shared/ipc.h"
#include "../../third_party/minhook/include/MinHook.h"
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)

extern BYTE g_rumble[2]; static std::wstring g_dir, g_log; static GuvrShared* g_shm; static CRITICAL_SECTION g_logCs;
void Log(const char* fmt, ...) {
    char b[2048]; va_list a; va_start(a, fmt); _vsnprintf_s(b, _TRUNCATE, fmt, a); va_end(a);
    EnterCriticalSection(&g_logCs);
    static int lost, why; FILE* f = _wfsopen(g_log.c_str(), L"a", _SH_DENYNO); if (!f) { ++lost; why = (int)GetLastError(); }   // _wfopen_s refuses while anybody else has the log open
    if (f) { SYSTEMTIME t; GetLocalTime(&t); if (lost) { fprintf(f, "(%d lines lost, error %d)\n", lost, why); lost = 0; } fprintf(f, "%02d:%02d:%02d.%03d %s\n", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds, b); fclose(f); }
    LeaveCriticalSection(&g_logCs);
}

enum State { Waiting = 0, Connected = 1, Ready = 2, Failed = 3 };
static std::atomic<int> g_state{Waiting}; static bool g_sim; static int g_simMode; static std::atomic<bool> g_connecting{false}; static ULONGLONG g_nextTry;
static XrInstance g_inst; static XrSystemId g_sys; static XrSession g_ses; static XrSpace g_space, g_headSpace; static bool g_running; static XrSessionState g_sesState;
static XrEnvironmentBlendMode g_blend = XR_ENVIRONMENT_BLEND_MODE_OPAQUE;
static ComPtr<ID3D11Device> g_dev; static ComPtr<ID3D11Device1> g_dev1; static ComPtr<ID3D11DeviceContext> g_ctx; static ComPtr<ID3D11DeviceContext1> g_ctx1;
static ComPtr<ID3DDeviceContextState> g_cs; static ComPtr<ID3D11VertexShader> g_vs; static ComPtr<ID3D11PixelShader> g_ps[4]; static ComPtr<ID3D11SamplerState> g_smp; static ComPtr<ID3D11RasterizerState> g_rs;
#include "pass12.h"
#include "surfaces12.h"
static Pass12 g_pass12;
static void Reset12();
static void SaveSnapshots12();
struct Compositor12 final : uni2vr::Graphics {
    uint32_t Capabilities() const override;
    uni2vr::Layers Prepare(const uni2vr::Ticket&, uni2vr::Status&) override;
    bool Write(const uni2vr::Ticket&, int, uint32_t, uni2vr::Status&) override;
    void Finish(const uni2vr::Ticket&, uni2vr::Layers&, uni2vr::Status&) override;
    void Release(const uni2vr::Ticket&) noexcept override;
};
static Compositor12 g_compositor12;
static Surfaces12 g_surfaces12;
static uni2vr::D3D12Graphics::Binding g_binding12{};
struct Target {
    std::vector<ComPtr<ID3D12Resource>> images12;
    DXGI_FORMAT format12 = DXGI_FORMAT_UNKNOWN;
    ID3D12Resource* Local12() const { return images12.empty() ? nullptr : images12.front().Get(); }
     XrSwapchain sc = XR_NULL_HANDLE; int w = 0, h = 0, edge = 0, sw = 0, sh = 0; float off = 0; bool fitted = false, used = false; std::vector<ComPtr<ID3D11Texture2D>> img; ComPtr<ID3D11Texture2D> pic; ComPtr<ID3D11RenderTargetView> picV; ComPtr<ID3D11ShaderResourceView> picS; std::vector<ComPtr<ID3D11RenderTargetView>> rtv; ComPtr<ID3D11Texture2D> simTex; };
static int g_recW = 0; static Target g_tgt[4];  // left, right, ui, menu
// Main-thread source size for the next prediction. A resize during a pair
// deliberately invalidates mismatched attachments until the next prediction.
static int g_sourceW, g_sourceH;
API void guvr_source_size(int width, int height) { g_sourceW = width; g_sourceH = height; }
static int g_w, g_h, g_ew, g_eh, g_maxW = 8192, g_maxH = 8192; static std::atomic<float> g_out{1}; static std::atomic<int> g_sym{1}; static bool g_symOn;
static bool g_useOpenVR;
static std::atomic<bool> g_fovAvailable{false};
static std::atomic<uint32_t> g_requestedFoveation{0};
API void guvr_foveation_options(int gaze, int visibility) {
    g_requestedFoveation = (gaze ? foveation::Gaze : 0) | (visibility ? foveation::Visibility : 0);
}
static std::atomic<bool> g_depthRequested{false}, g_warpRequested{false};
API void guvr_space_warp_enable() {
    if (g_sim || g_useOpenVR) Log("SpaceWarp requires a live OpenXR runtime");
    else g_warpRequested = true;
}
API void guvr_depth_enable() { g_depthRequested = true; } // before the first poll
struct PanelData { float quad[18], curve; bool live; };
static PanelData g_panels[4];
struct D3D11Graphics final : uni2vr::Graphics {
    bool Attach(void* texture, const LUID* adapter);
    void Capture(int slot, void* left, void* right, void* ui, void* menu, void* white, const float* more);
    uint32_t Capabilities() const override;
    depth::Adapter depthPass;
    ID3D11Texture2D* EyeColor(const uni2vr::Ticket& t, int i) { return sources[t.id.Slot()].tex[i].Get(); }
    depth::Capture& Depth(const uni2vr::Ticket& ticket) { return sources[ticket.id.Slot()].depth; }
    bool SubmitDepth(const uni2vr::Ticket&, FrameResult&, depth::Submission&,
                     XrCompositionLayerProjectionView (&)[2], XrCompositionLayerDepthInfoKHR (&)[2]);
    bool Retire(bool& used);
    bool Bind(Target& target, const std::vector<ID3D11Texture2D*>& images, DXGI_FORMAT format, bool panel);
private:
    struct Sources {
        ComPtr<ID3D11Texture2D> tex[5], gui, mirror;
        depth::Capture depth;
        void* tex9[5];
        bool menu;
        float more[44];
    } sources[4]{};
    ComPtr<ID3DDeviceContextState> old;
    bool entered = false;
    void Enter(const uni2vr::Ticket&) override;
    uni2vr::Layers Prepare(const uni2vr::Ticket&, uni2vr::Status&) override;
    bool Write(const uni2vr::Ticket&, int, uint32_t, uni2vr::Status&) override;
    void Finish(const uni2vr::Ticket&, uni2vr::Layers&, uni2vr::Status&) override;
    void Release(const uni2vr::Ticket&) noexcept override;
};
struct TargetRuntime : uni2vr::Runtime {
    FrameResult xr;
    void ResetTargets() { xr = {}; }
    uni2vr::Status& Result() override { return xr; }
    bool Image(const uni2vr::Ticket&, int, uni2vr::Graphics&) override;
    // A cancelled wait has no acquired images. Session teardown retires it without a begin.
    void Cancel(const uni2vr::Ticket&) noexcept override {}
};
#include "depth12.h"
static bool PublishDepth12(const uni2vr::Ticket&);
static void WriteDepth12(const uni2vr::Ticket&, uni2vr::Layers&, uni2vr::Status&);
struct OpenXRRuntime final : TargetRuntime {
    foveation::OpenXRFoveation shading;
    bool CreateSession(float scale, const void* binding, bool other = false);
    void CloseSession();
    depth::Extensions extensions;
    depth::Submission submission;
    depth::SpaceWarp warp;
    depth::Motion motion{};
    depth::WarpSubmission flow;
    depth::Attachments12 attachments12;
    bool prepared = false;
    unsigned waitingForMotion = 0;
    uint32_t Capabilities() const override {
        if (!extensions.depth || submission.disabled || attachments12.submission.disabled) return shading.Capabilities();
        return shading.Capabilities() | uni2vr::Depth | (extensions.warp && !flow.disabled &&
            !attachments12.flow.disabled && warp.width && warp.height ? uni2vr::Motion : 0);
    }
    void Cancel(const uni2vr::Ticket&) noexcept override { warp.previous = {}; motion = {}; prepared = false; }
    bool Predict(const uni2vr::Identity&, uni2vr::Prediction&, uni2vr::EyeExtras (&)[2], uint32_t) override;
    bool Begin(const uni2vr::Ticket&) override { return xr.Begin(g_ses); }
    bool End(const uni2vr::Ticket&, const uni2vr::Layers&) override;
};
struct Simulator final : TargetRuntime {
    bool Simulated() const override { return true; }
    bool Predict(const uni2vr::Identity&, uni2vr::Prediction&, uni2vr::EyeExtras (&)[2], uint32_t) override;
    bool Begin(const uni2vr::Ticket&) override { return true; }
    bool End(const uni2vr::Ticket&, const uni2vr::Layers&) override;
};
static D3D11Graphics g_d3d11;
static uni2vr::D3D12Graphics g_d3d12;
static bool g_dx12;
static OpenXRRuntime g_openxr;
static Simulator g_simulator;
static uni2vr::Runtime* g_runtime;
static uni2vr::Coordinator g_frames;
static uint64_t g_deviceGeneration;
static foveation::SceneRates12 g_sceneRates12;

// Request optional input only after a complete pair of eligible Unity draws.
API void guvr_scene_features12(int ready) {
    g_d3d12.SceneFeatures(g_dx12 && ready ? g_requestedFoveation.load() : 0);
}
API int guvr_scene_rates12(int token, int eye, int width, int height, int tile, uint32_t palette,
                           uint8_t* rates, int count, int refresh) {
    if (!g_dx12 || eye < 0 || eye > 1) return 0;
    return g_sceneRates12.Read(g_frames, token, eye, g_openxr.shading.masks[eye].mesh,
                               width, height, tile, palette, rates, count, refresh != 0);
}

static HANDLE g_done; static bool g_warned;
static unsigned g_simFrames;
static XrView g_view[2]; static bool g_positions;
static std::atomic<unsigned> g_updates;
static void ReportFrame() {
    const auto& xr = g_runtime->Result();
    const auto& totals = g_frames.Totals();
    bool pair = g_frames.Submitted();
    if (!g_runtime->Simulated() && pair && totals.stereo == 1) Log("first stereo frame submitted");
    if (xr.first.stage && (totals.failures <= 10 || totals.failures % 300 == 0 || xr.restart)) {
        auto report = [](const FrameIssue& e) { Log("%s %d (target %d)", e.stage, e.result, e.target); };
        report(xr.first);
        if (xr.loss.stage && xr.loss.stage != xr.first.stage && xr.loss.stage != xr.last.stage) report(xr.loss);
        if (xr.last.stage != xr.first.stage || xr.last.result != xr.first.result || xr.last.target != xr.first.target) report(xr.last);
    }
    const auto& e = totals.error; unsigned updates = g_updates;
    if (xr.restart || updates % 1800 == 0) Log("updates %u, stereo %u, simulated %u, skipped %u, failures %u, last %s %d", updates, totals.stereo, totals.simulated, totals.skipped, totals.failures, e.stage ? e.stage : "none", e.result);
}

#define XRC(x) [&]{ XrResult r_ = (x); if (XR_FAILED(r_)) { char n_[XR_MAX_RESULT_STRING_SIZE] = "?"; if (g_inst) xrResultToString(g_inst, r_, n_); Log("%s -> %s (%d)", #x, n_, r_); } return r_; }()

#include "post_shared.h"

static bool InitD3D() {
    auto comp = [](const char* e, const char* p) { ComPtr<ID3DBlob> b, err; if (FAILED(D3DCompile(kHlsl, strlen(kHlsl), 0, 0, 0, e, p, 0, 0, &b, &err))) Log("shader %s: %s", e, err ? (char*)err->GetBufferPointer() : "?"); return b; };
    auto v = comp("vs", "vs_4_0"), p0 = comp("ps0", "ps_4_0"), p1 = comp("ps1", "ps_4_0"), p2 = comp("ps2", "ps_4_0"), p3 = comp("ps3", "ps_4_0"); if (!v || !p0 || !p1 || !p2 || !p3) return false; g_dev->CreatePixelShader(p3->GetBufferPointer(), p3->GetBufferSize(), 0, &g_ps[3]); g_dev->CreatePixelShader(p2->GetBufferPointer(), p2->GetBufferSize(), 0, &g_ps[2]);
    g_dev->CreateVertexShader(v->GetBufferPointer(), v->GetBufferSize(), 0, &g_vs);
    g_dev->CreatePixelShader(p0->GetBufferPointer(), p0->GetBufferSize(), 0, &g_ps[0]); g_dev->CreatePixelShader(p1->GetBufferPointer(), p1->GetBufferSize(), 0, &g_ps[1]);
    D3D11_SAMPLER_DESC sd = {}; sd.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR; sd.AddressU = sd.AddressV = sd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; sd.MaxLOD = D3D11_FLOAT32_MAX; g_dev->CreateSamplerState(&sd, &g_smp);
    D3D11_RASTERIZER_DESC rd = {}; rd.FillMode = D3D11_FILL_SOLID; rd.CullMode = D3D11_CULL_NONE; rd.DepthClipEnable = TRUE; g_dev->CreateRasterizerState(&rd, &g_rs);
    if (FAILED(g_dev.As(&g_dev1)) || FAILED(g_ctx.As(&g_ctx1))) { Log("D3D11.1 missing"); return false; }
    D3D_FEATURE_LEVEL fl = g_dev->GetFeatureLevel();
    HRESULT hr = g_dev1->CreateDeviceContextState((g_dev->GetCreationFlags() & D3D11_CREATE_DEVICE_SINGLETHREADED) ? D3D11_1_CREATE_DEVICE_CONTEXT_STATE_SINGLETHREADED : 0, &fl, 1, D3D11_SDK_VERSION, __uuidof(ID3D11Device), nullptr, &g_cs);
    if (FAILED(hr)) { Log("CreateDeviceContextState 0x%08x", hr); return false; }
    return true;
}
// Panel and menu are drawn larger than the headset shows them, and not every runtime shrinks such a layer properly (Virtual Desktop never asks for the good filter): it skips pixels, letters fall apart
// and every line crawls. So they are drawn in full size into a picture of our own (pic) and shrunk by us, with a good filter, to about the size they have in the headset (see FitPanel).
// A clear edge all around, because nobody smooths the outline of such a panel. w, h: the drawn part without that edge; sw, sh: what the headset gets, with it.
static const int PanelEdge = 12; static int g_off = 0;   // where in its target the picture starts while a panel is drawn
bool D3D11Graphics::Retire(bool& used) {
    // The GPU may still be using the previous image, even after a release. On a stalled device
    // leave the handle to session teardown instead of destroying it under outstanding draws.
    if (std::exchange(used, false)) {
        D3D11_QUERY_DESC desc = {D3D11_QUERY_EVENT}; ComPtr<ID3D11Query> done;
        if (FAILED(g_dev->CreateQuery(&desc, &done))) { Log("could not check GPU completion"); return false; }
        g_ctx->End(done.Get()); g_ctx->Flush(); ULONGLONG start = GetTickCount64(); HRESULT hr;
        while ((hr = g_ctx->GetData(done.Get(), nullptr, 0, D3D11_ASYNC_GETDATA_DONOTFLUSH)) == S_FALSE && GetTickCount64() - start < 100) Sleep(1);
        if (hr != S_OK) { Log("GPU still busy or unavailable (0x%08lx)", hr); return false; }
    }
    return true;
}
static XrResult DropSwapchain(XrSwapchain& handle, bool& used) {
    bool safe = g_dx12 ? !used : g_d3d11.Retire(used);
    XrSwapchain sc = handle; handle = XR_NULL_HANDLE;
    if (!safe) return XR_ERROR_RUNTIME_FAILURE;
    return sc ? xrDestroySwapchain(sc) : XR_SUCCESS;
}

static XrResult DropChain(Target& t) {
    if (g_dx12 && !t.used) t.images12.clear();
    t.rtv.clear(); t.img.clear(); t.simTex.Reset();
    return DropSwapchain(t.sc, t.used);
}

bool D3D11Graphics::Bind(Target& t, const std::vector<ID3D11Texture2D*>& tex, DXGI_FORMAT fmt, bool panel) {
    for (auto x : tex) { CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, fmt); ComPtr<ID3D11RenderTargetView> v; HRESULT hr = g_dev->CreateRenderTargetView(x, &rd, &v); if (FAILED(hr)) { Log("RTV 0x%08x", hr); return false; } t.rtv.push_back(v); if (panel) t.img.push_back(x); }
    return true;
}
static bool MakeChain(FrameResult& xr, Target& t, int w, int h, bool panel, DXGI_FORMAT& fmt) {
    std::vector<ID3D11Texture2D*> tex; t.rtv.clear(); t.img.clear(); t.sw = w; t.sh = h; fmt = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    if ((g_sim || g_useOpenVR) && g_dx12) {
        D3D12_HEAP_PROPERTIES heap{};
        heap.Type = D3D12_HEAP_TYPE_DEFAULT;
        heap.CreationNodeMask = heap.VisibleNodeMask = 1;
        D3D12_RESOURCE_DESC d{};
        d.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
        d.Width = w;
        d.Height = h;
        d.DepthOrArraySize = d.MipLevels = 1;
        d.SampleDesc.Count = 1;
        d.Format = fmt;
        d.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
        ComPtr<ID3D12Resource> resource;
        auto state = g_useOpenVR ? D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE : D3D12_RESOURCE_STATE_RENDER_TARGET;
        HRESULT hr = g_binding12.device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &d,
            state, nullptr, IID_PPV_ARGS(&resource));
        if (FAILED(hr)) return xr.Issue("D3D12 local target", hr);
        t.images12 = {resource};
        t.format12 = fmt;
    } else if (g_sim || g_useOpenVR) {
        CD3D11_TEXTURE2D_DESC d(fmt, w, h, 1, 1, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE); if (FAILED(g_dev->CreateTexture2D(&d, 0, t.simTex.ReleaseAndGetAddressOf()))) return false; tex.push_back(t.simTex.Get());
    } else {
        uint32_t n = 0; if (!xr.Check("xrEnumerateSwapchainFormats", xrEnumerateSwapchainFormats(g_ses, 0, &n, nullptr)) || !n) return false;
        std::vector<int64_t> f(n); if (!xr.Check("xrEnumerateSwapchainFormats", xrEnumerateSwapchainFormats(g_ses, n, &n, f.data()))) return false;
        bool rgba = false, bgra = false; for (auto x : f) { rgba |= x == DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; bgra |= x == DXGI_FORMAT_B8G8R8A8_UNORM_SRGB; }
        if (!rgba && bgra) fmt = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB; else if (!rgba) { Log("no sRGB swapchain format"); return false; }
        XrSwapchainCreateInfo ci{XR_TYPE_SWAPCHAIN_CREATE_INFO}; ci.usageFlags = XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT | XR_SWAPCHAIN_USAGE_SAMPLED_BIT;
        ci.format = fmt; ci.sampleCount = 1; ci.width = w; ci.height = h; ci.faceCount = ci.arraySize = ci.mipCount = 1; if (!xr.Check("xrCreateSwapchain", xrCreateSwapchain(g_ses, &ci, &t.sc))) return false;
        if (!xr.Check("xrEnumerateSwapchainImages", xrEnumerateSwapchainImages(t.sc, 0, &n, nullptr)) || !n) return false;
        if (g_dx12) {
            std::vector<XrSwapchainImageD3D12KHR> images(n, {XR_TYPE_SWAPCHAIN_IMAGE_D3D12_KHR});
            if (!xr.Check("xrEnumerateSwapchainImages", xrEnumerateSwapchainImages(t.sc, n, &n,
                    reinterpret_cast<XrSwapchainImageBaseHeader*>(images.data())))) return false;
            t.images12.clear();
            for (auto& image : images) {
                if (!image.texture) return false;
                t.images12.emplace_back(image.texture);
            }
            t.format12 = fmt;
        } else {
        std::vector<XrSwapchainImageD3D11KHR> im(n, {XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR});
        if (!xr.Check("xrEnumerateSwapchainImages", xrEnumerateSwapchainImages(t.sc, n, &n, (XrSwapchainImageBaseHeader*)im.data()))) return false;
        for (auto& i : im) tex.push_back(i.texture);
        }
    }
    return g_dx12 ? !t.images12.empty() : g_d3d11.Bind(t, tex, fmt, panel);
}
template<class Write>
static bool WriteTarget(FrameResult& xr, Target& t, int i, Write write) {
    if (g_sim || g_useOpenVR) {
        if (g_dx12 ? !t.Local12() : t.rtv.empty() || !t.simTex) return xr.Issue("missing local target", -1, i);
        return write(0) || xr.Issue("local draw", -1, i);
    }
    if (xr.restart) return false;
    if (!t.sc) {   // replace a retired chain on its next use
        DXGI_FORMAT fmt;
        if (!MakeChain(xr, t, t.sw, t.sh, i >= 2, fmt)) { xr.Retired("retire partial swapchain", DropChain(t), i); return false; }
    }
    return xr.Image(i, t.sc, g_dx12 ? t.images12.size() : t.rtv.size(), [&](uint32_t ix){ t.used = true; return write(ix); }, [&]{ return DropChain(t); });
}
static bool MakeTarget(FrameResult& xr, Target& t, int w, int h, bool panel = false) {
    t.w = w; t.h = h; t.edge = panel ? PanelEdge : 0; w += 2 * t.edge; h += 2 * t.edge; DXGI_FORMAT fmt; if (!MakeChain(xr, t, w, h, panel, fmt)) return false; if (!panel || g_dx12) return true;
    CD3D11_TEXTURE2D_DESC d(fmt, w, h, 1, 4, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE, D3D11_USAGE_DEFAULT, 0, 1, 0, D3D11_RESOURCE_MISC_GENERATE_MIPS); HRESULT hr = g_dev->CreateTexture2D(&d, 0, t.pic.ReleaseAndGetAddressOf());
    if (FAILED(hr) || FAILED(g_dev->CreateRenderTargetView(t.pic.Get(), nullptr, t.picV.ReleaseAndGetAddressOf())) || FAILED(g_dev->CreateShaderResourceView(t.pic.Get(), nullptr, t.picS.ReleaseAndGetAddressOf()))) { Log("panel picture 0x%08x", hr); return false; }
    return true;
}
static bool Blit(ID3D11Texture2D* src, ID3D11RenderTargetView* dst, int w, int h, int force = -1, ID3D11VertexShader* quad = nullptr) {
    float c[4] = {}; g_ctx->ClearRenderTargetView(dst, c); if (!src) return false;
    D3D11_TEXTURE2D_DESC d; src->GetDesc(&d); DXGI_FORMAT f = d.Format; int ps = 0;
    if (f == DXGI_FORMAT_R8G8B8A8_TYPELESS) f = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; else if (f == DXGI_FORMAT_B8G8R8A8_TYPELESS) f = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    else if (f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM) ps = 1; else if (f == DXGI_FORMAT_R16G16B16A16_TYPELESS) f = DXGI_FORMAT_R16G16B16A16_FLOAT;
    CD3D11_SHADER_RESOURCE_VIEW_DESC sd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, 1); ComPtr<ID3D11ShaderResourceView> srv; HRESULT hr = g_dev->CreateShaderResourceView(src, &sd, &srv); if (force >= 0) ps = force;
    if (FAILED(hr)) { if (!g_warned) Log("SRV failed 0x%08x, texture format %d", hr, d.Format); g_warned = true; return false; }
    D3D11_VIEWPORT vp = {(float)g_off, (float)g_off, (float)w, (float)h, 0, 1};
    g_ctx->OMSetRenderTargets(1, &dst, nullptr); g_ctx->OMSetBlendState(nullptr, nullptr, ~0u); g_ctx->OMSetDepthStencilState(nullptr, 0); g_ctx->RSSetState(g_rs.Get()); g_ctx->RSSetViewports(1, &vp);
    g_ctx->IASetInputLayout(nullptr); g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->VSSetShader(quad ? quad : g_vs.Get(), 0, 0); g_ctx->PSSetShader(g_ps[ps].Get(), 0, 0); g_ctx->PSSetSamplers(0, 1, g_smp.GetAddressOf()); g_ctx->PSSetShaderResources(0, 1, srv.GetAddressOf()); g_ctx->Draw(quad ? 6 : 3, 0);
    ID3D11ShaderResourceView* nul = nullptr; g_ctx->PSSetShaderResources(0, 1, &nul); ID3D11RenderTargetView* nrt = nullptr; g_ctx->OMSetRenderTargets(1, &nrt, nullptr); return true;
}
// Intros and fades put a black sheet over everything. As a panel in the room that is only in the way: hidden while there is nothing on it.
static ComPtr<ID3D11Texture2D> g_bkT, g_bkS[3]; static ComPtr<ID3D11RenderTargetView> g_bkV; static unsigned g_bkN; static int g_black; static std::atomic<int> g_allow{-1}; static BYTE g_solid[18][32], g_touch[18][32], g_lit[18][32]; static int g_touched, g_lits; static bool g_solidOk;
static bool PanelCells(const BYTE* bytes, UINT pitch) {
    int lit = 0, clear = 0; g_touched = 0; for (int y = 0; y < 18; y++) for (int x = 0; x < 32; x++) { const BYTE* p = bytes + y * pitch + x * 4; lit += g_lit[y][x] = p[0] > 127; clear += p[1] > 127; g_solid[y][x] = p[1] <= 127; g_touched += g_touch[y][x] = p[2] > 127; } g_lits = lit; g_solidOk = true;
    bool was = g_black >= 6; g_black = lit <= g_allow && !clear ? g_black + 1 : 0; if (was != (g_black >= 6)) Log(was ? "panel has content again" : "panel is completely black, hidden"); return g_black >= 6;
}
static bool PanelBlack(ID3D11Texture2D* src) {
    if (g_allow < 0) { g_black = 0; g_solidOk = false; return false; }
    if (!g_bkT) { CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_R8G8B8A8_UNORM, 32, 18, 1, 1, D3D11_BIND_RENDER_TARGET); g_dev->CreateTexture2D(&d, 0, &g_bkT); if (g_bkT) g_dev->CreateRenderTargetView(g_bkT.Get(), 0, &g_bkV); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; for (auto& s : g_bkS) g_dev->CreateTexture2D(&d, 0, &s); g_bkN = 0; }
    if (!g_bkV || !g_bkS[2]) return false; Blit(src, g_bkV.Get(), 32, 18, 2); g_ctx->CopyResource(g_bkS[g_bkN % 3].Get(), g_bkT.Get()); if (++g_bkN < 3) return false;
    D3D11_MAPPED_SUBRESOURCE m; auto s = g_bkS[g_bkN % 3].Get(); if (FAILED(g_ctx->Map(s, 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &m))) return g_black >= 6;
    bool black = PanelCells(static_cast<const BYTE*>(m.pData), m.RowPitch);
    g_ctx->Unmap(s, 0);
    return black;
}
static std::atomic<int> g_hudOff{0}; API void guvr_hud_off(int on) { g_hudOff = on; }   // the panel is measured, but not shown
API int guvr_panel_count() { return g_solidOk ? g_touched : -1; }
// cells (of 32 x 18) that may be lit, because our own pointer is on the panel; -1 = never hide
API void guvr_panel(int cells) { g_allow = cells; }
// how much of the panel around this point (0..1, origin top left) is painted, 0..1; -1 = not measured
API float guvr_panel_solid(float u, float v) {
    if (!g_solidOk) return -1; int cx = (int)(u * 32), cy = (int)(v * 18), n = 0, s = 0;
    for (int y = cy - 1; y <= cy + 1; y++) for (int x = cx - 2; x <= cx + 2; x++) if (x >= 0 && y >= 0 && x < 32 && y < 18) { n++; s += g_solid[y][x]; }
    // a half transparent dialog: a block without gaps on a mostly empty panel. A tinted HUD over everything is none, single lines of text are none.
    if (cx >= 0 && cy >= 0 && cx < 32 && cy < 18 && g_touch[cy][cx] && g_touched < 32 * 18 * 35 / 100) { int t = 0; for (int y = cy - 1; y <= cy + 1; y++) for (int x = cx - 1; x <= cx + 1; x++) t += x >= 0 && y >= 0 && x < 32 && y < 18 && g_touch[y][x]; if (t >= 8) return 1; }
    return n ? (float)s / n : 0;
}
// 1 = every part of the panel is painted, nothing of the world shows through; -1 = not measured
API int guvr_panel_full() { if (!g_solidOk) return -1; for (auto& r : g_solid) for (BYTE b : r) if (!b) return 0; return 1; }
// 1 = something is drawn at or right beside this place and the panel as a whole is mostly empty, apart from a dark sheet over everything
API int guvr_panel_touch(float u, float v) {
    int cx = (int)(u * 32), cy = (int)(v * 18); const int most = 32 * 18 * 35 / 100; bool a = g_touched < most, b = g_lits < most; if (!g_solidOk || (!a && !b)) return 0;
    for (int y = cy - 1; y <= cy + 1; y++) for (int x = cx - 1; x <= cx + 1; x++) if (x >= 0 && y >= 0 && x < 32 && y < 18 && ((a && g_touch[y][x]) || (b && g_lit[y][x]))) return 1; return 0;
}
#include "post.h"
#include "menu.h"
#include "dx9.h"
static void SaveBmp(Target& t, const wchar_t* name, const BYTE* rgba, UINT pitch) {
    FILE* f = nullptr; _wfopen_s(&f, (g_dir + L"\\" + name).c_str(), L"wb");
    if (f) {
        BITMAPFILEHEADER fh = {}; BITMAPINFOHEADER ih = {}; ih.biSize = 40; ih.biWidth = t.w; ih.biHeight = -t.h; ih.biPlanes = 1; ih.biBitCount = 32; fh.bfType = 0x4D42; fh.bfOffBits = 54; fh.bfSize = 54 + t.w * t.h * 4;
        fwrite(&fh, 14, 1, f); fwrite(&ih, 40, 1, f); std::vector<BYTE> row(t.w * 4);
        for (int y = 0; y < t.h; y++) { const BYTE* p = rgba + (y + t.edge) * pitch + t.edge * 4; for (int x = 0; x < t.w; x++) { row[x*4] = p[x*4+2]; row[x*4+1] = p[x*4+1]; row[x*4+2] = p[x*4]; row[x*4+3] = p[x*4+3]; } fwrite(row.data(), row.size(), 1, f); }
        fclose(f);
    }
}
static void DumpBmp(Target& t, const wchar_t* name) {
    ID3D11Texture2D* from = t.pic ? t.pic.Get() : t.simTex.Get(); D3D11_TEXTURE2D_DESC d; from->GetDesc(&d); d.MipLevels = 1; d.MiscFlags = 0; d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; ComPtr<ID3D11Texture2D> s; if (FAILED(g_dev->CreateTexture2D(&d, 0, &s))) return;
    g_ctx->CopySubresourceRegion(s.Get(), 0, 0, 0, 0, from, 0, nullptr); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(g_ctx->Map(s.Get(), 0, D3D11_MAP_READ, 0, &m))) return;
    SaveBmp(t, name, static_cast<const BYTE*>(m.pData), m.RowPitch);
    g_ctx->Unmap(s.Get(), 0);
}

#include "runtime.h"
API void guvr_status(const char* s);
static bool g_round;   // the runtime can show curved panels itself
static std::wstring g_second; static bool g_onSecond, g_noRuntime; static int g_silent;   // the other runtime, see runtime.h
static void LookForRuntimes() {
    static bool done; if (done) return; done = true; wchar_t set[8]; if (GetEnvironmentVariableW(L"XR_RUNTIME_JSON", set, 8)) { Log("OpenXR runtime chosen by XR_RUNTIME_JSON"); return; }   // the player's own choice
    int bits = (int)sizeof(void*) * 8; std::wstring own = runtime::Active(bits), other = runtime::Active(96 - bits); bool ok = runtime::Bits(runtime::Library(own)) == bits; g_second = runtime::Second(own, other, bits); g_noRuntime = !ok && g_second.empty();
    Log("OpenXR for %d-bit games: %ls%s", bits, own.empty() ? L"not set" : own.c_str(), own.empty() || ok ? "" : " (its DLL is missing or has the wrong bits)"); if (!g_second.empty()) Log("OpenXR for %d-bit games: %ls, so also possible: %ls", 96 - bits, other.c_str(), g_second.c_str());
    if (!ok && !g_second.empty()) { g_onSecond = true; SetEnvironmentVariableW(L"XR_RUNTIME_JSON", g_second.c_str()); Log("the set one cannot work, starting with the other"); }
}
static void OtherRuntime() {
    if (g_second.empty()) return; if (g_inst) { xrDestroyInstance(g_inst); g_inst = XR_NULL_HANDLE; } g_onSecond = !g_onSecond; g_silent = 0; SetEnvironmentVariableW(L"XR_RUNTIME_JSON", g_onSecond ? g_second.c_str() : nullptr); static int told; if (told++ < 6) Log("trying the %s OpenXR runtime", g_onSecond ? "other" : "set");
}
static void ConnectOpenXR() {
    LookForRuntimes();
    if (!g_inst) {
        XrInstanceCreateInfo ci{XR_TYPE_INSTANCE_CREATE_INFO};
        const char* ext[6] = {g_dx12 ? XR_KHR_D3D12_ENABLE_EXTENSION_NAME : XR_KHR_D3D11_ENABLE_EXTENSION_NAME, XR_KHR_COMPOSITION_LAYER_CYLINDER_EXTENSION_NAME};
        uint32_t en = 0;
        if (xrEnumerateInstanceExtensionProperties(nullptr, 0, &en, nullptr) != XR_SUCCESS) en = 0;
        std::vector<XrExtensionProperties> ep(en, {XR_TYPE_EXTENSION_PROPERTIES});
        if (en && xrEnumerateInstanceExtensionProperties(nullptr, en, &en, ep.data()) != XR_SUCCESS) ep.clear();
        g_round = false;
        for (auto& x : ep) if (!strcmp(x.extensionName, ext[1])) g_round = true;
        ci.enabledExtensionCount = g_round ? 2 : 1; ci.enabledExtensionNames = ext;
        const uint32_t baseCount = ci.enabledExtensionCount;
        g_openxr.shading.Extensions(g_requestedFoveation, ep, ext, ci.enabledExtensionCount);
        strcpy_s(ci.applicationInfo.applicationName, "Uni2VR"); strcpy_s(ci.applicationInfo.engineName, "Unity"); ci.applicationInfo.apiVersion = XR_API_VERSION_1_0;
        g_openxr.extensions.Select(ep, g_depthRequested, g_warpRequested);
        XrInstance i = XR_NULL_HANDLE;
        XrResult r = g_openxr.extensions.CreateInstance(ext, ci.enabledExtensionCount, [&]{ return xrCreateInstance(&ci, &i); });
        static XrResult last = XR_SUCCESS;
        if (XR_FAILED(r) && ci.enabledExtensionCount != baseCount) {
            g_openxr.shading.enabled = 0;
            ci.enabledExtensionCount = baseCount;
            g_openxr.extensions.Select(ep, g_depthRequested, g_warpRequested);
            r = g_openxr.extensions.CreateInstance(ext, ci.enabledExtensionCount, [&]{ return xrCreateInstance(&ci, &i); });
        }
        if (g_dx12 && r == XR_ERROR_EXTENSION_NOT_PRESENT) {
            Log("OpenXR runtime lacks XR_KHR_D3D12_enable");
            guvr_status("OpenXR runtime lacks D3D12. Disable Direct3D 12 and restart the game.");
            g_state = Failed; g_connecting = false; return;
        }
        if (XR_FAILED(r)) { if (r != last) Log("xrCreateInstance -> %d (no runtime/headset yet, retrying)", r); last = r; if (r == XR_ERROR_FILE_ACCESS_ERROR && runtime::SkipBrokenLayers([](const std::wstring& j) { Log("OpenXR add-on that cannot be loaded, off for this game: %ls", j.c_str()); })) { g_nextTry = 0; g_connecting = false; return; } if (g_noRuntime && sizeof(void*) == 4) { g_noRuntime = false; guvr_status("No OpenXR runtime for 32-bit games is set in Windows. Set your VR software as the OpenXR runtime again, or reinstall it."); } bool first = !g_onSecond; OtherRuntime(); if (first && g_onSecond) g_nextTry = 0; g_connecting = false; return; }
        g_inst = i; XrInstanceProperties p{XR_TYPE_INSTANCE_PROPERTIES}; xrGetInstanceProperties(i, &p); Log("OpenXR runtime: %s", p.runtimeName);
    }
    XrSystemGetInfo si{XR_TYPE_SYSTEM_GET_INFO}; si.formFactor = XR_FORM_FACTOR_HEAD_MOUNTED_DISPLAY; XrResult r = xrGetSystem(g_inst, &si, &g_sys); static XrResult last = XR_SUCCESS;
    if (XR_SUCCEEDED(r)) { Log("headset found"); g_state = Connected; } else { if (r != last) Log("xrGetSystem -> %d (headset not connected, retrying)", r); last = r; if (++g_silent >= 3) OtherRuntime(); }
    g_connecting = false;
}

// Keys and mouse buttons held for the player. They lie in shared memory, so that the Uni2VR window can let them go if the game ends in the middle of it: Windows would keep them pressed for every other program.
struct Held { bool key[512], btn[8]; }; static Held g_ownHeld, *g_held = &g_ownHeld;
static void ShareHeld() { wchar_t n[64]; swprintf(n, 64, L"Local\\Uni2VR_Held_%lu", GetCurrentProcessId()); HANDLE m = CreateFileMappingW(INVALID_HANDLE_VALUE, nullptr, PAGE_READWRITE, 0, sizeof(Held), n); if (void* p = m ? MapViewOfFile(m, FILE_MAP_ALL_ACCESS, 0, 0, sizeof(Held)) : nullptr) g_held = (Held*)p; }

BOOL WINAPI DllMain(HINSTANCE h, DWORD r, LPVOID ending) {
    if (r == DLL_PROCESS_DETACH && ending) Leave9();
    if (r == DLL_PROCESS_ATTACH) { DisableThreadLibraryCalls(h); g_module = h; ShareHeld(); wchar_t p[MAX_PATH]; GetModuleFileNameW(h, p, MAX_PATH); *wcsrchr(p, L'\\') = 0; g_dir = p; InitializeCriticalSection(&g_logCs);
        g_shm = OpenShared(); if (g_shm) { g_dir = std::wstring(g_shm->root) + L"\\logs"; g_log = g_dir + L"\\" + GameKey() + L".log"; } }
    return TRUE;
}
// ---- controllers ----
static XrActionSet g_set; static XrAction a_aim, a_grip, a_stick, a_trig, a_sq, a_click, a_b1, a_b2, a_menu, a_hap, a_rest, a_touch; static std::atomic<int> g_pulse[2]; static XrPath g_hand[2]; static XrSpace s_aim[2], s_grip[2]; static float g_in[48]; static int g_recenter;
static XrPath Pth(const std::string& s) { XrPath p = 0; xrStringToPath(g_inst, s.c_str(), &p); return p; }
static void MakeAction(XrAction& a, XrActionType t, const char* n) { XrActionCreateInfo c{XR_TYPE_ACTION_CREATE_INFO}; c.actionType = t; strcpy_s(c.actionName, n); strcpy_s(c.localizedActionName, n); c.countSubactionPaths = 2; c.subactionPaths = g_hand; XRC(xrCreateAction(g_set, &c, &a)); }
static void InitInput() {
    XrActionSetCreateInfo si{XR_TYPE_ACTION_SET_CREATE_INFO}; strcpy_s(si.actionSetName, "guvr"); strcpy_s(si.localizedActionSetName, "Uni2VR"); if (XR_FAILED(XRC(xrCreateActionSet(g_inst, &si, &g_set)))) return;
    g_hand[0] = Pth("/user/hand/left"); g_hand[1] = Pth("/user/hand/right");
    MakeAction(a_aim, XR_ACTION_TYPE_POSE_INPUT, "aim"); MakeAction(a_grip, XR_ACTION_TYPE_POSE_INPUT, "grip"); MakeAction(a_stick, XR_ACTION_TYPE_VECTOR2F_INPUT, "stick"); MakeAction(a_trig, XR_ACTION_TYPE_FLOAT_INPUT, "trigger"); MakeAction(a_sq, XR_ACTION_TYPE_FLOAT_INPUT, "squeeze");
    MakeAction(a_click, XR_ACTION_TYPE_BOOLEAN_INPUT, "stickclick"); MakeAction(a_b1, XR_ACTION_TYPE_BOOLEAN_INPUT, "button1"); MakeAction(a_b2, XR_ACTION_TYPE_BOOLEAN_INPUT, "button2"); MakeAction(a_menu, XR_ACTION_TYPE_BOOLEAN_INPUT, "menu"); MakeAction(a_hap, XR_ACTION_TYPE_VIBRATION_OUTPUT, "haptic"); MakeAction(a_rest, XR_ACTION_TYPE_BOOLEAN_INPUT, "thumbrest"); MakeAction(a_touch, XR_ACTION_TYPE_BOOLEAN_INPUT, "buttontouch");
    auto suggest = [](const char* prof, std::vector<std::pair<XrAction, const char*>> l, std::vector<std::pair<XrAction, const char*>> extra) { for (int full = 1; full >= 0; full--) {   // a runtime that does not know the touch sensors must not lose all other buttons
        if (full) l.insert(l.end(), extra.begin(), extra.end()); else l.resize(l.size() - extra.size());
        std::vector<XrActionSuggestedBinding> b; for (auto& x : l) b.push_back({x.first, Pth(x.second)});
        XrInteractionProfileSuggestedBinding s{XR_TYPE_INTERACTION_PROFILE_SUGGESTED_BINDING}; s.interactionProfile = Pth(prof); s.countSuggestedBindings = (uint32_t)b.size(); s.suggestedBindings = b.data(); if (XR_SUCCEEDED(XRC(xrSuggestInteractionProfileBindings(g_inst, &s)))) return; } };
#define H(x) "/user/hand/left/" x
#define R(x) "/user/hand/right/" x
    suggest("/interaction_profiles/oculus/touch_controller", {{a_aim, H("input/aim/pose")}, {a_aim, R("input/aim/pose")}, {a_grip, H("input/grip/pose")}, {a_grip, R("input/grip/pose")}, {a_stick, H("input/thumbstick")}, {a_stick, R("input/thumbstick")}, {a_trig, H("input/trigger/value")}, {a_trig, R("input/trigger/value")},
        {a_sq, H("input/squeeze/value")}, {a_sq, R("input/squeeze/value")}, {a_click, H("input/thumbstick/click")}, {a_click, R("input/thumbstick/click")}, {a_b1, H("input/x/click")}, {a_b1, R("input/a/click")}, {a_b2, H("input/y/click")}, {a_b2, R("input/b/click")}, {a_menu, H("input/menu/click")}, {a_hap, H("output/haptic")}, {a_hap, R("output/haptic")}},
        {{a_rest, H("input/thumbrest/touch")}, {a_rest, R("input/thumbrest/touch")}, {a_touch, H("input/x/touch")}, {a_touch, H("input/y/touch")}, {a_touch, R("input/a/touch")}, {a_touch, R("input/b/touch")}});
    suggest("/interaction_profiles/valve/index_controller", {{a_aim, H("input/aim/pose")}, {a_aim, R("input/aim/pose")}, {a_grip, H("input/grip/pose")}, {a_grip, R("input/grip/pose")}, {a_stick, H("input/thumbstick")}, {a_stick, R("input/thumbstick")}, {a_trig, H("input/trigger/value")}, {a_trig, R("input/trigger/value")},
        {a_sq, H("input/squeeze/value")}, {a_sq, R("input/squeeze/value")}, {a_click, H("input/thumbstick/click")}, {a_click, R("input/thumbstick/click")}, {a_b1, H("input/a/click")}, {a_b1, R("input/a/click")}, {a_b2, H("input/b/click")}, {a_b2, R("input/b/click")}, {a_menu, H("input/trackpad/force")}, {a_hap, H("output/haptic")}, {a_hap, R("output/haptic")}},
        {{a_rest, H("input/trackpad/touch")}, {a_rest, R("input/trackpad/touch")}, {a_touch, H("input/a/touch")}, {a_touch, H("input/b/touch")}, {a_touch, R("input/a/touch")}, {a_touch, R("input/b/touch")}});
    g_openxr.shading.Bind(g_inst, g_sys);
    if (XRC(g_openxr.shading.Attach(g_ses, g_set)) != XR_SUCCESS) { g_set = XR_NULL_HANDLE; return; }
    for (int i = 0; i < 2; i++) { XrActionSpaceCreateInfo c{XR_TYPE_ACTION_SPACE_CREATE_INFO}; c.poseInActionSpace.orientation.w = 1; c.subactionPath = g_hand[i]; c.action = a_aim; XRC(xrCreateActionSpace(g_ses, &c, &s_aim[i])); c.action = a_grip; XRC(xrCreateActionSpace(g_ses, &c, &s_grip[i])); }
    Log("controller actions ready");
}
// per hand 24 floats: valid, aim pos3 quat4, grip pos3 quat4, trigger, squeeze, stick xy, click, b1, b2, menu, touch (1 = thumb rest, +2 = thumb on a button)
static void ReadInput(const uni2vr::Prediction& p, uni2vr::EyeExtras (&extras)[2], uint32_t features) {
    const XrTime time = p.time;
    // Consume pulses once, even on focus loss or a failed action sync.
    const int pulse[2] = {g_pulse[0].exchange(0), g_pulse[1].exchange(0)};
    memset(g_in, 0, sizeof g_in);
    if (!g_openxr.shading.Sync(g_ses, g_set, g_space, features, p, extras)) return;
    for (int i = 0; i < 2; i++) {
        float* o = g_in + i * 24; XrActionStateGetInfo gi{XR_TYPE_ACTION_STATE_GET_INFO}; gi.subactionPath = g_hand[i];
        auto loc = [&](XrSpace s, float* p, XrSpaceLocationFlags needed, bool& tracked) { XrSpaceLocation l{XR_TYPE_SPACE_LOCATION}; if (XR_FAILED(xrLocateSpace(s, g_space, time, &l)) || !(l.locationFlags & XR_SPACE_LOCATION_ORIENTATION_VALID_BIT) || !(l.locationFlags & XR_SPACE_LOCATION_POSITION_VALID_BIT)) return false;
            tracked = (l.locationFlags & needed) == needed; auto& q = l.pose; float v[7] = {q.position.x, q.position.y, q.position.z, q.orientation.x, q.orientation.y, q.orientation.z, q.orientation.w}; memcpy(p, v, sizeof v); return true; };
        auto fl = [&](XrAction a) { XrActionStateFloat s{XR_TYPE_ACTION_STATE_FLOAT}; gi.action = a; return XR_SUCCEEDED(xrGetActionStateFloat(g_ses, &gi, &s)) && s.isActive ? s.currentState : 0.f; };
        auto bo = [&](XrAction a) { XrActionStateBoolean s{XR_TYPE_ACTION_STATE_BOOLEAN}; gi.action = a; return XR_SUCCEEDED(xrGetActionStateBoolean(g_ses, &gi, &s)) && s.isActive && s.currentState ? 1.f : 0.f; };
        // Keep the legacy valid-pose test and distinguish actively tracked samples for aim and contact feedback.
        bool aimTracked = false, gripTracked = false;
        bool valid = loc(s_aim[i], o + 1, XR_SPACE_LOCATION_ORIENTATION_TRACKED_BIT, aimTracked)
            && loc(s_grip[i], o + 8, XR_SPACE_LOCATION_POSITION_TRACKED_BIT, gripTracked);
        o[0] = valid ? (aimTracked && gripTracked ? 2.f : 1.f) : 0.f; o[15] = fl(a_trig); o[16] = fl(a_sq);
        XrActionStateVector2f v{XR_TYPE_ACTION_STATE_VECTOR2F}; gi.action = a_stick; if (XR_SUCCEEDED(xrGetActionStateVector2f(g_ses, &gi, &v)) && v.isActive) { o[17] = v.currentState.x; o[18] = v.currentState.y; }
        o[19] = bo(a_click); o[20] = bo(a_b1); o[21] = bo(a_b2); o[22] = bo(a_menu); o[23] = bo(a_rest) + 2 * bo(a_touch);
        { BYTE m = o[0] > 1.5f ? max(g_rumble[i], (BYTE)pulse[i]) : g_rumble[i]; static bool on[2]; XrHapticActionInfo hi{XR_TYPE_HAPTIC_ACTION_INFO}; hi.action = a_hap; hi.subactionPath = g_hand[i];
            if (m > 8) { XrHapticVibration hv{XR_TYPE_HAPTIC_VIBRATION}; hv.duration = 60000000; hv.amplitude = m / 255.f; hv.frequency = XR_FREQUENCY_UNSPECIFIED; xrApplyHapticFeedback(g_ses, &hi, (XrHapticBaseHeader*)&hv); on[i] = true; } else if (on[i]) { xrStopHapticFeedback(g_ses, &hi); on[i] = false; } }
    }
}
// Test without headset: logs\\sim_input.txt holds "index=value" pairs for the 48 floats, plus ryaw/rpitch (degrees) for the right aim pose
extern float g_simPad[8]; static float g_simHead[5], g_simShake, g_simPose[4][2]; static float g_simFlick, g_simSweep, g_simAim[2]; static int g_simSeq, g_simTick;   // hyaw, hpitch (degrees), hx, hy, hf (metres to the side, up, forward)
static void SetPeriod(float s);
static double NowMs() { LARGE_INTEGER f, c; QueryPerformanceFrequency(&f); QueryPerformanceCounter(&c); return c.QuadPart * 1000.0 / f.QuadPart; } static void SimHand();
static void SimInput() {
    static int n; if (n++ % 4) { if (g_simFlick || g_simSweep) SimHand(); return; } { FILE* t = nullptr; errno_t e = _wfopen_s(&t, (g_dir + L"\\sim_input.txt").c_str(), L"r"); if (t) fclose(t); else if (e != ENOENT) return; } memset(g_in, 0, sizeof g_in); float yaw = 0, pitch = 0, flick = 0, sweep = 0; g_in[0] = g_in[24] = 2; g_in[7] = g_in[14] = g_in[31] = g_in[38] = 1; g_in[1] = g_in[8] = -.2f; g_in[25] = g_in[32] = .2f; g_in[2] = g_in[9] = g_in[26] = g_in[33] = -.25f; g_in[3] = g_in[10] = g_in[27] = g_in[34] = -.35f;
    FILE* f = nullptr; _wfopen_s(&f, (g_dir + L"\\sim_input.txt").c_str(), L"r"); if (f) { char k[32]; float v; while (fscanf_s(f, " %31[^=]=%f", k, 32, &v) == 2) { if (!strcmp(k, "ryaw")) yaw = v; else if (!strcmp(k, "rpitch")) pitch = v; else if (!strcmp(k, "hyaw")) g_simHead[0] = v; else if (!strcmp(k, "hpitch")) g_simHead[1] = v; else if (!strcmp(k, "hx")) g_simHead[2] = v; else if (!strcmp(k, "hy")) g_simHead[3] = v; else if (!strcmp(k, "hf")) g_simHead[4] = v; else if (k[0] == 'g') { static const char* n[] = {"gb", "glt", "grt", "glx", "gly", "grx", "gry"}; for (int j = 0; j < 7; j++) if (!strcmp(k, n[j])) { g_simPad[j] = v; g_simPad[7] = 1; } } else if (!strcmp(k, "shake")) g_simShake = v; else if (!strcmp(k, "flick")) flick = v; else if (!strcmp(k, "sweep")) sweep = v; else if (!strcmp(k, "hz")) SetPeriod(v > 0 ? 1 / v : 0); else if (!strcmp(k, "seq")) { static float old; if (v != old) { old = v; g_simSeq = 24; } } else { int i = atoi(k); if (i >= 0 && i < 48) g_in[i] = v; } } fclose(f); }
    g_simFlick = flick; g_simSweep = sweep; g_simAim[0] = yaw; g_simAim[1] = pitch; SimHand();
}
// flick=degrees: every two seconds a quick turn of the hand to the side and back again, each a quarter of a second long; sweep=degrees: calmly from side to side
static void SimHand() {
    double t = NowMs() / 1000; float a = (float)fmod(t, 2), yaw = g_simAim[0], pitch = g_simAim[1]; auto ease = [](float x) { x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * x * (10 - 15 * x + 6 * x * x); };
    yaw += g_simFlick * (ease(a / .25f) - ease((a - 1) / .25f)) + g_simSweep * (float)sin(t * 3.14159); float y = -yaw * .0087266f, p = pitch * .0087266f, q[4] = {cosf(y) * sinf(p), sinf(y) * cosf(p), -sinf(y) * sinf(p), cosf(y) * cosf(p)}; memcpy(g_in + 28, q, 16); memcpy(g_in + 35, q, 16);
}
static volatile bool g_lefty;
API void guvr_pulse(int hand, float amp) {
    auto& pulse = g_pulse[(hand & 1) ^ (g_lefty ? 1 : 0)];
    int want = (int)(amp * 255), pending = pulse.load();
    // Keep stronger feedback if multiple events occur before the next XR poll.
    while (pending < want && !pulse.compare_exchange_weak(pending, want)) {}
}
// left main hand: the two controllers trade places completely, the Menu button stays where it is (the right controller has none)
API void guvr_lefty(int on) { g_lefty = on != 0; }
API void guvr_input(float* o) { if (!g_lefty) { memcpy(o, g_in, sizeof g_in); return; } memcpy(o, g_in + 24, 24 * sizeof(float)); memcpy(o + 24, g_in, 24 * sizeof(float)); o[22] = g_in[22]; o[46] = g_in[46]; }
// 1 = initial focus, 2 = runtime moved its origin. A fixed portal ignores initial focus.
API int guvr_take_recenter() { int r = g_recenter; g_recenter = 0; return r; }
API const wchar_t* guvr_root() { return g_shm ? g_shm->root : L""; }
API const wchar_t* guvr_game() { return GameKey(); }
// The profile of this game: games\\<exe name>.ini. Until early 1.32 each had a folder of its own: the newest one counts, wherever it lies. Same order as Profiles.Find in src/app/Profiles.cs.
// Looked up here and not in C#, because games strip the parts of C# that list folders.
API const wchar_t* guvr_profile() {
    static std::wstring r; std::wstring dir = std::wstring(guvr_root()) + L"\\games\\", file = std::wstring(GameKey()) + L".ini"; r.clear(); FILETIME best = {}; WIN32_FIND_DATAW d;
    auto look = [&](const std::wstring& f) { WIN32_FILE_ATTRIBUTE_DATA a; if (GetFileAttributesExW(f.c_str(), GetFileExInfoStandard, &a) && !(a.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) && (r.empty() || CompareFileTime(&a.ftLastWriteTime, &best) > 0)) { r = f; best = a.ftLastWriteTime; } }; look(dir + file);
    HANDLE h = FindFirstFileW((dir + L"*").c_str(), &d); if (h != INVALID_HANDLE_VALUE) { do { if (!(d.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) || d.cFileName[0] == L'.' && (!d.cFileName[1] || d.cFileName[1] == L'.' && !d.cFileName[2])) continue; look(dir + d.cFileName + L"\\" + file); } while (FindNextFileW(h, &d)); FindClose(h); }
    if (r.empty()) r = dir + file; return r.c_str();
}
API int guvr_simulate() { return g_shm ? g_shm->simulate : 0; }
API void guvr_status(const char* s) { if (g_shm) strncpy_s(g_shm->status, s, _TRUNCATE); }
// Games forget all keys when their window loses the focus. g_turn counts how often it came back: a key we still hold from before is pressed again then.
static int g_turn; static bool Foreground() { DWORD p = 0; GetWindowThreadProcessId(GetForegroundWindow(), &p); bool f = p == GetCurrentProcessId(); static bool was = true; if (f != was) { was = f; if (f) g_turn++; static int said; if (said < 40) { said++; Log(f ? "the game window is in front again" : "the game window is no longer in front"); } } return f; }
static ULONGLONG g_btnUp[5], g_moved;   // when we moved the mouse last
static HWND GameWindow() { static HWND w; if (!w || !IsWindow(w)) { w = nullptr; EnumWindows([](HWND h, LPARAM l) -> BOOL { DWORD p; GetWindowThreadProcessId(h, &p); wchar_t c[32] = L""; GetClassNameW(h, c, 32); if (p != GetCurrentProcessId() || !IsWindowVisible(h) || wcscmp(c, L"UnityWndClass")) return TRUE; *(HWND*)l = h; return FALSE; }, (LPARAM)&w); } return w; }
// Some games open their window far away from every monitor: nothing to see there and nothing to click. Back to the main monitor with it.
static void OnMonitor(HWND g) { static int n; if (n > 4 || MonitorFromWindow(g, MONITOR_DEFAULTTONULL)) return; n++; RECT a = {}; SystemParametersInfoW(SPI_GETWORKAREA, 0, &a, 0); Log("the window of the game was on no monitor, moved back"); SetWindowPos(g, 0, a.left, a.top, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE); }
API int guvr_client(int* w, int* h) { HWND g = GameWindow(); RECT c; if (!g || IsIconic(g)) return 0; OnMonitor(g); if (!GetClientRect(g, &c) || c.right < 100) return 0; *w = c.right; *h = c.bottom; return 1; }
// Real mouse events, but only while the game has the focus. Returns 0 if it has not.
API int guvr_mouse_move(int dx, int dy, int wheel) {
    if (!Foreground()) return 0; if (dx || dy) g_moved = GetTickCount64(); INPUT i[2] = {}; int n = 0; if (dx || dy) { i[n].type = INPUT_MOUSE; i[n].mi.dx = dx; i[n].mi.dy = dy; i[n++].mi.dwFlags = MOUSEEVENTF_MOVE; } if (wheel) { i[n].type = INPUT_MOUSE; i[n].mi.mouseData = wheel; i[n++].mi.dwFlags = MOUSEEVENTF_WHEEL; } if (n) SendInput(n, i, sizeof(INPUT)); return 1;
}
API int guvr_mouse_to(float u, float v) {   // 0..1, origin top left of the game picture
    HWND w = GameWindow(); RECT c; if (!w || !Foreground() || !GetClientRect(w, &c)) return 0; POINT p = {(LONG)(u * (c.right - 1)), (LONG)(v * (c.bottom - 1))}; ClientToScreen(w, &p); g_moved = GetTickCount64();
    int vx = GetSystemMetrics(SM_XVIRTUALSCREEN), vy = GetSystemMetrics(SM_YVIRTUALSCREEN), vw = GetSystemMetrics(SM_CXVIRTUALSCREEN), vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
    INPUT i = {}; i.type = INPUT_MOUSE; i.mi.dx = (LONG)(((p.x - vx) * 65536.0 + 32768) / vw); i.mi.dy = (LONG)(((p.y - vy) * 65536.0 + 32768) / vh); i.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK; SendInput(1, &i, sizeof i); return 1;
}
// A click beside the picture would grab the title bar: Windows then moves the window and the game stands still until the button is released, which only the game itself could do.
static void IntoWindow() { HWND w = GameWindow(); RECT c; POINT p; if (!w || !GetClientRect(w, &c) || !GetCursorPos(&p)) return; POINT q = p; ScreenToClient(w, &q); if (q.x >= 1 && q.y >= 1 && q.x < c.right - 1 && q.y < c.bottom - 1) return; q = {c.right / 2, c.bottom / 2}; ClientToScreen(w, &q); SetCursorPos(q.x, q.y); }
// Another window may lie over the game although the game has the focus: the click would go there. Bring the game to the top first, and never click into anything else.
static void Raise(HWND w) { if (GetWindowLongW(w, GWL_EXSTYLE) & WS_EX_TOPMOST) return; const UINT f = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER; SetWindowPos(w, HWND_TOPMOST, 0, 0, 0, 0, f); SetWindowPos(w, HWND_NOTOPMOST, 0, 0, 0, 0, f); }
static volatile bool g_front = false; API void guvr_front(int on) { g_front = on != 0; }   // option: may GUVR bring the game window to the front?
static bool OverGame() {
    auto ours = [] { POINT p; DWORD q = 0; if (!GetCursorPos(&p)) return true; GetWindowThreadProcessId(WindowFromPoint(p), &q); return q == GetCurrentProcessId(); }; if (ours()) return true; HWND w = GameWindow(); static ULONGLONG next; if (!w || GetTickCount64() < next) return false; next = GetTickCount64() + 500;
    static int said;   // a press on the controller is a clear wish, the option is not needed for it
    if (said < 5) { said++; Log("another window lies over the game, bringing the game to the top"); } Raise(w); return ours();
}
#define g_btn g_held->btn
#define g_key g_held->key
static volatile ULONGLONG g_beat;
static DWORD WINAPI Watch(void*) { for (;;) { Sleep(250); if ((g_btn[0] || g_btn[1]) && GetTickCount64() - g_beat > 1500) for (int b = 0; b < 2; b++) if (g_btn[b]) { g_btn[b] = false; INPUT i = {}; i.type = INPUT_MOUSE; i.mi.dwFlags = b ? MOUSEEVENTF_RIGHTUP : MOUSEEVENTF_LEFTUP; SendInput(1, &i, sizeof i); Log("game stands still, mouse button released"); } } }
static bool g_clickLost; API int guvr_click_lost() { return g_clickLost; }   // the last press was kept back, another program's window lies over the game
API void guvr_mouse_button(int b, int down) { bool* st = g_btn; if (b < 0 || b > 4) return; if (st[b] == (down != 0) || (down && !Foreground())) return; if (down) { static bool w = false; if (!w) { w = true; CloseHandle(CreateThread(0, 0, Watch, 0, 0, 0)); } IntoWindow(); g_clickLost = !OverGame(); if (g_clickLost) return; } g_beat = GetTickCount64(); st[b] = down != 0; if (!down) g_btnUp[b] = GetTickCount64(); INPUT i = {}; i.type = INPUT_MOUSE; static const DWORD fl[5][2] = {{MOUSEEVENTF_LEFTUP, MOUSEEVENTF_LEFTDOWN}, {MOUSEEVENTF_RIGHTUP, MOUSEEVENTF_RIGHTDOWN}, {MOUSEEVENTF_MIDDLEUP, MOUSEEVENTF_MIDDLEDOWN}, {MOUSEEVENTF_XUP, MOUSEEVENTF_XDOWN}, {MOUSEEVENTF_XUP, MOUSEEVENTF_XDOWN}}; i.mi.dwFlags = fl[b][down ? 1 : 0]; if (b > 2) i.mi.mouseData = b == 3 ? XBUTTON1 : XBUTTON2; SendInput(1, &i, sizeof i); }
// vk + 256: the twin on the right side of the keyboard (numpad enter and the like)
API int guvr_hotkey(int vk) { static bool was[256]; bool d = (GetAsyncKeyState(vk) & 0x8000) != 0 && !g_key[vk] && Foreground(), e = d && !was[vk]; was[vk] = d; return e; }   // pressed by the player, not by us
static int g_keyTurn[512]; static ULONGLONG g_keyUp[512];
API void guvr_key(int vk, int down) { bool* st = g_key; vk &= 511; if ((st[vk] == (down != 0) && (!down || g_keyTurn[vk] == g_turn)) || (down && !Foreground())) return; st[vk] = down != 0; if (down) g_keyTurn[vk] = g_turn; else g_keyUp[vk] = GetTickCount64(); INPUT i = {}; i.type = INPUT_KEYBOARD; bool ext = vk > 255 || (vk >= 0x21 && vk <= 0x2E) || vk == 0xA3 || vk == 0xA5 || vk == 0x6F; vk &= 255; i.ki.wVk = (WORD)vk; i.ki.wScan = (WORD)MapVirtualKeyW(vk, 0); i.ki.dwFlags = (down ? 0 : KEYEVENTF_KEYUP) | (ext ? KEYEVENTF_EXTENDEDKEY : 0); SendInput(1, &i, sizeof i); }
// Is the player at the real keyboard or mouse? What we press ourselves does not count. 1: keys, 2: mouse buttons, 4: the mouse moves
API int guvr_real_keys() {
    if (!Foreground()) return 0; ULONGLONG now = GetTickCount64(); int r = 0; static const BYTE keys[] = {'W', 'A', 'S', 'D', 'E', 'Q', 'F', 'R', 'C', 'I', VK_UP, VK_DOWN, VK_LEFT, VK_RIGHT, VK_SPACE, VK_RETURN, VK_SHIFT, VK_CONTROL, VK_TAB};
    for (BYTE k : keys) if ((GetAsyncKeyState(k) & 0x8000) && !g_key[k] && now - g_keyUp[k] > 250) r |= 1; bool swap = GetSystemMetrics(SM_SWAPBUTTON) != 0; for (int b = 0; b < 2; b++) if ((GetAsyncKeyState(((b == 0) != swap) ? VK_LBUTTON : VK_RBUTTON) & 0x8000) && !g_btn[0] && !g_btn[1] && now - g_btnUp[b] > 250) r |= 2;
    static POINT last; static int far_; POINT p; if (GetCursorPos(&p)) { /* a cursor the game itself puts somewhere is no hand on the mouse: that leaves no input behind */ LASTINPUTINFO li = {sizeof li}; bool touched = !GetLastInputInfo(&li) || GetTickCount() - li.dwTime < 250; if (now - g_moved < 300 || !touched) far_ = 0; else { int d = abs(p.x - last.x) + abs(p.y - last.y); far_ = d > 0 ? far_ + d : max(0, far_ - 1); if (far_ > 60) { r |= 4; far_ = 60; } } last = p; } return r;
}
// where the mouse is in the game picture, 0..1 from the top left. 0: outside
API int guvr_mouse_at(float* o) { HWND w = GameWindow(); RECT c; POINT p; if (!w || !GetClientRect(w, &c) || c.right < 2 || c.bottom < 2 || !GetCursorPos(&p)) return 0; ScreenToClient(w, &p); o[0] = p.x / (float)(c.right - 1); o[1] = p.y / (float)(c.bottom - 1); return o[0] >= 0 && o[1] >= 0 && o[0] <= 1 && o[1] <= 1; }
// asked: the player pressed something on a controller, that is a clear wish to play this game. Without it only the option brings the window to the front.
API int guvr_focus(int asked) {
    if (!g_front && !asked) return Foreground(); HWND w = GameWindow(); if (w && IsIconic(w)) ShowWindowAsync(w, SW_RESTORE); else if (Foreground()) return 1; if (!w) return 0;
    DWORD t = GetWindowThreadProcessId(GetForegroundWindow(), nullptr), me = GetCurrentThreadId(); if (t && t != me) AttachThreadInput(me, t, TRUE); SetForegroundWindow(w); BringWindowToTop(w); if (t && t != me) AttachThreadInput(me, t, FALSE); if (Foreground()) return 1;
    // Windows keeps the focus with the program the player used last (often GUVR's own window). A tap on Alt lifts that lock, as many programs do it.
    INPUT k[2] = {}; k[0].type = k[1].type = INPUT_KEYBOARD; k[0].ki.wVk = k[1].ki.wVk = VK_MENU; k[1].ki.dwFlags = KEYEVENTF_KEYUP; SendInput(1, &k[0], sizeof(INPUT)); SetForegroundWindow(w); SendInput(1, &k[1], sizeof(INPUT)); BringWindowToTop(w);
    return Foreground();
}
API void guvr_log(const char* s) { Log("%s", s); }
static DWORD WINAPI MemoryWatch(void*);
// the machine, for the log
static void Machine() {
    typedef LONG(WINAPI* FVer)(OSVERSIONINFOW*); OSVERSIONINFOW v = {sizeof v}; if (auto f = (FVer)GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "RtlGetVersion")) f(&v); MEMORYSTATUSEX m = {sizeof m}; GlobalMemoryStatusEx(&m);
    Log("Windows %lu.%lu.%lu, memory %.1f of %.1f GB free", v.dwMajorVersion, v.dwMinorVersion, v.dwBuildNumber, m.ullAvailPhys / 1073741824.0, m.ullTotalPhys / 1073741824.0);
    ComPtr<IDXGIFactory1> f; if (SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&f)))) { ComPtr<IDXGIAdapter1> a; for (UINT i = 0; f->EnumAdapters1(i, a.ReleaseAndGetAddressOf()) == S_OK; i++) { DXGI_ADAPTER_DESC1 d; if (SUCCEEDED(a->GetDesc1(&d)) && !(d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE)) Log("graphics card %u: %ls, %.1f GB", i, d.Description, d.DedicatedVideoMemory / 1073741824.0); } }
}
// Video memory of this game in MB: used, and what Windows grants it at the moment. 0: not known
API int guvr_vram(float* o) {
    static ComPtr<IDXGIAdapter3> a;
    static ID3D11Device* of;
    static LUID last{};
    if (g_dx12 && g_binding12.device) {
        LUID id = g_binding12.device->GetAdapterLuid();
        if (!a || memcmp(&last, &id, sizeof id)) {
            ComPtr<IDXGIFactory4> factory;
            a.Reset();
            if (FAILED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))) ||
                FAILED(factory->EnumAdapterByLuid(id, IID_PPV_ARGS(&a)))) return 0;
            last = id;
        }
    } else if (!g_dev) return 0;
    else if (of != g_dev.Get()) { of = g_dev.Get(); a.Reset(); ComPtr<IDXGIDevice> d; ComPtr<IDXGIAdapter> b; if (SUCCEEDED(g_dev.As(&d)) && SUCCEEDED(d->GetAdapter(&b))) b.As(&a); }
    DXGI_QUERY_VIDEO_MEMORY_INFO i = {}; if (!a || FAILED(a->QueryVideoMemoryInfo(0, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, &i)) || !i.Budget) return 0; o[0] = i.CurrentUsage / 1048576.f; o[1] = i.Budget / 1048576.f; return 1;
}
static DWORD WINAPI StallWatch(void*);
static void StallInit();
static ID3D12Resource* SteamEye12(int i) { return g_tgt[i].Local12(); }
static ID3D12CommandQueue* SteamQueue12() { return g_binding12.queue; }
#include "openvr_win.h"

static void ConnectOpenVR() {
    if (g_steam.Open()) {
        int waiting = Waiting;
        if (!g_state.compare_exchange_strong(waiting, Connected)) g_steam.Close();
    }
    g_connecting = false;
}

static void TryConnect() {
    uni2vr::steam::Connect(g_useOpenVR, ConnectOpenVR, ConnectOpenXR);
}

API void guvr_init(int simulate, int dx12) {
    g_dx12 = dx12 != 0;
    wchar_t choice[32] = {};
    DWORD n = GetEnvironmentVariableW(L"UNI2VR_RUNTIME", choice, 32);
    g_useOpenVR = n < 32 && uni2vr::steam::Selected(simulate != 0, choice);
    if (g_useOpenVR) Log("OpenVR selected");
    StallInit(); if (HANDLE t = CreateThread(0, 0, StallWatch, 0, 0, 0)) CloseHandle(t); if (HANDLE t = CreateThread(0, 0, MemoryWatch, 0, 0, 0)) CloseHandle(t); g_sim = simulate != 0; g_simMode = simulate; g_done = CreateEventW(0, TRUE, TRUE, 0); Log("core init, simulate=%d, %d bit", simulate, (int)sizeof(void*) * 8); Machine(); if (g_sim) g_state = Connected; }
API int guvr_poll() {
    if (g_state == Waiting && !g_connecting && GetTickCount64() > g_nextTry) { g_connecting = true; g_nextTry = GetTickCount64() + 3000; std::thread(TryConnect).detach(); }
    return g_state;
}
static void FpsDrop();
void OpenXRRuntime::CloseSession() {
    shading.Drop();
    attachments12 = {};
    submission = {}; extensions = {}; warp = {}; motion = {}; flow = {}; prepared = false;
    g_set = XR_NULL_HANDLE;
    if (g_headSpace) xrDestroySpace(g_headSpace);
    if (g_space) xrDestroySpace(g_space);
    if (g_ses) xrDestroySession(g_ses);
    g_headSpace = g_space = XR_NULL_HANDLE;
    g_ses = XR_NULL_HANDLE;
    g_running = false;
    if (g_inst) xrDestroyInstance(g_inst);
    g_inst = XR_NULL_HANDLE;
}
static void DropSession() {
    if (!g_frames.Invalidate()) return;
    if (g_useOpenVR) { g_openvr.Reset(); g_steam.Close(); }
    g_fovAvailable = false;
    if (g_dx12) {
        g_d3d12.SceneFeatures(0);
        g_sceneRates12 = {};
        ULONGLONG deadline = GetTickCount64() + 500;
        while (!g_d3d12.Drain() && GetTickCount64() < deadline) Sleep(1);
        if (!g_d3d12.Retire()) {
            Log("D3D12 still in flight, retaining resources until process exit");
            g_state = Failed;
            return;
        }
    }
    if (g_dx12) Reset12();
    memset(g_in, 0, sizeof g_in);
    // Release D3D references first. The session owns any remaining swapchain handles.
    for (auto& t : g_tgt) t = Target();
    FpsDrop();
    g_d3d11.depthPass = {};
    if (!g_sim && !g_useOpenVR) g_openxr.CloseSession();
    g_nextTry = GetTickCount64() + 3000;
    g_state = g_steam.quitting ? Failed : g_sim ? Connected : Waiting;
}

uint32_t D3D11Graphics::Capabilities() const {
    const uint32_t shading = g_fovAvailable ? g_requestedFoveation.load() : 0;
    if (!g_depthRequested || g_dev9 || !g_dev || !g_vs || !g_rs) return shading;
    return shading | uni2vr::Depth | (g_warpRequested ? uni2vr::Motion : 0);
}
bool D3D11Graphics::Attach(void* tex, const LUID* adapter) {
    ID3D11Resource* res = nullptr; if (!tex) { Log("no texture"); return false; }
    if (FAILED(((IUnknown*)tex)->QueryInterface(IID_PPV_ARGS(&res)))) {
        if (!Start9(tex, adapter)) { Log("neither a Direct3D 11 nor a Direct3D 9 texture"); return false; }
    } else { g_dev.Reset(); g_ctx.Reset(); res->GetDevice(&g_dev); res->Release(); g_dev->GetImmediateContext(&g_ctx); }
    ComPtr<ID3D10Multithread> mt; if (SUCCEEDED(g_ctx.As(&mt))) mt->SetMultithreadProtected(TRUE);
    if (!g_vs && !InitD3D()) { return false; }
    { int z = 0; if (g_postState.compare_exchange_strong(z, 1)) { if (g_dev->GetCreationFlags() & D3D11_CREATE_DEVICE_SINGLETHREADED) CompilePost(g_dev); else std::thread(CompilePost, g_dev).detach(); } } ResetPost();
    return true;
}

#include "d3d12_session.h"
static bool CreateSession11(float scale, const XrGraphicsRequirementsD3D11KHR& gr) {
    ComPtr<IDXGIDevice> dd; ComPtr<IDXGIAdapter> ad; DXGI_ADAPTER_DESC ds = {}; if (SUCCEEDED(g_dev.As(&dd)) && SUCCEEDED(dd->GetAdapter(&ad))) ad->GetDesc(&ds);
    bool other = memcmp(&ds.AdapterLuid, &gr.adapterLuid, sizeof(LUID)) != 0; if (other) Log("warning: game runs on a different GPU than the headset");
    Log("feature level 0x%x (runtime wants 0x%x)", g_dev->GetFeatureLevel(), gr.minFeatureLevel);
    XrGraphicsBindingD3D11KHR gb{XR_TYPE_GRAPHICS_BINDING_D3D11_KHR}; gb.device = g_dev.Get();
    return g_openxr.CreateSession(scale, &gb, other);
}
bool OpenXRRuntime::CreateSession(float scale, const void* binding, bool other) {
    XrSessionCreateInfo ci{XR_TYPE_SESSION_CREATE_INFO, binding}; ci.systemId = g_sys;
    if (XR_FAILED(XRC(xrCreateSession(g_inst, &ci, &g_ses)))) { if (other) guvr_status("NEED_GPU"); return false; }
    waitingForMotion = 0;
    warp.Start(extensions.warp, g_inst, g_sys);
    if (g_warpRequested) {
        if (warp.width && warp.height) Log("experimental SpaceWarp negotiated, estimated motion %dx%d", warp.width, warp.height);
        else Log("SpaceWarp unavailable (requires FB space warp, KHR depth and recommended dimensions)");
    }
    XrReferenceSpaceCreateInfo rs{XR_TYPE_REFERENCE_SPACE_CREATE_INFO}; rs.referenceSpaceType = XR_REFERENCE_SPACE_TYPE_LOCAL; rs.poseInReferenceSpace.orientation.w = 1; XRC(xrCreateReferenceSpace(g_ses, &rs, &g_space)); rs.referenceSpaceType = XR_REFERENCE_SPACE_TYPE_VIEW; if (XR_FAILED(xrCreateReferenceSpace(g_ses, &rs, &g_headSpace))) g_headSpace = XR_NULL_HANDLE;
    shading.InitMasks(g_inst);
    InitInput();
    uint32_t n = 2; XrViewConfigurationView vc[2] = {{XR_TYPE_VIEW_CONFIGURATION_VIEW}, {XR_TYPE_VIEW_CONFIGURATION_VIEW}}; XRC(xrEnumerateViewConfigurationViews(g_inst, g_sys, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, 2, &n, vc));
    if (vc[0].maxImageRectWidth > 1000) { g_maxW = min(8192, (int)vc[0].maxImageRectWidth); g_maxH = min(8192, (int)vc[0].maxImageRectHeight); } g_recW = (int)vc[0].recommendedImageRectWidth; g_w = (int)(vc[0].recommendedImageRectWidth * scale) & ~3; g_h = (int)(vc[0].recommendedImageRectHeight * scale) & ~3;
    uint32_t bn = 0; XrEnvironmentBlendMode bm[8]; if (XR_SUCCEEDED(xrEnumerateEnvironmentBlendModes(g_inst, g_sys, XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO, 8, &bn, bm)) && bn) g_blend = bm[0];
    return true;
}

API int guvr_create_session(void* tex, float scale, int* w, int* h) {
    if (g_state != Connected) return 0;
    ++g_deviceGeneration;
    FrameResult xr;
    if (g_dx12) {
        XrGraphicsBindingD3D12KHR binding{XR_TYPE_GRAPHICS_BINDING_D3D12_KHR};
        if (!Bind12(tex, binding)) {
            DropSession(); g_state = Failed;
            guvr_status("D3D12 device unavailable. Check the headset GPU or disable Direct3D 12.");
            return 0;
        }
        if (g_sim) g_w = g_h = int(1400 * scale);
        else if (g_useOpenVR) {
            g_openvr.Reset();
            if (!g_steam.Configure(scale)) { DropSession(); return 0; }
        }
        else if (!g_openxr.CreateSession(scale, &binding)) { DropSession(); return 0; }
        if (!g_pass12.Init(binding.device, binding.queue)) {
            DropSession(); g_state = Failed; guvr_status("Direct3D 12 compositor unavailable."); return 0;
        }
    } else {
        PFN_xrGetD3D11GraphicsRequirementsKHR req = nullptr;
        XrGraphicsRequirementsD3D11KHR gr{XR_TYPE_GRAPHICS_REQUIREMENTS_D3D11_KHR};
        if (!g_sim && !g_useOpenVR) {
            xrGetInstanceProcAddr(g_inst, "xrGetD3D11GraphicsRequirementsKHR", (PFN_xrVoidFunction*)&req);
            if (req) XRC(req(g_inst, g_sys, &gr));
        }
        bool gpu = g_useOpenVR ? g_steam.Adapter(gr.adapterLuid) : req != nullptr;
        if (!g_d3d11.Attach(tex, gpu ? &gr.adapterLuid : nullptr)) { DropSession(); g_state = Failed; return 0; }
        if (g_sim) g_w = g_h = (int)(1400 * scale);
        else if (g_useOpenVR) {
            g_openvr.Reset();
            if (!g_steam.Configure(scale)) { DropSession(); return 0; }
        }
        else if (!CreateSession11(scale, gr)) { DropSession(); return 0; }
    }
    {
        if (!MakeTarget(xr, g_tgt[0], g_w, g_h) || !MakeTarget(xr, g_tgt[1], g_w, g_h)) {
            if (xr.first.stage) Log("%s %d", xr.first.stage, xr.first.result);
            DropSession(); if (!xr.restart) g_state = Failed; return 0;
        }
        for (int i = 2; i < 4; i++) if (!MakeTarget(xr, g_tgt[i], i == 2 ? 1920 : MenuW, i == 2 ? 1080 : MenuH, true)) {
            Log("panel %d unavailable (%d)", i, xr.last.result); xr.Retired("retire partial panel", DropChain(g_tgt[i]), i);
            g_tgt[i] = Target();
            if (xr.restart) { Log("%s %d", xr.last.stage, xr.last.result); DropSession(); return 0; }
        }
    }
    if (g_sim) g_runtime = &g_simulator;
    else if (g_useOpenVR) g_runtime = &g_openvr;
    else g_runtime = &g_openxr;
    if (!g_frames.Start(*g_runtime, g_dx12 ? static_cast<uni2vr::Graphics&>(g_compositor12) : g_d3d11, g_deviceGeneration)) { DropSession(); return 0; }
    g_positions = false;
    for (auto& v : g_view) { v = {XR_TYPE_VIEW}; v.pose.orientation.w = 1; }
    g_ew = g_w; g_eh = g_h; g_bkT.Reset(); *w = g_w; *h = g_h; Log("session ready, %dx%d per eye", g_w, g_h); g_state = Ready; return 1;
}
// Memory of this game in MB
static float OwnMemory() { PROCESS_MEMORY_COUNTERS_EX c = {sizeof c}; return K32GetProcessMemoryInfo(GetCurrentProcess(), (PROCESS_MEMORY_COUNTERS*)&c, sizeof c) ? c.PrivateUsage / 1048576.f : 0; }
API float guvr_memory() { return OwnMemory(); }
// ---- the game stands still: what does it hang on? ----
// Each thread says what it is about to do; if no new frame begins for a while, that goes into the log together with the modules on its stack and how much was read from the disk meanwhile.
static char g_mark[64] = "the game", g_rmark[32] = "idle"; static volatile ULONGLONG g_alive; static volatile DWORD g_mainId, g_rendId; static int g_lastToken = -1; static int g_lost;
static std::atomic<int> g_roomToken{-1};
static ULONGLONG g_roomSample;
API void guvr_mark(const char* s) { strncpy_s(g_mark, s, _TRUNCATE); }
static void RMark(const char* s) { strncpy_s(g_rmark, s, _TRUNCATE); }
#include "stall.h"
static DWORD WINAPI StallWatch(void*) {
    static const int at[] = {1500, 6000, 20000, 60000}; int step = 0, told = 0; ULONGLONG was = 0, start = 0; IO_COUNTERS io0 = {}; FILETIME a, b, k0, u0; auto t64 = [](FILETIME f) { return ((ULONGLONG)f.dwHighDateTime << 32 | f.dwLowDateTime) / 1e7; };
    for (;; Sleep(100)) {
        ULONGLONG x = g_alive, now = GetTickCount64(); if (!x || g_state != Ready) { step = 0; was = x; continue; }
        if (x != was) {
            if (step) { IO_COUNTERS io = {}; GetProcessIoCounters(GetCurrentProcess(), &io); FILETIME k, u; GetProcessTimes(GetCurrentProcess(), &a, &b, &k, &u); Log("the game goes on after %.1f s (read %.0f MB, processor %.1f s)", (now - start) / 1000.f, (io.ReadTransferCount - io0.ReadTransferCount) / 1048576.f, t64(k) + t64(u) - t64(k0) - t64(u0)); }
            was = x; start = x; step = 0; GetProcessIoCounters(GetCurrentProcess(), &io0); GetProcessTimes(GetCurrentProcess(), &a, &b, &k0, &u0); continue;
        }
        if (step > 3 || now < x + at[step] || told > 60) continue; if (!strncmp(g_mark, "waiting for the headset", 23) && at[step] < 6000) { if (step == 0) step = 1; continue; }   // taken off, for example
        char s[1500]; step++; told++; StackOf(g_mainId, s, sizeof s); Log("the game stands still for %.1f s, at: %s | %s", (now - x) / 1000.f, g_mark, s); if (g_rendId && g_rendId != g_mainId) { StackOf(g_rendId, s, sizeof s); Log("  its render thread, at: %s | %s", g_rmark, s); } if (step == 2) StallDetails();
    }
}
// Last resort: a game that has eaten nearly everything takes the whole PC down with it, only the reset button helps then.
static DWORD WINAPI MemoryWatch(void*) {
    for (float before = 0;; Sleep(1500)) {
        MEMORYSTATUSEX s = {sizeof s}; GlobalMemoryStatusEx(&s); float own = OwnMemory(), left = s.ullAvailPageFile / 1048576.f, all = s.ullTotalPhys / 1048576.f;
        if (left < 2000 && own > all * .5f && own > before) { Log("memory is used up (%.0f MB by this game, %.0f MB left), ending the game", own, left); guvr_status("Error: the game used up all memory and was ended"); TerminateProcess(GetCurrentProcess(), 1); }
        before = own;
    }
}
// The game quits: give the headset back in order. A process that dies with an open session can hang in the graphics driver.
API void guvr_quit() {
    int state = g_state.exchange(Failed);
    if (state == Connected && g_useOpenVR) g_steam.Close();
    if (state != Ready) return;
    // Even cancelling an unclaimed frame can release D3D objects. Keep that
    // work off the caller and retry if an early eye callback still borrows it.
    HANDLE t = CreateThread(0, 0, [](void*) -> DWORD {
        DWORD done = WaitForSingleObject(g_done, 500);
        while (done == WAIT_TIMEOUT) {
            if (g_frames.Invalidate(true)) { SetEvent(g_done); break; }
            done = WaitForSingleObject(g_done, 50);
        }
        if (done == WAIT_FAILED) return 1;
        if (g_running && !g_frames.Restart()) xrRequestExitSession(g_ses);
        DropSession();
        g_state = Failed;
        return 0;
    }, 0, 0, 0);
    if (t) {
        DWORD r = WaitForSingleObject(t, 2500);
        CloseHandle(t);
        Log(r == WAIT_OBJECT_0 ? "session closed" : "session did not close in time");
    }
}
API void guvr_terminate() { guvr_quit(); TerminateProcess(GetCurrentProcess(), 0); }
static void SetPeriod(float s);
#include "load.h"
#include "fps.h"
#include "fovea.h"
#include "compositor12.h"

static uni2vr::Pose PoseOf(const XrPosef& p) {
    const auto& q = p.orientation;
    return {p.position.x, p.position.y, p.position.z, q.x, q.y, q.z, q.w};
}
static XrPosef XrPoseOf(const uni2vr::Pose& p) { return {{p.qx, p.qy, p.qz, p.qw}, {p.x, p.y, p.z}}; }

static void PrepareViews(uni2vr::Prediction& prediction, bool fresh) {
    g_roomSample = GetTickCount64();
    if (fresh) for (int i = 0; i < 2; ++i) {
        const auto& a = g_view[i].fov;
        prediction.eye[i].realFov = {a.angleLeft, a.angleRight, a.angleUp, a.angleDown};
    }
    // Both eyes get the same, symmetric field of view. Image effects, fog, shadows and culling of most games assume that; a headset's real eye pictures are lopsided, and everything computed from them differs per eye.
    static float fx = 1, fy = 1; g_symOn = g_sym != 0; if (!g_symOn) fx = fy = 1; else if (fresh) { auto& a = g_view[0].fov; float w0 = tanf(a.angleRight) - tanf(a.angleLeft), h0 = tanf(a.angleUp) - tanf(a.angleDown); if (w0 > .1f && h0 > .1f) { float h = 0, v = 0; for (auto& e : g_view) { h = max(h, max(e.fov.angleRight, -e.fov.angleLeft)); v = max(v, max(e.fov.angleUp, -e.fov.angleDown)); } for (auto& e : g_view) e.fov = {-h, h, v, -v}; fx = 2 * tanf(h) / w0; fy = 2 * tanf(v) / h0; } }
    { int nw = (int)(g_w * fx) & ~3, nh = (int)(g_h * fy) & ~3; if (abs(nw - g_ew) > g_w / 100 || abs(nh - g_eh) > g_h / 100) { g_ew = nw; g_eh = nh; Log("eye pictures %dx%d%s", nw, nh, g_symOn ? ", same field of view for both eyes" : ""); } } { float k = min(g_out.load(), min((float)max(g_maxW, g_ew) / g_ew, (float)max(g_maxH, g_eh) / g_eh)); prediction.outputWidth = (int)(g_ew * k) & ~3; prediction.outputHeight = (int)(g_eh * k) & ~3; } g_beat = GetTickCount64();
    for (int i = 0; i < 2; ++i) {
        auto& eye = prediction.eye[i];
        eye.valid = fresh;
        const int width = g_sourceW > 0 ? g_sourceW : g_ew;
        const int height = g_sourceH > 0 ? g_sourceH : g_eh;
        eye.image = {width, height, 0, 0, width, height};
        if (!fresh) continue;
        eye.pose = PoseOf(g_view[i].pose);
        const auto& a = g_view[i].fov;
        eye.fov = {a.angleLeft, a.angleRight, a.angleUp, a.angleDown};
    }
}

void uni2vr::steam::Session::Views(const Identity&, Prediction& p, int center) {
    g_recenter |= center;
    if (p.render) for (int i = 0; i < 2; ++i) {
        const auto& view = p.eye[i];
        g_view[i].pose = XrPoseOf(view.pose);
        g_view[i].fov = {view.fov.left, view.fov.right, view.fov.up, view.fov.down};
    }
    PrepareViews(p, p.render);
}

bool Simulator::Predict(const uni2vr::Identity& id, uni2vr::Prediction& f, uni2vr::EyeExtras (&)[2], uint32_t) {
    xr = {};
    f.render = true; for (int i = 0; i < 2; i++) { XrView v{XR_TYPE_VIEW}; v.pose.orientation.w = 1; v.pose.position.x = i ? .032f : -.032f; float a = .82f, b = .70f; v.fov = {i ? -b : -a, i ? a : b, .78f, -.78f};
        if (g_simMode == 2 && g_simFrames % 300 >= 290) { // head turned 30 deg left and raised 0.4 m: checks the axis conversion
            float h = 0.2618f, x = v.pose.position.x; v.pose.orientation = {0, sinf(h), 0, cosf(h)}; v.pose.position = {x * cosf(2 * h), 0.4f, -x * sinf(2 * h)}; }
        { static float sy, sp; if (i == 0) { float t = (float)++g_simTick; sy = g_simShake * (sinf(t * .31f) * .06f + sinf(t * .083f) * .12f); sp = g_simShake * (sinf(t * .23f + 1) * .05f + sinf(t * .061f) * .08f); g_simPose[id.Slot()][0] = sy; g_simPose[id.Slot()][1] = sp; } float y = -(g_simHead[0] + sy) * .0087266f, p = (g_simHead[1] + sp) * .0087266f, s = v.pose.position.x; v.pose.orientation = {cosf(y) * sinf(p), sinf(y) * cosf(p), -sinf(y) * sinf(p), cosf(y) * cosf(p)}; v.pose.position = {s * cosf(2 * y) + g_simHead[2], g_simHead[3], -s * sinf(2 * y) - g_simHead[4]}; }
        g_view[i] = v; }
    f.tracked = true; // Synthetic poses can exercise presentation, never physical locomotion.
    PrepareViews(f, true);
    SimInput();
    return true;
}

bool OpenXRRuntime::Predict(const uni2vr::Identity& id, uni2vr::Prediction& f, uni2vr::EyeExtras (&extras)[2], uint32_t features) {
    xr = {};
    if (g_dx12) {
        // guvr_begin_frame drained all previous draws before this prediction.
        if (attachments12.count) g_pass12.hold.clear();
        attachments12.Drained(xr);
        if (xr.restart) return false;
    }
    XrEventDataBuffer e{XR_TYPE_EVENT_DATA_BUFFER}; XrResult event;
    while ((event = xrPollEvent(g_inst, &e)) == XR_SUCCESS) {
        if (e.type == XR_TYPE_EVENT_DATA_SESSION_STATE_CHANGED) {
            g_sesState = ((XrEventDataSessionStateChanged*)&e)->state; Log("session state %d", g_sesState);
            if (g_sesState == XR_SESSION_STATE_READY) { XrSessionBeginInfo bi{XR_TYPE_SESSION_BEGIN_INFO}; bi.primaryViewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO; g_running = xr.Check("xrBeginSession", xrBeginSession(g_ses, &bi)); }
            else if (g_sesState == XR_SESSION_STATE_STOPPING) { g_running = false; g_positions = false; f.discontinuity = true; shading.ResetMasks(); xr.Check("xrEndSession", xrEndSession(g_ses)); }
            else if (g_sesState == XR_SESSION_STATE_EXITING || g_sesState == XR_SESSION_STATE_LOSS_PENDING) { xr.restart = true; return false; }
            if (g_sesState == XR_SESSION_STATE_FOCUSED) { static bool first = true; if (first) g_recenter |= 1; first = false; }
        } else if (e.type == XR_TYPE_EVENT_DATA_VISIBILITY_MASK_CHANGED_KHR) {
            shading.Changed(g_ses, *(const XrEventDataVisibilityMaskChangedKHR*)&e);
        } else if (e.type == XR_TYPE_EVENT_DATA_EVENTS_LOST) {
            warp.previous = {};
            shading.ResetMasks();
        } else if (e.type == XR_TYPE_EVENT_DATA_REFERENCE_SPACE_CHANGE_PENDING) { Log("runtime recentered"); g_positions = false; f.discontinuity = true; g_recenter |= 2;
        } else if (e.type == XR_TYPE_EVENT_DATA_INSTANCE_LOSS_PENDING) { xr.restart = true; return false; }
        if (xr.first.stage) { xr.restart = true; return false; }
        e = {XR_TYPE_EVENT_DATA_BUFFER};
    }
    if (event != XR_EVENT_UNAVAILABLE && !xr.Check("xrPollEvent", event)) { return false; }
    if (!g_running) return false;
    XrFrameState fs{XR_TYPE_FRAME_STATE}; if (!xr.Check("xrWaitFrame", xrWaitFrame(g_ses, nullptr, &fs))) { return false; }
    f.time = fs.predictedDisplayTime; SetPeriod(fs.predictedDisplayPeriod / 1e9f); f.render = fs.shouldRender;
    XrViewLocateInfo li{XR_TYPE_VIEW_LOCATE_INFO}; li.viewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO; li.displayTime = f.time; li.space = g_space; XrViewState vs{XR_TYPE_VIEW_STATE}; uint32_t n = 0; XrView v[2] = {{XR_TYPE_VIEW}, {XR_TYPE_VIEW}};
    XrResult r = xrLocateViews(g_ses, &li, &vs, 2, &n, v);
    bool fresh = xr.Views(r, n, vs.viewStateFlags, v, g_view, g_positions);
    if (!fresh) f.render = false;
    const auto tracking = XR_VIEW_STATE_POSITION_VALID_BIT | XR_VIEW_STATE_POSITION_TRACKED_BIT |
                          XR_VIEW_STATE_ORIENTATION_VALID_BIT | XR_VIEW_STATE_ORIENTATION_TRACKED_BIT;
    f.tracked = fresh && n == 2 && (vs.viewStateFlags & tracking) == tracking;
    f.focused = g_sesState == XR_SESSION_STATE_FOCUSED;
    if (g_headSpace && f.render) {
        XrSpaceLocation l{XR_TYPE_SPACE_LOCATION}; const XrSpaceLocationFlags need = XR_SPACE_LOCATION_ORIENTATION_VALID_BIT | XR_SPACE_LOCATION_POSITION_VALID_BIT;
        if (xr.Check("xrLocateSpace", xrLocateSpace(g_headSpace, g_space, f.time, &l)) && (l.locationFlags & need) == need) { f.head = PoseOf(l.pose); f.headValid = true; }
    }
    if (xr.restart) return false;
    PrepareViews(f, fresh);
    if (f.render && (features & uni2vr::Visibility))
        for (uint32_t i = 0; i < 2; ++i)
            shading.masks[i].Read(shading.getMask, g_ses, id, i, f.eye[i], extras[i]);
    ReadInput(f, extras, features);
    return true;
}

// Return an opaque event ID. -2 asks Unity to retry the same callback without predicting again.
API int guvr_begin_frame(float* out) {
    g_roomToken = -1;
    if (g_state != Ready) return -1;
    // The host calls us immediately after submitting the previous pair. Keep
    // Unity running while the XR queue reads it, before opening another ticket.
    if (g_dx12 && !g_frames.Restart()) {
        if (!g_d3d12.Drain()) return -3; // consumer busy, retain tracking and input state
        SaveSnapshots12();
        if (!g_pass12.Reset()) { DropSession(); return -1; }
        for (auto& target : g_tgt) target.used = false;
        g_fpsT.used = false;
    }
    ++g_updates; g_mainId = GetCurrentThreadId();
    if (WaitForSingleObject(g_done, 200) != WAIT_OBJECT_0) {
        if (++g_lost >= 5) {
            g_lost = 0;
            // If Unity failed before setting textures, finish with an empty submission.
            if (g_dx12) { guvr_submit12(g_lastToken, 0); return -1; }
            if (g_frames.Pending() || g_frames.Publish(g_lastToken)) {
                static int said;
                if (said++ < 10) Log("the call to the render thread got lost, once more");
                return -2;
            }
        }
        return -1;
    }
    if (g_frames.Restart()) { DropSession(); return -1; }
    g_lost = 0; g_alive = GetTickCount64(); guvr_mark("waiting for the headset");
    const auto* ticket = g_frames.Predict();
    if (!ticket) {
        if (g_runtime->Result().first.stage) ReportFrame();
        if (g_frames.Restart()) DropSession();
        if (g_frames.Exhausted()) {
            g_state = Failed;
            guvr_status("Render event IDs exhausted. Restart the game to resume VR.");
        }
        return -1;
    }
    ResetEvent(g_done);
    g_lastToken = ticket->id.token;
    g_roomToken = g_lastToken;
    g_alive = GetTickCount64(); guvr_mark("Uni2VR");
    const auto& f = ticket->prediction;
    for (const auto& eye : f.eye) {
        const auto& p = eye.pose;
        float q[7] = {p.x, p.y, p.z, p.qx, p.qy, p.qz, p.qw};
        memcpy(out, q, sizeof q); out += 7;
    }
    for (int i = 0; i < 2; ++i) {
        const auto& a = f.eye[i].fov;
        *out++ = tanf(a.left); *out++ = tanf(a.right); *out++ = tanf(a.up); *out++ = tanf(a.down);
    }
    *out = f.render ? 1.f : 0.f;
    return g_lastToken;
}
// Cached poses may be drawn. Locomotion needs fresh tracking and focus on this prediction.
API int guvr_room_tracking(int token) {
    const auto* t = g_frames.PreparingFrame(token);
    if (!t) return 0;
    const auto& p = t->prediction;
    return p.render && p.tracked && p.focused && !p.discontinuity;
}
// After Publish the render thread owns the ticket. Only check its token and
// age here. Focus and tracking were checked while preparing this prediction.
namespace room {
    static bool Current(int token) {
        return g_state == Ready && g_roomToken == token && !g_recenter && GetTickCount64() - g_roomSample <= 100;
    }
}
#include "roomscale.h"
// Producer only. -1: unavailable, 0: wait for tracking or shaders, 1: usable pair.
API int guvr_portal_state(int token) {
    const auto* ticket = g_frames.PreparingFrame(token);
    if (!ticket || !ticket->prediction.render) return 0;
    if (g_dx12) return ticket->prediction.tracked;
    int state = g_postState;
    if (state == 3 || (state == 2 && (!v_icon || !g_cb2))) return -1;
    return state == 2 && ticket->prediction.tracked;
}
API int guvr_depth_ticket(int token, depth::Id* id, int recentered) {
    const auto* ticket = g_frames.PreparingFrame(token);
    if (!ticket || !id || !depth::Eligible(*ticket)) return 0;
    if (recentered) g_openxr.warp.previous = {};
    *id = depth::IdOf(*ticket);
    return (ticket->capabilities & uni2vr::Motion) ? 2 : 1;
}
API void guvr_space_warp_pose(int token, int eye, int camera, const XrPosef* world) {
    const auto* t = g_frames.PreparingFrame(token);
    if (!t || !(t->capabilities & uni2vr::Motion) || !world || eye < 0 || eye > 1) return;
    auto& v = g_openxr.motion.eye[eye];
    v.eye = eye; v.current = depth::IdOf(*t);
    v.world = *world; v.camera = camera;
}
API void guvr_depth_eye(int token, const depth::Eye* e) {
    const auto* ticket = g_frames.PreparingFrame(token);
    if (!ticket || !e || e->size != sizeof(*e) || e->version != 1) return;
    if (g_dx12) g_openxr.attachments12.frame.Set(*ticket, *e);
    else g_d3d11.Depth(*ticket).Set(*ticket, *e);
}
static bool PublishDepth12(const uni2vr::Ticket& ticket) {
    auto& frame = g_openxr.attachments12.frame;
    g_openxr.prepared = false;
    if (!frame.Validate(ticket, g_surfaces12)) return g_frames.Publish(ticket.id.token);
    uni2vr::EyeExtras extras[2];
    depth::LateExtras(ticket, frame.eyes, frame.colors, g_surfaces12.more[43] > .5f, extras);
    if (ticket.capabilities & uni2vr::Motion)
        g_openxr.prepared = g_openxr.warp.Prepare(ticket, g_openxr.motion, frame.eyes, extras);
    return g_frames.Publish(ticket.id.token, extras);
}
API void guvr_eye_size(int* w, int* h) { *w = g_ew; *h = g_eh; }
// size of the pictures the headset gets, 1 = what it asks for
API void guvr_out_scale(float s) { g_out = s < .3f ? .3f : s > 2 ? 2 : s; }
API void guvr_symmetric(int on) { g_sym = on; }
// radius of the cylinder the panel lies on, 0: flat
static std::atomic<int> g_live{0}; API void guvr_hud_live(int on) { g_live = on; }
static std::atomic<float> g_curve{0}; API void guvr_curve(float r) { g_curve = r; }
// time between two pictures of the headset in seconds, 0: unknown
static std::atomic<float> g_period{0}; API float guvr_period() { return g_period; }
// quads: UI and menu, each pos xyz, quat xyzw, width, height (metres, OpenXR axes). white: the panel once more on white ground.
// [43] Stereo Portal reuses [1..24] for the full window, with [0] and history disabled.
// more: [0] middle of the panel may go into the world, [1..12], [13..24] its centre, x and y axis as clip coordinates per eye, [25..32], [33..40] per eye: valid, rotation, position in the world
static void* g_gui; API int guvr_gui(void* t) { g_gui = g_dx12 || g_dev9 || g_postState != 2 ? nullptr : t; return g_gui != nullptr; }   // the old GUI of the next frame; 0: the panel needs it drawn in
static void* g_mirror; API int guvr_mirror(void* t) { g_mirror = g_dx12 || g_dev9 || g_postState != 2 ? nullptr : t; return g_mirror != nullptr; }   // a texture that gets the picture for the window on the desktop with the next frame; 0: not possible here
void D3D11Graphics::Capture(int slot, void* l, void* r, void* ui, void* menu, void* white, const float* more) {
    auto& f = sources[slot & 3];
    void* t[5] = {l, r, ui, nullptr, white};
    f.gui = (ID3D11Texture2D*)g_gui; g_gui = nullptr;
    f.mirror = (ID3D11Texture2D*)g_mirror; g_mirror = nullptr;
    f.menu = menu != nullptr;
    for (int i = 0; i < 5; i++) if (g_dev9) f.tex9[i] = t[i]; else f.tex[i] = (ID3D11Texture2D*)t[i];
    if (more) memcpy(f.more, more, sizeof f.more);
}
API ID3D12Resource* guvr_surface12(int token, int index, int width, int height) {
    auto t = g_frames.PreparingFrame(token);
    if (!g_dx12 || !t || t->id.graphics != g_deviceGeneration) return nullptr;
    return g_surfaces12.Borrow(g_binding12.device, *t, index, width, height);
}

static void CapturePanel(int slot, const float* quads) {
    auto& panel = g_panels[slot & 3];
    panel.curve = g_curve; panel.live = g_live != 0;
    if (quads) memcpy(panel.quad, quads, sizeof panel.quad);
}
API void guvr_layers12(int token, int mask, int menu, const float* quads, const float* more, void* left, void* right) {
    if (!g_dx12 || !g_frames.PreparingToken(token) || g_surfaces12.token != token) return;
    g_surfaces12.colors[0] = left;
    g_surfaces12.colors[1] = right;
    g_surfaces12.Set(token, mask, menu != 0, more);
    CapturePanel(token, quads);
}
API void guvr_set_frame(int slot, void* l, void* r, void* ui, void* menu, void* white, const float* quads, const float* more) {
    const auto* ticket = g_frames.PreparingFrame(slot);
    if (!ticket) return;
    g_d3d11.Capture(slot, l, r, ui, menu, white, more);
    CapturePanel(slot, quads);
    if (ticket->capabilities & uni2vr::Depth) {
        uni2vr::EyeExtras extras[2];
        const uintptr_t colors[] = {uintptr_t(l), uintptr_t(r)};
        // The portal composites a different frustum into the predicted eye.
        depth::LateExtras(*ticket, g_d3d11.Depth(*ticket).eyes, colors, more && more[43] > .5f, extras);
        if (ticket->capabilities & uni2vr::Motion)
            g_openxr.prepared = g_openxr.warp.Prepare(*ticket, g_openxr.motion, g_d3d11.Depth(*ticket).eyes, extras);
        g_frames.Publish(slot, extras);
    } else g_frames.Publish(slot);
}

static void SetPeriod(float s) { g_period = s; }
static int g_scrPhase; static bool g_scrAsked; static ComPtr<ID3D11Texture2D> g_ground[2];
// two small textures, black and white, the window starts with
API void guvr_grounds(void* black, void* white) { if (g_dx12) return; g_ground[0] = (ID3D11Texture2D*)black; g_ground[1] = (ID3D11Texture2D*)white; }
// The size a panel has in the headset, in pixels, and a bit more than that, because the headset samples it once more. Changed only when it is clearly off for a while: every change makes a new swapchain.
static void FitPanel(Target& t, FrameResult& xr, const uni2vr::Ticket& ticket, int i) {
    const auto& prediction = ticket.prediction;
    const auto& f = g_panels[ticket.id.Slot()];
    if (!g_dx12 && (!p_shrink || g_postState != 2)) return; auto& a = prediction.eye[0].fov; float open = tanf(a.right) - tanf(a.left); if (!(open > .2f)) return;
    const auto& h = prediction.headValid ? prediction.head : prediction.eye[0].pose; const float* p = f.quad + (i - 2) * 9; float x = p[0] - h.x, y = p[1] - h.y, z = p[2] - h.z, dist = sqrtf(x * x + y * y + z * z); if (!(p[7] > 0) || !(dist > .05f)) return;
    int all = t.w + 2 * t.edge, tall = t.h + 2 * t.edge; float want = p[7] / dist * (g_recW ? g_recW : g_w) / open * 1.5f * all / t.w, k = max(.2f, min(1.f, want / all)), now = (float)t.sw / all; if (k > .9f) k = 1;
    if (t.fitted && k < now * 1.18f && k > now * .8f) { t.off = 0; return; } t.off += 1; if (t.fitted && t.off < 45) return; t.off = 0; t.fitted = true; int w = k == 1 ? all : (int)(all * k) & ~3, hh = k == 1 ? tall : (int)(tall * k) & ~3; if (w == t.sw && hh == t.sh) return;
    Target n; DXGI_FORMAT fmt; if (!MakeChain(xr, n, w, hh, true, fmt)) { Log("panel: new size not possible"); xr.Retired("retire partial panel", DropChain(n), i); return; }
    xr.Retired("retire panel", DropChain(t), i);
    t.images12 = std::move(n.images12); t.format12 = n.format12;
    t.sc = n.sc; t.rtv = std::move(n.rtv); t.img = std::move(n.img); t.simTex = n.simTex; t.sw = w; t.sh = hh; Log("%s: %d x %d pixels for the headset, drawn with %d x %d", i == 2 ? "panel" : "menu", w, hh, all, tall);
}
static Tmp g_mid[2]; static int g_midW[2], g_midH[2];   // the shrunk panel and menu, before they are sharpened
static void HandPanel(Target& t, ID3D11RenderTargetView* to, ID3D11Texture2D* img, int n) {
    int w = t.w + 2 * t.edge, h = t.h + 2 * t.edge; bool same = t.sw == w && t.sh == h; float sh = g_postState == 2 && p_crisp ? g_sharp * 1.2f : 0; float ck[8] = {0, 0, 0, 0, sh};
    if (same) { if (sh > 0) { g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, ck, 0, 0); Pass(p_crisp.Get(), {t.picS.Get()}, to, w, h, true); } else g_ctx->CopySubresourceRegion(img, 0, 0, 0, 0, t.pic.Get(), 0, nullptr); return; }
    Tmp& mid = g_mid[n]; if (sh > 0 && (!mid.t || g_midW[n] != t.sw || g_midH[n] != t.sh)) { g_midW[n] = t.sw; g_midH[n] = t.sh; if (!MakeTex(mid, t.sw, t.sh, DXGI_FORMAT_R8G8B8A8_TYPELESS, DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_FORMAT_R8G8B8A8_UNORM_SRGB)) mid = Tmp(); } if (!mid.t) sh = 0;
    g_ctx->GenerateMips(t.picS.Get()); float k = (float)w / t.sw; int m = 0; while (k >= 2 && m < 3) { k /= 2; m++; }
    float cb[8] = {0, 0, (float)(w >> m), (float)(h >> m), (float)m, max(1.f, k), 0, 0}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); Pass(p_shrink.Get(), {t.picS.Get()}, sh > 0 ? mid.rtvS.Get() : to, t.sw, t.sh, true);
    if (sh > 0) { g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, ck, 0, 0); Pass(p_crisp.Get(), {mid.srvS.Get()}, to, t.sw, t.sh, true); }
}
static void FillGrounds() { for (int i = 0; i < 2; i++) if (g_ground[i]) { D3D11_TEXTURE2D_DESC d; g_ground[i]->GetDesc(&d); CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, d.Format == DXGI_FORMAT_R8G8B8A8_TYPELESS ? DXGI_FORMAT_R8G8B8A8_UNORM : d.Format == DXGI_FORMAT_B8G8R8A8_TYPELESS ? DXGI_FORMAT_B8G8R8A8_UNORM : d.Format); ComPtr<ID3D11RenderTargetView> v; if (FAILED(g_dev->CreateRenderTargetView(g_ground[i].Get(), &rd, &v))) continue; float c[4] = {(float)i, (float)i, (float)i, 0}; g_ctx->ClearRenderTargetView(v.Get(), c); } }

void D3D11Graphics::Enter(const uni2vr::Ticket& ticket) {
    g_rendId = GetCurrentThreadId(); FovMark(2, ticket); RMark("starting the picture");
    g_ctx1->SwapDeviceContextState(g_cs.Get(), &old);
    entered = true;
    if (!ticket.prediction.render) { g_uiOk = false; g_hole = 0; }
}

uni2vr::Layers D3D11Graphics::Prepare(const uni2vr::Ticket& ticket, uni2vr::Status& status) {
    auto& f = sources[ticket.id.Slot()];
    if (g_dev9) Cross9(status, (IDirect3DTexture9* const*)f.tex9, f.tex);
    bool haveEyes = f.tex[0] && f.tex[1];
    bool ui = f.tex[2] && g_tgt[2].picS, menu = f.menu && g_tgt[3].picS;
    if (menu) { f.tex[3] = MenuPicture(); menu = f.tex[3] != nullptr; }
    if (ui) { MergeUi(f.tex[2].Get(), f.tex[4].Get(), f.gui.Get()); g_holeX = g_holeY = 0; if (f.more[0] > 1.5f) { /* carried out of an inventory: what hangs on the cursor */ g_hole = g_uiOk ? .11f : 0; g_holeX = f.more[41]; g_holeY = f.more[42]; } else FindIcon(f.more[0] > .5f); } else { g_uiOk = false; g_hole = 0; }
    RMark("pictures to the headset");
    return {{haveEyes, haveEyes, ui, menu, true}};
}

bool TargetRuntime::Image(const uni2vr::Ticket& ticket, int i, uni2vr::Graphics& graphics) {
    auto write = [&](uint32_t ix) { return graphics.Write(ticket, i, ix, xr); };
    if (i == uni2vr::Fps) return FpsReady(xr, write);
    const auto& p = ticket.prediction;
    if (i == uni2vr::Left && p.outputWidth && (g_tgt[0].w != p.outputWidth || g_tgt[0].h != p.outputHeight)) {
        auto drop = [&](Target& t){ xr.Retired("retire eye", DropChain(t)); };
        if (!ResizeEyes(g_tgt, [&](Target& t){ return MakeTarget(xr, t, p.outputWidth, p.outputHeight); }, drop)) {
            Log("eye pictures: new size not possible"); g_out = 1;
        }
    }
    Target& t = g_tgt[i];
    if (i >= uni2vr::Hud) FitPanel(t, xr, ticket, i);
    return WriteTarget(xr, t, i, write);
}

bool D3D11Graphics::Write(const uni2vr::Ticket& ticket, int i, uint32_t ix, uni2vr::Status&) {
    if (i == uni2vr::Fps) return WriteFps(ix);
    auto& f = sources[ticket.id.Slot()];
    Target& t = g_tgt[i];
    if (i < 2) {
        auto& a = ticket.prediction.eye[i].fov; float tn[4] = {tanf(a.left), tanf(a.right), tanf(a.up), tanf(a.down)};
        const bool portal = f.more[43] > .5f;
        const float* quad = f.more + 1 + i * 12;
        if (!BlitEye(f.tex[i].Get(), t.rtv[ix].Get(), t.w, t.h, i, f.more + 25 + i * 8, tn, portal ? quad : nullptr)) return false;
        if (!portal) DrawIcon(t.rtv[ix].Get(), t.w, t.h, quad);
    } else {
        g_off = t.edge; bool ok = true;
        if (i == 2 && g_uiOk) DrawPanel(t.picV.Get(), t.w, t.h);
        else {
            ok = Blit(f.tex[i].Get(), t.picV.Get(), t.w, t.h, i == 3 ? 3 : -1);
            if (ok && i == 3) MenuDot(t.picV.Get(), t.w, t.h, g_off, g_off, false);
        }
        g_off = 0; if (!ok) return false;
        HandPanel(t, t.rtv[ix].Get(), t.img[ix].Get(), i - 2);
    }
    return true;
}

void D3D11Graphics::Finish(const uni2vr::Ticket& ticket, uni2vr::Layers& layers, uni2vr::Status&) {
    auto& f = sources[ticket.id.Slot()];
    bool eyes = layers.Eyes(), menu = layers.ready[uni2vr::Menu];
    bool& ui = layers.ready[uni2vr::Hud];
    if (eyes && f.mirror) DrawMirror(f.mirror.Get(), f.tex[0].Get(), ui, menu && d_on != 1 ? f.tex[3].Get() : nullptr, f.more[43] > .5f);
    if (ui && (PanelBlack(g_uiOk ? g_ui.t.Get() : f.tex[2].Get()) || g_hudOff)) ui = false;
}

void D3D11Graphics::Release(const uni2vr::Ticket& ticket) noexcept {
    sources[ticket.id.Slot()] = {};
    g_panels[ticket.id.Slot()] = {};
    if (entered) {
        g_ctx1->SwapDeviceContextState(old.Get(), nullptr);
        old.Reset();
        entered = false;
    }
}

bool Simulator::End(const uni2vr::Ticket& ticket, const uni2vr::Layers& layers) {
    const int slot = ticket.id.Slot();
    const auto& f = g_panels[slot];
    bool eyes = layers.Eyes(), ui = layers.ready[uni2vr::Hud], menu = layers.ready[uni2vr::Menu], fps = layers.ready[uni2vr::Fps];
    if (g_simSeq > 0 && eyes) { static wchar_t n[40]; swprintf_s(n, L"sim_seq_%02d.bmp", 24 - g_simSeq); if (g_simSeq == 24) if (FILE* t = _wfsopen((g_dir + L"\\sim_seq.txt").c_str(), L"w", _SH_DENYNO)) fclose(t); if (FILE* t = _wfsopen((g_dir + L"\\sim_seq.txt").c_str(), L"a", _SH_DENYNO)) { fprintf(t, "%f %f\n", g_simPose[slot & 3][0], g_simPose[slot & 3][1]); fclose(t); } if (g_dx12) {
            if (g_pass12.Begin()) {
                auto image = g_tgt[0].Local12();
                g_pass12.External(image, D3D12_RESOURCE_STATE_RENDER_TARGET);
                sequence12.Capture(image, n);
                if (!g_pass12.Submit()) sequence12.pending = nullptr;
            }
        } else DumpBmp(g_tgt[0], n); g_simSeq--; }
    if (g_dx12) {
        if (eyes && g_simFrames++ % 300 == 0) Log("D3D12 simulator stereo pair submitted (%d x %d)", g_tgt[0].w, g_tgt[0].h);
        return eyes;
    }
    if (g_simFrames % 300 == 0 && ui) Log("sim panel at %.2f %.2f %.2f, turn %.2f %.2f %.2f %.2f, %.2f x %.2f, curve %.2f, eye %dx%d", f.quad[0], f.quad[1], f.quad[2], f.quad[3], f.quad[4], f.quad[5], f.quad[6], f.quad[7], f.quad[8], f.curve, ticket.prediction.outputWidth, ticket.prediction.outputHeight); ++g_simFrames; if (g_simMode == 2 && eyes && g_simFrames % 300 == 285) DumpBmp(g_tgt[0], L"sim_neutral.bmp"); if (g_simFrames % 300 == 0) { if (eyes) { DumpBmp(g_tgt[0], L"sim_left.bmp"); DumpBmp(g_tgt[1], L"sim_right.bmp"); } if (ui) { DumpBmp(g_tgt[2], L"sim_ui.bmp"); Target o = g_tgt[2]; o.pic = nullptr; o.edge = 0; o.w = o.sw; o.h = o.sh; DumpBmp(o, L"sim_ui_out.bmp"); /* as the headset gets it */ } if (menu) DumpBmp(g_tgt[3], L"sim_menu.bmp"); if (fps) DumpBmp(g_fpsT, L"sim_fps.bmp"); }
    return eyes;
}

bool D3D11Graphics::SubmitDepth(const uni2vr::Ticket& ticket, FrameResult& xr, depth::Submission& submission,
                                XrCompositionLayerProjectionView (&views)[2], XrCompositionLayerDepthInfoKHR (&info)[2]) {
    const auto& f = sources[ticket.id.Slot()];
    if (!(ticket.extras[0].valid & ticket.extras[1].valid & uni2vr::Depth) || g_hole || g_aa >= 3 ||
        !depthPass.Supports(g_dev.Get(), f.depth, f.tex[0].Get(), f.tex[1].Get())) return false;
    if (!depthPass.always && !depthPass.Init(xr, g_dev.Get())) { submission.Disable(xr, DropSwapchain); return false; }
    const uintptr_t colors[] = {uintptr_t(f.tex[0].Get()), uintptr_t(f.tex[1].Get())};
    return submission.Submit(xr, g_ses, g_dev.Get(), ticket, f.depth.eyes, colors, views, info,
        [&](int i, ID3D11DepthStencilView* dst) {
            return depthPass.Draw(g_dev.Get(), g_ctx.Get(), g_vs.Get(), g_rs.Get(),
                                  f.depth.eyes[i], f.depth.source[i].Get(), dst);
        }, DropSwapchain);
}

static void PanelQuads(const uni2vr::Ticket& ticket, XrCompositionLayerQuad* ql) {
    const auto& f = g_panels[ticket.id.Slot()];
    const auto& p = ticket.prediction;
    for (int i = 0; i < 2; i++) { auto& q = ql[i]; const float* p = f.quad + i * 9; const Target& g = g_tgt[2 + i]; int gw = g.w + 2 * g.edge, gh = g.h + 2 * g.edge; q = {XR_TYPE_COMPOSITION_LAYER_QUAD}; q.layerFlags = XR_COMPOSITION_LAYER_BLEND_TEXTURE_SOURCE_ALPHA_BIT; q.space = g_space; q.eyeVisibility = XR_EYE_VISIBILITY_BOTH; q.subImage.swapchain = g_tgt[2 + i].sc; q.subImage.imageRect = {{0, 0}, {g.sw, g.sh}};
        q.pose.position = {p[0], p[1], p[2]}; q.pose.orientation = {p[3], p[4], p[5], p[6]}; q.size = {p[7] * gw / g.w, p[8] * gh / g.h}; }
    // A HUD that goes with the view hangs on the headset itself, not on the room: the headset moves it with every picture of its own, however slowly the game draws.
    if (f.live && p.headValid) {
        const auto head = XrPoseOf(p.head);
        auto& q = ql[0]; auto& h = head.orientation; XrQuaternionf c = {-h.x, -h.y, -h.z, h.w}, o = q.pose.orientation; float x = q.pose.position.x - head.position.x, y = q.pose.position.y - head.position.y, z = q.pose.position.z - head.position.z;
        float tx = 2 * (c.y * z - c.z * y), ty = 2 * (c.z * x - c.x * z), tz = 2 * (c.x * y - c.y * x); q.pose.position = {x + c.w * tx + c.y * tz - c.z * ty, y + c.w * ty + c.z * tx - c.x * tz, z + c.w * tz + c.x * ty - c.y * tx};
        q.pose.orientation = {c.w * o.x + c.x * o.w + c.y * o.z - c.z * o.y, c.w * o.y - c.x * o.z + c.y * o.w + c.z * o.x, c.w * o.z + c.x * o.y - c.y * o.x + c.z * o.w, c.w * o.w - c.x * o.x - c.y * o.y - c.z * o.z}; q.space = g_headSpace;
    }
}
#include "openvr_panels.h"

static void ProjectionViews(const uni2vr::Prediction& p, XrCompositionLayerProjectionView (&pv)[2]) {
    for (int i = 0; i < 2; i++) {
        const auto& a = p.eye[i].fov;
        pv[i] = {XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW};
        pv[i].pose = XrPoseOf(p.eye[i].pose);
        pv[i].fov = {a.left, a.right, a.up, a.down};
        pv[i].subImage.swapchain = g_tgt[i].sc;
        pv[i].subImage.imageRect = {{0, 0}, {g_tgt[i].w, g_tgt[i].h}};
    }
}

static void WriteDepth12(const uni2vr::Ticket& ticket, uni2vr::Layers& layers, uni2vr::Status& status) {
    if (g_runtime != &g_openxr || status.restart || !layers.Eyes() || panels12.hole || g_aa >= 3 ||
        !(ticket.extras[0].valid & ticket.extras[1].valid & uni2vr::Depth)) return;
    XrCompositionLayerProjectionView pv[2];
    ProjectionViews(ticket.prediction, pv);
    g_openxr.attachments12.Write(g_pass12, g_openxr.xr, g_ses, ticket, g_openxr.warp,
                                 g_openxr.motion, g_openxr.prepared, pv);
}

bool OpenXRRuntime::End(const uni2vr::Ticket& ticket, const uni2vr::Layers& layers) {
    const auto& f = g_panels[ticket.id.Slot()];
    const auto& p = ticket.prediction;
    static_cast<uni2vr::Layers&>(xr) = layers;
    bool eyes = layers.Eyes(), ui = layers.ready[uni2vr::Hud], menu = layers.ready[uni2vr::Menu], fps = layers.ready[uni2vr::Fps];
    XrCompositionLayerProjectionView pv[2];
    ProjectionViews(p, pv);
    XrCompositionLayerDepthInfoKHR depthInfo[2]{};
    bool withDepth = false, withWarp = false;
    if (eyes && g_dx12) attachments12.Link(ticket, pv, withDepth, withWarp);
    if (!g_dx12 && eyes && (ticket.capabilities & uni2vr::Depth)) {
        // Allocation of an optional swapchain can fail after the color images were released.
        // Still close this begun frame once, with the original projection.
        try { withDepth = g_d3d11.SubmitDepth(ticket, xr, submission, pv, depthInfo); }
        catch (...) { xr.Issue("depth setup exception", -1); submission.Disable(xr, DropSwapchain); }
    }
    XrCompositionLayerSpaceWarpInfoFB warpInfo[2]{};
    if (!g_dx12 && withDepth && prepared && (ticket.capabilities & uni2vr::Motion)) {
        ID3D11Texture2D* colors[] = {g_d3d11.EyeColor(ticket, 0), g_d3d11.EyeColor(ticket, 1)};
        try {
            withWarp = flow.Submit(xr, g_ses, g_dev.Get(), g_ctx.Get(), g_d3d11.depthPass, g_vs.Get(), g_rs.Get(),
                g_d3d11.Depth(ticket), colors, submission, warp, motion, ticket, pv, depthInfo, warpInfo, DropSwapchain);
        } catch (...) { xr.Issue("SpaceWarp setup exception", -1); flow.Disable(xr, DropSwapchain); }
    }
    XrCompositionLayerProjection pl{XR_TYPE_COMPOSITION_LAYER_PROJECTION}; pl.space = g_space; pl.viewCount = 2; pl.views = pv;
    XrCompositionLayerQuad ql[2]; PanelQuads(ticket, ql);
    const XrCompositionLayerBaseHeader* ly[16]; uint32_t n = 0; if (eyes) ly[n++] = (XrCompositionLayerBaseHeader*)&pl; XrCompositionLayerCylinderKHR cy{XR_TYPE_COMPOSITION_LAYER_CYLINDER_KHR}; XrCompositionLayerQuad st[12];
    if (ui && f.curve > .1f) {   // curved panel: a cylinder around a point in front of it, or twelve narrow flat ones
        auto& q = ql[0]; auto& o = q.pose.orientation; float r = f.curve, all = min(q.size.width / r, 5.8f); auto turn = [&](float x, float z) { float y2 = o.y * o.y, x2 = o.x * o.x, z2 = o.z * o.z; return XrVector3f{(1 - 2 * (y2 + z2)) * x + 2 * (o.x * o.z + o.y * o.w) * z, 2 * (o.x * o.y + o.z * o.w) * x + 2 * (o.y * o.z - o.x * o.w) * z, 2 * (o.x * o.z - o.y * o.w) * x + (1 - 2 * (x2 + y2)) * z}; };
        XrVector3f c = turn(0, r); c.x += q.pose.position.x; c.y += q.pose.position.y; c.z += q.pose.position.z;
        if (g_round) { cy.layerFlags = q.layerFlags; cy.space = q.space; cy.eyeVisibility = q.eyeVisibility; cy.subImage = q.subImage; cy.pose.orientation = o; cy.pose.position = c; cy.radius = r; cy.centralAngle = all; cy.aspectRatio = q.size.width / q.size.height; ly[n++] = (XrCompositionLayerBaseHeader*)&cy; }
        else for (int k = 0; k < 12; k++) { auto& s = st[k] = q; float half = all / 24, a = (k + .5f) * 2 * half - all / 2, d = r * cosf(half); XrVector3f p = turn(d * sinf(a), -d * cosf(a)); s.pose.position = {c.x + p.x, c.y + p.y, c.z + p.z}; float sn = sinf(-a / 2), cs = cosf(a / 2); s.pose.orientation = {o.x * cs - o.z * sn, o.y * cs + o.w * sn, o.z * cs + o.x * sn, o.w * cs - o.y * sn}; s.size.width = 2 * r * sinf(half); int w = q.subImage.imageRect.extent.width / 12; s.subImage.imageRect = {{k * w, 0}, {w, q.subImage.imageRect.extent.height}}; ly[n++] = (XrCompositionLayerBaseHeader*)&s; }
    } else if (ui) ly[n++] = (XrCompositionLayerBaseHeader*)&ql[0]; if (menu) ly[n++] = (XrCompositionLayerBaseHeader*)&ql[1]; XrCompositionLayerQuad fq; if (fps) { FpsLayer(fq); ly[n++] = (XrCompositionLayerBaseHeader*)&fq; }
    XrFrameEndInfo ei{XR_TYPE_FRAME_END_INFO}; ei.displayTime = p.time; ei.environmentBlendMode = g_blend; ei.layerCount = n; ei.layers = ly; RMark("handing over to the headset");
    // A rejection with both extensions first disables only SpaceWarp. Do
    // not end the same frame twice or discard the working KHR depth path.
    auto retire12 = [&](XrSwapchain& handle, bool& used) { return attachments12.Retire(handle, used); };
    bool accepted = g_dx12 ? attachments12.submission.End(xr, g_ses, ei, withDepth && !withWarp, retire12)
                           : submission.End(xr, g_ses, ei, withDepth && !withWarp, DropSwapchain);
    if (extensions.warp) {
        if (g_dx12) attachments12.flow.Finish(xr, accepted, withWarp, warp, ticket, motion, attachments12.frame, retire12);
        else flow.Finish(xr, accepted, withWarp, warp, ticket, motion, g_d3d11.Depth(ticket), DropSwapchain);
        if (withWarp && !accepted) Log("SpaceWarp disabled after frame rejection, retaining ordinary depth");
        if (withWarp) waitingForMotion = 0;
        else if (accepted && (ticket.capabilities & uni2vr::Motion) && ++waitingForMotion == 120) {
            if (!withDepth) Log("SpaceWarp waiting for stereo depth. Check direct forward rendering, HDR off, 100%% resolution, no temporal AA, crosshair or beam");
            else if (!prepared) Log("SpaceWarp waiting for matching tracked eye poses and input focus");
            else Log("SpaceWarp waiting for consecutive frames with stable projection, scale and motion images");
        }
        motion = {}; prepared = false;
        if (accepted && withWarp && !flow.reported) {
            flow.reported = true;
            Log("first stereo frame accepted with experimental SpaceWarp, estimated motion %dx%d", warp.width, warp.height);
        }
    }
    if (withDepth && accepted && !submission.reported) {
        submission.reported = true;
        Log("first stereo frame accepted with depth, %dx%d", g_tgt[0].w, g_tgt[0].h);
    }
    return accepted;
}
static void __stdcall OnRenderEvent(int slot) {   // Unity render thread
    if (slot >= 64 && slot <= 66) { if (slot & 2) { FillGrounds(); return; } g_scrPhase = slot & 1; g_scrAsked = true; return; }   // the window was given its ground for this frame
    if (!g_frames.Consume(slot)) return;
    if (!g_frames.Submitted()) g_roomToken = -1;
    ReportFrame();
    RMark("the game"); SetEvent(g_done);
}
API void* guvr_render_event() { return (void*)OnRenderEvent; }
// Unity 4 cannot call a plugin on its render thread. The game's own Present runs there, after everything that was drawn in the frame.
static std::atomic<int> g_pending{-1}; typedef HRESULT(WINAPI* FPresent)(IDXGISwapChain*, UINT, UINT); static FPresent o_present;
// Games with a render pipeline of their own draw menus only straight onto the window, never through a camera of ours. Then the window itself is the panel: nothing else is drawn there, and it starts
// in black one frame and in white the next, from which the transparency follows. Both pictures go into the panel's textures; the window gets black again before anybody sees it.
static std::atomic<bool> g_scr; static ComPtr<ID3D11Texture2D> g_scrTo[2], g_scrT[2]; static CRITICAL_SECTION g_scrCs; static bool g_scrHave[2];
static void GroundOf(IDXGISwapChain* sc, float v) { ComPtr<ID3D11Texture2D> b; ComPtr<ID3D11RenderTargetView> r; if (FAILED(sc->GetBuffer(0, IID_PPV_ARGS(&b))) || FAILED(g_dev->CreateRenderTargetView(b.Get(), nullptr, &r))) return; float c[4] = {v, v, v, 0}; g_ctx->ClearRenderTargetView(r.Get(), c); }
static void TakeScreen(IDXGISwapChain* sc) {
    ComPtr<ID3D11Texture2D> b; if (FAILED(sc->GetBuffer(0, IID_PPV_ARGS(&b)))) return; D3D11_TEXTURE2D_DESC d, e; b->GetDesc(&d); int p = g_scrPhase; EnterCriticalSection(&g_scrCs);
    if (g_scrTo[0] && g_scrTo[1]) {
        g_scrTo[0]->GetDesc(&e); static int said; if ((e.Width != d.Width || e.Height != d.Height) && said != (int)d.Width) { said = d.Width; Log("window %ux%u, panel %ux%u, format %d and %d", d.Width, d.Height, e.Width, e.Height, d.Format, e.Format); }
        if (g_scrT[p]) { D3D11_TEXTURE2D_DESC t; g_scrT[p]->GetDesc(&t); if (t.Width != d.Width || t.Height != d.Height || t.Format != d.Format) g_scrT[p].Reset(); }
        if (!g_scrT[p]) { g_scrHave[p] = false; D3D11_TEXTURE2D_DESC t = d; t.SampleDesc = {1, 0}; t.BindFlags = D3D11_BIND_SHADER_RESOURCE; t.MiscFlags = 0; g_dev->CreateTexture2D(&t, nullptr, &g_scrT[p]); }
        if (g_scrT[p]) { if (d.SampleDesc.Count > 1) g_ctx->ResolveSubresource(g_scrT[p].Get(), 0, b.Get(), 0, d.Format); else g_ctx->CopyResource(g_scrT[p].Get(), b.Get()); g_scrHave[p] = true; }
        if (g_scrHave[0] && g_scrHave[1]) {   // turned over on the way: Unity keeps its textures upside down
            ComPtr<ID3DDeviceContextState> old; g_ctx1->SwapDeviceContextState(g_cs.Get(), &old); DXGI_FORMAT f = e.Format == DXGI_FORMAT_R8G8B8A8_TYPELESS ? DXGI_FORMAT_R8G8B8A8_UNORM : e.Format == DXGI_FORMAT_B8G8R8A8_TYPELESS ? DXGI_FORMAT_B8G8R8A8_UNORM : e.Format; bool srgb = f == DXGI_FORMAT_R8G8B8A8_UNORM_SRGB || f == DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
            for (int i = 0; i < 2; i++) { CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); ComPtr<ID3D11RenderTargetView> v; HRESULT h = g_dev->CreateRenderTargetView(g_scrTo[i].Get(), &rd, &v); if (SUCCEEDED(h)) Blit(g_scrT[i].Get(), v.Get(), e.Width, e.Height, srgb ? 1 : 0); else if (said != -2) { said = -2; Log("panel texture: 0x%08lx, format %d", h, e.Format); } }
            g_ctx1->SwapDeviceContextState(old.Get(), nullptr);
        }
    }
    LeaveCriticalSection(&g_scrCs);
}
static HRESULT WINAPI h_present(IDXGISwapChain* sc, UINT a, UINT b) {
    if (g_scr && !g_dev9 && !(b & DXGI_PRESENT_TEST)) { ComPtr<ID3D11Device> d; if (SUCCEEDED(sc->GetDevice(IID_PPV_ARGS(&d))) && d == g_dev) { if (g_scrAsked) { g_scrAsked = false; TakeScreen(sc); } GroundOf(sc, 0); return o_present(sc, a, b); } }
    if (g_pending >= 0 && !g_dev9 && !(b & DXGI_PRESENT_TEST)) { ComPtr<ID3D11Device> d; if (SUCCEEDED(sc->GetDevice(IID_PPV_ARGS(&d))) && d == g_dev) { int s = g_pending.exchange(-1); if (s >= 0) OnRenderEvent(s); } }
    return o_present(sc, a, b);
}
static void Pending() { int s = g_pending.exchange(-1); if (s >= 0) OnRenderEvent(s); }
static bool HookPresent() {
    if (g_dev9) return HookPresent9();
    ComPtr<IDXGIDevice> dd; ComPtr<IDXGIAdapter> ad; ComPtr<IDXGIFactory> fa; if (FAILED(g_dev.As(&dd)) || FAILED(dd->GetAdapter(&ad)) || FAILED(ad->GetParent(IID_PPV_ARGS(&fa)))) return false;
    HWND w = CreateWindowExW(0, L"STATIC", L"", WS_POPUP, 0, 0, 16, 16, nullptr, nullptr, nullptr, nullptr); DXGI_SWAP_CHAIN_DESC d = {}; d.BufferDesc.Width = d.BufferDesc.Height = 16; d.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM; d.SampleDesc.Count = 1; d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT; d.BufferCount = 1; d.OutputWindow = w; d.Windowed = TRUE;
    ComPtr<IDXGISwapChain> sc; HRESULT h = fa->CreateSwapChain(g_dev.Get(), &d, &sc); bool ok = false; if (SUCCEEDED(h)) { void* f = (*(void***)sc.Get())[8]; ok = MH_CreateHook(f, (void*)h_present, (void**)&o_present) == MH_OK && MH_EnableHook(f) == MH_OK; } sc.Reset(); DestroyWindow(w);
    Log("Present hook: %s (0x%lx)", ok ? "ok" : "failed", h); return ok;
}
API int guvr_screen(void* black, void* white) {
    if (g_dx12) return 0;
    static int st = 0; if (!st) { InitializeCriticalSection(&g_scrCs); st = !g_dev9 && (o_present || HookPresent()) ? 1 : 2; } if (st != 1) return 0;
    EnterCriticalSection(&g_scrCs); if (g_scrTo[0].Get() != black) g_scrTo[0] = (ID3D11Texture2D*)black; if (g_scrTo[1].Get() != white) g_scrTo[1] = (ID3D11Texture2D*)white; LeaveCriticalSection(&g_scrCs); g_scr = black != nullptr; return 1;
}
API void guvr_queue_event(int slot) {
    // Older Unity fallback has no callback address. Only queue submission after
    // publication, never an early eye mark that shares the submission token.
    if (slot >= 256 && !g_frames.Pending()) return;
    static int st = 0; if (!st) st = HookPresent() ? 1 : 2; if (st == 1) g_pending = slot; else OnRenderEvent(slot); }
