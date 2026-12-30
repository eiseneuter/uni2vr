// Exercise the live GPU passes and swapchain transaction without a headset.
// Only OpenXR is scripted. Both WARP backends run the same pixel checks.
#include <windows.h>
#define XR_USE_PLATFORM_WIN32
#ifdef TEST_D3D12
#define XR_USE_GRAPHICS_API_D3D12
#include <cstdio>
#include <cstdarg>
static void Log(const char* fmt, ...) {
    va_list args;
    va_start(args,fmt);
    vfprintf(stderr,fmt,args);
    va_end(args);
}
#include "../../src/core/depth12.h"
using Texture = ID3D12Resource;
#else
#define XR_USE_GRAPHICS_API_D3D11
#include "../../src/core/spacewarp_d3d11.h"
using Texture = ID3D11Texture2D;
#endif
#include "../../src/core/frame.h"
#include <DirectXPackedVector.h>
#include <cstdio>
#include <cstdlib>
#define CHECK(x) do { if (!(x)) { fprintf(stderr, "line %d: %s\n", __LINE__, #x); exit(1); } } while (0)
namespace vr = uni2vr;
using namespace depth;

constexpr int W = 32, H = 24;
#ifdef TEST_D3D12
#include "warp12.h"
#else
static ComPtr<ID3D11Device> device;
static ComPtr<ID3D11DeviceContext> context;
static ComPtr<ID3D11Texture2D> targets[7];
#endif
static XrSwapchain IdOfChain(int n) { return (XrSwapchain)(uintptr_t)n; }
static int chainCount, released, ends;
static bool failRight, reject;
static XrSwapchain owned;

