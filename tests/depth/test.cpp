// Offline production logic. Script only the OpenXR entry points, no runtime or device.
#include <windows.h>
#define XR_USE_PLATFORM_WIN32
#define XR_USE_GRAPHICS_API_D3D11
#include "../../src/core/depth_d3d11.h"
#include "../../src/core/spacewarp_d3d11.h"
#include "../../src/core/frame.h"
#include <cstdio>
#include <cstdlib>
#include <string>
#define CHECK(x) do { if (!(x)) { fprintf(stderr, "line %d: %s\n", __LINE__, #x); exit(1); } } while (0)
using namespace depth;
namespace vr = uni2vr;
static XrSwapchain ChainId(int i) { return (XrSwapchain)(uintptr_t)i; }
static std::string calls;
struct Script {
    XrResult acquire = XR_SUCCESS, wait = XR_SUCCESS, cleanup = XR_SUCCESS, release = XR_SUCCESS;
    XrResult retire = XR_SUCCESS, end = XR_SUCCESS;
    bool draw = true, partial = false;
    XrSwapchain acquired = XR_NULL_HANDLE;
    uint32_t layers = 0;
} script;
static int properties;
XRAPI_ATTR XrResult XRAPI_CALL xrGetSystemProperties(XrInstance, XrSystemId, XrSystemProperties* p) {
    p->graphicsProperties.maxSwapchainImageWidth = p->graphicsProperties.maxSwapchainImageHeight = 4096;
    auto w = (XrSystemSpaceWarpPropertiesFB*)p->next;
    CHECK(w && w->type == XR_TYPE_SYSTEM_SPACE_WARP_PROPERTIES_FB);
    ++properties;
    w->recommendedMotionVectorImageRectWidth = 64;
    w->recommendedMotionVectorImageRectHeight = 48;
    return XR_SUCCESS;
}
// Fail the second eye so the first image is already released.
XRAPI_ATTR XrResult XRAPI_CALL xrAcquireSwapchainImage(XrSwapchain sc, const XrSwapchainImageAcquireInfo*, uint32_t* ix) {
    calls += 'A'; *ix = 0; script.acquired = sc;
    return sc == ChainId(4) ? script.acquire : XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrWaitSwapchainImage(XrSwapchain sc, const XrSwapchainImageWaitInfo* wi) {
    CHECK(sc == script.acquired && wi->timeout >= 0 && wi->timeout <= 1000000);
    const bool cleanup = calls.back() == 'W';
    calls += 'W';
    return sc == ChainId(4) ? (cleanup ? script.cleanup : script.wait) : XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrReleaseSwapchainImage(XrSwapchain sc, const XrSwapchainImageReleaseInfo*) {
    CHECK(sc == script.acquired);
    calls += 'R'; return sc == ChainId(4) ? script.release : XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEndFrame(XrSession, const XrFrameEndInfo* info) {
    calls += 'E'; script.layers = info->layerCount; return script.end;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEnumerateSwapchainFormats(XrSession, uint32_t n, uint32_t* count, int64_t* formats) {
    *count = 2;
    if (n) { formats[0] = DXGI_FORMAT_D24_UNORM_S8_UINT; formats[1] = DXGI_FORMAT_D32_FLOAT; }
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrCreateSwapchain(XrSession, const XrSwapchainCreateInfo*, XrSwapchain* out) {
    if (script.partial) { *out = ChainId(5); return XR_SUCCESS; }
    return XR_ERROR_SWAPCHAIN_FORMAT_UNSUPPORTED;
}
XRAPI_ATTR XrResult XRAPI_CALL xrEnumerateSwapchainImages(XrSwapchain, uint32_t, uint32_t*, XrSwapchainImageBaseHeader*) {
    return XR_ERROR_RUNTIME_FAILURE;
}

static void Negotiation() {
    Extensions x;
    XrExtensionProperties ep[2]{};
    strcpy_s(ep[0].extensionName, XR_FB_SPACE_WARP_EXTENSION_NAME);
    x.Select(ep, true, true); CHECK(!x.depth && !x.warp);
    strcpy_s(ep[1].extensionName, XR_KHR_COMPOSITION_LAYER_DEPTH_EXTENSION_NAME);
    x.Select(ep, false, true); CHECK(!x.depth && !x.warp);
    x.Select(ep, true, false); CHECK(x.depth && !x.warp);
    x.Select(ep, true, true); CHECK(x.depth && x.warp);
    const char* names[4] = {"graphics", "cylinder"};
    uint32_t count = 2, attempts = 0;
    CHECK(x.CreateInstance(names, count, [&] {
        ++attempts;
        CHECK(count == 5 - attempts);
        if (count == 4) CHECK(!strcmp(names[3], XR_FB_SPACE_WARP_EXTENSION_NAME));
        if (count >= 3) CHECK(!strcmp(names[2], XR_KHR_COMPOSITION_LAYER_DEPTH_EXTENSION_NAME));
        return count > 2 ? XR_ERROR_EXTENSION_NOT_PRESENT : XR_SUCCESS;
    }) == XR_SUCCESS);
    CHECK(count == 2 && attempts == 3 && !x.depth && !x.warp);
}

struct Pair {
    Id id{1, 2};
    vr::Ticket ticket{};
    Eye eye[2]{};
    uintptr_t colors[2]{11, 12};
    XrCompositionLayerProjectionView views[2]{};
    XrCompositionLayerDepthInfoKHR info[2]{};
    FrameResult result;
    Submission submission;
    Pair() {
        script = {};
        Next();
        ticket.id = {id.generation, id.pair, 7, 258};
        ticket.capabilities = vr::Depth;
        ticket.prediction.render = ticket.prediction.tracked = true;
        for (int i = 0; i < 2; ++i) {
            auto& chain = submission.chains[i];
            chain.handle = ChainId(3+i); chain.w = 64; chain.h = 48; chain.images.resize(1);
            auto& v = views[i]; v.type = XR_TYPE_COMPOSITION_LAYER_PROJECTION_VIEW;
            v.next = this; v.fov = {i ? -.7f : -.8f, i ? .8f : .7f, .75f, -.75f};
            v.subImage = {ChainId(i + 1), {{0,0},{64,48}}, 0};
            auto& view = ticket.prediction.eye[i];
            view.valid = true;
            view.fov = {v.fov.angleLeft, v.fov.angleRight, v.fov.angleUp, v.fov.angleDown};
            view.image = {64,48,0,0,64,48};
            eye[i] = {sizeof(Eye), 1, id, i, 64, 48, 1, .25f, 200.f, .5f, tanf(v.fov.angleLeft),
                      tanf(v.fov.angleRight), tanf(v.fov.angleUp), tanf(v.fov.angleDown), colors[i], uintptr_t(21+i)};
        }
    }
    void Next() {
        calls.clear();
        result = {};
        result.begun = result.ready[0] = result.ready[1] = true;
        views[0].next = views[1].next = this;
    }
    XrResult Retire(XrSwapchain& sc, bool& used) {
        CHECK(sc && submission.chains[sc == ChainId(3) ? 0 : 1].images.empty());
        calls += sc == ChainId(3) ? 'l' : 'r'; // retire left or right
        sc = XR_NULL_HANDLE; used = false;
        return script.retire;
    }
    bool End(bool withDepth) {
        XrCompositionLayerProjection layer{XR_TYPE_COMPOSITION_LAYER_PROJECTION};
        layer.views = views; layer.viewCount = 2;
        auto header = reinterpret_cast<const XrCompositionLayerBaseHeader*>(&layer);
        XrFrameEndInfo frame{XR_TYPE_FRAME_END_INFO};
        frame.layerCount = 1; frame.layers = &header;
        return submission.End(result, XR_NULL_HANDLE, frame, withDepth,
            [&](XrSwapchain& sc, bool& used) { return Retire(sc, used); });
    }
    bool Submit() {
        LateExtras(ticket, eye, colors, false, ticket.extras);
        vr::Validate(ticket, 0);
        return Submit(ticket);
    }
    bool Submit(const vr::Ticket& published) {
        return submission.Submit(result, XR_NULL_HANDLE, nullptr, published, eye, colors, views, info,
            [](int i, ID3D11DepthStencilView*) { calls += 'D'; return !i || script.draw; },
            [&](XrSwapchain& sc, bool& used) { return Retire(sc, used); });
    }
};
template<class Change> static void Reject(Change change) {
    Pair p; change(p.eye[1], p.views[1]);
    CHECK(!p.Submit() && calls.empty() && p.views[0].next == &p && p.views[1].next == &p);
}
static void Stereo() {
    Pair p; CHECK(p.Submit() && calls == "AWDRAWDR");
    CHECK(p.submission.format == DXGI_FORMAT_D32_FLOAT);
    CHECK(p.views[1].next == &p.info[1] && p.info[1].next == &p);
    CHECK(p.info[0].subImage.swapchain == ChainId(3) && p.info[1].subImage.swapchain == ChainId(4));
    CHECK(p.info[0].minDepth == 0 && p.info[0].maxDepth == 1 && p.info[0].nearZ == 100 && p.info[0].farZ == .125f);
    Pair normal; normal.eye[0].reversed = normal.eye[1].reversed = 0;
    CHECK(normal.Submit() && normal.info[1].nearZ == .125f && normal.info[1].farZ == 100);
    Pair failed; script.release = XR_ERROR_RUNTIME_FAILURE;
    CHECK(!failed.Submit() && failed.result.Eyes() && !failed.result.restart && calls == "AWDRAWDRr");
    CHECK(!failed.submission.chains[1].handle && failed.submission.chains[1].images.empty());
    CHECK(failed.views[0].next == &failed && failed.views[1].next == &failed);
    Pair lost; script.release = XR_ERROR_SESSION_LOST;
    CHECK(!lost.Submit() && lost.result.restart && calls == "AWDRAWDR");
    Pair resize; resize.submission.chains[1].w = 32;
    CHECK(!resize.Submit() && resize.submission.disabled && resize.result.Eyes() && calls == "AWDRrl");
    CHECK(resize.views[0].next == &resize && resize.views[1].next == &resize);
    Reject([](Eye& e, auto&) { e.size--; });
    Reject([](Eye& e, auto&) { e.version++; });
    Reject([](Eye& e, auto&) { e.id.generation++; });
    Reject([](Eye& e, auto&) { e.id.pair--; });
    Reject([](Eye& e, auto&) { e.eye = 0; });
    Reject([](Eye& e, auto&) { e.color++; });
    Reject([](Eye& e, auto&) { e.resource = 0; });
    Reject([](Eye& e, auto&) { e.resource = e.color; });
    Reject([](Eye& e, auto&) { e.resource = 21; });
    Reject([](Eye& e, auto&) { e.nearZ = NAN; });
    Reject([](Eye& e, auto&) { e.nearZ = e.farZ; });
    Reject([](Eye& e, auto&) { e.farZ = INFINITY; });
    Reject([](Eye& e, auto&) { e.metresPerUnit = 0; });
    Reject([](Eye& e, auto&) { e.metresPerUnit = 1; });
    Reject([](Eye& e, auto&) { e.reversed = 2; });
    Reject([](Eye& e, auto&) { e.left += .01f; });
    Reject([](Eye&, auto& v) { v.subImage.imageRect.offset.y++; });
    Reject([](Eye&, auto& v) { v.subImage.imageRect.extent.width--; });
    Reject([](Eye&, auto& v) { v.subImage.imageArrayIndex++; });
}

static void Failures() {
    Pair timeout;
    script.wait = XR_TIMEOUT_EXPIRED;
    CHECK(!timeout.Submit() && calls == "AWDRAWWR" && !timeout.result.restart);
    CHECK(timeout.views[0].next == &timeout && timeout.views[1].next == &timeout);
    CHECK(timeout.End(false) && script.layers == 1 && !timeout.submission.disabled);
    timeout.Next();
    script.cleanup = XR_TIMEOUT_EXPIRED;
    CHECK(!timeout.Submit() && calls == "AWDRAWWr" && !timeout.submission.chains[1].handle);
    CHECK(timeout.End(false) && script.layers == 1);

    // Cleanup can succeed every time while the image is never ready for drawing.
    Pair slow;
    script.wait = XR_TIMEOUT_EXPIRED;
    for (int i = 0; i < 3; ++i) {
        slow.Next();
        CHECK(!slow.Submit() && slow.submission.disabled == (i == 2));
        CHECK(calls == (i == 2 ? "AWDRAWWRlr" : "AWDRAWWR"));
        CHECK(slow.End(false) && script.layers == 1);
    }

    Pair repeated;
    script.draw = false;
    for (int i = 0; i < 2; ++i) {
        CHECK(!repeated.Submit() && calls == "AWDRAWDR" && !repeated.submission.disabled);
        CHECK(repeated.submission.failures == unsigned(i + 1) && repeated.End(false));
        repeated.Next();
    }
    script.draw = true;
    CHECK(repeated.Submit() && repeated.End(true)); // successful pair resets the streak
    repeated.Next();
    script.acquire = XR_ERROR_RUNTIME_FAILURE;
    CHECK(!repeated.Submit() && !repeated.submission.disabled && repeated.End(false));
    repeated.Next();
    script.acquire = XR_SUCCESS; script.wait = XR_TIMEOUT_EXPIRED;
    CHECK(!repeated.Submit() && !repeated.submission.disabled && repeated.End(false));
    repeated.Next();
    ++repeated.eye[1].id.pair; // no attempt, neither count nor reset
    CHECK(!repeated.Submit() && calls.empty() && !repeated.submission.disabled && repeated.End(false));
    --repeated.eye[1].id.pair;
    repeated.Next();
    script.wait = XR_SUCCESS; script.release = XR_ERROR_RUNTIME_FAILURE;
    CHECK(!repeated.Submit() && repeated.submission.disabled && calls == "AWDRAWDRrl");
    CHECK(repeated.End(false) && !repeated.result.restart);
    for (auto& chain : repeated.submission.chains) CHECK(!chain.handle && chain.images.empty() && !chain.used);
    repeated.Next();
    CHECK(!repeated.Submit() && calls.empty() && repeated.End(false));

    Pair partial;
    partial.submission.chains[1].w = 32; script.partial = true;
    CHECK(!partial.Submit() && partial.submission.disabled && calls == "AWDRrlr");
    CHECK(partial.End(false) && !partial.result.restart);

    Pair colorOnly;
    script.end = XR_ERROR_LAYER_INVALID;
    CHECK(!colorOnly.End(false) && !colorOnly.submission.disabled && calls == "E");

    Pair rejected;
    script.end = XR_ERROR_LAYER_INVALID;
    CHECK(rejected.Submit() && !rejected.End(true) && calls == "AWDRAWDRElr");
    CHECK(rejected.submission.disabled && !rejected.result.restart && !rejected.result.begun);
    rejected.Next();
    script.end = XR_SUCCESS;
    CHECK(!rejected.Submit() && rejected.End(false) && calls == "E" && script.layers == 1);

    Pair lost;
    script.wait = XR_TIMEOUT_EXPIRED; script.cleanup = XR_ERROR_INSTANCE_LOST;
    CHECK(!lost.Submit() && lost.result.restart && !lost.End(false) && calls == "AWDRAWW");
    Pair pending;
    script.end = XR_SESSION_LOSS_PENDING;
    CHECK(pending.Submit() && !pending.End(true) && pending.result.restart && calls == "AWDRAWDRE");
    Pair busy;
    script.end = XR_ERROR_LAYER_INVALID; script.retire = XR_ERROR_RUNTIME_FAILURE;
    CHECK(busy.Submit() && !busy.End(true) && busy.result.restart && calls == "AWDRAWDREl");
    CHECK(busy.submission.disabled && busy.submission.chains[1].handle);
    Pair retireFailed;
    script.release = script.retire = XR_ERROR_RUNTIME_FAILURE;
    CHECK(!retireFailed.Submit() && retireFailed.result.restart && !retireFailed.End(false));
    CHECK(calls == "AWDRAWDRrE" && !script.layers);
}

// Predict unrelated extras first, then use the same late merge and submission as Unity.
struct Renderer : vr::Graphics {
    int releases = 0;
    uint32_t features = vr::Gaze | vr::Visibility | vr::Depth;
    uint32_t Capabilities() const override { return features; }
    vr::Layers Prepare(const vr::Ticket&, vr::Status&) override { return {{true,true}}; }
    bool Write(const vr::Ticket&, int, uint32_t, vr::Status&) override { return true; }
    void Finish(const vr::Ticket&, vr::Layers&, vr::Status&) override {}
    void Release(const vr::Ticket&) noexcept override { ++releases; }
};

struct Headset : vr::Runtime {
    Pair p;
    bool depth = false, tracked = true;
    int ends = 0, cancelled = 0;
    uint32_t Capabilities() const override { return vr::Gaze | vr::Visibility | vr::Depth | vr::Motion; }
    vr::Status& Result() override { return p.result; }
    bool Predict(const vr::Identity& id, vr::Prediction& pred, vr::EyeExtras (&extras)[2], uint32_t) override {
        pred = p.ticket.prediction; pred.time = 900; pred.tracked = tracked;
        for (uint32_t i = 0; i < 2; ++i) {
            const auto& v = pred.eye[i];
            auto& x = extras[i];
            x.valid = vr::Gaze | vr::Visibility;
            x.sampleTime = 895; x.maxAge = 10; x.u = .25f; x.v = .75f;
            x.visibility = {id, i, v.fov, v.image, 99+i};
            p.eye[i].id = {id.session, id.pair};
            p.views[i].next = this;
        }
        calls.clear();
        return true;
    }
    bool Begin(const vr::Ticket&) override { return true; }
    bool Image(const vr::Ticket& t, int i, vr::Graphics& g) override { return g.Write(t, i, 0, Result()); }
    bool End(const vr::Ticket& t, const vr::Layers& layers) override {
        ++ends;
        CHECK(layers.Eyes());
        for (int i = 0; i < 2; ++i) {
            const auto& x = t.extras[i];
            CHECK((x.valid & (vr::Gaze | vr::Visibility)) == (vr::Gaze | vr::Visibility));
            CHECK(x.u == .25f && x.v == .75f && x.visibility.resource == 99u+i && !(x.valid & vr::Motion));
        }
        depth = p.Submit(t);
        if (!depth) CHECK(calls.empty() && p.views[0].next == this && p.views[1].next == this);
        return true;
    }
    void Cancel(const vr::Ticket&) noexcept override { ++cancelled; }
};

static void Lifecycle() {
    vr::Coordinator frames;
    Headset xr; Renderer graphics;
    CHECK(frames.Start(xr, graphics, 7));
    enum Case { Normal, Portal, Stale, Device, Crop, Missing, Untracked, Unsupported, Retry };
    int first = 0;
    for (auto mode : {Normal, Portal, Stale, Device, Crop, Missing, Untracked, Unsupported, Retry, Normal}) {
        xr.tracked = mode != Untracked;
        graphics.features = vr::Gaze | vr::Visibility | (mode == Unsupported ? 0 : vr::Depth);
        const auto* t = frames.Predict();
        CHECK(t && !(t->capabilities & vr::Motion));
        int token = t->id.token;
        if (!first) first = token;
        CHECK(frames.PreparingFrame(token) == t && !frames.PreparingFrame(token-4));
        CHECK(Eligible(*t) == (mode != Unsupported && mode != Untracked));
        vr::EyeExtras late[2];
        auto& p = xr.p;
        if (mode == Stale) --p.eye[1].id.pair;
        if (mode == Missing) p.eye[0].resource = 0;
        LateExtras(*t, p.eye, p.colors, mode == Portal, late);
        p.eye[0].resource = 21;
        if (mode == Device) ++late[1].depth.id.graphics;
        if (mode == Crop) --late[0].depth.image.w;
        CHECK(!frames.Publish(token-4, late));
        CHECK(frames.Publish(token, mode == Retry ? nullptr : late));
        CHECK(!frames.PreparingFrame(token) && !frames.Consume(token-4));
        CHECK(frames.Consume(token) && !frames.Consume(token) && frames.Submitted());
        CHECK(xr.depth == (mode == Normal));
    }
    CHECK(frames.Totals().stereo == 10 && xr.ends == 10 && graphics.releases == 10);
    int pending = frames.Predict()->id.token;
    CHECK(frames.Invalidate() && xr.cancelled == 1 && graphics.releases == 11);
    CHECK(frames.Start(xr, graphics, 8));
    const auto* next = frames.Predict();
    CHECK(next && next->id.session == 2 && !frames.PreparingFrame(first) && !frames.PreparingFrame(pending));
    CHECK(frames.Publish(next->id.token) && frames.Invalidate() && !frames.Consume(next->id.token));
    CHECK(graphics.releases == 12 && xr.cancelled == 2);
}

static void Graphics() {
    Pair p;
    CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_D24_UNORM_S8_UINT, 64, 48, 1, 1, D3D11_BIND_DEPTH_STENCIL);
    CHECK(SourceFormat(d, p.eye[0]).sample == DXGI_FORMAT_R24_UNORM_X8_TYPELESS);
    d.Format = DXGI_FORMAT_R32_TYPELESS;
    CHECK(SourceFormat(d, p.eye[0]).sample == DXGI_FORMAT_R32_FLOAT);
    d.SampleDesc.Count = 4; CHECK(!SourceFormat(d, p.eye[0]).family);
    d.SampleDesc.Count = 1; d.Width++; CHECK(!SourceFormat(d, p.eye[0]).family);
    d.Width--; d.Format = DXGI_FORMAT_R8G8B8A8_UNORM; CHECK(!SourceFormat(d, p.eye[0]).family);
    ComPtr<ID3DBlob> blob, error;
    HRESULT hr = D3DCompile(shader, sizeof(shader)-1, nullptr, nullptr, nullptr, "main", "ps_4_0", 0, 0, &blob, &error);
    if (error) fprintf(stderr, "%s", (const char*)error->GetBufferPointer());
    CHECK(SUCCEEDED(hr) && blob);
    for (auto entry : {"packEye", "warpDepth", "flow"}) {
        blob.Reset(); error.Reset();
        hr = D3DCompile(flowShader, sizeof(flowShader)-1, nullptr, nullptr, nullptr, entry, "ps_4_0", 0, 0, &blob, &error);
        if (error) fprintf(stderr, "%s", (const char*)error->GetBufferPointer());
        CHECK(SUCCEEDED(hr) && blob);
    }
}

static void History() {
    SpaceWarp w;
    w.Start(false, XR_NULL_HANDLE, 1); CHECK(!properties);
    w.Start(true, XR_NULL_HANDLE, 1); CHECK(properties == 1 && w.width == 64 && w.height == 48);
    Pair p; CHECK(p.Submit());
    XrCompositionLayerSpaceWarpInfoFB out[2]{};
    Motion m{}; m.appSpace.orientation.w = 1;
    Id prior{1,1};
    Eye previous[2]{p.eye[0], p.eye[1]};
    for (int i = 0; i < 2; ++i) {
        previous[i].id = prior;
        m.eye[i] = {p.id, prior, i, p.views[i].fov, {ChainId(5+i), {{0,0},{64,48}}, 0}, true, uint64_t(30+i), {ChainId(7+i), {{0,0},{64,48}}, 0}};
        auto& x = p.ticket.extras[i];
        x.motion = x.depth; x.motion.resource = m.eye[i].resource;
        x.previousPair = prior.pair; x.valid |= vr::Motion;
    }
    p.ticket.capabilities |= vr::Motion;
    vr::Validate(p.ticket, prior.pair);
    auto attach = [&]{ return w.Attach(p.ticket, m, p.eye, p.views, p.info, out); };
    CHECK(!attach());
    w.Complete(true, prior, m, previous, 0);
    p.ticket.prediction.discontinuity = true; CHECK(!attach()); p.ticket.prediction.discontinuity = false;
    p.ticket.extras[1].valid &= ~vr::Motion; CHECK(!attach()); p.ticket.extras[1].valid |= vr::Motion;
    ++m.eye[1].resource; CHECK(!attach()); --m.eye[1].resource;
    m.discontinuity = true; CHECK(!attach()); m.discontinuity = false;
    auto good = m;
    m.eye[0].releasedNdcXYZ = false; CHECK(!attach()); m = good;
    m.eye[1].image.imageRect.extent.width--; CHECK(!attach()); m = good;
    m.eye[0].previous.pair = 0; CHECK(!attach()); m = good;
    m.eye[0].current.generation++; CHECK(!attach()); m = good;
    m.eye[1].fov.angleUp += .01f; CHECK(!attach()); m = good;
    m.appSpace.orientation.w = 0; CHECK(!attach()); m = good;
    w.Complete(false, prior, m, previous, 0); CHECK(!attach());
    w.Complete(true, prior, m, previous, 0);
    CHECK(p.views[0].next == &p.info[0] && p.views[1].next == &p.info[1]);
    m.appSpace.position.x = .25f;
    CHECK(attach() && p.views[1].next == &out[1] && out[1].next == &p.info[1]);
    CHECK(out[0].appSpaceDeltaPose.position.x == .25f && out[0].nearZ == 100 && out[1].farZ == .125f);
    CHECK(out[0].depthSubImage.swapchain == ChainId(7) && out[0].motionVectorSubImage.swapchain == ChainId(5));
}
static void TrackingOrigin() {
    Pair p;
    auto& t = p.ticket;
    t.capabilities |= vr::Motion;
    t.prediction.focused = true;
    t.prediction.time = 1000000000;
    LateExtras(t,p.eye,p.colors,false,t.extras);
    Motion m{};
    // 90 degrees around Y and a translated origin. Each tracked eye has
    // its own offset, while both world eyes must reconstruct the same rig.
    float s = sqrtf(.5f);
    for (int i = 0; i < 2; ++i) {
        float offset = i ? .03f : -.03f;
        t.prediction.eye[i].pose.x = offset;
        auto& v = m.eye[i];
        v.eye = i; v.current = p.id; v.camera = 11;
        v.world = {{0,s,0,s},{1,2,3-offset}};
    }
    SpaceWarp warp;
    auto prepare = [&] {
        vr::EyeExtras extras[] = {t.extras[0], t.extras[1]};
        bool ok = warp.Prepare(t,m,p.eye,extras);
        CHECK(bool(extras[0].valid & extras[1].valid & vr::Motion) == (ok && !m.discontinuity));
        return ok;
    };
    CHECK(prepare() && m.discontinuity);
    CHECK(fabsf(m.appSpace.position.x-1) < .0001f && fabsf(m.appSpace.position.z-3) < .0001f);
    warp.Complete(true,p.id,m,p.eye,t.prediction.time);
    ++t.id.pair; t.prediction.time += 10000000;
    for (int i = 0; i < 2; ++i) {
        ++m.eye[i].current.pair; ++p.eye[i].id.pair;
        m.eye[i].world.position.z -= .1f;
    }
    LateExtras(t,p.eye,p.colors,false,t.extras);
    CHECK(prepare() && !m.discontinuity);
    CHECK(fabsf(Difference(warp.origin,m.appSpace).position.x-.1f) < .0001f);
    t.prediction.focused = false; CHECK(!prepare()); t.prediction.focused = true;
    ++m.eye[1].camera; CHECK(!prepare()); --m.eye[1].camera;
    ++m.eye[1].world.position.x; CHECK(!prepare()); --m.eye[1].world.position.x;
    t.prediction.time += 100000000; CHECK(prepare() && m.discontinuity); t.prediction.time -= 100000000;
    p.eye[0].metresPerUnit *= 2; CHECK(prepare() && m.discontinuity); p.eye[0].metresPerUnit /= 2;
    for (auto& eye : m.eye) eye.world.position.x += 2;
    CHECK(prepare() && m.discontinuity);
}

int main() {
    TrackingOrigin(); Negotiation(); Stereo(); Failures(); Lifecycle(); Graphics(); History();
    puts("depth: negotiation, coordinator, paired submission, failure cleanup, formats, offline shader compile and SpaceWarp history passed");
}
