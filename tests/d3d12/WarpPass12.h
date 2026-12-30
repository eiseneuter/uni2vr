#pragma once
#include <windows.h>
#include <dxgi1_4.h>
#include <atomic>
#include <cmath>
#include <cassert>
#include <cstdarg>
#include <cstdio>
static void Log(const char* fmt, ...) {
    va_list ap;
    va_start(ap, fmt);
    vfprintf(stderr, fmt, ap);
    va_end(ap);
    fputc('\n', stderr);
}
#include "pass12.h"
using Microsoft::WRL::ComPtr;
#include "post_shared.h"

struct WarpPass12 {
    ComPtr<ID3D12Device> device;
    ComPtr<ID3D12CommandQueue> queue;
    ComPtr<ID3D12Fence> fence;
    UINT64 value = 0;
    Pass12 gpu;

    WarpPass12() {
        g_module = GetModuleHandleW(nullptr);
        ComPtr<IDXGIFactory4> factory;
        ComPtr<IDXGIAdapter> adapter;
        assert(SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))));
        assert(SUCCEEDED(factory->EnumWarpAdapter(IID_PPV_ARGS(&adapter))));
        assert(SUCCEEDED(D3D12CreateDevice(adapter.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&device))));
        D3D12_COMMAND_QUEUE_DESC desc{};
        assert(SUCCEEDED(device->CreateCommandQueue(&desc, IID_PPV_ARGS(&queue))));
        assert(SUCCEEDED(device->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&fence))));
        assert(gpu.Init(device.Get(), queue.Get()));
    }

    void Begin() { assert(gpu.Reset() && gpu.Begin()); }

    void Submit() {
        assert(gpu.Submit());
        HANDLE done = CreateEventW(nullptr, FALSE, FALSE, nullptr);
        assert(done && SUCCEEDED(queue->Signal(fence.Get(), ++value)));
        assert(SUCCEEDED(fence->SetEventOnCompletion(value, done)));
        assert(WaitForSingleObject(done, 10000) == WAIT_OBJECT_0);
        CloseHandle(done);
        assert(fence->GetCompletedValue() == value && SUCCEEDED(device->GetDeviceRemovedReason()));
    }

    // Append a copy to the current command list, wait and strip the padded row pitch.
    std::vector<BYTE> Read(ID3D12Resource* texture) {
        auto desc = texture->GetDesc();
        D3D12_TEXTURE_COPY_LOCATION src{}, dst{};
        dst.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
        UINT rows;
        UINT64 bytes, size;
        device->GetCopyableFootprints(&desc, 0, 1, 0, &dst.PlacedFootprint, &rows, &bytes, &size);
        D3D12_RESOURCE_DESC buffer{D3D12_RESOURCE_DIMENSION_BUFFER,0,size,1,1,1,DXGI_FORMAT_UNKNOWN,
                                   {1,0},D3D12_TEXTURE_LAYOUT_ROW_MAJOR};
        D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_READBACK};
        heap.CreationNodeMask = heap.VisibleNodeMask = 1;
        ComPtr<ID3D12Resource> staging;
        assert(SUCCEEDED(device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &buffer,
            D3D12_RESOURCE_STATE_COPY_DEST, nullptr, IID_PPV_ARGS(&staging))));
        src.pResource = texture;
        dst.pResource = staging.Get();
        gpu.Change(texture, D3D12_RESOURCE_STATE_COPY_SOURCE);
        gpu.list->CopyTextureRegion(&dst,0,0,0,&src,nullptr);
        gpu.Change(texture, D3D12_RESOURCE_STATE_COPY_SOURCE,true);
        Submit();
        std::vector<BYTE> result(size_t(rows*bytes));
        BYTE* ptr = nullptr;
        assert(SUCCEEDED(staging->Map(0,nullptr,reinterpret_cast<void**>(&ptr))));
        for (UINT y = 0; y < rows; ++y)
            memcpy(result.data()+size_t(y*bytes),ptr+y*dst.PlacedFootprint.Footprint.RowPitch,size_t(bytes));
        D3D12_RANGE noWrites{};
        staging->Unmap(0,&noWrites);
        return result;
    }
};
