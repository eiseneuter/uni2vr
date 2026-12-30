// Exercise the same coordinator used by Unity, with no platform, graphics or XR headers.
#include "../../src/core/lifecycle.h"
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <future>
#include <thread>

using namespace uni2vr;
#define CHECK(x) do { if (!(x)) { std::fprintf(stderr, "line %d: %s\n", __LINE__, #x); std::exit(1); } } while (0)
static_assert(sizeof(Identity) == 32 && sizeof(Pose) == 28 && sizeof(ImageRect) == 24);
constexpr uint32_t all = Gaze | Visibility | Depth | Motion;

struct Renderer : Graphics {
    int entries = 0, releases = 0, writes[TargetCount]{}, fail = -1;
    bool throws = false;
    uint32_t features = all;
    Ticket seen{};
    uint32_t Capabilities() const override { return features; }
    void Enter(const Ticket& t) override { ++entries; seen = t; }
    Layers Prepare(const Ticket&, Status&) override {
        if (throws) throw 1;
        return {{true, true, true, true, true}};
    }
    bool Write(const Ticket& t, int i, uint32_t image, Status& result) override {
        CHECK(t.id.pair == seen.id.pair && image == 9);
        ++writes[i];
        return i != fail || result.Issue("draw", -1, i);
    }
    void Finish(const Ticket&, Layers&, Status&) override {}
    void Release(const Ticket&) noexcept override { ++releases; }
};

struct Headset : Runtime {
    Status result;
    int predictions = 0, begins = 0, ends = 0, cancellations = 0;
    bool waiting = false, failPredict = false, failBegin = false, failEnd = false;
    bool render = true, valid = true, discontinuity = false;
    uint32_t features = all;
    Layers last;
    std::atomic<bool> hold{false}, drawing{false};
    uint32_t Capabilities() const override { return features; }
    Status& Result() override { return result; }
    bool Predict(const Identity& id, Prediction& p, EyeExtras (&extras)[2], uint32_t) override {
        ++predictions;
        result = {};
        if (waiting) return false;
        if (failPredict) return result.Issue("wait", -2);
        p.render = render;
        p.discontinuity = discontinuity;
        p.time = 1000;
        for (uint32_t i = 0; i < 2; ++i) {
            auto& v = p.eye[i];
            v.valid = !i || valid;
            v.pose.x = i ? .03f : -.03f;
            v.image = {1000, 800, 1, 2, 950, 796};
            v.fov = {-.7f, .8f, .6f, -.6f};
            auto& e = extras[i];
            e.valid = all;
            e.u = .4f; e.v = .3f; e.sampleTime = 995; e.maxAge = 10;
            e.depth = e.motion = e.visibility = {id, i, v.fov, v.image, 12};
            e.nearZ = .01f; e.farZ = 100; e.metresPerUnit = 1;
            e.previousPair = id.pair - 1;
        }
        return true;
    }
    bool Begin(const Ticket&) override {
        ++begins;
        drawing = true;
        while (hold) std::this_thread::yield();
        return !failBegin || result.Issue("begin", -3);
    }
    bool Image(const Ticket& t, int i, Graphics& g) override { return g.Write(t, i, 9, result); }
    bool End(const Ticket& t, const Layers& layers) override {
        ++ends;
        CHECK(t.prediction.time == 1000);
        last = layers;
        // The coordinator must independently reject an incomplete pair.
        return !failEnd || result.Issue("present", -4);
    }
    void Cancel(const Ticket&) noexcept override { ++cancellations; }
};

static Identity Queue(Coordinator& c) {
    const auto* t = c.Predict();
    CHECK(t && !c.Predict() && !c.Pending());
    auto id = t->id;
    CHECK(id.token > 130 && !c.Consume(id.token) && !c.Publish(id.token + 4));
    CHECK(c.Publish(id.token) && c.Pending() && !c.Publish(id.token));
    return id;
}
static void Run(Coordinator& c) {
    auto id = Queue(c);
    CHECK(c.Consume(id.token) && !c.Consume(id.token));
}

