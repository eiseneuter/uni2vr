#pragma once
#include <iterator>

// Owned by the D3D12 session. Unity can write only these resources, never a
// compositor image. The caller drains the previous consumer before Predict.
struct Surfaces12 {
    struct Surface {
        ComPtr<ID3D12Resource> texture;
        int width = 0, height = 0;
    };
    static constexpr int Mirror = 6;
    bool mirrorReady = false;
    void* colors[2]{};
    Surface input[Mirror+1]; // left, right, HUD over black, HUD over white
    int token = 0, borrowed = 0, ready = 0;
    bool menu = false, finished = false;
    float more[44]{};

    ID3D12Resource* Borrow(ID3D12Device* device, const uni2vr::Ticket& t, int i, int w, int h) {
        if (!device || !t.prediction.render || !t.id.token || (token && token != t.id.token) ||
            i < 0 || i > Mirror || (borrowed & (1 << i)) || ready ||
            w <= 0 || h <= 0 || w > 16384 || h > 16384) return nullptr;
        auto& s = input[i];
        if (!s.texture || s.width != w || s.height != h) {
            D3D12_HEAP_PROPERTIES heap{};
            heap.Type = D3D12_HEAP_TYPE_DEFAULT;
            heap.CreationNodeMask = heap.VisibleNodeMask = 1;
            D3D12_RESOURCE_DESC d{};
            d.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
            d.Width = w;
            d.Height = h;
            d.DepthOrArraySize = d.MipLevels = 1;
            d.SampleDesc.Count = 1;
            // Both gamma and linear projects produce encoded bytes.
            d.Format = i == 4 || i == 5 ? DXGI_FORMAT_R32_FLOAT : DXGI_FORMAT_R8G8B8A8_TYPELESS;
            d.Flags = D3D12_RESOURCE_FLAG_ALLOW_SIMULTANEOUS_ACCESS;
            if (i == Mirror) {
                d.Flags |= D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
                mirrorReady = false;
            }
            ComPtr<ID3D12Resource> texture;
            if (FAILED(device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &d,
                    D3D12_RESOURCE_STATE_COMMON, nullptr, IID_PPV_ARGS(&texture)))) return nullptr;
            s = {texture, w, h};
        }
        token = t.id.token;
        borrowed |= 1 << i;
        return s.texture.Get();
    }

    bool Pair(int i, int mask) const {
        return ((mask & borrowed) & (3 << i)) == (3 << i) &&
            input[i].width == input[i + 1].width && input[i].height == input[i + 1].height;
    }

    void Set(int id, int mask, bool open, const float* values) {
        if (id != token || ready || !Pair(0, mask)) return;
        ready = 3;
        if (Pair(2, mask)) ready |= 12;
        if (Pair(4, mask)) ready |= 48;
        menu = open;
        if (values) memcpy(more, values, sizeof more);
    }

    void End(bool producerFinished) {
        // A timed-out producer may still be recording. Do not release those
        // allocations underneath Unity, even if the consumer queue is idle.
        if (!producerFinished) for (int i = 0; i < int(std::size(input)); ++i)
            if (borrowed & (1 << i)) (void)input[i].texture.Detach();
        token = borrowed = ready = 0;
        menu = finished = false;
        memset(more, 0, sizeof more);
    }
};
