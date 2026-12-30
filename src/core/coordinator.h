#pragma once
#include <cmath>

// Included by lifecycle.h. Early eye draws borrow the ticket before the final submission claim.
namespace uni2vr {
inline bool ClaimFrame(std::atomic<int>& state, int token, int claimed = -1) {
    return token >= 0 && state.compare_exchange_strong(token, claimed);
}

inline bool Matches(const Attachment& a, const Ticket& t, uint32_t i) {
    const auto& view = t.prediction.eye[i];
    const auto& c = view.image;
    const auto& b = a.image;
    return a.resource && a.eye == i && a.id.session == t.id.session && a.id.graphics == t.id.graphics &&
        a.id.pair == t.id.pair && a.id.token == t.id.token &&
        a.fov.left == view.fov.left && a.fov.right == view.fov.right &&
        a.fov.up == view.fov.up && a.fov.down == view.fov.down &&
        c.w > 0 && c.h > 0 && c.width >= c.w && c.height >= c.h && c.x >= 0 && c.y >= 0 && c.x <= c.width - c.w && c.y <= c.height - c.h &&
        b.width == c.width && b.height == c.height && b.x == c.x && b.y == c.y && b.w == c.w && b.h == c.h;
}

inline void Validate(Ticket& t, uint64_t previous) {
    for (uint32_t i = 0; i < 2; ++i) {
        auto& e = t.extras[i];
        e.valid &= t.prediction.render ? t.capabilities : 0;
        if (!(e.u >= 0 && e.u <= 1 && e.v >= 0 && e.v <= 1 && e.maxAge > 0 &&
            e.sampleTime > 0 && e.sampleTime <= t.prediction.time && t.prediction.time - e.sampleTime <= e.maxAge))
            e.valid &= ~Gaze;
        if (!Matches(e.visibility, t, i)) e.valid &= ~Visibility;
        if (!Matches(e.depth, t, i) || !(e.nearZ > 0 && e.farZ > e.nearZ && std::isfinite(e.farZ) &&
            e.metresPerUnit > 0 && std::isfinite(e.metresPerUnit))) e.valid &= ~Depth;
        if (!(e.valid & Depth) || !Matches(e.motion, t, i) || !previous || e.previousPair != previous)
            e.valid &= ~Motion;
    }
}

inline bool Coordinator::Start(Runtime& r, Graphics& g, uint64_t graphicsGeneration) {
    if (state != Idle || runtime) return false;
    runtime = &r;
    graphics = &g;
    ++generation;
    device = graphicsGeneration;
    previous = 0;
    restart = submitted = false;
    return true;
}

inline const Ticket* Coordinator::Predict() {
    if (state != Idle || !runtime || restart) return nullptr;
    // Preserve 64..130 for Unity's other events. Never recycle a token across a session reset.
    if (Exhausted()) { restart = true; return nullptr; }
    state = Predicting;
    ticket = {};
    ++pair;
    ticket.id = {generation, pair, device, int32_t(pair + 256)};
    auto& p = ticket.prediction;
    bool predicted = false;
    try {
        ticket.capabilities = runtime->Capabilities() & graphics->Capabilities() & (Gaze | Visibility | Depth | Motion);
        predicted = runtime->Predict(ticket.id, p, ticket.extras, ticket.capabilities);
    }
    catch (...) { runtime->Result().Issue("prediction exception", -1); runtime->Result().restart = true; }
    auto& result = runtime->Result();
    if (!predicted || result.restart) {
        // Waiting for the session to start isn't a skipped frame.
        if (predicted || result.restart || result.first.stage) {
            runtime->Cancel(ticket);
            Complete(false);
        } else { previous = 0; state = Idle; }
        return nullptr;
    }
    if (p.discontinuity) previous = 0;
    p.render = p.render && p.eye[0].valid && p.eye[1].valid;
    Validate(ticket, previous);
    state = Preparing;
    return &ticket;
}

inline bool Coordinator::Publish(int token, const EyeExtras* extras) {
    // Texture-only publication can overlap a read-only eye callback. An
    // attachment update must also exclude cancellation until publication.
    std::unique_lock<std::mutex> lock(early, std::defer_lock);
    if (extras) lock.lock();
    if (!PreparingToken(token)) return false;
    if (extras) {
        for (int i = 0; i < 2; ++i) ticket.extras[i] = extras[i];
        Validate(ticket, previous);
    }
    int expected = Preparing;
    return state.compare_exchange_strong(expected, token);
}

inline void Coordinator::Complete(bool accepted) {
    graphics->Release(ticket);
    const auto& result = runtime->Result();
    restart = result.restart;
    submitted = accepted && !restart;
    counts.Add(result, runtime->Simulated(), submitted);
    previous = submitted ? ticket.id.pair : 0;
    state = Idle;
}

inline bool Coordinator::Consume(int token) {
    {
        std::lock_guard<std::mutex> lock(early);
        if (!ClaimFrame(state, token, Drawing)) return false;
    }
    auto& result = runtime->Result();
    bool begun = false, accepted = false;
    Layers layers;
    try {
        graphics->Enter(ticket);
        begun = runtime->Begin(ticket);
        if (begun && !result.restart && ticket.prediction.render) {
            auto requested = graphics->Prepare(ticket, result);
            for (int i = 0; i < TargetCount && !result.restart; ++i) {
                if (!requested.ready[i] || (i == Left && !requested.Eyes()) || (i == Right && !layers.ready[Left])) continue;
                layers.ready[i] = runtime->Image(ticket, i, *graphics);
            }
            const Layers written = layers;
            graphics->Finish(ticket, layers, result);
            for (int i = 0; i < TargetCount; ++i) layers.ready[i] &= written.ready[i];
        }
    } catch (...) {
        result.Issue("render exception", -1);
        result.restart = true;
    }
    if (begun) {
        if (result.restart) layers = {};
        if (!layers.Eyes()) layers.ready[Left] = layers.ready[Right] = false;
        try { accepted = runtime->End(ticket, layers) && layers.Eyes(); }
        catch (...) { result.Issue("submission exception", -1); result.restart = true; }
    } else runtime->Cancel(ticket);
    Complete(accepted);
    return true; // callback consumed, even for an empty or failed frame
}

inline bool Coordinator::Invalidate(bool pendingOnly) {
    // Idle has no outstanding borrow. Otherwise a driver call in WithFrame
    // may be stalled indefinitely, so leave ownership intact and retry later.
    if (state != Idle) {
        std::unique_lock<std::mutex> lock(early, std::try_to_lock);
        if (!lock) return false;
        const int s = state.load();
        if (s != Preparing && s < 0) return false;
        state = Drawing;
        lock.unlock();
        runtime->Cancel(ticket);
        Complete(false);
    } else if (pendingOnly) return false; // render callback may still be reporting
    runtime = nullptr;
    graphics = nullptr;
    previous = 0;
    return true;
}
} // namespace uni2vr
