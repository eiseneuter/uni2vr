#pragma once
#include "lifecycle.h"
#include "../../third_party/openvr/openvr.h"
#include <cmath>
#include <cstring>
#include <cwchar>

namespace uni2vr::steam {
inline bool Selected(bool simulated, const wchar_t* value) {
    return !simulated && value && !_wcsicmp(value, L"openvr");
}

template<class StartOpenVR, class StartOpenXR>
void Connect(bool openvr, StartOpenVR startOpenVR, StartOpenXR startOpenXR) {
    if (openvr) startOpenVR();
    else startOpenXR();
}

using Matrix = vr::HmdMatrix34_t;
inline Matrix Compose(const Matrix& a, const Matrix& b) {
    Matrix out{};
    for (int i = 0; i < 3; ++i) for (int j = 0; j < 4; ++j) {
        for (int k = 0; k < 3; ++k) out.m[i][j] += a.m[i][k] * b.m[k][j];
        if (j == 3) out.m[i][j] += a.m[i][3];
    }
    return out;
}

// OpenVR and the native side of guvr_begin_frame both use metres, +Y up,
// -Z forward. Unity's handedness conversion stays in the managed adapter.
inline bool ReadPose(const Matrix& transform, Pose& p) {
    const auto& m = transform.m;
    for (auto& row : m) for (float x : row) if (!std::isfinite(x)) return false;
    for (int i = 0; i < 3; ++i) {
        int j = (i + 1) % 3, k = (i + 2) % 3;
        float norm = 0;
        for (int a = 0; a < 3; ++a) {
            norm += m[i][a] * m[i][a];
            int b = (a + 1) % 3, c = (a + 2) % 3;
            if (fabsf(m[j][b] * m[k][c] - m[j][c] * m[k][b] - m[i][a]) > .01f) return false;
        }
        if (fabsf(norm - 1) > .01f) return false;
    }
    float q[4], trace = m[0][0] + m[1][1] + m[2][2];
    if (trace > 0) {
        float s = 2 * sqrtf(1 + trace);
        q[3] = s / 4;
        for (int i = 0; i < 3; ++i) {
            int j = (i + 1) % 3, k = (i + 2) % 3;
            q[i] = (m[k][j] - m[j][k]) / s;
        }
    } else {
        int i = m[0][0] > m[1][1] ? 0 : 1;
        if (m[2][2] > m[i][i]) i = 2;
        int j = (i + 1) % 3, k = (i + 2) % 3;
        float s = 2 * sqrtf(1 + m[i][i] - m[j][j] - m[k][k]);
        q[i] = s / 4;
        q[j] = (m[i][j] + m[j][i]) / s;
        q[k] = (m[i][k] + m[k][i]) / s;
        q[3] = (m[k][j] - m[j][k]) / s;
    }
    float n = sqrtf(q[0]*q[0] + q[1]*q[1] + q[2]*q[2] + q[3]*q[3]);
    p = {m[0][3], m[1][3], m[2][3], q[0]/n, q[1]/n, q[2]/n, q[3]/n};
    return true;
}

inline bool Tracked(const vr::TrackedDevicePose_t& d) {
    return d.bDeviceIsConnected && d.bPoseIsValid && d.eTrackingResult == vr::TrackingResult_Running_OK;
}

// Solve x_ndc,y_ndc = +/-1 for the rays at z = -1. This avoids relying
// on the historical top/bottom naming of GetProjectionRaw.
inline bool Frustum(const vr::HmdMatrix44_t& projection, Fov& f) {
    const auto& m = projection.m;
    if (!(m[0][0] > 0 && m[1][1] > 0 && m[3][2] == -1)) return false;
    f = {atanf((m[0][2]-1)/m[0][0]), atanf((m[0][2]+1)/m[0][0]),
         atanf((m[1][2]+1)/m[1][1]), atanf((m[1][2]-1)/m[1][1])};
    return f.left < 0 && f.right > 0 && f.down < 0 && f.up > 0;
}

// Unity may draw a larger symmetric frustum. The compositor expects the
// native eye rectangle within that drawing, with D3D's origin at top left.
inline bool Bounds(const View& drawn, const Fov& native, vr::VRTextureBounds_t& uv) {
    auto& c = drawn.image;
    if (c.w <= 0 || c.h <= 0 || c.width < c.w || c.height < c.h ||
        c.x < 0 || c.y < 0 || c.x > c.width - c.w || c.y > c.height - c.h) return false;
    auto& f = drawn.fov;
    float l = tanf(f.left), r = tanf(f.right), u = tanf(f.up), d = tanf(f.down);
    if (!(l < r && d < u)) return false;
    auto x = [&](float a) { return (c.x + c.w * ((tanf(a) - l) / (r - l))) / c.width; };
    auto y = [&](float a) { return (c.y + c.h * ((u - tanf(a)) / (u - d))) / c.height; };
    uv = {x(native.left), y(native.up), x(native.right), y(native.down)};
    return uv.uMin >= 0 && uv.uMin < uv.uMax && uv.uMax <= 1 &&
           uv.vMin >= 0 && uv.vMin < uv.vMax && uv.vMax <= 1;
}

inline void Hand(float* out, const Pose& p, const vr::VRControllerState_t& s) {
    const float pose[] = {p.x, p.y, p.z, p.qx, p.qy, p.qz, p.qw};
    out[0] = 2; // Running_OK and valid. Distinguish active tracking from an inferred pose.
    // Legacy input has one device pose. Use it for both aim and grip.
    memcpy(out + 1, pose, sizeof pose);
    memcpy(out + 8, pose, sizeof pose);
    auto down = [&](vr::EVRButtonId id) { return (s.ulButtonPressed & vr::ButtonMaskFromId(id)) ? 1.f : 0.f; };
    out[15] = s.rAxis[1].x;
    out[16] = down(vr::k_EButton_Grip);
    out[17] = s.rAxis[0].x; out[18] = s.rAxis[0].y;
    out[19] = down(vr::k_EButton_Axis0);
    out[20] = down(vr::k_EButton_A);
    out[22] = down(vr::k_EButton_ApplicationMenu);
    out[23] = (s.ulButtonTouched & vr::ButtonMaskFromId(vr::k_EButton_Axis0)) ? 2.f : 0.f;
}

// OpenVR takes the address of this descriptor, even for a single-node device.
inline vr::Texture_t Texture12(vr::D3D12TextureData_t& data, ID3D12Resource* image, ID3D12CommandQueue* queue) {
    data = {image, queue, 0};
    return {image && queue ? &data : nullptr, vr::TextureType_DirectX12, vr::ColorSpace_Gamma};
}

// The transport supplies the SDK interfaces, existing view sizing and borrowed
// eye targets. Tests substitute the same calls without initializing SteamVR.
template<class Transport, class Targets>
class Provider final : public Targets {
    Transport& io;
    Status& result;
    Fov native[2]{};
    bool continuous = false;
    int recenter = 1; // 1 initial focus, 2 tracking origin changed
    uint32_t previousId = 0;
    int64_t time = 0;

