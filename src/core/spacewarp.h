#pragma once
#include "depth.h"

namespace depth {
// The live producer estimates object motion from per-eye RGB and depth history.
// Both images must be released in OpenXR orientation before attachment.
struct MotionEye {
    Id current, previous;
    int eye;
    XrFovf fov;
    XrSwapchainSubImage image;
    bool releasedNdcXYZ;
    uint64_t resource; // must match the coordinator-validated motion attachment
    XrSwapchainSubImage depth;
    XrPosef world; // actual camera, metres, right-handed
    int camera;
};
struct Motion {
    XrPosef appSpace; // tracking origin in application world, metres, OpenXR axes
    bool discontinuity;
    MotionEye eye[2];
};

inline bool Valid(const XrPosef& p) {
    const auto& q = p.orientation;
    return std::isfinite(p.position.x) && std::isfinite(p.position.y) && std::isfinite(p.position.z) &&
        fabsf(q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w - 1) < .0001f;
}

inline XrPosef Difference(const XrPosef& previous, const XrPosef& current) {
    // inverse(previous) * current, not the tracked headset's motion.
    auto a = previous.orientation, b = current.orientation;
    a.x = -a.x; a.y = -a.y; a.z = -a.z;
    float x = current.position.x - previous.position.x, y = current.position.y - previous.position.y,
          z = current.position.z - previous.position.z;
    float u = 2*(a.y*z-a.z*y), v = 2*(a.z*x-a.x*z), w = 2*(a.x*y-a.y*x);
    return {{a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y, a.w*b.y-a.x*b.z+a.y*b.w+a.z*b.x,
             a.w*b.z+a.x*b.y-a.y*b.x+a.z*b.w, a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z},
            {x+a.w*u+a.y*w-a.z*v, y+a.w*v+a.z*u-a.x*w, z+a.w*w+a.x*v-a.y*u}};
}

inline XrPosef Inverse(const XrPosef& p) {
    return Difference(p, {{0,0,0,1}, {}});
}

inline float DistanceSquared(const XrPosef& p) {
    auto a = p.position;
    return a.x*a.x + a.y*a.y + a.z*a.z;
}

struct SpaceWarp {
    int width = 0, height = 0;
    Id previous{};
    XrPosef origin{};
    Eye last[2]{};
    XrPosef eyeWorld[2]{};
    int camera = 0;
    int64_t time = 0;

    void Start(bool enabled, XrInstance instance, XrSystemId system) {
        *this = {};
        if (!enabled) return;
        XrSystemSpaceWarpPropertiesFB warp{XR_TYPE_SYSTEM_SPACE_WARP_PROPERTIES_FB};
        XrSystemProperties properties{XR_TYPE_SYSTEM_PROPERTIES, &warp};
        if (xrGetSystemProperties(instance, system, &properties) != XR_SUCCESS) return;
        if (!warp.recommendedMotionVectorImageRectWidth || !warp.recommendedMotionVectorImageRectHeight ||
            warp.recommendedMotionVectorImageRectWidth > properties.graphicsProperties.maxSwapchainImageWidth ||
            warp.recommendedMotionVectorImageRectHeight > properties.graphicsProperties.maxSwapchainImageHeight ||
            warp.recommendedMotionVectorImageRectWidth > INT32_MAX ||
            warp.recommendedMotionVectorImageRectHeight > INT32_MAX) return;
        width = int(warp.recommendedMotionVectorImageRectWidth);
        height = int(warp.recommendedMotionVectorImageRectHeight);
    }

