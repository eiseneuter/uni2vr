#include "d3d12_graphics.h"
#include <dxgi.h>
#include <wrl/client.h>
#include <utility>
#include <vector>
#ifdef UNI2VR_UNITY_PLUGIN
#include <IUnityGraphics.h>
#include <IUnityGraphicsD3D12.h>
#endif

namespace uni2vr {
using Microsoft::WRL::ComPtr;
namespace {
thread_local D3D12Graphics* callback = nullptr;

bool Same(IUnknown* a, IUnknown* b) {
    ComPtr<IUnknown> x, y;
    return a && b && SUCCEEDED(a->QueryInterface(IID_PPV_ARGS(&x))) &&
        SUCCEEDED(b->QueryInterface(IID_PPV_ARGS(&y))) && x.Get() == y.Get();
}

bool Owned(ID3D12Device* device, ID3D12DeviceChild* child) {
    ComPtr<ID3D12Device> owner;
    return child && SUCCEEDED(child->GetDevice(IID_PPV_ARGS(&owner))) && Same(device, owner.Get());
}

bool Same(const Identity& a, const Identity& b) {
    return a.session == b.session && a.pair == b.pair && a.graphics == b.graphics && a.token == b.token;
}

bool ColorTexture(const D3D12_RESOURCE_DESC& d) {
    return d.Dimension == D3D12_RESOURCE_DIMENSION_TEXTURE2D && d.Width && d.Height &&
        d.DepthOrArraySize == 1 && d.MipLevels == 1 && d.SampleDesc.Count == 1 && !d.SampleDesc.Quality &&
        !(d.Flags & (D3D12_RESOURCE_FLAG_ALLOW_DEPTH_STENCIL | D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS));
}

bool ColorBacking(DXGI_FORMAT format, DXGI_FORMAT backing) {
    switch (format) {
    case DXGI_FORMAT_R8G8B8A8_UNORM:
    case DXGI_FORMAT_R8G8B8A8_UNORM_SRGB:
        return backing == format || backing == DXGI_FORMAT_R8G8B8A8_TYPELESS;
    case DXGI_FORMAT_B8G8R8A8_UNORM:
    case DXGI_FORMAT_B8G8R8A8_UNORM_SRGB:
        return backing == format || backing == DXGI_FORMAT_B8G8R8A8_TYPELESS;
    case DXGI_FORMAT_R16G16B16A16_FLOAT:
        return backing == format || backing == DXGI_FORMAT_R16G16B16A16_TYPELESS;
    default:
        return false;
    }
}

bool ValidSource(const D3D12_RESOURCE_DESC& d, D3D12_RESOURCE_STATES state, const ImageRect& r) {
    constexpr auto shaders = D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE | D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE;
    const bool known = state == D3D12_RESOURCE_STATE_COMMON || state == D3D12_RESOURCE_STATE_COPY_SOURCE ||
        (state == D3D12_RESOURCE_STATE_RENDER_TARGET && (d.Flags & D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET)) ||
        (!(state & ~shaders) && !(d.Flags & D3D12_RESOURCE_FLAG_DENY_SHADER_RESOURCE));
    return known && ColorTexture(d) && r.width > 0 && r.height > 0 &&
        d.Width == UINT(r.width) && d.Height == UINT(r.height) && r.x >= 0 && r.y >= 0 &&
        r.w > 0 && r.h > 0 && r.x <= r.width - r.w && r.y <= r.height - r.h;
}

void Transition(ID3D12GraphicsCommandList* list, ID3D12Resource* texture,
                D3D12_RESOURCE_STATES before, D3D12_RESOURCE_STATES after) {
    if (before == after) return;
    D3D12_RESOURCE_BARRIER barrier{};
    barrier.Type = D3D12_RESOURCE_BARRIER_TYPE_TRANSITION;
    barrier.Transition = {texture, D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES, before, after};
    list->ResourceBarrier(1, &barrier);
}
} // namespace

struct D3D12Graphics::State {
    ComPtr<ID3D12Device> device;
    ComPtr<ID3D12CommandQueue> queue;
    ComPtr<ID3D12Fence> fence;
    uint64_t generation = 0, submitted = 0;
    bool stopped = false, unsignaled = false;
    HRESULT removal = S_OK;
    struct Target {
        DXGI_FORMAT format;
        UINT64 width;
        UINT height;
        std::vector<ComPtr<ID3D12Resource>> images;
    } targets[2]{};
    ComPtr<ID3D12Resource> external[2];
    Identity borrowed{}, capture{};
    bool dedicated = false;
    struct SnapshotBuffer {
        ComPtr<ID3D12Resource> buffer;
        D3D12_PLACED_SUBRESOURCE_FOOTPRINT layout{};
    } snapshots[2];
    bool snapshotReady = false, snapshotRequested = false;
    ComPtr<ID3D12Resource> sources[2];
    D3D12_RESOURCE_STATES states[2]{};

