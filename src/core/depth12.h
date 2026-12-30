#pragma once
#include "pass12.h"
#include "depth_submission.h"
#include "frame.h"

namespace depth {
// Unity's bottom-up RGBA8 and RFloat copies are ready on the same fence.
// Keep raw Unity pointers only as identities until the pair is validated.
struct Capture12 {
    Eye eyes[2]{};
    uintptr_t colors[2]{};

    void Set(const uni2vr::Ticket& t, const Eye& e) {
        if (e.eye >= 0 && e.eye < 2 && Eligible(t) && Fits(t, e, e.eye, e.color)) eyes[e.eye] = e;
    }

    template<class Surfaces>
    bool Validate(const uni2vr::Ticket& t, const Surfaces& surfaces) {
        constexpr int required = (3 << 4) | 3; // stereo depth and color
        if (!Eligible(t) || surfaces.token != t.id.token || (surfaces.ready & required) != required ||
            eyes[0].resource == eyes[1].resource || eyes[0].color == eyes[1].color) return false;
        for (int i = 0; i < 2; ++i) {
            const auto& rgb = surfaces.input[i];
            const auto& z = surfaces.input[4+i];
            const auto& e = eyes[i];
            if (!Fits(t,e,i,uintptr_t(surfaces.colors[i])) || !rgb.texture || !z.texture ||
                rgb.texture->GetDesc().Format != DXGI_FORMAT_R8G8B8A8_TYPELESS ||
                z.texture->GetDesc().Format != DXGI_FORMAT_R32_FLOAT ||
                e.width != rgb.width || e.height != rgb.height || e.width != z.width || e.height != z.height)
                return false;
        }
        // After this point the capture only names provider-owned resources.
        for (int i = 0; i < 2; ++i) {
            colors[i] = eyes[i].color = uintptr_t(surfaces.input[i].texture.Get());
            eyes[i].resource = uintptr_t(surfaces.input[4+i].texture.Get());
        }
        return colors[0] != colors[1] && eyes[0].resource != eyes[1].resource;
    }

    View12 Z(int i) const { return {reinterpret_cast<ID3D12Resource*>(eyes[i].resource), DXGI_FORMAT_R32_FLOAT}; }
    View12 Color(int i) const { return {reinterpret_cast<ID3D12Resource*>(colors[i]), DXGI_FORMAT_R8G8B8A8_UNORM}; }
};

template<bool MotionTarget>
struct Views12 {
    using Device = Pass12;
    using Image = XrSwapchainImageD3D12KHR;
    using View = ID3D12Resource;
    static constexpr auto type = XR_TYPE_SWAPCHAIN_IMAGE_D3D12_KHR;
    static constexpr bool color = MotionTarget;
    static HRESULT Bind(Device* pass, const Image& image, DXGI_FORMAT fmt, ComPtr<View>& view, int width, int height) {
        const auto d = image.texture->GetDesc();
        const auto family = MotionTarget ? DXGI_FORMAT_R16G16B16A16_TYPELESS :
            fmt == DXGI_FORMAT_D32_FLOAT ? DXGI_FORMAT_R32_TYPELESS : DXGI_FORMAT_R24G8_TYPELESS;
        const auto flags = MotionTarget ? D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET : D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL;
        ComPtr<ID3D12Device> owner;
        if (d.Dimension != D3D12_RESOURCE_DIMENSION_TEXTURE2D || d.Width != UINT64(width) || d.Height != UINT(height) ||
            d.DepthOrArraySize != 1 || d.MipLevels != 1 || d.SampleDesc.Count != 1 || !(d.Flags & flags) ||
            (d.Format != fmt && d.Format != family) || FAILED(image.texture->GetDevice(IID_PPV_ARGS(&owner))) ||
            owner.Get() != pass->device.Get()) return E_INVALIDARG;
        view = image.texture;
        return S_OK;
    }
};

using Chain12 = XrChain<Views12<false>>;
using Submission12 = StereoSubmission<Chain12>;

constexpr char depthVS12[] =
    "float4 vs(uint i:SV_VertexID):SV_Position { float2 q=float2((i<<1)&2,i&2);"
    "return float4(q*float2(2,-2)+float2(-1,1),0,1); }";

// FrameResult releases each XR image as soon as this callback returns.
// Queue the draw, including restoration to the runtime's state, before then.
inline bool Draw12(Pass12& pass, View12 dst, D3D12_RESOURCE_STATES state, const char* source,
                   const char* entry, std::initializer_list<View12> inputs, const FlowParams* params = nullptr) {
    if (!pass.Begin()) return false;
    if (state != D3D12_RESOURCE_STATE_COMMON) pass.External(dst.resource, state);
    const bool drawn = pass.Draw(dst, source, entry, inputs, reinterpret_cast<const float*>(params),
                                 params ? 16 : 0, nullptr, 0, depthVS12);
    return pass.Submit() && drawn;
}

struct SceneFlow12 {
    static constexpr auto format = DXGI_FORMAT_R32G32B32A32_FLOAT;
    ComPtr<ID3D12Resource> current[2], prior[2];
    bool Ready() const { return prior[1] != nullptr; }
    bool Init(Pass12* pass, int width, int height) {
        for (int i = 0; i < 2; ++i)
            if (!pass->Texture(current[i], width, height, format) || !pass->Texture(prior[i], width, height, format))
                return false;
        return true;
    }
    void Commit() { for (int i = 0; i < 2; ++i) std::swap(current[i],prior[i]); }

