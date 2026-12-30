#include "../../src/core/openvr_provider.h"
#include <cassert>
#include <cstdio>
using namespace uni2vr;
using namespace uni2vr::steam;

static bool Near(float a, float b) { return fabsf(a - b) < .00001f; }
static Matrix IdentityMatrix() { return {{{1,0,0,0}, {0,1,0,0}, {0,0,1,0}}}; }

// Opaque pointer identities only. No graphics device or loader is needed.
struct ID3D12Resource {};
struct ID3D12CommandQueue {};

struct Fake {
    Fake *system = this, *compositor = this;
    int lostFocus = 0, waits = 0, polls = 0, submits = 0, clears = 0, centers = 0, hides = 0, quits = 0;
    uint32_t prediction = UINT32_MAX, event = 0;
    int64_t periodNs = 10000000;
    bool hadFocus = false, focused = true, tracked = true, hand = true, inputAvailable = true, overlayError = false, badView = false;
    bool symmetric = true, panelsVisible = false;
    float input[48]{};
    int textures[2]{};
    bool dx12 = false, missingRight = false, missingQueue = false;
    ID3D12Resource eyes[2];
    ID3D12CommandQueue queue;
    vr::VRTextureBounds_t uv[2]{};
    vr::EVRCompositorError waitError{}, submitError[2]{};
    bool PollNextEvent(vr::VREvent_t* e, uint32_t) {
        e->eventType = event; event = 0; return e->eventType != 0;
    }
    vr::EVRCompositorError WaitGetPoses(vr::TrackedDevicePose_t* poses, uint32_t count, void* game, uint32_t n) {
        assert(count == vr::k_unMaxTrackedDeviceCount && !game && !n);
        ++waits;
        poses[0].bDeviceIsConnected = true;
        poses[0].bPoseIsValid = tracked;
        poses[0].eTrackingResult = vr::TrackingResult_Running_OK;
        poses[0].mDeviceToAbsoluteTracking = {{{0,0,1,1}, {0,1,0,2}, {-1,0,0,-3}}};
        poses[1] = poses[0]; poses[1].bPoseIsValid = hand;
        return waitError;
    }
    vr::EVRCompositorError GetLastPosePredictionIDs(uint32_t* render, uint32_t* game) {
        *render = prediction++; *game = prediction; return vr::VRCompositorError_None;
    }
    bool CanRenderScene() { return focused; }
    bool IsInputAvailable() { return inputAvailable; }
    vr::HmdMatrix44_t GetProjectionMatrix(vr::EVREye eye, float, float) {
        // l=-1.2 r=.8 (mirrored for right), top=1.1 bottom=-.9
        vr::HmdMatrix44_t m{};
        m.m[0][0] = m.m[1][1] = 1;
        m.m[0][2] = eye ? .2f : -.2f;
        m.m[1][2] = .1f;
        m.m[3][2] = badView && eye ? 0.f : -1.f;
        return m;
    }
    Matrix GetEyeToHeadTransform(vr::EVREye eye) {
        Matrix m = IdentityMatrix();
        m.m[0][3] = eye ? .032f : -.032f;
        if (eye) { m.m[0][0] = m.m[1][1] = -1; }
        return m;
    }
    uint32_t GetTrackedDeviceIndexForControllerRole(vr::ETrackedControllerRole role) {
        return role == vr::TrackedControllerRole_LeftHand ? 1 : vr::k_unTrackedDeviceIndexInvalid;
    }
    bool GetControllerState(uint32_t id, vr::VRControllerState_t* s, uint32_t size) {
        assert(id == 1 && size == sizeof *s); ++polls;
        s->rAxis[1].x = .65f;
        s->ulButtonPressed = vr::ButtonMaskFromId(vr::k_EButton_Grip);
        return true;
    }
    void ClearInput() { memset(input, 0, sizeof input); }
    void Focus(bool now) { if (hadFocus && !now) ++lostFocus; hadFocus = now; }
    int discarded[2]{};
    void DiscardPulse(int index) { ++discarded[index]; }
    void Haptic(int, uint32_t) {}
    void Views(const Identity&, Prediction& p, int center) {
        centers += center;
        for (auto& v : p.eye) {
            v.image = {1000, 800, 0, 0, 1000, 800};
            if (symmetric) v.fov = {-atanf(1.2f), atanf(1.2f), atanf(1.1f), -atanf(1.1f)};
        }
    }
    vr::Texture_t Texture(int i, vr::D3D12TextureData_t& data) {
        if (dx12) return Texture12(data, missingRight && i == Right ? nullptr : &eyes[i], missingQueue ? nullptr : &queue);
        return {&textures[i], vr::TextureType_DirectX, vr::ColorSpace_Gamma};
    }
    vr::EVRCompositorError Submit(vr::EVREye eye, const vr::Texture_t* t, const vr::VRTextureBounds_t* bounds) {
        assert(submits % 2 == eye && t->handle && t->eColorSpace == vr::ColorSpace_Gamma);
        if (dx12) {
            assert(t->eType == vr::TextureType_DirectX12);
            auto* data = static_cast<const vr::D3D12TextureData_t*>(t->handle);
            assert(data->m_pResource == &eyes[eye] && data->m_pCommandQueue == &queue && data->m_nNodeMask == 0);
        } else assert(t->eType == vr::TextureType_DirectX && t->handle == &textures[eye]);
        ++submits; uv[eye] = *bounds;
        return submitError[eye];
    }
    void ClearLastSubmittedFrame() { ++clears; }
    void Panels(const Ticket&, const Layers& layers, Status& s) {
        panelsVisible = layers.ready[Hud] && !overlayError;
        if (overlayError && layers.ready[Hud]) s.Issue("overlay", -1, Hud);
    }
    void HidePanels() { ++hides; panelsVisible = false; }
    void Quit() { ++quits; }
};