    // Keep command storage and inputs alive after the CPU ticket is released.
    struct Batch {
        ComPtr<ID3D12CommandAllocator> allocator;
        ComPtr<ID3D12Resource> textures[2];
        uint64_t point = 0;
    } batches[4];
    Batch* active = nullptr;
    int written = 0;

    void ReportLoss(Status& result) const {
        result.restart = true;
        result.Issue("D3D12 device lost", removal);
        result.loss = result.last;
    }

    bool Collect(Status* result = nullptr) {
        // Resize can observe loss between tickets, before a frame has a Status.
        if (FAILED(removal)) {
            if (result) ReportLoss(*result);
            return true;
        }
        const auto done = fence->GetCompletedValue();
        const HRESULT reason = device->GetDeviceRemovedReason();
        if (FAILED(reason) || done == UINT64_MAX) {
            stopped = true;
            removal = FAILED(reason) ? reason : DXGI_ERROR_DEVICE_REMOVED;
            if (result) ReportLoss(*result);
            return true; // removed device can no longer access the allocations
        }
        if (unsignaled) return false;
        for (auto& batch : batches)
            if (batch.point && batch.point <= done) batch = {};
        return done >= submitted;
    }

    bool Stop(Status& result, const char* stage, HRESULT hr, int eye = -1) {
        stopped = result.restart = true;
        result.Issue(stage, hr, eye);
        Collect(&result);
        return false;
    }
};

D3D12Graphics::D3D12Graphics() = default;
D3D12Graphics::~D3D12Graphics() {
    // Host contract violation: never free storage still referenced by the GPU.
    if (gpu && (gpu->borrowed.pair || !gpu->Collect())) (void)gpu.release();
}

#ifdef UNI2VR_UNITY_PLUGIN
int D3D12Graphics::Configure(IUnityInterfaces* interfaces) {
    if (unity || !interfaces || !interfaces->GetInterface) return -1;
    auto graphics = interfaces->Get<IUnityGraphics>();
    if (!graphics || !graphics->GetRenderer || graphics->GetRenderer() != kUnityGfxRendererD3D12 ||
        !graphics->ReserveEventIDRange) return -1;
    auto api = interfaces->Get<IUnityGraphicsD3D12v7>();
    if (!api || !api->ConfigureEvent || !api->GetDevice || !api->GetCommandQueue) return -1;
    event = graphics->ReserveEventIDRange(1);
    if (event < 0) return -1;
    UnityD3D12PluginEventConfig config{};
    config.graphicsQueueAccess = kUnityD3D12GraphicsQueueAccess_Allow;
    config.flags = kUnityD3D12EventConfigFlag_FlushCommandBuffers | kUnityD3D12EventConfigFlag_SyncWorkerThreads;
    api->ConfigureEvent(event, &config);
    unity = api;
    return event;
}

D3D12Graphics::Binding D3D12Graphics::Bind(int id, uint64_t generation, LUID adapter, D3D_FEATURE_LEVEL minimum) {
    if (!unity || id != event || gpu || !generation || minimum < D3D_FEATURE_LEVEL_11_0) return {};
    return BindQueue(unity->GetDevice(), unity->GetCommandQueue(), generation, adapter, minimum);
}
#endif

D3D12Graphics::Binding D3D12Graphics::BindExternal(IUnknown* probe, uint64_t generation, const LUID* adapter, D3D_FEATURE_LEVEL minimum) {
    if (!probe || gpu || unity || !generation || minimum < D3D_FEATURE_LEVEL_11_0) return {};
    ComPtr<ID3D12Resource> resource;
    ComPtr<ID3D12Device> device;
    if (FAILED(probe->QueryInterface(IID_PPV_ARGS(&resource))) ||
        FAILED(resource->GetDevice(IID_PPV_ARGS(&device)))) return {};
    D3D12_COMMAND_QUEUE_DESC desc{};
    desc.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
    ComPtr<ID3D12CommandQueue> queue;
    if (FAILED(device->CreateCommandQueue(&desc, IID_PPV_ARGS(&queue)))) return {};
    auto binding = BindQueue(device.Get(), queue.Get(), generation, adapter ? *adapter : device->GetAdapterLuid(), minimum);
    if (gpu) gpu->dedicated = true;
    return binding;
}

D3D12Graphics::Binding D3D12Graphics::BindQueue(ID3D12Device* device, ID3D12CommandQueue* queue,
                                               uint64_t generation, LUID adapter, D3D_FEATURE_LEVEL minimum) {
    if (!device || !Owned(device, queue) || queue->GetDesc().Type != D3D12_COMMAND_LIST_TYPE_DIRECT ||
        device->GetNodeCount() != 1 || FAILED(device->GetDeviceRemovedReason())) return {};
    auto luid = device->GetAdapterLuid();
    D3D12_FEATURE_DATA_FEATURE_LEVELS levels{1, &minimum, {}};
    if (luid.HighPart != adapter.HighPart || luid.LowPart != adapter.LowPart ||
        FAILED(device->CheckFeatureSupport(D3D12_FEATURE_FEATURE_LEVELS, &levels, sizeof levels)) ||
        levels.MaxSupportedFeatureLevel < minimum) return {};
    auto next = std::make_unique<State>();
    if (FAILED(device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&next->fence)))) return {};
    next->generation = generation;
    next->device = device;
    next->queue = queue;
    gpu = std::move(next);
    return {device, queue};
}