static void Ownership() {
    Coordinator c;
    Headset h, other;
    Renderer g;
    CHECK(!c.Predict() && c.Start(h, g, 7) && !c.Start(other, g, 7));
    auto first = Queue(c);
    CHECK(!c.Predict() && h.predictions == 1 && !other.predictions);
    CHECK(c.Consume(first.token) && !c.Consume(first.token));
    for (int i = 0; i < 3; ++i) Run(c);
    auto reused = Queue(c);
    CHECK(reused.Slot() == first.Slot() && !c.Consume(first.token));
    CHECK(c.Invalidate() && h.cancellations == 1 && g.releases == 5 && !c.Consume(reused.token));
    CHECK(c.Start(other, g, 8));
    auto fresh = Queue(c);
    CHECK(fresh.session != first.session && fresh.graphics == 8 && fresh.pair > reused.pair);
    CHECK(!c.Consume(reused.token) && c.Consume(fresh.token));
    CHECK(c.Totals().stereo == 5 && c.Totals().skipped == 1 && other.predictions == 1);
    CHECK(c.Predict() && c.Invalidate() && other.cancellations == 1 && g.releases == 7);
}

static void InFlight() {
    Coordinator c;
    Headset h;
    Renderer g;
    CHECK(c.Start(h, g, 1));
    const auto* pending = c.Predict();
    CHECK(pending);
    auto id = pending->id;
    CHECK(c.PreparingFrame(id.token) == pending && !c.PreparingFrame(id.token - 4));
    CHECK(c.Publish(id.token) && !c.PreparingFrame(id.token));
    h.hold = true;
    std::thread callback([&] { CHECK(c.Consume(id.token)); });
    while (!h.drawing) std::this_thread::yield();
    CHECK(!c.Invalidate() && !c.Predict() && !c.Consume(id.token) && !g.releases);
    h.hold = false;
    callback.join();
    CHECK(!c.Invalidate(true)); // the render callback owns the completion signal
    CHECK(c.Invalidate() && g.releases == 1 && h.ends == 1 && !h.cancellations);
}

static void EarlyBorrow() {
    Coordinator c;
    Headset h;
    Renderer g;
    CHECK(c.Start(h, g, 1));
    const auto* frame = c.Predict();
    CHECK(frame);
    const int token = frame->id.token;
    std::promise<void> reading, resume;
    auto stalled = resume.get_future();
    std::thread callback([&] {
        CHECK(c.WithFrame(token, [&](const Ticket& t) {
            CHECK(&t == frame && t.extras[0].valid == (all & ~Motion));
            reading.set_value();
            CHECK(stalled.wait_for(std::chrono::seconds(3)) == std::future_status::ready);
            CHECK(!g.releases && !h.cancellations);
        }));
    });
    reading.get_future().wait();
    CHECK(!c.Invalidate() && c.PreparingToken(token));
    CHECK(c.Publish(token) && !c.Invalidate(true) && c.Pending());
    CHECK(!g.releases && !h.cancellations && !c.Predict());
    resume.set_value();
    callback.join();
    CHECK(c.Invalidate(true));
    CHECK(g.releases == 1 && h.cancellations == 1);
    CHECK(!c.WithFrame(token, [](const Ticket&) { CHECK(false); }));
    CHECK(!c.Publish(token) && !c.Consume(token));
}

static void Failures() {
    Coordinator c;
    Headset h;
    Renderer g;
    CHECK(c.Start(h, g, 1));
    h.waiting = true;
    CHECK(!c.Predict() && !c.Totals().skipped);
    h.waiting = false; h.failPredict = true;
    CHECK(!c.Predict() && c.Totals().failures == 1 && g.releases == 1);
    h.failPredict = false; h.failBegin = true;
    Run(c);
    CHECK(!h.ends && !g.writes[Left] && h.cancellations == 2);
    h.failBegin = false; h.render = false;
    Run(c);
    h.render = true; h.valid = false;
    Run(c);
    CHECK(!h.last.Eyes() && !g.writes[Left] && h.ends == 2);
    h.valid = true; g.fail = Left;
    Run(c);
    CHECK(!g.writes[Right] && h.last.ready[Hud] && !c.Submitted());
    g.fail = Right;
    Run(c);
    CHECK(!c.Submitted() && !h.last.ready[Left] && !h.last.ready[Right] && c.Totals().skipped == 6);
    g.fail = -1; h.failEnd = true;
    Run(c);
    CHECK(!c.Submitted() && !c.Totals().stereo);
    h.failEnd = false;
    for (int i = Hud; i <= Fps; ++i) {
        g.fail = i;
        Run(c);
        CHECK(c.Submitted() && !h.last.ready[i] && c.Totals().error.target == i);
    }
    CHECK(c.Totals().stereo == 3 && c.Totals().failures == 8 && g.releases == 10);
    g.throws = true;
    Run(c);
    CHECK(c.Restart() && !c.Predict() && !h.last.Eyes() && h.ends == 9 && g.releases == 11);
    CHECK(c.Invalidate() && c.Start(h, g, 2) && !c.Restart());
    g.throws = false;
    Run(c);
    CHECK(c.Submitted() && c.Invalidate());
}

