// Real D3D12 copy and queue handoff on the Windows software adapter.
#include "d3d12_graphics.h"
#include <dxgi1_4.h>
#include <wrl/client.h>
#include <cassert>
#include <cstdio>

using namespace uni2vr;
using Microsoft::WRL::ComPtr;
#include "surfaces12.h"
constexpr UINT W = 13, H = 11;
constexpr DXGI_FORMAT format = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
static unsigned checked;
static void Check(int eye, const BYTE* pixels, UINT pitch) {
    for (UINT row = 0; row < H; ++row) for (UINT col = 0; col < W; ++col) {
        const auto p = pixels + pitch * row + 4 * col;
        assert(p[0] == eye + 1 && p[1] == row && p[2] == col && p[3] == 255);
    }
    ++checked;
}

struct Headless final : Runtime {
    Status result{};
    Status& Result() override { return result; }
    bool Predict(const Identity&, Prediction& p, EyeExtras (&)[2], uint32_t) override {
        result = {};
        p.render = true;
        p.outputWidth = W;
        p.outputHeight = H;
        for (auto& e : p.eye) { e.valid = true; e.image = {W, H, 0, 0, W, H}; }
        return true;
    }
    bool Begin(const Ticket&) override { return true; }
    bool Image(const Ticket& t, int eye, Graphics& g) override { return g.Write(t, eye, 0, result); }
    bool End(const Ticket&, const Layers& layers) override { return layers.Eyes(); }
    void Cancel(const Ticket&) noexcept override {}
};