bool D3D12Graphics::InEvent(int id) const {
    if (gpu && gpu->dedicated) return id == event;
#ifdef UNI2VR_UNITY_PLUGIN
    return unity && id == event && gpu && Same(unity->GetDevice(), gpu->device.Get()) &&
        Same(unity->GetCommandQueue(), gpu->queue.Get());
#else
    return false;
#endif
}

bool D3D12Graphics::CreateExternal() {
    if (!gpu || !gpu->dedicated || gpu->external[0]) return false;
    D3D12_HEAP_PROPERTIES heap{};
    heap.Type = D3D12_HEAP_TYPE_DEFAULT;
    heap.CreationNodeMask = heap.VisibleNodeMask = 1;
    ComPtr<ID3D12Resource> next[2];
    for (int i = 0; i < 2; ++i) {
        const auto& target = gpu->targets[i];
        if (target.images.empty() || target.format != DXGI_FORMAT_R8G8B8A8_UNORM_SRGB) return false;
        D3D12_RESOURCE_DESC desc{};
        desc.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
        desc.Width = target.width;
        desc.Height = target.height;
        desc.DepthOrArraySize = desc.MipLevels = 1;
        desc.SampleDesc.Count = 1;
        // We own the encoding. Unity creates a UNORM view in gamma projects
        // and an sRGB view in linear projects, both carrying sRGB output bytes.
        desc.Format = DXGI_FORMAT_R8G8B8A8_TYPELESS;
        desc.Flags = D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS;
        if (FAILED(gpu->device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &desc,
                D3D12_RESOURCE_STATE_COMMON, nullptr, IID_PPV_ARGS(&next[i])))) return false;
    }
    for (int i = 0; i < 2; ++i) gpu->external[i] = std::move(next[i]);
    return true;
}

bool D3D12Graphics::Borrow(const Coordinator& owner, const Ticket& t, ID3D12Resource* (&textures)[2], Status& status) {
    if (!gpu || !gpu->external[0] || gpu->borrowed.pair || gpu->capture.pair ||
        !t.prediction.render || !t.id.pair || t.id.graphics != gpu->generation ||
        owner.PreparingFrame(t.id.token) != &t || !gpu->Collect(&status) || gpu->stopped) return false;
    for (int i = 0; i < 2; ++i) textures[i] = gpu->external[i].Get();
    gpu->borrowed = t.id;
    return true;
}

