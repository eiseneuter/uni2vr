#pragma once

// Included after the shared panel shaders, menu painter and FPS rasterizer.
// Prepare runs once the previous ticket's queue fence has completed. Only the
// small HUD coverage grids come back to the CPU, never the player's pictures.
struct Panels12 {
    static constexpr DXGI_FORMAT srgb = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    static constexpr DXGI_FORMAT rgba = DXGI_FORMAT_R8G8B8A8_UNORM;
    using Texture = ComPtr<ID3D12Resource>;
    Texture merged, menuPixels, fpsPixels;
    struct Picture { Texture full, half[3], filtered; } picture[2];
    bool hud = false, menu = false, hidden = false;
    DWORD menuVersion = 0;
    float aspect = 1, hole = 0, x = 0, y = 0;
    int seen = 0;

    struct Probe {
        static constexpr UINT pitch = D3D12_TEXTURE_DATA_PITCH_ALIGNMENT;
        Texture grid, buffer;
        bool pending = false;

        template<class Read>
        bool Previous(Read read) {
            if (!pending) return false;
            pending = false;
            void* bytes = nullptr;
            if (FAILED(buffer->Map(0, nullptr, &bytes))) return false;
            read(static_cast<const BYTE*>(bytes), pitch);
            D3D12_RANGE none{};
            buffer->Unmap(0, &none);
            return true;
        }

        // Both grid formats (32 R8 or RGBA8 pixels) fit one aligned row.
        bool Record(Pass12& gpu, View12 src, bool icon, float ratio) {
            const UINT rows = icon ? 32 : 18;
            DXGI_FORMAT format = icon ? DXGI_FORMAT_R8_UNORM : rgba;
            if (!gpu.Texture(grid, 32, rows, format)) return false;
            if (!buffer) {
                D3D12_HEAP_PROPERTIES heap{};
                heap.Type = D3D12_HEAP_TYPE_READBACK;
                heap.CreationNodeMask = heap.VisibleNodeMask = 1;
                D3D12_RESOURCE_DESC desc{};
                desc.Dimension = D3D12_RESOURCE_DIMENSION_BUFFER;
                desc.Width = pitch * rows;
                desc.Height = desc.DepthOrArraySize = desc.MipLevels = 1;
                desc.SampleDesc.Count = 1;
                desc.Layout = D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
                if (FAILED(gpu.device->CreateCommittedResource(&heap, D3D12_HEAP_FLAG_NONE, &desc,
                        D3D12_RESOURCE_STATE_COPY_DEST, nullptr, IID_PPV_ARGS(&buffer)))) return false;
            }
            float cb[8] = {0, 0, 0, 0, 0, 0, 0, ratio};
            if (!gpu.Draw({grid.Get(), format}, icon ? kPost : kHlsl, icon ? "probe" : "ps2", {src}, cb, 8)) return false;
            D3D12_TEXTURE_COPY_LOCATION from{}, to{};
            from.pResource = grid.Get();
            from.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
            to.pResource = buffer.Get();
            to.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
            to.PlacedFootprint.Footprint = {format, 32, rows, 1, pitch};
            gpu.Change(grid.Get(), D3D12_RESOURCE_STATE_COPY_SOURCE);
            gpu.list->CopyTextureRegion(&to, 0, 0, 0, &from, nullptr);
            gpu.Change(grid.Get(), D3D12_RESOURCE_STATE_COPY_SOURCE, true);
            pending = true;
            return true;
        }
    } cells, center;

    bool MenuImage(Pass12& gpu) {
        DWORD version = m_count;
        if (menuPixels && menuVersion == version) return true;
        if (!gpu.Texture(menuPixels, MenuW, MenuH, rgba)) return false;
        EnterCriticalSection(&m_cs);
        struct Unlock { ~Unlock() { LeaveCriticalSection(&m_cs); } } unlock;
        if (m_pix.size() != size_t(MenuW) * MenuH || !gpu.Upload(menuPixels.Get(), m_pix.data(), MenuW * 4)) return false;
        menuVersion = version;
        return true;
    }

