#pragma once
#include <dxgi1_4.h>

static Pass12 testPass;
static ComPtr<ID3D12Resource> targets[7];
static ComPtr<ID3D12Fence> fence;
static UINT64 sequence;
static Attachments12 attachments;
static bool d24;

static void Start12() {
    ComPtr<IDXGIFactory4> factory;
    ComPtr<IDXGIAdapter> warp;
    ComPtr<ID3D12Device> dev;
    ComPtr<ID3D12CommandQueue> queue;
    D3D12_COMMAND_QUEUE_DESC q{};
    CHECK(SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))));
    CHECK(SUCCEEDED(factory->EnumWarpAdapter(IID_PPV_ARGS(&warp))));
    CHECK(SUCCEEDED(D3D12CreateDevice(warp.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&dev))));
    CHECK(SUCCEEDED(dev->CreateCommandQueue(&q, IID_PPV_ARGS(&queue))));
    CHECK(SUCCEEDED(dev->CreateFence(0, D3D12_FENCE_FLAG_NONE, IID_PPV_ARGS(&fence))));
    CHECK(testPass.Init(dev.Get(), queue.Get()));
}

static void Wait12() {
    CHECK(SUCCEEDED(testPass.queue->Signal(fence.Get(), ++sequence)));
    ULONGLONG deadline = GetTickCount64() + 10000;
    while (fence->GetCompletedValue() < sequence && GetTickCount64() < deadline) Sleep(1);
    CHECK(fence->GetCompletedValue() == sequence);
}

static void Texture12(ComPtr<ID3D12Resource>& dst, UINT width, UINT height, DXGI_FORMAT fmt,
                      D3D12_RESOURCE_FLAGS flags, D3D12_RESOURCE_STATES state) {
    D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_DEFAULT};
    heap.CreationNodeMask = heap.VisibleNodeMask = 1;
    D3D12_RESOURCE_DESC desc{D3D12_RESOURCE_DIMENSION_TEXTURE2D,0,width,height,1,1,fmt,{1,0},
                             D3D12_TEXTURE_LAYOUT_UNKNOWN,flags};
    CHECK(SUCCEEDED(testPass.device->CreateCommittedResource(&heap,D3D12_HEAP_FLAG_NONE,&desc,state,nullptr,IID_PPV_ARGS(&dst))));
}

static float Pixel(int target, int x, int y, int channel = -1) {
    auto texture = targets[target].Get();
    auto d = texture->GetDesc();
    UINT64 bytes;
    D3D12_TEXTURE_COPY_LOCATION dst{}, src{};
    dst.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
    testPass.device->GetCopyableFootprints(&d,0,1,0,&dst.PlacedFootprint,nullptr,nullptr,&bytes);
    D3D12_RESOURCE_DESC desc{D3D12_RESOURCE_DIMENSION_BUFFER,0,bytes,1,1,1,DXGI_FORMAT_UNKNOWN,{1,0},D3D12_TEXTURE_LAYOUT_ROW_MAJOR};
    D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_READBACK};
    heap.CreationNodeMask = heap.VisibleNodeMask = 1;
    ComPtr<ID3D12Resource> read;
    CHECK(SUCCEEDED(testPass.device->CreateCommittedResource(&heap,D3D12_HEAP_FLAG_NONE,&desc,
                    D3D12_RESOURCE_STATE_COPY_DEST,nullptr,IID_PPV_ARGS(&read))));
    dst.pResource = read.Get();
    src.pResource = texture;
    CHECK(testPass.Begin());
    testPass.External(texture,channel < 0 ? D3D12_RESOURCE_STATE_DEPTH_WRITE : D3D12_RESOURCE_STATE_RENDER_TARGET);
    testPass.Change(texture,D3D12_RESOURCE_STATE_COPY_SOURCE);
    testPass.list->CopyTextureRegion(&dst,0,0,0,&src,nullptr);
    testPass.Change(texture,D3D12_RESOURCE_STATE_COPY_SOURCE,true);
    CHECK(testPass.Submit());
    Wait12();
    BYTE* data = nullptr;
    CHECK(SUCCEEDED(read->Map(0,nullptr,reinterpret_cast<void**>(&data))));
    const auto row = data + y*dst.PlacedFootprint.Footprint.RowPitch;
    float v = channel >= 0 ? DirectX::PackedVector::XMConvertHalfToFloat(reinterpret_cast<uint16_t*>(row)[x*4+channel]) :
        d24 ? float(reinterpret_cast<uint32_t*>(row)[x] & 0xffffff) / 16777215.f : reinterpret_cast<float*>(row)[x];
    read->Unmap(0,nullptr);
    return v;
}

static XrResult Retire(XrSwapchain& sc, bool& used) { return attachments.Retire(sc,used); }
XRAPI_ATTR XrResult XRAPI_CALL xrDestroySwapchain(XrSwapchain sc) {
    CHECK(testPass.hold.empty());
    targets[(int)(uintptr_t)sc].Reset();
    return XR_SUCCESS;
}

struct Sources12 {
    struct Surface { ComPtr<ID3D12Resource> texture; int width = W*2, height = H*2; } input[6];
    int token = 0, ready = 51;
    void* colors[2]{};
};