    // Validate actual rendered eye poses against the predicted stereo rig. A
    // mismatch means that an app-space delta cannot explain both cameras.
    bool Prepare(const uni2vr::Ticket& t, Motion& m, const Eye (&eyes)[2], uni2vr::EyeExtras (&extras)[2]) const {
        if (!(t.capabilities & uni2vr::Motion) || !Eligible(t) || !t.prediction.focused ||
            !(extras[0].valid & extras[1].valid & uni2vr::Depth) ||
            !m.eye[0].camera || m.eye[0].camera != m.eye[1].camera) return false;
        const Id id = IdOf(t);
        bool continuous = !t.prediction.discontinuity && previous.pair && id.generation == previous.generation &&
            id.pair == previous.pair+1 && camera == m.eye[0].camera && t.prediction.time > time &&
            uint64_t(t.prediction.time) - uint64_t(time) <= 100000000;
        for (int i = 0; i < 2; ++i) {
            auto& v = m.eye[i];
            const auto& e = eyes[i]; const auto& p = last[i];
            const auto& a = t.prediction.eye[i];
            const auto& h = a.pose;
            const XrPosef tracking{{h.qx,h.qy,h.qz,h.qw},{h.x,h.y,h.z}};
            if (!Same(v.current, id) || v.eye != i || !Valid(v.world) || !Valid(tracking)) return false;
            // worldEye = appSpace * trackedEye
            XrPosef app = Difference(Inverse(v.world), Inverse(tracking));
            if (!Valid(app)) return false;
            if (i == 0) m.appSpace = app;
            else {
                const auto rig = Difference(m.appSpace, app);
                if (!(DistanceSquared(rig) < .000025f && fabsf(rig.orientation.w) > .99999f)) return false;
            }
            v.fov = {a.fov.left,a.fov.right,a.fov.up,a.fov.down};
            const auto delta = Difference(eyeWorld[i], v.world);
            // Reject cuts, teleports, large snap turns and changing projections.
            continuous &= Matches(p, previous, i, v.fov, p.color) && e.width == p.width && e.height == p.height &&
                e.nearZ == p.nearZ && e.farZ == p.farZ && e.metresPerUnit == p.metresPerUnit &&
                e.reversed == p.reversed && DistanceSquared(delta) < .25f && fabsf(delta.orientation.w) > .98f;
        }
        m.discontinuity = !continuous;
        if (continuous) for (uint32_t i = 0; i < 2; ++i) {
            auto& v = m.eye[i]; auto& x = extras[i];
            v.previous = previous;
            v.resource = (uint64_t(1) << 63) | Resource(t, i);
            x.motion = x.depth; // full-size current and previous inputs, downsampled at submission
            x.motion.resource = v.resource;
            x.previousPair = previous.pair;
            x.valid |= uni2vr::Motion;
        }
        return true;
    }

    void Complete(bool submittedWithDepth, Id id, const Motion& m, const Eye (&eyes)[2], int64_t displayTime) {
        previous = {};
        if (!submittedWithDepth || !Valid(m.appSpace)) return;
        previous = id;
        origin = m.appSpace;
        time = displayTime;
        camera = m.eye[0].camera;
        for (int i = 0; i < 2; ++i) { last[i] = eyes[i]; eyeWorld[i] = m.eye[i].world; }
    }

    // The FB depth is dedicated to motion and may be smaller than the KHR image.
    bool Attach(const uni2vr::Ticket& ticket, const Motion& m, const Eye (&eyes)[2], XrCompositionLayerProjectionView (&views)[2],
                const XrCompositionLayerDepthInfoKHR (&depthInfo)[2], XrCompositionLayerSpaceWarpInfoFB (&out)[2]) const {
        const Id id = IdOf(ticket);
        if (!(ticket.capabilities & uni2vr::Motion) || ticket.prediction.discontinuity ||
            !previous.pair || id.generation != previous.generation || id.pair != previous.pair + 1 ||
            m.discontinuity || !Valid(m.appSpace) || m.eye[0].image.swapchain == m.eye[1].image.swapchain ||
            m.eye[0].depth.swapchain == m.eye[1].depth.swapchain) return false;
        XrPosef delta = Difference(origin, m.appSpace);
        if (!Valid(delta)) return false;
        for (int i = 0; i < 2; ++i) {
            const auto& e = eyes[i]; const auto& p = last[i]; const auto& v = m.eye[i];
            const auto& d = depthInfo[i];
            const auto& x = ticket.extras[i];
            if (!(x.valid & uni2vr::Motion) || x.previousPair != previous.pair || !v.resource ||
                x.motion.resource != v.resource || views[i].next != &d ||
                !Full(d.subImage, e.width, e.height) || !Full(v.depth, width, height) || !Full(v.image, width, height) ||
                !v.releasedNdcXYZ || v.eye != i || !Same(v.current, id) || !Same(v.previous, previous) ||
                !Matches(e, id, i, v.fov, e.color) || !Matches(p, previous, i, v.fov, p.color) ||
                e.width != p.width || e.height != p.height || e.nearZ != p.nearZ || e.farZ != p.farZ ||
                e.metresPerUnit != p.metresPerUnit || e.reversed != p.reversed) return false;
            auto& w = out[i];
            w = {XR_TYPE_COMPOSITION_LAYER_SPACE_WARP_INFO_FB, &d};
            w.motionVectorSubImage = v.image; w.depthSubImage = v.depth;
            w.appSpaceDeltaPose = delta;
            w.minDepth = d.minDepth; w.maxDepth = d.maxDepth; w.nearZ = d.nearZ; w.farZ = d.farZ;
        }
        for (int i = 0; i < 2; ++i) views[i].next = &out[i];
        return true;
    }
};
} // namespace depth