int main() {
    ComPtr<IDXGIFactory4> factory;
    ComPtr<IDXGIAdapter> adapter;
    ComPtr<ID3D12Device> device;
    assert(SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))));
    assert(SUCCEEDED(factory->EnumWarpAdapter(IID_PPV_ARGS(&adapter))));
    assert(SUCCEEDED(D3D12CreateDevice(adapter.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&device))));

    {
        Surfaces12 transfer;
        Ticket frame{};
        frame.id.token = 9;
        assert(!transfer.Borrow(device.Get(), frame, 0, W, H));
        frame.prediction.render = true;
        auto first = transfer.Borrow(device.Get(), frame, 0, W, H);
        assert(first && !transfer.Borrow(device.Get(), frame, 0, W, H));
        assert(!transfer.Borrow(device.Get(), frame, -1, W, H));
        assert(!transfer.Borrow(device.Get(), frame, 1, 0, H));
        ++frame.id.token;
        assert(!transfer.Borrow(device.Get(), frame, 1, W, H));
        --frame.id.token;
        assert(transfer.Borrow(device.Get(), frame, 1, W, H));
        assert(transfer.Borrow(device.Get(), frame, 2, 128, 73));
        assert(transfer.Borrow(device.Get(), frame, 3, 128, 72));
        transfer.Set(10, 15, true, nullptr);
        assert(!transfer.ready);
        transfer.Set(9, 15, true, nullptr);
        assert(transfer.ready == 3 && transfer.menu);
        transfer.End(true);
        ++frame.id.token;
        assert(transfer.Borrow(device.Get(), frame, 0, W, H) == first);
        assert(transfer.Borrow(device.Get(), frame, 1, W, H));
        assert(transfer.Borrow(device.Get(), frame, 2, 128, 72));
        assert(transfer.Borrow(device.Get(), frame, 3, 128, 72));
        transfer.Set(10, 15, false, nullptr);
        assert(transfer.ready == 15 && !transfer.menu);
        transfer.End(true);
    }

    D3D12_HEAP_PROPERTIES heap{};
    heap.Type = D3D12_HEAP_TYPE_DEFAULT;
    heap.CreationNodeMask = heap.VisibleNodeMask = 1;
    D3D12_RESOURCE_DESC image{};
    image.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
    image.Width = W;
    image.Height = H;
    image.DepthOrArraySize = image.MipLevels = 1;
    image.SampleDesc.Count = 1;
    image.Format = format;
    image.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
    ComPtr<ID3D12Resource> images[2];
    for (auto& r : images) assert(SUCCEEDED(device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE,
        &image, D3D12_RESOURCE_STATE_RENDER_TARGET, nullptr, IID_PPV_ARGS(&r))));

    D3D12Graphics gpu;
    LUID luid = device->GetAdapterLuid();
    ++luid.LowPart;
    assert(!gpu.BindExternal(images[0].Get(), 1, &luid, D3D_FEATURE_LEVEL_11_0).device);
    --luid.LowPart;
    auto binding = gpu.BindExternal(images[0].Get(), 1, &luid, D3D_FEATURE_LEVEL_11_0);
    assert(binding.device && binding.queue && binding.queue->GetDesc().Type == D3D12_COMMAND_LIST_TYPE_DIRECT);
    D3D12Graphics::Chain chains[2]{{images[0].GetAddressOf(), 1, format}, {images[1].GetAddressOf(), 1, format}};
    assert(gpu.Resize(chains) && gpu.CreateExternal() && gpu.EnableSnapshots());
    Coordinator frames;
    Headless xr;
    assert(frames.Start(xr, gpu, 1));
    auto t = frames.Predict();
    assert(t);
    ID3D12Resource* external[2]{};
    Ticket duplicate = *t;
    assert(!gpu.Borrow(frames, duplicate, external, xr.result));
    assert(!gpu.Complete(frames, *t));
    assert(gpu.Borrow(frames, *t, external, xr.result));
    assert(!gpu.Borrow(frames, *t, external, xr.result));
    assert(!gpu.Complete(frames, duplicate) && !gpu.Retire());

    // The second direct queue stands in for Unity. Write asymmetric colors with a
    // nontrivial row pitch so a swap, a flip or a stale image fails the check.
    D3D12_COMMAND_QUEUE_DESC q{};
    ComPtr<ID3D12CommandQueue> producer;
    ComPtr<ID3D12CommandAllocator> pool;
    ComPtr<ID3D12GraphicsCommandList> list;
    ComPtr<ID3D12Fence> fence;
    assert(SUCCEEDED(device->CreateCommandQueue(&q, IID_PPV_ARGS(&producer))));
    assert(SUCCEEDED(device->CreateCommandAllocator(q.Type, IID_PPV_ARGS(&pool))));
    assert(SUCCEEDED(device->CreateCommandList(0, q.Type, pool.Get(), nullptr, IID_PPV_ARGS(&list))));
    assert(SUCCEEDED(device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&fence))));
    ComPtr<ID3D12Resource> uploads[2];
    heap.Type = D3D12_HEAP_TYPE_UPLOAD;
    for (int i = 0; i < 2; ++i) {
        auto desc = external[i]->GetDesc();
        assert(desc.Flags == D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS);
        D3D12_TEXTURE_COPY_LOCATION src{}, dst{};
        D3D12_RESOURCE_DESC buffer{};
        buffer.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
        buffer.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
        buffer.Height = buffer.DepthOrArraySize = buffer.MipLevels = 1;
        buffer.SampleDesc.Count = 1;
        device->GetCopyableFootprints(&desc, 0, 1, 0, &src.PlacedFootprint, nullptr, nullptr, &buffer.Width);
        assert(SUCCEEDED(device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE,
            &buffer, D3D12_RESOURCE_STATE_GENERIC_READ, nullptr, IID_PPV_ARGS(&uploads[i]))));
        void* data;
        assert(SUCCEEDED(uploads[i]->Map(0, nullptr, &data)));
        for (UINT y = 0; y < H; ++y) for (UINT x = 0; x < W; ++x) {
            BYTE* p = static_cast<BYTE*>(data) + src.PlacedFootprint.Footprint.RowPitch * y + 4 * x;
            p[0] = BYTE(i + 1); p[1] = BYTE(y); p[2] = BYTE(x); p[3] = 255;
        }
        uploads[i]->Unmap(0, nullptr);
        src.pResource = uploads[i].Get();
        src.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
        dst.pResource = external[i];
        list->CopyTextureRegion(&dst, 0, 0, 0, &src, nullptr);
    }
    assert(SUCCEEDED(list->Close()));
    ID3D12CommandList* commands[] = {list.Get()};
    producer->ExecuteCommandLists(1, commands);
    assert(SUCCEEDED(producer->Signal(fence.Get(), 1)));
    auto deadline = GetTickCount64() + 5000;
    while (fence->GetCompletedValue() == 0 && GetTickCount64() < deadline) Sleep(1);
    assert(fence->GetCompletedValue() == 1);
    assert(gpu.Complete(frames, *t) && !gpu.Complete(frames, *t));
    int token = t->id.token;
    assert(frames.Publish(token));
    assert(gpu.ConsumeExternal(token, frames) && frames.Submitted());
    assert(!gpu.ConsumeExternal(token, frames));
    while (!gpu.Drain() && GetTickCount64() < deadline) Sleep(1);
    assert(gpu.Drain() && gpu.ReadSnapshots(Check) && checked == 2);
    assert(frames.Invalidate() && gpu.Retire());
    std::puts("D3D12 WARP producer, handoff, stereo copy and pixel checks passed");
}
