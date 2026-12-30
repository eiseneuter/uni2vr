#pragma once
#include <d3d12.h>
#include <cassert>
#include <vector>

// Scripted Windows SDK COM objects. No D3D12 device or runtime is loaded.
struct Script {
    ID3D12Device *device, *foreign;
    ID3D12CommandQueue* queue;
    ID3D12Resource* textures[8];
    D3D12_RESOURCE_DESC desc[8];
    int refs[8], allocators, objects;
    D3D12_COMMAND_LIST_TYPE type;
    ID3D12Device* queueDevice;
    int foreignIndex;
    HRESULT removed, close, signal, allocator;
    UINT64 done, signaled;
    int executed;
    std::vector<D3D12_RESOURCE_TRANSITION_BARRIER> barriers;
    std::vector<ID3D12Resource*> copies;
    void Init();
};
extern Script script;