    bool Prepare(Pass12& gpu) {
        auto& s = g_surfaces12;
        bool wantMenu = s.menu && m_have;
        menu = wantMenu && MenuImage(gpu);
        hud = hidden = false;
        x = y = 0;
        bool wantHud = (s.ready & 12) == 12;
        if (wantHud) {
            int w = s.input[2].width, h = s.input[2].height;
            aspect = float(w) / h;
            float cb[8] = {1.f / w, 1.f / h, float(w), float(h), 0, 1, 0, aspect};
            hud = gpu.Texture(merged, w, h, DXGI_FORMAT_R8G8B8A8_TYPELESS) &&
                gpu.Draw({merged.Get(), srgb}, kPost, "merge",
                    {{s.input[2].texture.Get(), srgb}, {s.input[3].texture.Get(), srgb}}, cb, 8);
        }
        if (!hud || g_allow < 0) {
            g_black = 0;
            g_solidOk = cells.pending = false;
        } else {
            if (!cells.Previous([](const BYTE* data, UINT pitch) { PanelCells(data, pitch); })) {
                g_black = 0;
                g_solidOk = false;
            }
            cells.Record(gpu, {merged.Get(), srgb}, false, aspect);
        }
        hidden = g_hudOff || g_black >= 6;
        if (hud && s.more[0] > .5f && s.more[0] <= 1.5f && s.more[43] <= .5f) {
            if (!center.Previous([&](const BYTE* data, UINT pitch) { IconCells(data, pitch, seen, hole); })) {
                hole = 0;
                seen = 0;
            }
            center.Record(gpu, {merged.Get(), rgba}, true, aspect);
        } else {
            center.pending = false;
            seen = 0;
            hole = 0;
            if (hud && s.more[0] > 1.5f && s.more[43] <= .5f) {
                hole = .11f;
                x = s.more[41];
                y = s.more[42];
            }
        }
        return (!wantMenu || menu) && (!wantHud || hud);
    }

    bool Icon(Pass12& gpu, int eye, ID3D12Resource* dst, DXGI_FORMAT fmt, int, int) {
        if (!hud || hole <= 0) return true;
        float cb[32]{};
        cb[16] = hole; cb[17] = aspect; cb[18] = x; cb[19] = -y;
        memcpy(cb + 20, g_surfaces12.more + 1 + 12 * eye, 12 * sizeof(float));
        return gpu.Draw({dst, fmt}, kPost, "icon", {{merged.Get(), srgb}},
            nullptr, 0, cb, 32, kPost, "vicon", 6, false, true);
    }

    // Use the same clip-space quad and pointer geometry for the headset and mirror.
    static bool Dot(Pass12& gpu, View12 dst, int W, int H, int w, int h, int ox, int oy, bool up) {
        float dot[4];
        if (!MenuPointer(dot, w, h, ox, oy, up)) return true;
        static const char* shader =
            "cbuffer D:register(b0){float4 circle;}"
            "float4 pointer(float4 p:SV_Position):SV_Target{float r=length(p.xy-circle.xy);"
            "clip(circle.z-r);return r<=circle.w?float4(.25,.7,1,1):float4(0,0,0,1);}";
        float cb[32]{};
        cb[16] = .5f; cb[17] = 1;
        cb[20] = 2 * dot[0] / W - 1; cb[21] = 1 - 2 * dot[1] / H; cb[23] = 1;
        cb[24] = 4 * dot[2] / W; cb[29] = 4 * dot[2] / H;
        return gpu.Draw(dst, shader, "pointer", {}, dot, 4, cb, 32, kPost, "vicon", 6);
    }