bool D3D12Graphics::Complete(const Coordinator& owner, const Ticket& t) {
    if (!gpu || !gpu->borrowed.pair || !Same(t.id, gpu->borrowed) || owner.PreparingFrame(t.id.token) != &t)
        return false;
    gpu->borrowed = {};
    for (int i = 0; i < 2; ++i) {
        const auto& target = gpu->targets[i];
        const auto& image = t.prediction.eye[i].image;
        if (image.width != t.prediction.outputWidth || image.height != t.prediction.outputHeight ||
            image.width <= 0 || UINT64(image.width) != target.width || UINT(image.height) != target.height ||
            image.x || image.y || image.w != image.width || image.h != image.height) return false;
    }
    gpu->capture = t.id;
    for (int i = 0; i < 2; ++i) {
        gpu->sources[i] = gpu->external[i];
        // ALLOW_SIMULTANEOUS_ACCESS textures decay to COMMON when ExecuteCommandLists
        // finishes. The Unity fence covers both producer copies before this handoff.
        gpu->states[i] = D3D12_RESOURCE_STATE_COMMON;
    }
    return true;
}

bool D3D12Graphics::ConsumeExternal(int token, Coordinator& owner) {
    if (!gpu || !gpu->dedicated || callback) return false;
    struct Reset { ~Reset() { callback = nullptr; } } reset;
    callback = this;
    return owner.Consume(token);
}

bool D3D12Graphics::EnableSnapshots() {
    if (!gpu || !gpu->dedicated || !gpu->external[0] || gpu->snapshots[0].buffer) return false;
    D3D12_HEAP_PROPERTIES heap{};
    heap.Type = D3D12_HEAP_TYPE_READBACK;
    heap.CreationNodeMask = heap.VisibleNodeMask = 1;
    State::SnapshotBuffer next[2];
    for (int i = 0; i < 2; ++i) {
        auto desc = gpu->targets[i].images[0]->GetDesc();
        D3D12_RESOURCE_DESC buffer{};
        buffer.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
        buffer.Height = buffer.DepthOrArraySize = buffer.MipLevels = 1;
        buffer.SampleDesc.Count = 1;
        buffer.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
        gpu->device->GetCopyableFootprints(&desc, 0, 1, 0, &next[i].layout, nullptr, nullptr, &buffer.Width);
        if (FAILED(gpu->device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &buffer,
                D3D12_RESOURCE_STATE_COPY_DEST, nullptr, IID_PPV_ARGS(&next[i].buffer)))) return false;
    }
    for (int i = 0; i < 2; ++i) gpu->snapshots[i] = std::move(next[i]);
    gpu->snapshotRequested = true;
    return true;
}

void D3D12Graphics::RequestSnapshot() {
    if (gpu && gpu->snapshots[0].buffer) gpu->snapshotRequested = true;
}

bool D3D12Graphics::ReadSnapshots(Snapshot save) {
    if (!gpu || !gpu->snapshotReady || !gpu->Collect() || gpu->stopped) return false;
    for (int i = 0; i < 2; ++i) {
        auto& s = gpu->snapshots[i];
        void* bytes = nullptr;
        if (FAILED(s.buffer->Map(0, nullptr, &bytes))) return false;
        save(i, static_cast<const BYTE*>(bytes), s.layout.Footprint.RowPitch);
        D3D12_RANGE none{};
        s.buffer->Unmap(0, &none);
    }
    gpu->snapshotReady = false;
    return true;
}

bool D3D12Graphics::SignalConsumer(Status& status) {
    if (!gpu || !gpu->dedicated || gpu->unsignaled) return false;
    HRESULT hr = gpu->queue->Signal(gpu->fence.Get(), ++gpu->submitted);
    if (SUCCEEDED(hr)) return true;
    gpu->unsignaled = true;
    return gpu->Stop(status, "D3D12 compositor fence", hr);
}

bool D3D12Graphics::Drain() {
    if (!gpu) return true;
    if (gpu->dedicated && gpu->unsignaled) RecoverSignal(event);
    return gpu->Collect();
}

bool D3D12Graphics::Consume(int id, int token, Coordinator& owner) {
    if (!unity || id != event || !gpu || callback) return false;
    // The coordinator claims the token before any per-ticket data is read.
    struct Reset { ~Reset() { callback = nullptr; } } reset;
    callback = this;
    return owner.Consume(token);
}

