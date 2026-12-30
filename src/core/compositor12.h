#pragma once
#include "eyes12.h"
#include "panels12.h"

static Eyes12 eyes12;
static Panels12 panels12;

// Readbacks are for the simulator only. Consume them after the same queue
// fence as the frame, never waiting on an acquired runtime image.
struct Snapshot12 {
    ComPtr<ID3D12Resource> buffer;
    D3D12_PLACED_SUBRESOURCE_FOOTPRINT layout{};
    const wchar_t* pending = nullptr;
    void Capture(ID3D12Resource* src, const wchar_t* name) {
        auto d = src->GetDesc();
        UINT64 size;
        g_binding12.device->GetCopyableFootprints(&d,0,1,0,&layout,nullptr,nullptr,&size);
        if (!buffer || buffer->GetDesc().Width < size) {
            D3D12_HEAP_PROPERTIES heap{D3D12_HEAP_TYPE_READBACK};
            heap.CreationNodeMask = heap.VisibleNodeMask = 1;
            D3D12_RESOURCE_DESC b{D3D12_RESOURCE_DIMENSION_BUFFER,0,size,1,1,1,DXGI_FORMAT_UNKNOWN,{1,0},D3D12_TEXTURE_LAYOUT_ROW_MAJOR};
            if (FAILED(g_binding12.device->CreateCommittedResource(&heap,D3D12_HEAP_FLAG_NONE,&b,D3D12_RESOURCE_STATE_COPY_DEST,
                nullptr,IID_PPV_ARGS(buffer.ReleaseAndGetAddressOf())))) return;
        }
        D3D12_TEXTURE_COPY_LOCATION read{}, image{};
        read.pResource = buffer.Get();
        read.Type = D3D12_TEXTURE_COPY_TYPE_PLACED_FOOTPRINT;
        read.PlacedFootprint = layout;
        image.pResource = src;
        image.Type = D3D12_TEXTURE_COPY_TYPE_SUBRESOURCE_INDEX;
        g_pass12.Change(src,D3D12_RESOURCE_STATE_COPY_SOURCE);
        g_pass12.list->CopyTextureRegion(&read,0,0,0,&image,nullptr);
        g_pass12.Change(src,D3D12_RESOURCE_STATE_COPY_SOURCE,true);
        pending = name;
    }
    void Save() {
        auto name = std::exchange(pending, nullptr);
        void* ptr;
        if (!name || FAILED(buffer->Map(0,nullptr,&ptr))) return;
        Target t;
        t.w = layout.Footprint.Width;
        t.h = layout.Footprint.Height;
        SaveBmp(t,name,static_cast<const BYTE*>(ptr),layout.Footprint.RowPitch);
        D3D12_RANGE empty{};
        buffer->Unmap(0,&empty);
    }
};
static Snapshot12 snapshots12[uni2vr::TargetCount], sequence12, hud12;
static void SaveSnapshots12() {
    if (!g_sim) return;
    for (auto& s : snapshots12) s.Save();
    sequence12.Save();
    hud12.Save();
}
static void Reset12() {
    g_surfaces12.End(g_surfaces12.finished);
    g_surfaces12 = {};
    for (auto& s : snapshots12) s = {};
    sequence12 = {};
    hud12 = {};
    eyes12 = {};
    panels12 = {};
    g_pass12 = {};
    g_binding12 = {};
}

uint32_t Compositor12::Capabilities() const { return g_d3d12.Capabilities() | (g_depthRequested ? uni2vr::Depth | (g_warpRequested ? uni2vr::Motion : 0) : 0); }

uni2vr::Layers Compositor12::Prepare(const uni2vr::Ticket& t, uni2vr::Status& status) {
    if (g_surfaces12.token != t.id.token || !g_surfaces12.finished || (g_surfaces12.ready & 3) != 3) return {};
    g_rendId = GetCurrentThreadId();
    if (!g_pass12.Begin()) { status.restart = true; return {}; }
    if (!panels12.Prepare(g_pass12)) status.Issue("D3D12 panel preparation", E_FAIL);
    if (!g_pass12.Submit()) { status.restart = true; return {}; }
    return {{true, true, panels12.hud && !panels12.hidden, panels12.menu, true}};
}

