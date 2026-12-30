#pragma once
#include "depth_shaders.h"
#include <vector>
#include <wrl/client.h>
#include <openxr/openxr_platform.h>

namespace depth {
using Microsoft::WRL::ComPtr;

// Both graphics providers use the same negotiation, atomic stereo attachment,
// image ownership, fallback and commit rules. Only views and draws differ.
template<class Backend>
struct XrChain {
    using Device = typename Backend::Device;
    static constexpr bool MotionTarget = Backend::color;
    XrSwapchain handle = XR_NULL_HANDLE;
    int w = 0, h = 0;
    bool used = false;
    using View = typename Backend::View;
    std::vector<ComPtr<View>> images;

    template<class Retire>
    XrResult Drop(Retire retire) {
        images.clear();
        return handle ? retire(handle, used) : XR_SUCCESS;
    }

    template<class Result>
    bool Create(Result& xr, XrSession session, Device* device, DXGI_FORMAT format, int width, int height) {
        XrSwapchainCreateInfo ci{XR_TYPE_SWAPCHAIN_CREATE_INFO};
        ci.usageFlags = XR_SWAPCHAIN_USAGE_SAMPLED_BIT | (MotionTarget ?
            XR_SWAPCHAIN_USAGE_COLOR_ATTACHMENT_BIT : XR_SWAPCHAIN_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT);
        ci.format = format;
        ci.width = width; ci.height = height;
        ci.arraySize = ci.mipCount = ci.faceCount = ci.sampleCount = 1;
        XrSwapchain created = XR_NULL_HANDLE;
        if (!xr.Check(MotionTarget ? "create motion" : "create depth", xrCreateSwapchain(session, &ci, &created))) return false;
        handle = created;
        uint32_t n = 0;
        if (!xr.Check(MotionTarget ? "motion images" : "depth images", xrEnumerateSwapchainImages(handle, 0, &n, nullptr)) || !n) return false;
        std::vector<typename Backend::Image> list(n, {Backend::type});
        if (!xr.Check(MotionTarget ? "motion images" : "depth images", xrEnumerateSwapchainImages(handle, n, &n,
            reinterpret_cast<XrSwapchainImageBaseHeader*>(list.data()))) || !n || n > list.size()) return false;
        images.resize(n);
        for (uint32_t i = 0; i < n; ++i) {
            if (!list[i].texture) return false;
            HRESULT hr = Backend::Bind(device, list[i], format, images[i], width, height);
            if (FAILED(hr)) return xr.Issue(MotionTarget ? "motion view" : "depth view", hr);
        }
        w = width; h = height;
        return true;
    }
};

template<class Chain>
struct StereoSubmission {
    Chain chains[2];
    DXGI_FORMAT format = DXGI_FORMAT_UNKNOWN;
    bool disabled = false, reported = false, rgba16 = false;
    unsigned failures = 0;

    // A lost session or failed GPU retirement leaves remaining handles to session teardown.
    template<class Result, class Retire>
    void Disable(Result& xr, Retire retire) {
        disabled = true;
        for (auto& chain : chains) {
            if (xr.restart) break;
            if (!xr.Check("retire depth", chain.Drop(retire))) xr.restart = true;
        }
    }

    template<class Result, class Retire>
    bool End(Result& xr, XrSession session, XrFrameEndInfo& info, bool withDepth, Retire retire) {
        const bool accepted = xr.End(session, info);
        // Never retry a rejected frame. Future pairs can still use color.
        if (withDepth && !accepted) Disable(xr, retire);
        return accepted;
    }

    template<class Result>
    bool Init(Result& xr, XrSession session) {
        uint32_t n = 0;
        if (!xr.Check("depth formats", xrEnumerateSwapchainFormats(session, 0, &n, nullptr)) || !n) return false;
        std::vector<int64_t> formats(n);
        if (!xr.Check("depth formats", xrEnumerateSwapchainFormats(session, n, &n, formats.data()))) return false;
        for (auto f : formats) {
            if (f == DXGI_FORMAT_R16G16B16A16_FLOAT) rgba16 = true;
            if (f == DXGI_FORMAT_D32_FLOAT) format = DXGI_FORMAT_D32_FLOAT;
            if (!format && f == DXGI_FORMAT_D24_UNORM_S8_UINT) format = DXGI_FORMAT_D24_UNORM_S8_UINT;
        }
        return format != DXGI_FORMAT_UNKNOWN || xr.Issue("no D32/D24 swapchain", 0);
    }