bool D3D12Graphics::Resize(const Chain (&chains)[2], Status* result) {
    if (!gpu || gpu->external[0] || gpu->capture.pair || !gpu->Collect(result) || gpu->stopped) return false;
    State::Target next[2]{};
    for (int i = 0; i < 2; ++i) {
        const auto& chain = chains[i];
        if (!chain.images || !chain.count) return false;
        auto& target = next[i];
        target.format = chain.format;
        for (uint32_t j = 0; j < chain.count; ++j) {
            auto image = chain.images[j];
            if (!Owned(gpu->device.Get(), image)) return false;
            auto desc = image->GetDesc();
            if (!ColorTexture(desc) || !(desc.Flags & D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET) ||
                !ColorBacking(target.format, desc.Format)) return false;
            if (!j) {
                target.width = desc.Width;
                target.height = desc.Height;
            } else if (desc.Width != target.width || desc.Height != target.height) return false;
            for (auto& eye : next)
                for (auto& other : eye.images) if (Same(image, other.Get())) return false;
            target.images.emplace_back(image);
        }
    }
    for (int i = 0; i < 2; ++i) gpu->targets[i] = std::move(next[i]);
    return true;
}

bool D3D12Graphics::Capture(const Coordinator& owner, const Ticket& t, const Source (&inputs)[2]) {
    if (!gpu || gpu->dedicated || gpu->stopped || gpu->capture.pair || owner.PreparingFrame(t.id.token) != &t ||
        !t.id.pair || t.id.graphics != gpu->generation || !t.prediction.render) return false;
    for (int i = 0; i < 2; ++i) {
        auto texture = inputs[i].texture;
        const auto& target = gpu->targets[i];
        if (!inputs[i].state || !Owned(gpu->device.Get(), texture) || target.images.empty()) return false;
        const auto desc = texture->GetDesc();
        const auto& rect = t.prediction.eye[i].image;
        // CopyResource preserves bits. Only the exact negotiated source encoding is safe.
        if (desc.Format != target.format || desc.Width != target.width || desc.Height != target.height ||
            !ValidSource(desc, *inputs[i].state, rect) ||
            ((t.prediction.outputWidth || t.prediction.outputHeight) &&
                (t.prediction.outputWidth != rect.width || t.prediction.outputHeight != rect.height))) return false;
        for (auto& eye : gpu->targets)
            for (auto& image : eye.images) if (Same(texture, image.Get())) return false;
    }
    if (Same(inputs[0].texture, inputs[1].texture)) return false;
    gpu->capture = t.id;
    for (int i = 0; i < 2; ++i) {
        gpu->sources[i] = inputs[i].texture;
        gpu->states[i] = *inputs[i].state;
    }
    return true;
}

Layers D3D12Graphics::Prepare(const Ticket& t, Status& result) {
    Layers layers;
    if (gpu && FAILED(gpu->removal)) {
        gpu->ReportLoss(result);
        return layers;
    }
    if (callback != this || !InEvent(event) || gpu->stopped) {
        result.restart = true;
        result.Issue("D3D12 queue ownership", E_ACCESSDENIED);
        return layers;
    }
    auto& g = *gpu;
    g.Collect(&result);
    if (result.restart) return layers;
    if (!Same(t.id, g.capture)) {
        result.Issue("D3D12 missing color pair", E_INVALIDARG);
        return layers;
    }
    auto& batch = g.batches[t.id.Slot()];
    if (batch.point) {
        result.Issue("D3D12 slot in flight", DXGI_ERROR_WAS_STILL_DRAWING);
        return layers;
    }
    HRESULT hr = g.device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&batch.allocator));
    if (FAILED(hr)) {
        g.Stop(result, "D3D12 allocator", hr);
        return layers;
    }
    g.active = &batch;
    g.written = 0;
    layers.ready[Left] = layers.ready[Right] = true;
    return layers;
}