bool Compositor12::Write(const uni2vr::Ticket& t, int i, uint32_t index, uni2vr::Status& status) {
    auto& target = i == uni2vr::Fps ? g_fpsT : g_tgt[i];
    if (index >= target.images12.size() || !g_pass12.Begin()) return status.Issue("D3D12 target", E_FAIL, i);
    auto dst = target.images12[index].Get();
    g_pass12.External(dst, g_useOpenVR ? D3D12_RESOURCE_STATE_PIXEL_SHADER_RESOURCE : D3D12_RESOURCE_STATE_RENDER_TARGET);
    bool ok;
    if (i < 2) {
        const auto& f = t.prediction.eye[i].fov;
        float tn[] = {tanf(f.left), tanf(f.right), tanf(f.up), tanf(f.down)};
        auto& s = g_surfaces12.input[i];
        auto more = g_surfaces12.more;
        const bool portal = more[43] > .5f;
        ok = eyes12.Draw(g_pass12, i, s.texture.Get(), dst, target.format12,
            s.width, s.height, target.sw, target.sh, more+25+i*8, tn, portal ? more+1+i*12 : nullptr);
        if (ok && !portal && !panels12.Icon(g_pass12, i, dst, target.format12, target.sw, target.sh)) {
            panels12.hole = 0;
            status.Issue("D3D12 HUD icon", E_FAIL, i);
        }
    } else ok = panels12.Draw(g_pass12, i, dst, target.format12, target.sw, target.sh);
    if (g_sim && ok) {
        static const wchar_t* names[] = {L"sim_left.bmp", L"sim_right.bmp", L"sim_ui_out.bmp", L"sim_menu.bmp", L"sim_fps.bmp"};
        if (g_simFrames % 300 == 0) {
            snapshots12[i].Capture(dst,names[i]);
            if (i == uni2vr::Hud && panels12.picture[0].full)
                hud12.Capture(panels12.picture[0].full.Get(), L"sim_ui.bmp");
        }
        else if (i == 0 && g_simMode == 2 && g_simFrames % 300 == 284) snapshots12[i].Capture(dst,L"sim_neutral.bmp");
    }
    if (!g_pass12.Submit()) {
        snapshots12[i].pending = nullptr;
        ok = false;
    }
    return ok || status.Issue("D3D12 compositor draw", E_FAIL, i);
}

void Compositor12::Finish(const uni2vr::Ticket& ticket, uni2vr::Layers& layers, uni2vr::Status& status) {
    WriteDepth12(ticket, layers, status);
    auto& s = g_surfaces12;
    s.mirrorReady = false;
    if (layers.Eyes() && (s.borrowed & (1 << Surfaces12::Mirror)) && g_pass12.Begin()) {
        auto& m = s.input[Surfaces12::Mirror];
        bool drawn = panels12.Mirror(g_pass12, m.texture.Get(), m.width, m.height);
        s.mirrorReady = g_pass12.Submit() && drawn;
        if (!s.mirrorReady) status.Issue("D3D12 mirror", E_FAIL);
    }
}

API int guvr_mirror_ready12(int token) {
    return g_dx12 && g_frames.PreparingToken(token) && g_surfaces12.token == token && g_surfaces12.mirrorReady;
}

void Compositor12::Release(const uni2vr::Ticket& t) noexcept {
    if (g_pass12.opened) g_pass12.Submit();
    // Includes any SteamVR work issued during End, even for a rejected pair.
    g_d3d12.SignalConsumer(g_runtime->Result());
    g_surfaces12.End(g_surfaces12.finished);
    g_panels[t.id.Slot()] = {};
}
