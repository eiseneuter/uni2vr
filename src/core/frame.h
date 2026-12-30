#pragma once
#include <openxr/openxr.h>
#include <utility>
#include <atomic>
#include <stddef.h>

static bool ClaimFrame(std::atomic<int>& open, int slot) {
    return slot >= 0 && slot < 4 && open.compare_exchange_strong(slot, -1);
}

// One prediction, one render callback. The main thread handles a restart after the callback has finished.
struct FrameIssue {
    const char* stage = nullptr;
    int result = 0;   // OpenXR result or a local diagnostic value
    int target = -1;   // left, right, HUD, menu, FPS
};

struct FrameResult {
    FrameIssue first, last, loss;
    bool restart = false, dead = false, begun = false;
    bool ready[4] = {};
    bool Eyes() const { return ready[0] && ready[1]; }

    bool Issue(const char* stage, int value, int target = -1) {
        last = {stage, value, target};
        if (!first.stage) first = last;
        return false;
    }
    bool Check(const char* stage, XrResult r, int target = -1) {
        if (r == XR_SUCCESS) return true;
        Issue(stage, r, target);
        if (r == XR_ERROR_SESSION_LOST || r == XR_ERROR_INSTANCE_LOST || r == XR_ERROR_SESSION_NOT_RUNNING) {
            dead = true; loss = last;
        } else if (r == XR_SESSION_LOSS_PENDING) loss = last;
        if (loss.stage) restart = true;
        return false;
    }

    // A failed retirement leaves the handle to session teardown, even for a partial allocation.
    void Retired(const char* stage, XrResult r, int target = -1) {
        if (!Check(stage, r, target)) restart = true;
    }

    // A fresh orientation can use the last known eye positions. Never borrow a missing view or orientation.
    bool Views(XrResult r, uint32_t n, XrViewStateFlags flags, XrView v[2], XrView cache[2], bool& positions) {
        if (!Check("xrLocateViews", r)) return false;
        if (n != 2) return Issue("view count", (int)n);
        if (!(flags & XR_VIEW_STATE_ORIENTATION_VALID_BIT)) return false;
        if (flags & XR_VIEW_STATE_POSITION_VALID_BIT) positions = true;
        else if (!positions) return false;
        else for (int i = 0; i < 2; i++) v[i].pose.position = cache[i].pose.position;
        for (int i = 0; i < 2; i++) cache[i] = v[i];
        return true;
    }

    bool Begin(XrSession session) {
        XrResult r = xrBeginFrame(session, nullptr);
        // FRAME_DISCARDED refers to the previous frame. This one has begun.
        if (r != XR_FRAME_DISCARDED && !Check("xrBeginFrame", r)) restart = true;
        begun = r == XR_SUCCESS || r == XR_FRAME_DISCARDED || r == XR_SESSION_LOSS_PENDING;
        return begun;
    }

    bool End(XrSession session, XrFrameEndInfo& info) {
        if (!begun || dead) return false;
        begun = false;
        if (restart) info.layerCount = 0;
        if (!Check("xrEndFrame", xrEndFrame(session, &info)) || !Eyes() || !info.layerCount) return false;
        // The projection, when present, is always the first layer.
        return info.layers[0]->type == XR_TYPE_COMPOSITION_LAYER_PROJECTION &&
            ((const XrCompositionLayerProjection*)info.layers[0])->viewCount == 2;
    }

    // A timed-out image is still acquired. One more wait on the same image is for cleanup only.
    // A chain with unresolved ownership must be destroyed before the next acquisition.
    template<class Write, class Retire>
    bool Image(int target, XrSwapchain chain, size_t count, Write write, Retire retire) {
        if (!begun || restart) return false;
        uint32_t ix = 0;
        if (!Check("xrAcquireSwapchainImage", xrAcquireSwapchainImage(chain, nullptr, &ix), target)) return false;
        XrSwapchainImageWaitInfo wi{XR_TYPE_SWAPCHAIN_IMAGE_WAIT_INFO};
        wi.timeout = 1000000000;
        XrResult r = xrWaitSwapchainImage(chain, &wi);
        bool draw = Check("xrWaitSwapchainImage", r, target);
        if (r == XR_TIMEOUT_EXPIRED) {
            wi.timeout = 10000000;
            r = xrWaitSwapchainImage(chain, &wi);
            Check("cleanup wait", r, target);
        }
        if (r == XR_SUCCESS) {
            if (draw && ix >= count) draw = Issue("invalid image index", (int)ix, target);
            if (draw && !write(ix)) draw = Issue("failed to draw image", (int)ix, target);
            if (Check("xrReleaseSwapchainImage", xrReleaseSwapchainImage(chain, nullptr), target)) return draw;
        }
        if (!restart) Retired("retire swapchain", retire(), target);
        return false;
    }
};

struct FrameCounts {
    unsigned stereo = 0, simulated = 0, skipped = 0, failures = 0;
    FrameIssue error;
    void Add(const FrameResult& f, bool sim, bool pair) {
        if (!pair) ++skipped;
        else if (sim) ++simulated;
        else ++stereo;
        // A missing optional layer can coincide with a successful stereo submission.
        if (f.first.stage) { ++failures; error = f.last; }
    }
};

// Keep both old eyes if either allocation fails, including a partially built second chain.
template<class T, class Make, class Drop>
static bool ResizeEyes(T* eyes, Make make, Drop drop) {
    T next[2] = {};
    bool ok = make(next[0]) && make(next[1]);
    if (ok) for (int i = 0; i < 2; i++) std::swap(eyes[i], next[i]);
    for (auto& t : next) drop(t);
    return ok;
}
