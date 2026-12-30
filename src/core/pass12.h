#pragma once
#include <d3d12.h>
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <vector>
#include <array>
#include <string>
#include <algorithm>
#include <cstring>

struct View12 { ID3D12Resource* resource; DXGI_FORMAT format; };

// One allocator and descriptor arena per serialized session. Reset only
// after the consumer fence. Each acquired XR image gets a separate submission.
struct Pass12 {
    template<class T> using Ref = Microsoft::WRL::ComPtr<T>;
    Ref<ID3D12Device> device;
    Ref<ID3D12CommandQueue> queue;
    Ref<ID3D12GraphicsCommandList> list;
    Ref<ID3D12CommandAllocator> allocator;
    Ref<ID3D12RootSignature> root;
    Ref<ID3D12DescriptorHeap> views, targets, depth;
    static constexpr UINT capacity = 128;
    UINT cursor = 0, uploadIndex = 0;
    struct Pipeline {
        std::string vs, ps;
        const char *vertex, *pixel;
        DXGI_FORMAT format;
        bool blend;
        Ref<ID3D12PipelineState> state;
    };
    std::vector<Pipeline> pipelines;
    std::vector<Ref<ID3D12Resource>> hold, uploads;
    std::vector<std::pair<ID3D12Resource*, D3D12_RESOURCE_STATES>> external;
    bool opened = false;