    template<class Result, class Draw, class Retire>
    bool Submit(Result& xr, XrSession session, typename Chain::Device* device, const uni2vr::Ticket& ticket,
                const Eye (&eyes)[2], const uintptr_t (&colors)[2], XrCompositionLayerProjectionView (&views)[2],
                XrCompositionLayerDepthInfoKHR (&info)[2], Draw draw, Retire retire) {
        if (disabled || xr.restart) return false;
        const bool attached = Attach(ticket, eyes, colors, views, info, [&](int i) -> XrSwapchain {
            if (!format && !Init(xr, session)) { Disable(xr, retire); return XR_NULL_HANDLE; }
            Chain& t = chains[i];
            const auto& e = eyes[i];
            auto drop = [&] { return t.Drop(retire); };
            if (!t.handle || t.w != e.width || t.h != e.height) {
                if (!xr.Check("retire depth", drop())) { xr.restart = true; return XR_NULL_HANDLE; }
                if (!t.Create(xr, session, device, format, e.width, e.height)) {
                    Disable(xr, retire);
                    return XR_NULL_HANDLE;
                }
            }
            bool ok = xr.Image(i, t.handle, t.images.size(), [&](uint32_t ix) {
                t.used = true;
                return draw(i, t.images[ix].Get());
            }, drop, {1000000, 1000000}); // Optional depth gets 1 ms each for readiness and cleanup.
            // Attach stops on the first failed eye. Count attempted pairs only,
            // so an ineligible frame or a successful left eye cannot mask a bad right eye.
            if (!ok && ++failures >= 3) Disable(xr, retire);
            return ok ? t.handle : XR_NULL_HANDLE;
        });
        if (attached) failures = 0;
        return attached;
    }
};

// The coordinator publishes the identity of the input pair. XR image
// ownership stays on the render thread, within the same begun frame.
template<class SceneFlow, class Chain, class VectorChain>
struct StereoWarp {
    SceneFlow gpu;
    VectorChain vectors[2];
    Chain depths[2];
    bool disabled = false, reported = false, captured = false;
    unsigned failures = 0;

    template<class Result, class Retire>
    void Disable(Result& xr, Retire retire) {
        disabled = true;
        captured = false;
        for (int i = 0; i < 2; ++i) {
            if (!xr.restart) xr.Retired("retire motion", vectors[i].Drop(retire));
            if (!xr.restart) xr.Retired("retire warp depth", depths[i].Drop(retire));
        }
        gpu = {};
    }

    template<class Result, class Draw, class Retire>
    bool SubmitPair(Result& xr, XrSession session, typename Chain::Device* dev, const Eye (&eyes)[2],
                    const StereoSubmission<Chain>& depth, const SpaceWarp& warp, Motion& motion,
                    const uni2vr::Ticket& ticket, XrCompositionLayerProjectionView (&views)[2],
                    XrCompositionLayerDepthInfoKHR (&info)[2], XrCompositionLayerSpaceWarpInfoFB (&out)[2],
                    Draw draw, Retire retire) {
        if (disabled || xr.restart || !Valid(motion.appSpace) || !(ticket.capabilities & uni2vr::Motion)) return false;
        const int w = warp.width, h = warp.height;
        if (!depth.rgba16 || !w || !h || (!gpu.Ready() && !gpu.Init(dev,w,h))) {
            xr.Issue(depth.rgba16 ? "SpaceWarp GPU setup" : "no RGBA16F motion swapchain", -1);
            Disable(xr,retire);
            return false;
        }
        // Always seed both histories, including the first frame after a reset.
        if (!draw(0,nullptr,nullptr) || !draw(1,nullptr,nullptr)) {
            xr.Issue("SpaceWarp capture", -1);
            if (++failures >= 3) Disable(xr,retire);
            return false;
        }
        captured = true;
        if (motion.discontinuity || !(ticket.extras[0].valid & ticket.extras[1].valid & uni2vr::Motion)) return false;

        for (int i = 0; i < 2; ++i) {
            auto& d = depths[i]; auto& v = vectors[i];
            if ((!d.handle && !d.Create(xr,session,dev,depth.format,w,h)) ||
                (!v.handle && !v.Create(xr,session,dev,DXGI_FORMAT_R16G16B16A16_FLOAT,w,h))) {
                Disable(xr,retire);
                return false;
            }
            auto write = [&](auto& chain, auto render) {
                return xr.Image(i,chain.handle,chain.images.size(),[&](uint32_t index) {
                    chain.used = true;
                    return render(chain.images[index].Get());
                },[&]{ return chain.Drop(retire); },{1000000,1000000});
            };
            if (!write(d,[&](auto dst){ return draw(i,nullptr,dst); }) ||
                !write(v,[&](auto dst){ return draw(i,dst,nullptr); })) {
                if (++failures >= 3) Disable(xr,retire);
                return false;
            }
            auto& eye = motion.eye[i];
            eye.image = {v.handle,{{0,0},{w,h}},0};
            eye.depth = {d.handle,{{0,0},{w,h}},0};
            eye.releasedNdcXYZ = true;
        }
        failures = 0;
        return warp.Attach(ticket,motion,eyes,views,info,out);
    }

    template<class Result, class Capture, class Retire>
    void Finish(Result& xr, bool accepted, bool attached, SpaceWarp& warp, const uni2vr::Ticket& ticket,
                const Motion& motion, const Capture& frame, Retire retire) {
        if (attached && !accepted) Disable(xr,retire);
        if (accepted && captured) gpu.Commit();
        warp.Complete(accepted && captured, IdOf(ticket), motion, frame.eyes, ticket.prediction.time);
        captured = false;
    }
};
} // namespace depth