bool D3D12Graphics::Write(const Ticket& t, int eye, uint32_t index, Status& result) {
    if (callback != this || !gpu || !gpu->active || gpu->stopped || !Same(t.id, gpu->capture) ||
        eye < Left || eye > Right || eye != gpu->written || index >= gpu->targets[eye].images.size())
        return result.Issue("D3D12 image", E_INVALIDARG, eye);
    auto& g = *gpu;
    auto& batch = *g.active;
    ComPtr<ID3D12GraphicsCommandList> list;
    HRESULT hr = g.device->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, batch.allocator.Get(),
        nullptr, IID_PPV_ARGS(&list));
    if (FAILED(hr)) return g.Stop(result, "D3D12 command list", hr, eye);
    auto src = g.sources[eye].Get();
    auto dst = g.targets[eye].images[index].Get();
    // XR_KHR_D3D12_enable requires RENDER_TARGET at both wait and release.
    Transition(list.Get(), src, g.states[eye], D3D12_RESOURCE_STATE_COPY_SOURCE);
    Transition(list.Get(), dst, D3D12_RESOURCE_STATE_RENDER_TARGET, D3D12_RESOURCE_STATE_COPY_DEST);
    list->CopyResource(dst, src);
    auto& snap = g.snapshots[eye];
    if (g.snapshotRequested) {
        Transition(list.Get(), dst, D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_COPY_SOURCE);
        D3D12_TEXTURE_COPY_LOCATION read{}, image{};
        read.pResource = snap.buffer.Get();
        read.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
        read.PlacedFootprint = snap.layout;
        image.pResource = dst;
        image.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
        list->CopyTextureRegion(&read, 0, 0, 0, &image, nullptr);
        Transition(list.Get(), dst, D3D12_RESOURCE_STATE_COPY_SOURCE, D3D12_RESOURCE_STATE_RENDER_TARGET);
    } else Transition(list.Get(), dst, D3D12_RESOURCE_STATE_COPY_DEST, D3D12_RESOURCE_STATE_RENDER_TARGET);
    Transition(list.Get(), src, D3D12_RESOURCE_STATE_COPY_SOURCE, g.states[eye]);
    hr = list->Close();
    if (FAILED(hr)) return g.Stop(result, "D3D12 close", hr, eye);

    // Runtime::Image releases this image before the next Write. Queue it now.
    batch.textures[eye] = src;
    batch.point = ++g.submitted;
    ID3D12CommandList* commands[] = {list.Get()};
    g.queue->ExecuteCommandLists(1, commands);
    hr = g.queue->Signal(g.fence.Get(), batch.point);
    if (FAILED(hr)) {
        g.unsignaled = true;
        return g.Stop(result, "D3D12 signal", hr, eye);
    }
    ++g.written;
    return true;
}

void D3D12Graphics::Finish(const Ticket& t, Layers& layers, Status& result) {
    if (gpu && !gpu->stopped) gpu->Collect(&result);
    if (!gpu || !gpu->active || !Same(t.id, gpu->capture) || gpu->written != 2 || !layers.Eyes() || result.restart)
        layers = {};
    else if (gpu->snapshotRequested) { gpu->snapshotReady = true; gpu->snapshotRequested = false; }
}

void D3D12Graphics::Release(const Ticket& t) noexcept {
    // The coordinator never recycles tokens.
    if (!gpu) return;
    if (gpu->borrowed.token == t.id.token && gpu->borrowed.pair) {
        // Shutdown or a producer exception before Unity reported completion. Only
        // the pair exposed to Unity must survive until process exit. The XR queue,
        // swapchains and session can still retire normally.
        for (auto& texture : gpu->external) (void)texture.Detach();
        gpu->borrowed = {};
        gpu->stopped = true;
    }
    if (gpu->capture.token != t.id.token) return;
    if (gpu->active && !gpu->active->point) *gpu->active = {};
    gpu->active = nullptr;
    gpu->capture = {};
    for (auto& source : gpu->sources) source.Reset();
}

bool D3D12Graphics::RecoverSignal(int id) {
    if (!InEvent(id) || !gpu->unsignaled || FAILED(gpu->queue->Signal(gpu->fence.Get(), gpu->submitted)))
        return false;
    gpu->unsignaled = false;
    return true;
}

bool D3D12Graphics::Retire() {
    if (gpu) {
        if (gpu->capture.pair || gpu->borrowed.pair) return false;
        gpu->stopped = true;
        if (!gpu->Collect()) return false;
        gpu.reset();
    }
    unity = nullptr;
    event = -1;
    return true;
}
} // namespace uni2vr