struct Targets : Runtime {
    Status status{};
    Status& Result() override { return status; }
    void ResetTargets() { status = {}; }
    bool Image(const Ticket& t, int i, Graphics& g) override { return g.Write(t, i, 0, status); }
};

struct Draw : Graphics {
    int fail = -1, releases = 0;
    Layers Prepare(const Ticket&, Status&) override { return {{true,true,true}}; }
    bool Write(const Ticket&, int i, uint32_t index, Status& s) override {
        assert(index == 0);
        return i != fail || s.Issue("write", -1, i);
    }
    void Finish(const Ticket&, Layers&, Status&) override {}
    void Release(const Ticket&) noexcept override { ++releases; }
};

static void TestSelectionAndBounds() {
    int xr = 0, steamStarts = 0;
    for (auto choice : {L"", L"OpenXR", L"unknown", L"OpenVR"}) {
        Connect(Selected(false, choice), [&] { ++steamStarts; }, [&] { ++xr; });
    }
    assert(xr == 3 && steamStarts == 1 && !Selected(true, L"openvr") && !Selected(false, nullptr));
    View crop{};
    crop.image = {100, 200, 10, 40, 60, 100};
    crop.fov = {-.8f, .7f, .9f, -.6f};
    vr::VRTextureBounds_t uv{};
    assert(Bounds(crop, crop.fov, uv) && Near(uv.uMin, .1f) && Near(uv.vMax, .7f));
    crop.image.w = 91;
    assert(!Bounds(crop, crop.fov, uv));
    Pose pose{};
    Matrix corrupt{};
    assert(!ReadPose(corrupt, pose));
    corrupt = IdentityMatrix(); corrupt.m[2][3] = NAN;
    assert(!ReadPose(corrupt, pose));
}

