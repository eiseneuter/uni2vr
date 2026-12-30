#pragma once
#include "lifecycle.h"
#include <openxr/openxr.h>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <cstddef>

namespace depth {
struct Extensions {
    bool depth = false, warp = false;
    template<class Range>
    void Select(const Range& available, bool requested, bool requestMotion) {
        depth = warp = false;
        for (const auto& x : available) {
            if (!strcmp(x.extensionName, XR_KHR_COMPOSITION_LAYER_DEPTH_EXTENSION_NAME)) depth = requested;
            if (!strcmp(x.extensionName, XR_FB_SPACE_WARP_EXTENSION_NAME)) warp = requestMotion;
        }
        warp &= depth;
    }
    // Append after the ordinary extension list. Retry without optional attachments.
    template<class Create>
    XrResult CreateInstance(const char** names, uint32_t& count, Create create) {
        if (depth) names[count++] = XR_KHR_COMPOSITION_LAYER_DEPTH_EXTENSION_NAME;
        if (warp) names[count++] = XR_FB_SPACE_WARP_EXTENSION_NAME;
        XrResult r = create();
        if (XR_FAILED(r) && warp) { warp = false; --count; r = create(); }
        if (XR_FAILED(r) && depth) { depth = false; --count; r = create(); }
        return r;
    }
};

// Compact managed echo. Only the coordinator assigns identities and event tokens.
struct Id { uint64_t generation, pair; };
inline Id IdOf(const uni2vr::Ticket& t) { return {t.id.session, t.id.pair}; }
inline bool Same(Id a, Id b) {
    return a.generation && a.pair && a.generation == b.generation && a.pair == b.pair;
}

#pragma pack(push, 4)
struct Eye {
    uint32_t size, version;
    Id id;
    int32_t eye, width, height, reversed;
    float nearZ, farZ, metresPerUnit;
    float left, right, up, down; // tangents of the actual, unjittered Unity projection
    uintptr_t color, resource;
};
#pragma pack(pop)
static_assert(sizeof(Id) == 16 && offsetof(Eye, color) == 68 && sizeof(Eye) == (sizeof(void*) == 8 ? 84 : 76));

inline bool Matches(const Eye& e, Id id, int index, const XrFovf& fov, uintptr_t color) {
    if (e.size != sizeof(Eye) || e.version != 1 || !Same(e.id, id) || e.eye != index ||
        !color || e.color != color || !e.resource || color == e.resource ||
        e.width <= 0 || e.height <= 0 || (e.reversed != 0 && e.reversed != 1)) return false;
    float n = e.nearZ * e.metresPerUnit, f = e.farZ * e.metresPerUnit;
    return e.metresPerUnit > 0 && n > 0 && f > n && std::isfinite(f) &&
        e.left < e.right && e.down < e.up && std::isfinite(e.right - e.left) && std::isfinite(e.up - e.down) &&
        e.left == tanf(fov.angleLeft) && e.right == tanf(fov.angleRight) &&
        e.up == tanf(fov.angleUp) && e.down == tanf(fov.angleDown);
}

inline bool Full(const XrSwapchainSubImage& image, int w, int h) {
    auto& r = image.imageRect;
    return image.swapchain && !image.imageArrayIndex && !r.offset.x && !r.offset.y &&
        r.extent.width == w && r.extent.height == h && w > 0 && h > 0;
}

inline bool Eligible(const uni2vr::Ticket& t) {
    return (t.capabilities & uni2vr::Depth) && t.prediction.render && t.prediction.tracked;
}

inline bool Fits(const uni2vr::Ticket& t, const Eye& e, int i, uintptr_t color) {
    const auto& view = t.prediction.eye[i];
    const auto& f = view.fov;
    const auto& r = view.image;
    return view.valid && !r.x && !r.y && r.width == r.w && r.height == r.h &&
        r.w == e.width && r.h == e.height &&
        Matches(e, IdOf(t), i, {f.left, f.right, f.up, f.down}, color);
}

// A resource names a retained eye within this ticket. Never publish a COM pointer.
inline uint64_t Resource(const uni2vr::Ticket& t, int i) { return 2 * t.id.pair + i; }

inline void LateExtras(const uni2vr::Ticket& t, const Eye (&eyes)[2], const uintptr_t (&colors)[2],
                       bool customProjection, uni2vr::EyeExtras (&extras)[2]) {
    for (int i = 0; i < 2; ++i) {
        extras[i] = t.extras[i];
        // Publish revalidates any provider-supplied motion against depth and history.
        extras[i].valid &= ~uni2vr::Depth;
    }
    if (customProjection || !Eligible(t) || !Fits(t, eyes[0], 0, colors[0]) || !Fits(t, eyes[1], 1, colors[1])) return;
    for (uint32_t i = 0; i < 2; ++i) {
        const auto& view = t.prediction.eye[i];
        const auto& e = eyes[i];
        auto& x = extras[i];
        x.depth = {t.id, i, view.fov, view.image, Resource(t, i)};
        x.nearZ = e.nearZ; x.farZ = e.farZ; x.metresPerUnit = e.metresPerUnit;
        x.reversedZ = e.reversed != 0;
        x.valid |= uni2vr::Depth;
    }
}

// Only the full, one-to-one color blit is supported. Preserve the projection's
// existing next chain and never expose a single eye, even on a second-eye failure.
template<class Write>
bool Attach(const uni2vr::Ticket& t, const Eye (&input)[2], const uintptr_t (&colors)[2],
            XrCompositionLayerProjectionView (&views)[2], XrCompositionLayerDepthInfoKHR (&info)[2], Write write) {
    const auto& a = input[0]; const auto& b = input[1];
    if (a.resource == b.resource || a.color == b.color || a.reversed != b.reversed ||
        a.metresPerUnit != b.metresPerUnit || a.width != b.width || a.height != b.height) return false;
    for (int i = 0; i < 2; ++i) {
        const auto& e = input[i];
        const auto& x = t.extras[i];
        if (!(x.valid & uni2vr::Depth) || x.depth.resource != Resource(t, i) ||
            !Matches(e, IdOf(t), i, views[i].fov, colors[i]) || !Full(views[i].subImage, e.width, e.height) ||
            x.nearZ != e.nearZ || x.farZ != e.farZ || x.metresPerUnit != e.metresPerUnit ||
            x.reversedZ != (e.reversed != 0)) return false;
    }
    for (int i = 0; i < 2; ++i) {
        const auto& e = t.extras[i];
        auto& d = info[i];
        d = {XR_TYPE_COMPOSITION_LAYER_DEPTH_INFO_KHR};
        d.next = views[i].next;
        d.subImage = views[i].subImage;
        d.subImage.swapchain = write(i);
        if (!d.subImage.swapchain) return false;
        d.minDepth = 0;
        d.maxDepth = 1;
        d.nearZ = (e.reversedZ ? e.farZ : e.nearZ) * e.metresPerUnit;
        d.farZ = (e.reversedZ ? e.nearZ : e.farZ) * e.metresPerUnit;
    }
    for (int i = 0; i < 2; ++i) views[i].next = &info[i];
    return true;
}
} // namespace depth