    bool Error(const char* stage, vr::EVRCompositorError error, int target = -1) {
        continuous = false;
        result.Issue(stage, error, target);
        if (error != vr::VRCompositorError_DoNotHaveFocus && error != vr::VRCompositorError_AlreadySubmitted) {
            result.restart = true;
            result.loss = result.last;
        }
        return false;
    }

    void Input(const vr::TrackedDevicePose_t* poses) {
        for (int i = 0; i < 2; ++i) {
            auto id = io.system->GetTrackedDeviceIndexForControllerRole(i ? vr::TrackedControllerRole_RightHand : vr::TrackedControllerRole_LeftHand);
            Pose p{};
            vr::VRControllerState_t s{};
            if (id >= vr::k_unMaxTrackedDeviceCount || !Tracked(poses[id]) ||
                !ReadPose(poses[id].mDeviceToAbsoluteTracking, p) ||
                !io.system->GetControllerState(id, &s, sizeof s)) {
                io.DiscardPulse(i);
                continue;
            }
            Hand(io.input + 24*i, p, s);
            io.Haptic(i, id);
        }
    }

public:
    explicit Provider(Transport& transport) : io(transport), result(Targets::Result()) {}
    void Reset() {
        time = previousId = 0;
        continuous = false;
        recenter = 1;
        io.ClearInput();
    }

