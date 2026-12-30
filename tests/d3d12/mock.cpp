#define CINTERFACE
#include "mock.h"

Script script;
namespace {
ID3D12Device device, foreign;
ID3D12CommandQueue queue;
ID3D12Fence fence;
ID3D12Resource textures[8];
ID3D12CommandAllocator allocator;
ID3D12GraphicsCommandList list;

template<class T> ULONG STDMETHODCALLTYPE Add(T* p) {
    if constexpr (std::is_same_v<T, ID3D12Resource>) ++script.refs[p - textures];
    if constexpr (std::is_same_v<T, ID3D12CommandAllocator>) ++script.allocators;
    return ++script.objects;
}
template<class T> ULONG STDMETHODCALLTYPE Drop(T* p) {
    if constexpr (std::is_same_v<T, ID3D12Resource>) assert(--script.refs[p - textures] >= 0);
    if constexpr (std::is_same_v<T, ID3D12CommandAllocator>) assert(--script.allocators >= 0);
    assert(script.objects > 0);
    return --script.objects;
}
template<class T> HRESULT Return(T* p, void** out) {
    Add(p);
    *out = p;
    return S_OK;
}
template<class T> HRESULT STDMETHODCALLTYPE Query(T* p, REFIID, void** out) { return Return(p, out); }

template<class T, class V> void Setup(T& p, V& table) {
    table.QueryInterface = Query<T>;
    table.AddRef = Add<T>;
    table.Release = Drop<T>;
    p.lpVtbl = &table;
}
} // namespace

void Script::Init() {
    assert(!objects);
    *this = {};
    device = &::device;
    foreign = &::foreign;
    queue = &::queue;
    queueDevice = device;
    foreignIndex = -1;
    static ID3D12DeviceVtbl d{};
    static ID3D12CommandQueueVtbl q{};
    static ID3D12ResourceVtbl r{};
    static ID3D12FenceVtbl f{};
    static ID3D12CommandAllocatorVtbl a{};
    static ID3D12GraphicsCommandListVtbl l{};
    Setup(*device, d);
    Setup(*foreign, d);
    Setup(*queue, q);
    Setup(fence, f);
    Setup(::allocator, a);
    Setup(list, l);
    for (int i = 0; i < 8; ++i) {
        textures[i] = &::textures[i];
        Setup(*textures[i], r);
        auto& t = desc[i];
        t.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
        t.Width = 100;
        t.Height = 80;
        t.MipLevels = t.DepthOrArraySize = 1;
        t.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
        t.SampleDesc.Count = 1;
        t.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
    }
    d.GetNodeCount = [](ID3D12Device*) -> UINT { return 1; };
    d.GetAdapterLuid = [](ID3D12Device*, LUID* out) { *out = {42, 2}; return out; };
    d.GetDeviceRemovedReason = [](ID3D12Device*) { return script.removed; };
    d.CheckFeatureSupport = [](ID3D12Device*, D3D12_FEATURE feature, void* data, UINT) {
        assert(feature == D3D12_FEATURE_FEATURE_LEVELS);
        static_cast<D3D12_FEATURE_DATA_FEATURE_LEVELS*>(data)->MaxSupportedFeatureLevel = D3D_FEATURE_LEVEL_12_0;
        return S_OK;
    };
    d.CreateFence = [](ID3D12Device*, UINT64 n, D3D12_FENCE_FLAGS, REFIID, void** p) {
        assert(n == 0);
        return Return(&fence, p);
    };
    d.CreateCommandAllocator = [](ID3D12Device*, D3D12_COMMAND_LIST_TYPE kind, REFIID, void** p) {
        assert(kind == D3D12_COMMAND_LIST_TYPE_DIRECT);
        return FAILED(script.allocator) ? script.allocator : Return(&::allocator, p);
    };
    d.CreateCommandList = [](ID3D12Device*, UINT, D3D12_COMMAND_LIST_TYPE kind, ID3D12CommandAllocator* store,
        ID3D12PipelineState*, REFIID, void** p) {
        assert(kind == D3D12_COMMAND_LIST_TYPE_DIRECT && store == &::allocator && script.allocators);
        return Return(&list, p);
    };
    q.GetDevice = [](ID3D12CommandQueue*, REFIID, void** p) { return Return(script.queueDevice, p); };
    q.GetDesc = [](ID3D12CommandQueue*, D3D12_COMMAND_QUEUE_DESC* out) {
        *out = {};
        out->Type = script.type;
        return out;
    };
    q.ExecuteCommandLists = [](ID3D12CommandQueue*, UINT n, ID3D12CommandList* const* commands) {
        assert(n == 1 && commands[0] == reinterpret_cast<ID3D12CommandList*>(&list));
        ++script.executed;
    };
    q.Signal = [](ID3D12CommandQueue*, ID3D12Fence* target, UINT64 point) {
        assert(target == &fence && point > script.signaled);
        if (SUCCEEDED(script.signal)) script.signaled = point;
        return script.signal;
    };
    f.GetCompletedValue = [](ID3D12Fence*) { return script.done; };
    r.GetDevice = [](ID3D12Resource* p, REFIID, void** out) {
        return Return(p - ::textures == script.foreignIndex ? script.foreign : script.device, out);
    };
    r.GetDesc = [](ID3D12Resource* p, D3D12_RESOURCE_DESC* out) {
        *out = script.desc[p - ::textures];
        return out;
    };
    l.ResourceBarrier = [](ID3D12GraphicsCommandList*, UINT n, const D3D12_RESOURCE_BARRIER* b) {
        assert(n == 1 && b->Type == D3D12_RESOURCE_BARRIER_TYPE_TRANSITION);
        assert(b->Transition.Subresource == D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES);
        assert(b->Transition.StateBefore != b->Transition.StateAfter);
        script.barriers.push_back(b->Transition);
    };
    l.CopyResource = [](ID3D12GraphicsCommandList*, ID3D12Resource* dst, ID3D12Resource* src) {
        script.copies.push_back(src);
        script.copies.push_back(dst);
    };
    l.Close = [](ID3D12GraphicsCommandList*) { return script.close; };
}