    bool Draw(Pass12& pass, const Capture12& frame, int i, const SpaceWarp& warp, const Motion& motion,
              DXGI_FORMAT depthFormat, ID3D12Resource* mv, ID3D12Resource* z) {
        const FlowParams constants = Constants(frame.eyes[i], i, warp, motion);
        const View12 now{current[i].Get(), format};
        if (mv) return Draw12(pass, {mv, DXGI_FORMAT_R16G16B16A16_FLOAT}, D3D12_RESOURCE_STATE_RENDER_TARGET,
                              flowShader, "flow", {now, {prior[i].Get(),format}}, &constants);
        if (z) return Draw12(pass, {z, depthFormat}, D3D12_RESOURCE_STATE_DEPTH_WRITE, flowShader, "warpDepth", {now});
        return Draw12(pass, now, D3D12_RESOURCE_STATE_COMMON, flowShader, "packEye", {frame.Color(i),frame.Z(i)}, &constants);
    }
};

struct Attachments12 {
    Capture12 frame;
    Submission12 submission;
    StereoWarp<SceneFlow12, Chain12, XrChain<Views12<true>>> flow;
    Id written{};
    bool withDepth = false, withWarp = false;
    XrCompositionLayerDepthInfoKHR info[2]{};
    XrCompositionLayerSpaceWarpInfoFB out[2]{};

    // Hold retired swapchains until the provider drains the previous frame.
    // There are at most six old chains and two resized full-depth chains.
    XrSwapchain retired[8]{};
    unsigned count = 0;
    XrResult Retire(XrSwapchain& handle, bool& used) {
        if (count == 8) return XR_ERROR_RUNTIME_FAILURE;
        retired[count++] = std::exchange(handle, XR_NULL_HANDLE);
        used = false;
        return XR_SUCCESS;
    }
    void Drained(FrameResult& xr) {
        while (count && !xr.restart) xr.Retired("retire D3D12 attachment", xrDestroySwapchain(retired[--count]));
        frame = {};
        written = {};
        withDepth = withWarp = false;
    }

    void Write(Pass12& pass, FrameResult& xr, XrSession session, const uni2vr::Ticket& t,
               const SpaceWarp& warp, Motion& motion, bool prepared, XrCompositionLayerProjectionView (&views)[2]) {
        auto drop = [&](XrSwapchain& handle, bool& used) { return Retire(handle, used); };
        written = IdOf(t);
        try {
            withDepth = submission.Submit(xr,session,&pass,t,frame.eyes,frame.colors,views,info,
                [&](int i, ID3D12Resource* dst) {
                    return Draw12(pass, {dst,submission.format}, D3D12_RESOURCE_STATE_DEPTH_WRITE, shader,"main",{frame.Z(i)});
                },drop);
        } catch (...) { xr.Issue("D3D12 depth setup exception", E_FAIL); submission.Disable(xr,drop); }
        if (!withDepth || !prepared || !(t.capabilities & uni2vr::Motion)) return;
        try {
            withWarp = flow.SubmitPair(xr,session,&pass,frame.eyes,submission,warp,motion,t,views,info,out,
                [&](int i, ID3D12Resource* mv, ID3D12Resource* z) {
                    return flow.gpu.Draw(pass,frame,i,warp,motion,submission.format,mv,z);
                },drop);
        } catch (...) { xr.Issue("D3D12 SpaceWarp setup exception", E_FAIL); flow.Disable(xr,drop); }
    }

    void Link(const uni2vr::Ticket& t, XrCompositionLayerProjectionView (&views)[2], bool& depth, bool& motion) {
        if (!withDepth || !Same(written, IdOf(t))) return;
        for (int i = 0; i < 2; ++i) {
            info[i].next = views[i].next;
            views[i].next = &info[i];
            if (withWarp) { out[i].next = &info[i]; views[i].next = &out[i]; }
        }
        depth = true;
        motion = withWarp;
    }
};
} // namespace depth