    bool Predict(const Identity& id, Prediction& p, EyeExtras (&)[2], uint32_t) override {
        Targets::ResetTargets();
        p = {};
        io.ClearInput();
        vr::VREvent_t event{};
        while (io.system->PollNextEvent(&event, sizeof event)) {
            if (event.eventType == vr::VREvent_Quit || event.eventType == vr::VREvent_DriverRequestedQuit) {
                io.Quit();
                result.restart = true;
                return result.Issue("OpenVR quit", event.eventType);
            }
            if (event.eventType == vr::VREvent_SeatedZeroPoseReset || event.eventType == vr::VREvent_ChaperoneUniverseHasChanged)
                recenter = 2;
            if (event.eventType == vr::VREvent_IpdChanged) continuous = false;
        }
        vr::TrackedDevicePose_t poses[vr::k_unMaxTrackedDeviceCount]{};
        auto error = io.compositor->WaitGetPoses(poses, vr::k_unMaxTrackedDeviceCount, nullptr, 0);
        if (error && error != vr::VRCompositorError_DoNotHaveFocus) return Error("WaitGetPoses", error);
        const auto& hmd = poses[vr::k_unTrackedDeviceIndex_Hmd];
        p.headValid = !error && io.compositor->CanRenderScene() && Tracked(hmd) &&
                      ReadPose(hmd.mDeviceToAbsoluteTracking, p.head);
        p.render = p.headValid;
        if (p.render) {
            // Prediction IDs count vsync intervals. Use their deltas as a
            // session-relative nanosecond clock, including uint32 wrap.
            uint32_t renderId = 0, gameId = 0;
            error = io.compositor->GetLastPosePredictionIDs(&renderId, &gameId);
            if (error) return Error("GetLastPosePredictionIDs", error);
            uint32_t delta = renderId - previousId;
            if (!time || delta > 10000) { continuous = false; delta = 1; }
            previousId = renderId;
            time += int64_t(delta) * io.periodNs;
            p.time = time;
            for (int i = 0; i < 2; ++i) {
                auto eye = static_cast<vr::EVREye>(i);
                auto& v = p.eye[i];
                v.valid = ReadPose(Compose(hmd.mDeviceToAbsoluteTracking, io.system->GetEyeToHeadTransform(eye)), v.pose) &&
                          Frustum(io.system->GetProjectionMatrix(eye, .1f, 100.f), native[i]);
                v.fov = native[i];
                if (!v.valid) p.render = result.Issue("OpenVR view", -1, i);
            }
        }
        p.tracked = p.render;
        p.focused = p.render && io.system->IsInputAvailable();
        p.discontinuity = recenter || !continuous || !p.focused;
        continuous = p.focused;
        io.Focus(p.focused);
        if (p.focused) Input(poses);
        io.Views(id, p, p.focused ? recenter : 0);
        if (p.focused) recenter = 0;
        return true;
    }

    bool Begin(const Ticket&) override { return true; }
    bool End(const Ticket& t, const Layers& layers) override {
        bool pair = layers.Eyes() && t.prediction.render && !result.restart && io.compositor->CanRenderScene();
        vr::Texture_t textures[2]{};
        vr::D3D12TextureData_t data[2]{}; // Both descriptors must survive the two Submit calls.
        vr::VRTextureBounds_t bounds[2]{};
        for (int i = 0; pair && i < 2; ++i) {
            textures[i] = io.Texture(i, data[i]);
            if (!textures[i].handle || !Bounds(t.prediction.eye[i], native[i], bounds[i]))
                pair = result.Issue("OpenVR texture or bounds", -1, i);
        }
        if (pair) {
            for (int i = 0; i < 2; ++i) {
                auto error = io.compositor->Submit(static_cast<vr::EVREye>(i), &textures[i], &bounds[i]);
                if (error) pair = Error("Submit", error, i);
            }
            if (!pair) io.compositor->ClearLastSubmittedFrame();
        }
        if (!pair) { continuous = false; io.ClearInput(); }
        io.Panels(t, pair && t.prediction.focused ? layers : Layers{}, result);
        return pair;
    }

    void Cancel(const Ticket&) noexcept override {
        continuous = false;
        io.ClearInput();
        io.HidePanels();
    }
};
} // namespace uni2vr::steam
