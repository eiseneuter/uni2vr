#pragma once
#include <atomic>
#include <cstdint>
#include <mutex>

// Internal C++17 contract. No runtime handles, graphics objects or Unity pointers cross it.
namespace uni2vr {
struct Identity {
    uint64_t session, pair, graphics;
    int32_t token; // opaque Unity event ID, low two bits select the storage slot
    int Slot() const { return token & 3; }
};
struct Pose { float x, y, z, qx, qy, qz, qw = 1; };
struct Fov { float left, right, up, down; }; // radians, as drawn
struct ImageRect { int32_t width, height, x, y, w, h; }; // texture extent and pixel crop
struct View { Pose pose; Fov fov; ImageRect image; bool valid; Fov realFov; }; // before any symmetric expansion
struct Prediction {
    int64_t time; // runtime's predicted display time, ns
    View eye[2];
    int32_t outputWidth, outputHeight; // requested compositor extent, before resize fallback
    Pose head;
    bool headValid, render, discontinuity;
    bool tracked, focused; // both views actively tracked, runtime input focus
};

enum Feature : uint32_t { Gaze = 1, Visibility = 2, Depth = 4, Motion = 8 };
struct Attachment {
    Identity id;
    uint32_t eye;
    Fov fov;
    ImageRect image;
    uint64_t resource; // opaque, borrowed through Graphics::Release
};
struct EyeExtras {
    uint32_t valid; // Feature bits. Gaze is normalized within this eye's drawn crop.
    float u, v;
    int64_t sampleTime, maxAge; // ns on prediction clock
    Attachment visibility, depth, motion;
    float nearZ, farZ, metresPerUnit;
    bool reversedZ;
    uint64_t previousPair;
};
struct Ticket {
    Identity id;
    Prediction prediction;
    uint32_t capabilities; // intersection of active providers
    EyeExtras extras[2];
};

struct Issue { const char* stage = nullptr; int result = 0, target = -1; };
struct Status {
    uni2vr::Issue first, last, loss;
    bool restart = false;
    bool Issue(const char* stage, int value, int target = -1) {
        last = {stage, value, target};
        if (!first.stage) first = last;
        return false;
    }
};
struct Counts {
    unsigned stereo = 0, simulated = 0, skipped = 0, failures = 0;
    Issue error;
    void Add(const Status& result, bool sim, bool pair) {
        if (!pair) ++skipped;
        else if (sim) ++simulated;
        else ++stereo;
        if (result.first.stage) { ++failures; error = result.last; }
    }
};

enum TargetIndex { Left, Right, Hud, Menu, Fps, TargetCount };
struct Layers {
    bool ready[TargetCount] = {};
    bool Eyes() const { return ready[Left] && ready[Right]; }
};
struct Graphics {
    virtual ~Graphics() = default;
    virtual uint32_t Capabilities() const { return 0; }
    virtual void Enter(const Ticket&) {} // render context, including empty submissions
    virtual Layers Prepare(const Ticket&, Status&) = 0; // requested targets
    virtual bool Write(const Ticket&, int target, uint32_t image, Status&) = 0;
    virtual void Finish(const Ticket&, Layers&, Status&) = 0; // mirror, hide optional layers
    virtual void Release(const Ticket&) noexcept = 0; // also on cancellation or failed begin
};
struct Runtime {
    virtual ~Runtime() = default;
    virtual uint32_t Capabilities() const { return 0; }
    virtual bool Simulated() const { return false; }
    virtual Status& Result() = 0; // per-attempt diagnostics, reset by Predict
    virtual bool Predict(const Identity&, Prediction&, EyeExtras (&)[2], uint32_t capabilities) = 0; // events, wait, views, input once
    virtual bool Begin(const Ticket&) = 0;
    // Own acquisition, call Graphics::Write on a usable image and release or retire it.
    virtual bool Image(const Ticket&, int target, Graphics&) = 0;
    virtual bool End(const Ticket&, const Layers&) = 0; // true only after both eyes accepted
    virtual void Cancel(const Ticket&) noexcept = 0; // unbegun prediction, before session teardown
};

// One producer, one outstanding frame. Main thread Predict -> Publish, render thread Consume.
// Pass the returned token unchanged. Invalidate before dropping providers. Retry
// while borrowed, or wait for completion if drawing. Read counts after completion.
class Coordinator {
public:
    bool Start(Runtime&, Graphics&, uint64_t graphicsGeneration);
    const Ticket* Predict();
    bool PreparingToken(int token) const { return state.load() == Preparing && token == ticket.id.token; }
    // Producer only. A late view or movement policy must refer to this exact prediction.
    const Ticket* PreparingFrame(int token) const { return PreparingToken(token) ? &ticket : nullptr; }
    // Unity may start drawing either eye before textures are published. Borrow
    // this validated ticket only for the callback, never across release or reuse.
    template<class Read> bool WithFrame(int token, Read read) const {
        std::lock_guard<std::mutex> lock(early);
        const int s = state.load();
        if (token < 0 || (s != Preparing && s != token) || ticket.id.token != token) return false;
        read(ticket);
        return true;
    }
    bool Publish(int token, const EyeExtras* extras = nullptr); // optional two late eye records
    bool Pending() const { return state.load() >= 0; }
    bool Consume(int token);
    // While waiting for render completion, only cancel an unclaimed ticket.
    bool Invalidate(bool pendingOnly = false);
    const Counts& Totals() const { return counts; }
    bool Submitted() const { return submitted; }
    bool Exhausted() const { return pair >= INT32_MAX - 256; }
    bool Restart() const { return restart; }
private:
    enum { Idle = -1, Preparing = -2, Drawing = -3, Predicting = -4 };
    mutable std::mutex early;
    std::atomic<int> state{Idle};
    Runtime* runtime = nullptr;
    Graphics* graphics = nullptr;
    uint64_t generation = 0, pair = 0, device = 0, previous = 0;
    Ticket ticket{};
    Counts counts{};
    bool restart = false, submitted = false;
    void Complete(bool accepted);
};
} // namespace uni2vr

#include "coordinator.h"