XRAPI_ATTR XrResult XRAPI_CALL xrGetSystemProperties(XrInstance, XrSystemId, XrSystemProperties* p) {
    p->graphicsProperties.maxSwapchainImageWidth = p->graphicsProperties.maxSwapchainImageHeight = 4096;
    auto w = (XrSystemSpaceWarpPropertiesFB*)p->next;
    w->recommendedMotionVectorImageRectWidth = W;
    w->recommendedMotionVectorImageRectHeight = H;
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEnumerateSwapchainFormats(XrSession, uint32_t n, uint32_t* count, int64_t* f) {
    *count = 2;
    if (n) { f[0] = DXGI_FORMAT_D32_FLOAT; f[1] = DXGI_FORMAT_R16G16B16A16_FLOAT; }
#ifdef TEST_D3D12
    if (n && d24) f[0] = DXGI_FORMAT_D24_UNORM_S8_UINT;
#endif
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrCreateSwapchain(XrSession, const XrSwapchainCreateInfo* ci, XrSwapchain* out) {
    const bool color = ci->format == DXGI_FORMAT_R16G16B16A16_FLOAT;
#ifdef TEST_D3D12
    CHECK(color || ci->format == (d24 ? DXGI_FORMAT_D24_UNORM_S8_UINT : DXGI_FORMAT_D32_FLOAT));
#else
    CHECK(color || ci->format == DXGI_FORMAT_D32_FLOAT);
#endif
    CHECK(ci->usageFlags == (XR_SWAPCHAIN_USAGE_SAMPLED_BIT | (color ? XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT :
        XR_SWAPCHAIN_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT)));
    CHECK(ci->width == UINT(chainCount < 2 ? 2*W : W) && ci->height == UINT(chainCount < 2 ? 2*H : H));
    CHECK(++chainCount <= 6);
#ifdef TEST_D3D12
    Texture12(targets[chainCount], ci->width, ci->height,
        color ? DXGI_FORMAT_R16G16B16A16_TYPELESS : d24 ? DXGI_FORMAT_R24G8_TYPELESS : DXGI_FORMAT_R32_TYPELESS,
        color ? D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET : D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL,
        color ? D3D12_RESOURCE_STATE_RENDER_TARGET : D3D12_RESOURCE_STATE_DEPTH_WRITE);
#else
    CD3D11_TEXTURE2D_DESC d(color ? DXGI_FORMAT_R16G16B16A16_TYPELESS : DXGI_FORMAT_R32_TYPELESS,
        ci->width,ci->height,1,1,D3D11_BIND_SHADER_RESOURCE | (color ? D3D11_BIND_RENDER_TARGET : D3D11_BIND_DEPTH_STENCIL));
    CHECK(SUCCEEDED(device->CreateTexture2D(&d,nullptr,&targets[chainCount])));
#endif
    *out = IdOfChain(chainCount);
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEnumerateSwapchainImages(XrSwapchain chain, uint32_t n, uint32_t* count,
                                                          XrSwapchainImageBaseHeader* out) {
    *count = 1;
#ifdef TEST_D3D12
    if (n) {
        CHECK(out->type == XR_TYPE_SWAPCHAIN_IMAGE_D3D12_KHR);
        ((XrSwapchainImageD3D12KHR*)out)->texture = targets[(int)(uintptr_t)chain].Get();
    }
#else
    if (n) ((XrSwapchainImageD3D11KHR*)out)->texture = targets[(int)(uintptr_t)chain].Get();
#endif
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrAcquireSwapchainImage(XrSwapchain chain, const XrSwapchainImageAcquireInfo*, uint32_t* i) {
    CHECK(!owned);
    if (failRight && chain == IdOfChain(6)) return XR_ERROR_RUNTIME_FAILURE;
    *i = 0; owned = chain; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrWaitSwapchainImage(XrSwapchain chain, const XrSwapchainImageWaitInfo* wi) {
    CHECK(chain == owned && wi->timeout == 1000000);
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrReleaseSwapchainImage(XrSwapchain chain, const XrSwapchainImageReleaseInfo*) {
#ifdef TEST_D3D12
    CHECK(!testPass.opened);
#endif
    CHECK(chain == owned); ++released; owned = XR_NULL_HANDLE; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEndFrame(XrSession, const XrFrameEndInfo* e) {
    CHECK(!owned && e->layerCount == 1);
    ++ends;
    return reject ? XR_ERROR_LAYER_INVALID : XR_SUCCESS;
}
#ifndef TEST_D3D12
static XrResult Retire(XrSwapchain& sc, bool& used) {
    targets[(int)(uintptr_t)sc].Reset(); sc = XR_NULL_HANDLE; used = false; return XR_SUCCESS;
}

static float Pixel(int target, int x, int y, int channel = -1) {
    D3D11_TEXTURE2D_DESC d{};
    auto texture = targets[target].Get();
    texture->GetDesc(&d);
    d.BindFlags = 0; d.Usage = D3D11_USAGE_STAGING; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ;
    ComPtr<ID3D11Texture2D> staging;
    CHECK(SUCCEEDED(device->CreateTexture2D(&d,nullptr,&staging)));
    context->CopyResource(staging.Get(), texture);
    D3D11_MAPPED_SUBRESOURCE m{};
    CHECK(SUCCEEDED(context->Map(staging.Get(),0,D3D11_MAP_READ,0,&m)));
    const auto row = (BYTE*)m.pData + m.RowPitch*y;
    float v = channel < 0 ? ((float*)row)[x] :
        DirectX::PackedVector::XMConvertHalfToFloat(((uint16_t*)row)[x*4+channel]);
    context->Unmap(staging.Get(),0);
    return v;
}
#endif

static void Inputs(int center, int cy, float objectZ, int i, ComPtr<Texture>& color, ComPtr<Texture>& depth) {
    uint32_t c[H*2][W*2]{};
    float z[H*2][W*2]{};
    for (int y = 0; y < H*2; ++y) for (int x = 0; x < W*2; ++x) {
        bool object = abs(x/2-center) <= 1 && abs((H*2-1-y)/2-cy) <= 1;
        c[y][x] = object ? (i ? 0xffff0000 : 0xff00ff00) : 0xff101010;
        z[y][x] = object ? objectZ : .25f;
    }
#ifdef TEST_D3D12
    Texture12(color,W*2,H*2,DXGI_FORMAT_R8G8B8A8_TYPELESS,D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS,D3D12_RESOURCE_STATE_COMMON);
    Texture12(depth,W*2,H*2,DXGI_FORMAT_R32_FLOAT,D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS,D3D12_RESOURCE_STATE_COMMON);
    CHECK(testPass.Begin() && testPass.Upload(color.Get(),c,sizeof(c[0])) && testPass.Upload(depth.Get(),z,sizeof(z[0])) && testPass.Submit());
#else
    D3D11_SUBRESOURCE_DATA init{c,sizeof(c[0]),0};
    CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_R8G8B8A8_TYPELESS,W*2,H*2,1,1,D3D11_BIND_SHADER_RESOURCE);
    CHECK(SUCCEEDED(device->CreateTexture2D(&d,&init,&color)));
    d.Format = DXGI_FORMAT_D32_FLOAT; d.BindFlags = D3D11_BIND_DEPTH_STENCIL;
    init.pSysMem = z;
    CHECK(SUCCEEDED(device->CreateTexture2D(&d,&init,&depth)));
#endif
}

int main(int argc, char**) {
    SpaceWarp warp;
    warp.Start(true,XR_NULL_HANDLE,1);
    FrameResult xr;
#ifdef TEST_D3D12
    d24 = argc == 2;
    Start12();
    auto& flow = attachments.flow;
    auto& depth = attachments.submission;
#else
    CHECK(argc == 1);
    CHECK(SUCCEEDED(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_WARP,nullptr,0,nullptr,0,
        D3D11_SDK_VERSION,&device,nullptr,&context)));
    constexpr char vsText[] =
        "float4 main(uint i:SV_VertexID):SV_Position{float2 q=float2((i<<1)&2,i&2);return float4(q*float2(2,-2)+float2(-1,1),0,1);}";
    ComPtr<ID3DBlob> code;
    CHECK(SUCCEEDED(D3DCompile(vsText,sizeof(vsText)-1,nullptr,nullptr,nullptr,"main","vs_4_0",0,0,&code,nullptr)));
    ComPtr<ID3D11VertexShader> vs;
    CHECK(SUCCEEDED(device->CreateVertexShader(code->GetBufferPointer(),code->GetBufferSize(),nullptr,&vs)));
    CD3D11_RASTERIZER_DESC rd(D3D11_DEFAULT); rd.CullMode = D3D11_CULL_NONE;
    ComPtr<ID3D11RasterizerState> rs;
    CHECK(SUCCEEDED(device->CreateRasterizerState(&rd,&rs)));
    Adapter adapter;
    WarpSubmission flow;
    Submission depth;
    CHECK(adapter.Init(xr,device.Get()));
#endif
    int previous = 0;
    for (int k = 1; k <= 9; ++k) {
        xr = {};
        xr.begun = xr.ready[0] = xr.ready[1] = true;
        vr::Ticket t{};
        t.id = {1,uint64_t(k),7,k+256};
        t.capabilities = vr::Depth | (flow.disabled ? 0 : vr::Motion);
        t.prediction.time = k*20000000;
        t.prediction.render = t.prediction.tracked = t.prediction.focused = true;
        t.prediction.discontinuity = k == 5;
        Motion motion{};
        XrCompositionLayerProjectionView views[2]{};
#ifdef TEST_D3D12
        CHECK(testPass.Reset());
        attachments.Drained(xr);
        auto& frame = attachments.frame;
        auto& info = attachments.info;
        auto& out = attachments.out;
        auto& ptrs = frame.colors;
        Sources12 inputs;
#else
        Capture frame;
        ComPtr<ID3D11Texture2D> rgb[2];
        ID3D11Texture2D* colors[2]{};
        uintptr_t ptrs[2]{};
        XrCompositionLayerDepthInfoKHR info[2]{};
        XrCompositionLayerSpaceWarpInfoFB out[2]{};
#endif
        for (int i = 0; i < 2; ++i) {
#ifdef TEST_D3D12
            auto& color = inputs.input[i].texture;
            auto& z = inputs.input[4+i].texture;
            inputs.colors[i] = &inputs.input[i];
            uintptr_t original = uintptr_t(inputs.colors[i]), resource = uintptr_t(&inputs.input[4+i]);
#else
            auto& color = rgb[i];
            auto& z = frame.source[i];
#endif
            Inputs(k == 1 ? 12 : (i ? 8 : 16), k == 5 ? 10 : 6, k == 1 ? .4f : .5f, i, color, z);
#ifndef TEST_D3D12
            colors[i] = rgb[i].Get(); ptrs[i] = uintptr_t(colors[i]);
            uintptr_t original = ptrs[i], resource = uintptr_t(z.Get());
#endif
            auto& a = t.prediction.eye[i];
            a.valid = true;
            float f = atanf(1), b = tanf(f);
            a.fov = {-f,f,f,-f}; a.image = {W*2,H*2,0,0,W*2,H*2};
            a.pose.x = (i ? .03f : -.03f) + (k >= 4 ? .04f : 0);
            views[i].fov = {-f,f,f,-f};
            views[i].subImage = {IdOfChain(10+i),{{0,0},{W*2,H*2}},0};
            frame.eyes[i] = {sizeof(Eye),1,IdOf(t),i,W*2,H*2,k < 5 ? 1 : 0,1,101,1,-b,b,b,-b,original,resource};
            auto& e = motion.eye[i];
            e.eye = i; e.current = IdOf(t); e.camera = 123;
            e.world = {{0,0,0,1},{a.pose.x + (k >= 3 ? .1f : 0),0,0}};
        }
#ifdef TEST_D3D12
        CHECK(!frame.Validate(t,inputs));
        inputs.token = t.id.token;
        std::swap(inputs.colors[0],inputs.colors[1]);
        CHECK(!frame.Validate(t,inputs));
        std::swap(inputs.colors[0],inputs.colors[1]);
        inputs.ready &= ~32;
        CHECK(!frame.Validate(t,inputs));
        inputs.ready |= 32;
        --inputs.input[5].height;
        CHECK(!frame.Validate(t,inputs));
        ++inputs.input[5].height;
        CHECK(frame.Validate(t,inputs));
#endif
        LateExtras(t,frame.eyes,ptrs,false,t.extras);
        const bool prepared = warp.Prepare(t,motion,frame.eyes,t.extras);
        vr::Validate(t,previous);
        failRight = k == 7; reject = k == 8;
#ifdef TEST_D3D12
        attachments.Write(testPass,xr,XR_NULL_HANDLE,t,warp,motion,prepared,views);
        views[0].next = views[1].next = nullptr;
        bool withDepth = false, attached = false;
        auto wrong = t;
        ++wrong.id.pair;
        attachments.Link(wrong,views,withDepth,attached);
        CHECK(!withDepth && !attached && !views[0].next && !views[1].next);
        attachments.Link(t,views,withDepth,attached);
        CHECK(withDepth);
#else
        CHECK(adapter.Supports(device.Get(),frame,colors[0],colors[1]));
        CHECK(depth.Submit(xr,XR_NULL_HANDLE,device.Get(),t,frame.eyes,ptrs,views,info,
            [&](int i, auto dst){ return adapter.Draw(device.Get(),context.Get(),vs.Get(),rs.Get(),frame.eyes[i],
                frame.source[i].Get(),dst); },Retire));
        bool attached = prepared && flow.Submit(xr,XR_NULL_HANDLE,device.Get(),context.Get(),adapter,
            vs.Get(),rs.Get(),frame,colors,depth,warp,motion,t,views,info,out,Retire);
#endif
        CHECK(attached == (k == 2 || k == 3 || k == 4 || k == 6 || k == 8));
        for (int i = 0; i < 2; ++i) {
            if (!attached) CHECK(views[i].next == &info[i]);
            else {
                CHECK(views[i].next == &out[i] && out[i].next == &info[i]);
                CHECK(Full(out[i].motionVectorSubImage,W,H) && Full(out[i].depthSubImage,W,H));
                CHECK(fabsf(out[i].appSpaceDeltaPose.position.x - (k == 3 ? .1f : 0)) < .0001f);
            }
        }
        if (k == 2) {
            CHECK(fabsf(Pixel(1,32,12)-.5f) < 1e-6f && fabsf(Pixel(2,16,12)-.5f) < 1e-6f);
            CHECK(fabsf(Pixel(2,16,35)-.25f) < 1e-6f);
            CHECK(released == 8 && fabsf(Pixel(3,16,6)-.5f) < 1e-6f && fabsf(Pixel(3,16,17)-.25f) < 1e-6f);
            CHECK(Pixel(4,16,6,0) == .25f && Pixel(6,8,6,0) == -.25f);
            CHECK(fabsf(Pixel(4,16,6,2)-.1f) < .001f && Pixel(4,16,6,1) == 0);
        }
        if (k == 6) {
            CHECK(fabsf(Pixel(4,16,6,1) - 8.f/H) < .001f && out[0].nearZ == 1);
        }
        if (k == 3 || k == 4) {
            float dx = k == 3 ? .1f : .04f;
            CHECK(fabsf(Pixel(4,22,12,0) + dx*(.25f+.75f/101)) < .0001f);
        }
        XrCompositionLayerProjection projection{XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        projection.viewCount = 2; projection.views = views;
        auto header = (const XrCompositionLayerBaseHeader*)&projection;
        XrFrameEndInfo end{XR_TYPE_FRAME_END_INFO};
        end.layerCount = 1; end.layers = &header;
        bool accepted = depth.End(xr,XR_NULL_HANDLE,end,!attached,Retire);
        flow.Finish(xr,accepted,attached,warp,t,motion,frame,Retire);
        CHECK(accepted == !reject && !depth.disabled && !xr.restart && ends == k);
        CHECK(flow.disabled == (k >= 8));
#ifdef TEST_D3D12
        if (k == 8) CHECK(attachments.count == 4 && targets[6]);
        if (k == 9) CHECK(!attachments.count && !targets[6]);
        Wait12();
#endif
        previous = accepted ? k : 0;
    }
#ifdef TEST_D3D12
    puts(d24 ? "D3D12 WARP D24 depth and SpaceWarp passed" : "D3D12 WARP D32 depth and SpaceWarp passed");
#else
    puts("D3D11 WARP depth and SpaceWarp passed");
#endif
}