static void Metadata() {
    Coordinator c;
    Headset h;
    Renderer g;
    CHECK(c.Start(h, g, 1));
    Run(c);
    CHECK(g.seen.extras[0].valid == (all & ~Motion));
    Run(c);
    CHECK(g.seen.extras[0].valid == all && g.seen.extras[1].valid == all);
    const auto* t = c.Predict();
    CHECK(t);
    EyeExtras late[2] = {t->extras[0], t->extras[1]};
    late[0].sampleTime = 50;
    late[0].visibility.eye = 1;
    ++late[0].depth.id.graphics;
    late[1].motion.fov.left -= .1f;
    ++late[1].visibility.image.x;
    CHECK(c.Publish(t->id.token, late));
    late[1].valid = 0;
    CHECK(c.Consume(t->id.token) && !g.seen.extras[0].valid && g.seen.extras[1].valid == (Gaze | Depth));
    t = c.Predict();
    CHECK(t);
    late[0] = t->extras[0]; late[1] = t->extras[1];
    late[0].depth.id.pair--; late[0].visibility.id.session++;
    late[1].nearZ = -1; late[1].v = 2;
    CHECK(c.Publish(t->id.token, late) && c.Consume(t->id.token));
    CHECK(g.seen.extras[0].valid == Gaze && g.seen.extras[1].valid == Visibility);
    g.fail = Right; Run(c); g.fail = -1; Run(c);
    CHECK(!(g.seen.extras[0].valid & Motion));
    h.discontinuity = true; Run(c);
    CHECK(!(g.seen.extras[1].valid & Motion));
    h.features = Gaze | Visibility; g.features = Visibility | Depth;
    Run(c);
    CHECK(g.seen.capabilities == Visibility && g.seen.extras[1].valid == Visibility);
    CHECK(c.Invalidate());
}

// A second provider pair has no swapchains, optional layers or OpenXR state.
struct LocalDisplay final : Runtime {
    Status status;
    bool Simulated() const override { return true; }
    Status& Result() override { return status; }
    bool Predict(const Identity&, Prediction& p, EyeExtras (&)[2], uint32_t) override {
        status = {};
        p.eye[0].valid = p.eye[1].valid = p.render = true;
        return true;
    }
    bool Begin(const Ticket&) override { return true; }
    bool Image(const Ticket& t, int i, Graphics& g) override { return g.Write(t, i, 0, status); }
    bool End(const Ticket&, const Layers& l) override { return l.Eyes(); }
    void Cancel(const Ticket&) noexcept override {}
};
struct LocalGraphics final : Graphics {
    int eyes = 0;
    Layers Prepare(const Ticket&, Status&) override { return {{true, true}}; }
    bool Write(const Ticket&, int i, uint32_t image, Status&) override { CHECK(!image && i == eyes); ++eyes; return true; }
    void Finish(const Ticket&, Layers&, Status&) override {}
    void Release(const Ticket&) noexcept override { CHECK(eyes == 2); }
};
int main() {
    Ownership(); InFlight(); EarlyBorrow(); Failures(); Metadata();
    Coordinator c;
    LocalDisplay r;
    LocalGraphics g;
    CHECK(c.Start(r, g, 1));
    Run(c);
    CHECK(c.Totals().simulated == 1 && !c.Totals().stereo && c.Invalidate());
    std::puts("Frame lifecycle checks passed");
}