    bool Init(ID3D12Device* dev, ID3D12CommandQueue* q) {
        device = dev; queue = q;
        if (!dev || !q || FAILED(dev->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT, IID_PPV_ARGS(&allocator)))) return false;
        auto heap = [&](auto& dst, D3D12_DESCRIPTOR_HEAP_TYPE type, UINT n) {
            D3D12_DESCRIPTOR_HEAP_DESC d{type, n};
            if (type == D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV) d.Flags = D3D12_DESCRIPTOR_HEAP_FLAG_SHADER_VISIBLE;
            return SUCCEEDED(dev->CreateDescriptorHeap(&d, IID_PPV_ARGS(&dst)));
        };
        if (!heap(views, D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV, capacity * 4) ||
            !heap(targets, D3D12_DESCRIPTOR_HEAP_TYPE_RTV, capacity) ||
            !heap(depth, D3D12_DESCRIPTOR_HEAP_TYPE_DSV, capacity)) return false;
        D3D12_DESCRIPTOR_RANGE range{D3D12_DESCRIPTOR_RANGE_TYPE_SRV, 4, 0, 0, 0};
        D3D12_ROOT_PARAMETER params[3]{};
        params[0].ParameterType = D3D12_ROOT_PARAMETER_TYPE_DESCRIPTOR_TABLE;
        params[0].DescriptorTable = {1, &range};
        D3D12_STATIC_SAMPLER_DESC sam[2]{};
        for (UINT i = 0; i < 2; ++i) {
            params[1+i].ParameterType = D3D12_ROOT_PARAMETER_TYPE_CBV;
            params[1+i].Descriptor.ShaderRegister = i;
            sam[i].ShaderRegister = i;
            sam[i].Filter = i ? D3D12_FILTER_MIN_MAG_MIP_POINT : D3D12_FILTER_MIN_MAG_MIP_LINEAR;
            sam[i].AddressU = sam[i].AddressV = sam[i].AddressW = D3D12_TEXTURE_ADDRESS_MODE_CLAMP;
            sam[i].MaxLOD = D3D12_FLOAT32_MAX;
            sam[i].MaxAnisotropy = 1;
            sam[i].ComparisonFunc = D3D12_COMPARISON_FUNC_ALWAYS;
        }
        D3D12_ROOT_SIGNATURE_DESC sig{3, params, 2, sam};
        auto dll = GetModuleHandleW(L"d3d12.dll");
        auto serialize = dll ? reinterpret_cast<PFN_D3D12_SERIALIZE_ROOT_SIGNATURE>(GetProcAddress(dll, "D3D12SerializeRootSignature")) : nullptr;
        Ref<ID3DBlob> data;
        return serialize && SUCCEEDED(serialize(&sig, D3D_ROOT_SIGNATURE_VERSION_1, &data, nullptr)) &&
            SUCCEEDED(dev->CreateRootSignature(0, data->GetBufferPointer(), data->GetBufferSize(), IID_PPV_ARGS(&root)));
    }
    bool Reset() {
        if (opened) return false;
        hold.clear();
        cursor = uploadIndex = 0;
        return allocator && SUCCEEDED(allocator->Reset());
    }
    bool Begin() {
        if (opened) return false;
        external.clear();
        if (list) {
            if (FAILED(list->Reset(allocator.Get(), nullptr))) return false;
        } else if (FAILED(device->CreateCommandList(0, D3D12_COMMAND_LIST_TYPE_DIRECT, allocator.Get(), nullptr, IID_PPV_ARGS(&list)))) return false;
        list->SetGraphicsRootSignature(root.Get());
        ID3D12DescriptorHeap* heaps[] = {views.Get()};
        list->SetDescriptorHeaps(1, heaps);
        list->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        opened = true;
        return true;
    }
    bool Submit() {
        if (!opened) return false;
        opened = false;
        if (FAILED(list->Close())) { list.Reset(); return false; }
        ID3D12CommandList* work[] = {list.Get()};
        queue->ExecuteCommandLists(1, work);
        return true;
    }
    void External(ID3D12Resource* r, D3D12_RESOURCE_STATES state) { external.emplace_back(r, state); }
    void Change(ID3D12Resource* r, D3D12_RESOURCE_STATES state, bool restore = false) {
        auto from = D3D12_RESOURCE_STATE_COMMON;
        for (auto& item : external) if (r == item.first) from = item.second;
        if (!restore) hold.emplace_back(r);
        if (from == state) return;
        D3D12_RESOURCE_BARRIER b{};
        b.Transition = {r, D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES, restore ? state : from, restore ? from : state};
        list->ResourceBarrier(1, &b);
    }
    bool Texture(Ref<ID3D12Resource>& tex, int w, int h, DXGI_FORMAT format) {
        if (w <= 0 || h <= 0 || w > 16384 || h > 16384) return false;
        if (tex) {
            auto d = tex->GetDesc();
            if (d.Width == UINT(w) && d.Height == UINT(h) && d.Format == format) return true;
        }
        D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_DEFAULT};
        heap.CreationNodeMask = heap.VisibleNodeMask = 1;
        D3D12_RESOURCE_DESC d{D3D12_RESOURCE_DIMENSION_TEXTURE2D,0,UINT64(w),UINT(h),1,1,format,{1,0},
            D3D12_TEXTURE_LAYOUT_UNKNOWN,D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET};
        return SUCCEEDED(device->CreateCommittedResource(&heap,D3D12_HEAP_FLAG_NONE,&d,D3D12_RESOURCE_STATE_COMMON,
            nullptr,IID_PPV_ARGS(tex.ReleaseAndGetAddressOf())));
    }
    ID3D12Resource* Buffer(UINT64 size) {
        if (uploadIndex >= uploads.size()) uploads.emplace_back();
        auto& b = uploads[uploadIndex++];
        if (!b || b->GetDesc().Width < size) {
            D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_UPLOAD};
            heap.CreationNodeMask = heap.VisibleNodeMask = 1;
            D3D12_RESOURCE_DESC d{D3D12_RESOURCE_DIMENSION_BUFFER,0,size,1,1,1,DXGI_FORMAT_UNKNOWN,{1,0},D3D12_TEXTURE_LAYOUT_ROW_MAJOR};
            if (FAILED(device->CreateCommittedResource(&heap,D3D12_HEAP_FLAG_NONE,&d,D3D12_RESOURCE_STATE_GENERIC_READ,
                    nullptr,IID_PPV_ARGS(b.ReleaseAndGetAddressOf())))) return nullptr;
        }
        return b.Get();
    }
    bool Upload(ID3D12Resource* tex, const void* bytes, UINT pitch) {
        if (!opened || !tex || !bytes) return false;
        auto d = tex->GetDesc();
        D3D12_TEXTURE_COPY_LOCATION src{}, dst{};
        src.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
        UINT rows; UINT64 row, size;
        device->GetCopyableFootprints(&d,0,1,0,&src.PlacedFootprint,&rows,&row,&size);
        if (pitch < row) return false;
        src.pResource = Buffer(size);
        if (!src.pResource) return false;
        BYTE* ptr; D3D12_RANGE noRead{};
        if (FAILED(src.pResource->Map(0,&noRead,reinterpret_cast<void**>(&ptr)))) return false;
        for (UINT y=0; y<rows; ++y) memcpy(ptr+y*src.PlacedFootprint.Footprint.RowPitch,static_cast<const BYTE*>(bytes)+y*pitch,size_t(row));
        src.pResource->Unmap(0,nullptr);
        dst.pResource = tex;
        dst.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
        Change(tex,D3D12_RESOURCE_STATE_COPY_DEST);
        list->CopyTextureRegion(&dst,0,0,0,&src,nullptr);
        Change(tex,D3D12_RESOURCE_STATE_COPY_DEST,true);
        return true;
    }
    ID3D12PipelineState* PipelineFor(const char* vs, const char* ve, const char* ps, const char* pe,
                                     DXGI_FORMAT fmt, bool blend, bool z) {
        for (auto& p : pipelines) if (p.vertex == vs && p.pixel == ps && p.vs == ve && p.ps == pe &&
            p.format == fmt && p.blend == blend) return p.state.Get();
        auto compile = [](const char* src, const char* entry, const char* kind) {
            Ref<ID3DBlob> code, error;
            if (FAILED(D3DCompile(src,strlen(src),nullptr,nullptr,nullptr,entry,kind,0,0,&code,&error)))
                Log("D3D12 shader %s failed: %s", entry, error ? (char*)error->GetBufferPointer() : "?");
            return code;
        };
        auto v = compile(vs,ve,"vs_5_0"), p = compile(ps,pe,"ps_5_0");
        if (!v || !p) return nullptr;
        D3D12_GRAPHICS_PIPELINE_STATE_DESC d{};
        d.pRootSignature = root.Get();
        d.VS = {v->GetBufferPointer(),v->GetBufferSize()};
        d.PS = {p->GetBufferPointer(),p->GetBufferSize()};
        auto& b = d.BlendState.RenderTarget[0];
        b.BlendEnable = blend;
        b.SrcBlend = b.SrcBlendAlpha = D3D12_BLEND_ONE;
        b.DestBlend = b.DestBlendAlpha = D3D12_BLEND_INV_SRC_ALPHA;
        b.BlendOp = b.BlendOpAlpha = D3D12_BLEND_OP_ADD;
        b.LogicOp = D3D12_LOGIC_OP_NOOP;
        b.RenderTargetWriteMask = D3D12_COLOR_WRITE_ENABLE_ALL;
        d.SampleMask = UINT_MAX;
        d.RasterizerState.FillMode = D3D12_FILL_MODE_SOLID;
        d.RasterizerState.CullMode = D3D12_CULL_MODE_NONE;
        d.RasterizerState.DepthClipEnable = TRUE;
        d.DepthStencilState.DepthEnable = z;
        d.DepthStencilState.DepthWriteMask = D3D12_DEPTH_WRITE_MASK_ALL;
        d.DepthStencilState.DepthFunc = D3D12_COMPARISON_FUNC_ALWAYS;
        d.PrimitiveTopologyType = D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
        if (z) d.DSVFormat = fmt;
        else { d.NumRenderTargets = 1; d.RTVFormats[0] = fmt; }
        d.SampleDesc.Count = 1;
        Pipeline pipeline{ve,pe,vs,ps,fmt,blend};
        HRESULT hr = device->CreateGraphicsPipelineState(&d, IID_PPV_ARGS(&pipeline.state));
        if (FAILED(hr)) { Log("D3D12 pipeline %s failed 0x%08lx",pe,hr); return nullptr; }
        pipelines.push_back(std::move(pipeline));
        return pipelines.back().state.Get();
    }
    bool Draw(View12 dst, const char* ps, const char* pe, std::initializer_list<View12> inputs,
              const float* b0=nullptr, UINT n0=0, const float* b1=nullptr, UINT n1=0,
              const char* vs=nullptr, const char* ve="vs", UINT vertices=3,
              bool clear=false, bool blend=false, int inset=0) {
        if (!opened || !dst.resource || inputs.size()>4 || cursor>=capacity || n0>64 || n1>64) return false;
        for (auto& in : inputs) if (in.resource == dst.resource) return false;
        bool z = dst.format == DXGI_FORMAT_D32_FLOAT || dst.format == DXGI_FORMAT_D24_UNORM_S8_UINT;
        auto state = PipelineFor(vs ? vs : ps,ve,ps,pe,dst.format,blend,z);
        if (!state) return false;
        auto d = dst.resource->GetDesc();
        int w = int(d.Width), h = int(d.Height);
        if (w<=2*inset || h<=2*inset) return false;
        auto constants = Buffer(512);
        BYTE* ptr; D3D12_RANGE noRead{};
        if (!constants || FAILED(constants->Map(0,&noRead,reinterpret_cast<void**>(&ptr)))) return false;
        memset(ptr,0,512);
        if (b0) memcpy(ptr,b0,n0*4);
        if (b1) memcpy(ptr+256,b1,n1*4);
        constants->Unmap(0,nullptr);
        list->SetGraphicsRootConstantBufferView(1,constants->GetGPUVirtualAddress());
        list->SetGraphicsRootConstantBufferView(2,constants->GetGPUVirtualAddress()+256);
        auto hcpu = views->GetCPUDescriptorHandleForHeapStart();
        auto hgpu = views->GetGPUDescriptorHandleForHeapStart();
        UINT step = device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_CBV_SRV_UAV);
        hcpu.ptr += step*4*cursor;
        hgpu.ptr += step*4*cursor;
        ID3D12Resource* distinct[4]{};
        UINT count = 0;
        for (UINT i=0;i<4;++i) {
            View12 v = i<inputs.size() ? inputs.begin()[i] : View12{};
            D3D12_SHADER_RESOURCE_VIEW_DESC s{};
            s.Format = v.resource ? v.format : DXGI_FORMAT_R8G8B8A8_UNORM;
            s.ViewDimension = D3D12_SRV_DIMENSION_TEXTURE2D;
            s.Shader4ComponentMapping = D3D12_DEFAULT_SHADER_4_COMPONENT_MAPPING;
            s.Texture2D.MipLevels = 1;
            device->CreateShaderResourceView(v.resource,&s,hcpu);
            hcpu.ptr += step;
            if (v.resource && std::find(distinct,distinct+count,v.resource)==distinct+count) {
                distinct[count++] = v.resource;
                Change(v.resource,D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE);
            }
        }
        list->SetGraphicsRootDescriptorTable(0,hgpu);
        auto out = z ? D3D12_RESOURCE_STATE_DEPTH_WRITE : D3D12_RESOURCE_STATE_RENDER_TARGET;
        Change(dst.resource,out);
        auto handle = (z ? depth : targets)->GetCPUDescriptorHandleForHeapStart();
        handle.ptr += cursor++ * device->GetDescriptorHandleIncrementSize(z ? D3D12_DESCRIPTOR_HEAP_TYPE_DSV : D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        if (z) {
            D3D12_DEPTH_STENCIL_VIEW_DESC desc{dst.format,D3D12_DSV_DIMENSION_TEXTURE2D};
            device->CreateDepthStencilView(dst.resource,&desc,handle);
            list->OMSetRenderTargets(0,nullptr,FALSE,&handle);
        } else {
            D3D12_RENDER_TARGET_VIEW_DESC desc{dst.format,D3D12_RTV_DIMENSION_TEXTURE2D};
            device->CreateRenderTargetView(dst.resource,&desc,handle);
            list->OMSetRenderTargets(1,&handle,FALSE,nullptr);
            const float black[4]{};
            if (clear) list->ClearRenderTargetView(handle,black,0,nullptr);
        }
        D3D12_VIEWPORT vp{float(inset),float(inset),float(w-2*inset),float(h-2*inset),0,1};
        D3D12_RECT clip{inset,inset,w-inset,h-inset};
        list->RSSetViewports(1,&vp);
        list->RSSetScissorRects(1,&clip);
        list->SetPipelineState(state);
        list->DrawInstanced(vertices,1,0,0);
        Change(dst.resource,out,true);
        for (UINT i=0;i<count;++i) Change(distinct[i],D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE,true);
        return true;
    }
};