    bool Mirror(Pass12& gpu, ID3D12Resource* dst, int W, int H) {
        auto& s = g_surfaces12;
        auto& eye = s.input[0];
        if (!(s.ready & 1) || !dst || W <= 0 || H <= 0) return false;
        float cut = s.more[43] > .5f ? 1.f : min(1.f, float(H) / W * eye.width / eye.height);
        float mh = min(H * .86f, W * .86f * .75f), mw = mh / .75f;
        bool show = menu && d_on != 1;
        float cb[8] = {cut, mw / W, mh / H, 0, 0, 0, hud ? 1.f : 0.f, show ? 1.f : 0.f};
        View12 to{dst, srgb};
        if (!gpu.Draw(to, kPost, "mirror", {{eye.texture.Get(), srgb},
                {hud ? merged.Get() : nullptr, srgb}, {show ? menuPixels.Get() : nullptr, rgba}}, cb, 8)) return false;
        return !show || Dot(gpu, to, W, H, int(mw), int(mh), int((W - mw) / 2), int((H - mh) / 2), true);
    }

    bool Draw(Pass12& gpu, int i, ID3D12Resource* dst, DXGI_FORMAT fmt, int W, int H) {
        if (!dst || W <= 0 || H <= 0) return false;
        View12 to{dst, fmt};
        if (i == uni2vr::Fps) {
            std::vector<BYTE> pixels;
            FpsPicture(g_fpsPending, false, pixels);
            return gpu.Texture(fpsPixels, FpsPicW, FpsPicH, srgb) &&
                gpu.Upload(fpsPixels.Get(), pixels.data(), FpsPicW * 4) &&
                gpu.Draw(to, kPost, "copy", {{fpsPixels.Get(), srgb}});
        }
        if (!(i == uni2vr::Hud && hud) && !(i == uni2vr::Menu && menu)) return false;
        auto& t = g_tgt[i];
        auto& p = picture[i - uni2vr::Hud];
        int w = t.w + 2 * t.edge, h = t.h + 2 * t.edge;
        if (!gpu.Texture(p.full, w, h, srgb)) return false;
        View12 source{p.full.Get(), srgb};
        if (i == uni2vr::Hud) {
            float cb[8] = {x, y, 0, 0, 0, 0, hole, aspect};
            if (!gpu.Draw(source, kPost, "panel", {{merged.Get(), srgb}}, cb, 8,
                    nullptr, 0, nullptr, "vs", 3, true, false, t.edge)) return false;
        } else {
            if (!gpu.Draw(source, kHlsl, "ps3", {{menuPixels.Get(), rgba}}, nullptr, 0,
                    nullptr, 0, nullptr, "vs", 3, true, false, t.edge)) return false;
            if (!Dot(gpu, source, w, h, t.w, t.h, t.edge, t.edge, false)) return false;
        }
        float amount = g_sharp * 1.2f;
        if (w != W || h != H) {
            // Explicit half-size passes replace GenerateMips. The final cubic
            // filter samples the chosen level as an independent texture.
            for (auto& level : p.half) {
                if (w < W * 2 || h < H * 2) break;
                w /= 2; h /= 2;
                if (!gpu.Texture(level, w, h, srgb) ||
                    !gpu.Draw({level.Get(), srgb}, kPost, "copy", {source})) return false;
                source.resource = level.Get();
            }
            float cb[8] = {0, 0, float(w), float(h), 0, max(1.f, float(w) / W), 0, 0};
            if (amount <= 0) return gpu.Draw(to, kPost, "shrink", {source}, cb, 8);
            if (!gpu.Texture(p.filtered, W, H, srgb) ||
                !gpu.Draw({p.filtered.Get(), srgb}, kPost, "shrink", {source}, cb, 8)) return false;
            source.resource = p.filtered.Get();
        }
        if (amount <= 0) return gpu.Draw(to, kPost, "copy", {source});
        float cb[8] = {0, 0, 0, 0, amount};
        return gpu.Draw(to, kPost, "crisp", {source}, cb, 8);
    }
};