static void TestSession(bool dx12) {
    Fake io;
    io.dx12 = dx12;
    Provider<Fake, Targets> runtime(io);
    Draw graphics;
    Coordinator frames;
    assert(frames.Start(runtime, graphics, 1));
    auto predict = [&]() {
        const auto* t = frames.Predict();
        assert(t && !frames.Predict());
        return *t;
    };
    auto finish = [&](const Ticket& t) {
        int token = t.id.token;
        int before = graphics.releases;
        assert(frames.Publish(token) && !frames.Publish(token));
        assert(frames.Consume(token) && !frames.Consume(token));
        assert(graphics.releases == before + 1);
        return frames.Submitted();
    };
    auto t = predict();
    const auto& p = t.prediction;
    assert(p.time == io.periodNs && p.discontinuity && p.headValid && p.render && p.tracked && p.focused);
    assert(Near(p.head.qy, .70710678f) && Near(p.eye[0].pose.z, -2.968f) && Near(p.eye[1].pose.z, -3.032f));
    assert(Near(fabsf(p.eye[1].pose.qx), .70710678f) && Near(p.eye[1].pose.qw, 0));
    assert(io.discarded[0] == 0 && io.discarded[1] == 1);
    assert(io.waits == 1 && io.polls == 1 && io.centers == 1 && io.input[0] == 2 && !io.input[24]);
    assert(io.input[3] == -3 && io.input[10] == -3 && io.input[15] == .65f && io.input[16] == 1);
    assert(finish(t) && io.submits == 2 && io.panelsVisible);
    assert(Near(io.uv[0].uMin, 0) && Near(io.uv[0].uMax, 5.f/6) && Near(io.uv[1].uMin, 1.f/6));
    assert(Near(io.uv[1].vMin, 0) && Near(io.uv[1].vMax, 10.f/11));
    io.symmetric = false; io.overlayError = true; io.hand = false;
    auto second = predict();
    assert(!second.prediction.discontinuity && second.prediction.time == io.periodNs * 2);
    assert(!io.input[0] && !io.input[15] && io.polls == 1);
    assert(finish(second) && frames.Totals().stereo == 2 && frames.Totals().failures == 1);
    assert(!io.panelsVisible && Near(io.uv[1].vMax, 1) && Near(io.uv[0].uMax, 1));
    io.overlayError = false; io.hand = true; io.inputAvailable = false;
    auto dashboard = predict();
    assert(!dashboard.prediction.focused && dashboard.prediction.tracked && finish(dashboard) && !io.input[0] && io.polls == 1);
    assert(io.lostFocus == 1 && !io.panelsVisible);
    io.inputAvailable = true;
    io.waitError = vr::VRCompositorError_DoNotHaveFocus;
    auto lost = predict();
    assert(!lost.prediction.render && !lost.prediction.tracked && !lost.prediction.focused && !finish(lost) && !io.panelsVisible && !frames.Restart());
    assert(io.lostFocus == 1);
    io.waitError = vr::VRCompositorError_None;
    io.tracked = false;
    assert(!finish(predict()) && io.submits == 6);
    io.tracked = true; io.badView = true;
    assert(!finish(predict()) && io.submits == 6);
    io.badView = false; io.event = vr::VREvent_SeatedZeroPoseReset;
    auto recovered = predict();
    assert(recovered.prediction.discontinuity && io.centers == 3 && io.input[0]);
    io.focused = false;
    assert(!finish(recovered) && io.submits == 6 && !io.input[0]);
    io.focused = true; graphics.fail = Right;
    assert(!finish(predict()) && io.submits == 6 && !frames.Restart());
    graphics.fail = -1;
    for (int i = 0; i < 2; ++i) {
        io.submitError[i] = vr::VRCompositorError_DoNotHaveFocus;
        assert(!finish(predict()) && !frames.Restart() && runtime.Result().first.target == i);
        io.submitError[i] = vr::VRCompositorError_None;
    }
    assert(io.submits == 10 && io.clears == 2 && frames.Totals().stereo == 3);
    assert(finish(predict()));
    auto cancelled = predict();
    assert(frames.Publish(cancelled.id.token) && frames.Invalidate() && !frames.Consume(cancelled.id.token));
    assert(io.hides == 1 && !io.input[0] && !io.panelsVisible && io.submits == 12);
    runtime.Reset();
    assert(frames.Start(runtime, graphics, 2));
    if (dx12) {
        // Reject an incomplete descriptor before either Submit, then recover.
        io.missingRight = true;
        assert(!finish(predict()) && runtime.Result().first.target == Right && !frames.Restart());
        io.missingRight = false;
        io.missingQueue = true;
        assert(!finish(predict()) && runtime.Result().first.target == Left && !frames.Restart());
        io.missingQueue = false;
        assert(!io.panelsVisible && io.submits == 12 && finish(predict()) && io.submits == 14);
        assert(frames.Invalidate());
        runtime.Reset();
        assert(frames.Start(runtime, graphics, 2));
    }
    auto next = predict();
    assert(next.id.session != cancelled.id.session && next.prediction.time == io.periodNs);
    io.submitError[1] = vr::VRCompositorError_TextureIsOnWrongDevice;
    assert(!finish(next) && frames.Restart() && io.clears == 3 && !frames.Predict());
    assert(frames.Invalidate() && frames.Start(runtime, graphics, 3));
    int waits = io.waits;
    io.event = vr::VREvent_Quit;
    assert(!frames.Predict() && frames.Restart() && io.quits == 1 && io.waits == waits);
    assert(frames.Invalidate() && frames.Start(runtime, graphics, 4));
    io.waitError = vr::VRCompositorError_IsNotSceneApplication;
    assert(!frames.Predict() && frames.Restart() && frames.Invalidate());
}

int main() {
    TestSelectionAndBounds();
    TestSession(false);
    TestSession(true);
    printf("OpenVR fake compositor passed for D3D11 and D3D12 (%u-bit)\n", unsigned(sizeof(void*) * 8));
}
