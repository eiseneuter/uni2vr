#include "d3d12_graphics.h"
#include "mock.h"
#include <dxgi.h>
#include <IUnityGraphics.h>
#include <IUnityGraphicsD3D12.h>
#include <cstdio>

using namespace uni2vr;
namespace {
constexpr int eventId = 1200;
constexpr LUID adapter{42, 2};
constexpr uint64_t generation = 17;
constexpr DXGI_FORMAT rgba = DXGI_FORMAT_R8G8B8A8_UNORM;
IUnityInterfaces registry{};
IUnityGraphics graphics{};
IUnityGraphicsD3D12v7 api{};
int configured, queueReads;
void Init() {
    script.Init();
    configured = queueReads = 0;
    registry.GetInterface = [](UnityInterfaceGUID guid) -> IUnityInterface* {
        if (guid == GetUnityInterfaceGUID<IUnityGraphics>()) return &graphics;
        if (guid == GetUnityInterfaceGUID<IUnityGraphicsD3D12v7>()) return &api;
        return nullptr;
    };
    graphics.GetRenderer = [] { return kUnityGfxRendererD3D12; };
    graphics.ReserveEventIDRange = [](int count) { assert(count == 1); return eventId; };
    api.ConfigureEvent = [](int id, const UnityD3D12PluginEventConfig* cfg) {
        assert(id == eventId && cfg->graphicsQueueAccess == kUnityD3D12GraphicsQueueAccess_Allow);
        assert(cfg->flags == (kUnityD3D12EventConfigFlag_SyncWorkerThreads | kUnityD3D12EventConfigFlag_FlushCommandBuffers));
        ++configured;
    };
    api.GetDevice = [] { return script.device; };
    api.GetCommandQueue = [] { ++queueReads; return script.queue; };
}

struct RuntimeScript : Runtime {
    Status result;
    bool begin = true, failRight = false;
    int releases = 0, cancelled = 0, ended = 0;
    int width = 100, requestedWidth = 0, cropX = 1;
    uint32_t index = 0;
    Status& Result() override { return result; }
    bool Predict(const Identity&, Prediction& p, EyeExtras (&)[2], uint32_t) override {
        result = {};
        p.render = true;
        p.outputWidth = requestedWidth ? requestedWidth : width;
        p.outputHeight = 80;
        for (auto& e : p.eye) {
            e.valid = true;
            e.image = {width, 80, cropX, 0, width - 1, 80};
        }
        return true;
    }
    bool Begin(const Ticket&) override { return begin; }
    bool Image(const Ticket& t, int eye, Graphics& g) override {
        assert(eye == Left || eye == Right);
        if (failRight && eye == Right) return false;
        int prior = script.executed;
        bool ok = g.Write(t, eye, index, result);
        if (ok) assert(script.executed == prior + 1 && script.signaled == UINT64(script.executed));
        ++releases;
        return ok;
    }
    bool End(const Ticket&, const Layers& layers) override {
        assert(layers.ready[Left] == layers.ready[Right]);
        ++ended;
        return layers.Eyes();
    }
    void Cancel(const Ticket&) noexcept override { ++cancelled; }
};

struct Fixture {
    D3D12Graphics provider;
    Coordinator owner;
    RuntimeScript runtime;
    D3D12Graphics::Chain targets[2]{{&script.textures[2], 1, rgba}, {&script.textures[3], 1, rgba}};
    D3D12Graphics::Source inputs[2]{};
    Fixture() {
        Init();
        assert(provider.Configure(&registry) == eventId && configured == 1 && !queueReads);
        auto binding = provider.Bind(eventId, generation, adapter, D3D_FEATURE_LEVEL_11_0);
        assert(binding.device == script.device && binding.queue == script.queue);
        assert(provider.Resize(targets));
        inputs[0] = {script.textures[0], D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE};
        inputs[1] = {script.textures[1], D3D12_RESOURCE_STATE_COPY_SOURCE};
        assert(owner.Start(runtime, provider, generation));
    }
    int Publish() {
        auto t = owner.Predict();
        assert(t && provider.Capture(owner, *t, inputs));
        assert(!provider.Capture(owner, *t, inputs));
        assert(owner.Publish(t->id.token));
        return t->id.token;
    }
    void Draw() { int token = Publish(); assert(provider.Consume(eventId, token, owner)); }
    void ConsumeEmpty(const Ticket* t) {
        assert(t && !provider.Capture(owner, *t, inputs));
        assert(owner.Publish(t->id.token));
        assert(provider.Consume(eventId, t->id.token, owner) && !owner.Submitted());
    }
    ~Fixture() {
        assert(owner.Invalidate());
        script.done = script.signaled;
        assert(provider.Retire());
        assert(!script.objects);
    }
};

void Binding() {
    Init();
    D3D12Graphics p;
    assert(p.Configure(nullptr) < 0);
    graphics.GetRenderer = [] { return kUnityGfxRendererD3D11; };
    assert(p.Configure(&registry) < 0);
    Init();
    api.ConfigureEvent = nullptr;
    assert(p.Configure(&registry) < 0);
    Init();
    assert(p.Configure(&registry) == eventId);
    assert(!p.Bind(9, generation, adapter, D3D_FEATURE_LEVEL_11_0).queue && !queueReads);
    assert(!p.Bind(eventId, generation, {42, 3}, D3D_FEATURE_LEVEL_11_0).queue);
    assert(!p.Bind(eventId, generation, adapter, D3D_FEATURE_LEVEL_12_1).queue);
    script.type = D3D12_COMMAND_LIST_TYPE_COPY;
    assert(!p.Bind(eventId, generation, adapter, D3D_FEATURE_LEVEL_11_0).queue);
    script.type = D3D12_COMMAND_LIST_TYPE_DIRECT;
    script.queueDevice = script.foreign;
    assert(!p.Bind(eventId, generation, adapter, D3D_FEATURE_LEVEL_11_0).queue);
    assert(!script.objects);
}

void Pair() {
    Fixture f;
    int token = f.Publish();
    assert(!f.provider.Consume(eventId + 1, token, f.owner));
    assert(!f.provider.Consume(eventId, token - 1, f.owner));
    assert(f.provider.Consume(eventId, token, f.owner) && f.owner.Submitted());
    assert(!f.provider.Consume(eventId, token, f.owner));
    assert(f.owner.Totals().stereo == 1 && f.runtime.releases == 2 && script.signaled == 2);
    assert(script.copies.size() == 4 && script.barriers.size() == 6);
    for (int i = 0; i < 2; ++i) {
        assert(script.copies[i * 2] == script.textures[i] && script.copies[i * 2 + 1] == script.textures[i + 2]);
        auto& b = script.barriers[i ? 4 : 1];
        assert(b.pResource == script.textures[i + 2] && b.StateBefore == D3D12_RESOURCE_STATE_RENDER_TARGET);
        assert(b.StateAfter == D3D12_RESOURCE_STATE_COPY_DEST);
    }
    assert(script.barriers[0].StateBefore == D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);
    assert(script.barriers[0].StateAfter == D3D12_RESOURCE_STATE_COPY_SOURCE);
    for (int i : {0, 1, 4}) {
        auto& a = script.barriers[i];
        auto& b = script.barriers[i == 0 ? 3 : i + 1];
        assert(a.pResource == b.pResource && a.StateAfter == b.StateBefore && a.StateBefore == b.StateAfter);
    }
    assert(script.refs[0] == 1 && script.refs[1] == 1 && script.allocators == 1);
    script.done = 1;
    assert(!f.provider.Resize(f.targets));
    assert(f.owner.Invalidate() && !f.provider.Retire());
    script.done = 2;
    assert(f.provider.Retire() && !script.objects);
}

void ValidateAndResize() {
    Fixture f;
    auto t = f.owner.Predict();
    auto& in = f.inputs[0];
    in.state.reset();
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    in.state = D3D12_RESOURCE_STATE_DEPTH_WRITE;
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    in.state = D3D12_RESOURCE_STATE_COMMON;
    script.foreignIndex = 1;
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    script.foreignIndex = -1;
    script.desc[0].SampleDesc.Count = 4;
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    script.desc[0].SampleDesc.Count = 1;
    in.texture = script.textures[2];
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    in.texture = script.textures[0];
    assert(f.provider.Capture(f.owner, *t, f.inputs));
    assert(f.owner.Invalidate() && !script.refs[0] && f.runtime.cancelled == 1);
    assert(f.owner.Start(f.runtime, f.provider, generation));
    D3D12Graphics::Chain next[] = {{&script.textures[4], 1, rgba}, {&script.textures[5], 1, rgba}};
    script.desc[4].Width = script.desc[5].Width = 300;
    script.foreignIndex = 5;
    assert(!f.provider.Resize(next) && !script.refs[4] && script.refs[2]);
    script.foreignIndex = -1;
    f.Draw();
    assert(f.owner.Submitted() && script.copies[1] == script.textures[2]);
    assert(!f.provider.Resize(next));
    script.done = 2;
    assert(f.provider.Resize(next) && !script.refs[2]);
    script.desc[0].Width = script.desc[1].Width = f.runtime.width = 300;
    f.Draw();
    assert(f.owner.Submitted() && script.copies[5] == script.textures[4]);
}

void CapturePrediction() {
    Fixture f;
    f.runtime.width = 300;
    auto t = f.owner.Predict();
    assert(t);
    // A self-consistent copy matches the resources but disagrees with the actual prediction.
    auto copy = *t;
    copy.prediction.outputWidth = 100;
    for (auto& e : copy.prediction.eye) e.image = {100, 80, 1, 0, 99, 80};
    assert(!f.provider.Capture(f.owner, copy, f.inputs));
    f.ConsumeEmpty(t);
    f.runtime.width = 100;
    f.runtime.requestedWidth = 300;
    f.ConsumeEmpty(f.owner.Predict());
    f.runtime.requestedWidth = 100;
    f.runtime.cropX = 2;
    f.ConsumeEmpty(f.owner.Predict());
    assert(!script.executed && !script.refs[0] && !script.refs[1]);
    f.runtime.cropX = 1;
    t = f.owner.Predict();
    assert(t && f.owner.Publish(t->id.token));
    assert(!f.provider.Capture(f.owner, *t, f.inputs));
    assert(f.provider.Consume(eventId, t->id.token, f.owner) && !f.owner.Submitted());
    t = f.owner.Predict();
    assert(t);
    copy = *t;
    assert(!f.provider.Capture(f.owner, copy, f.inputs));
    ++copy.id.session;
    assert(!f.provider.Capture(f.owner, copy, f.inputs));
    assert(f.provider.Capture(f.owner, *t, f.inputs));
    assert(f.owner.Publish(t->id.token) && f.provider.Consume(eventId, t->id.token, f.owner));
    assert(f.owner.Submitted());
}

void Formats() {
    const struct { DXGI_FORMAT typed, typeless; } formats[] = {
        {rgba, DXGI_FORMAT_R8G8B8A8_TYPELESS},
        {DXGI_FORMAT_R8G8B8A8_UNORM_SRGB, DXGI_FORMAT_R8G8B8A8_TYPELESS},
        {DXGI_FORMAT_B8G8R8A8_UNORM, DXGI_FORMAT_B8G8R8A8_TYPELESS},
        {DXGI_FORMAT_B8G8R8A8_UNORM_SRGB, DXGI_FORMAT_B8G8R8A8_TYPELESS},
        {DXGI_FORMAT_R16G16B16A16_FLOAT, DXGI_FORMAT_R16G16B16A16_TYPELESS}
    };
    for (auto format : formats) {
        Fixture f;
        D3D12Graphics::Chain next[] = {{&script.textures[4], 2, format.typed}, {&script.textures[6], 2, rgba}};
        script.desc[0].Format = script.desc[4].Format = format.typed;
        script.desc[5].Format = format.typeless;
        script.desc[6].Format = DXGI_FORMAT_R8G8B8A8_TYPELESS;
        assert(f.provider.Resize(next));
        next[0].format = DXGI_FORMAT_UNKNOWN; // provider owns the negotiated format
        for (uint32_t i = 0; i < 2; ++i) {
            f.runtime.index = i;
            f.Draw();
            assert(f.owner.Submitted() && script.copies[4 * i + 1] == script.textures[4 + i]);
            assert(script.copies[4 * i + 3] == script.textures[6 + i]);
        }
    }
}

void RejectFormats() {
    Fixture f;
    constexpr auto srgb = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    D3D12Graphics::Chain next[] = {{&script.textures[4], 1, srgb}, {&script.textures[5], 2, rgba}};
    script.desc[4].Format = DXGI_FORMAT_R8G8B8A8_TYPELESS;
    for (auto format : {DXGI_FORMAT_UNKNOWN, DXGI_FORMAT_R8G8B8A8_TYPELESS, DXGI_FORMAT_R8G8B8A8_UINT}) {
        next[1].format = script.desc[5].Format = script.desc[6].Format = format;
        assert(!f.provider.Resize(next));
    }
    next[1].format = rgba;
    script.desc[5].Format = DXGI_FORMAT_R8G8B8A8_TYPELESS;
    for (auto backing : {srgb, DXGI_FORMAT_B8G8R8A8_TYPELESS, DXGI_FORMAT_R16G16B16A16_TYPELESS,
                         DXGI_FORMAT_R8G8B8A8_UINT, DXGI_FORMAT_UNKNOWN}) {
        script.desc[6].Format = backing;
        assert(!f.provider.Resize(next));
        assert(!script.refs[4] && !script.refs[5] && !script.refs[6]);
    }
    script.desc[6].Format = rgba;
    ++script.desc[6].Height;
    assert(!f.provider.Resize(next));
    --script.desc[6].Height;
    f.Draw(); // failed replacements preserve the old format and images
    assert(f.owner.Submitted() && script.copies[1] == script.textures[2]);
    script.done = script.signaled;
    assert(f.provider.Resize(next));
    auto t = f.owner.Predict();
    assert(t);
    for (auto source : {rgba, DXGI_FORMAT_B8G8R8A8_UNORM_SRGB, DXGI_FORMAT_R8G8B8A8_TYPELESS,
                        DXGI_FORMAT_R16G16B16A16_FLOAT}) {
        script.desc[0].Format = source;
        assert(!f.provider.Capture(f.owner, *t, f.inputs));
    }
    script.desc[0].Format = script.desc[1].Format = srgb;
    f.ConsumeEmpty(t);
    assert(script.executed == 2 && !script.refs[0] && !script.refs[1]);
    script.desc[1].Format = rgba;
    f.Draw();
    assert(f.owner.Submitted() && script.copies[5] == script.textures[4]);
}

void Failures() {
    {
        Fixture f;
        int token = f.Publish();
        assert(f.owner.Consume(token) && f.owner.Restart() && !script.executed);
    }
    {
        Fixture f;
        api.GetDevice = [] { return script.foreign; };
        f.Draw();
        assert(f.owner.Restart() && !script.executed);
    }
    {
        Fixture f;
        f.runtime.begin = false;
        f.Draw();
        assert(!script.executed && f.runtime.cancelled == 1 && !script.refs[0]);
    }
    {
        Fixture f;
        f.runtime.failRight = true;
        f.Draw();
        assert(!f.owner.Submitted() && script.executed == 1 && !script.refs[1] && script.refs[0]);
    }
    {
        Fixture f;
        f.runtime.index = 2;
        f.Draw();
        assert(!f.owner.Submitted() && !script.executed && f.runtime.releases == 1 && !script.allocators);
    }
    {
        Fixture f;
        for (int i = 0; i < 5; ++i) f.Draw();
        assert(!f.owner.Submitted() && script.executed == 8 && script.allocators == 4);
        script.done = 8;
        f.Draw();
        assert(f.owner.Submitted() && script.allocators == 1);
    }
    for (int mode = 0; mode < 2; ++mode) {
        Fixture f;
        if (mode) script.close = E_FAIL;
        else script.allocator = E_OUTOFMEMORY;
        f.Draw();
        assert(f.owner.Restart() && !script.executed && !script.allocators);
    }
    {
        Fixture f;
        script.signal = E_FAIL;
        f.Draw();
        assert(script.executed == 1 && f.owner.Restart() && !f.owner.Submitted());
        assert(f.owner.Invalidate() && !f.provider.Retire() && script.refs[0]);
        script.signal = S_OK;
        assert(!f.provider.RecoverSignal(eventId + 1) && f.provider.RecoverSignal(eventId));
        assert(!f.provider.Retire() && script.signaled == 1);
    }
    for (int mode = 0; mode < 2; ++mode) {
        Fixture f;
        f.Draw();
        if (mode) script.done = UINT64_MAX;
        else script.removed = DXGI_ERROR_DEVICE_RESET;
        f.Draw();
        assert(f.owner.Restart() && f.runtime.result.loss.stage && script.executed == 2);
        assert(f.runtime.result.loss.result == (mode ? DXGI_ERROR_DEVICE_REMOVED : DXGI_ERROR_DEVICE_RESET));
        assert(f.owner.Invalidate() && f.provider.Retire() && !script.objects);
    }
}

void ResizeLoss() {
    for (auto reason : {S_OK, DXGI_ERROR_DEVICE_HUNG, DXGI_ERROR_DEVICE_RESET}) {
        Fixture f;
        f.Draw();
        script.removed = reason;
        if (reason != DXGI_ERROR_DEVICE_RESET) script.done = UINT64_MAX;
        const HRESULT expected = FAILED(reason) ? reason : DXGI_ERROR_DEVICE_REMOVED;
        Status result;
        assert(!f.provider.Resize(f.targets, reason == S_OK ? &result : nullptr));
        if (reason == S_OK) assert(result.restart && result.loss.stage && result.loss.result == expected);
        // Later readings cannot turn the first loss into queue denial or a pending fence.
        script.removed = S_OK;
        script.done = 0;
        assert(!f.provider.Resize(f.targets, &result));
        assert(result.restart && result.loss.stage && result.loss.result == expected);
        f.ConsumeEmpty(f.owner.Predict());
        assert(f.owner.Restart() && f.runtime.result.loss.stage && f.runtime.result.loss.result == expected);
        assert(f.runtime.result.first.result == expected && script.executed == 2);
        assert(f.owner.Invalidate() && f.provider.Retire() && !script.objects);
    }
}
} // namespace

int main() {
    Binding();
    Pair();
    ValidateAndResize();
    CapturePrediction();
    Formats();
    RejectFormats();
    Failures();
    ResizeLoss();
    std::printf("D3D12 scripted coordinator and COM tests passed (%zu-bit)\n", sizeof(void*) * 8);
}
