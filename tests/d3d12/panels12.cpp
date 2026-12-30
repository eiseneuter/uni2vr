#include "WarpPass12.h"
#include "lifecycle.h"
#include "surfaces12.h"

// Supply synthetic UI, menu and FPS pixels to the real D3D12 passes.
static Surfaces12 g_surfaces12;
static struct Target { int w, h, edge; } g_tgt[4]{};
static constexpr int MenuW = 80, MenuH = 60, FpsPicW = 32, FpsPicH = 8;
static std::vector<DWORD> m_pix(MenuW * MenuH, 0x800000ff);
static CRITICAL_SECTION m_cs;
static std::atomic<DWORD> m_count{1};
static std::atomic<bool> m_have{true};
static int d_on, g_hudOff, g_allow, g_black, g_fpsPending[3];
static bool g_solidOk, dotOn;
static bool MenuPointer(float (&dot)[4], int w, int h, int ox, int oy, bool up) {
    dot[0] = float(ox + w / 2); dot[1] = float(oy + (up ? 3*h/4 : h/4));
    dot[2] = 4; dot[3] = 2;
    return dotOn;
}
static void FpsPicture(const int* values, bool bgra, std::vector<BYTE>& pixels) {
    assert(values == g_fpsPending && !bgra);
    pixels.assign(FpsPicW * FpsPicH * 4, 0);
    pixels[0] = 128; pixels[1] = 64; pixels[3] = 255;
}
static bool PanelCells(const BYTE* data, UINT pitch) {
    assert(pitch >= 32 * 4 && data[1] == 255 && data[17*pitch + 1] == 255);
    g_solidOk = true;
    return false;
}
#include "panels12.h"

int main() {
    InitializeCriticalSection(&m_cs);
    WarpPass12 test;
    auto& gpu = test.gpu;
    Panels12 panels;
    ComPtr<ID3D12Resource> output;
    constexpr int w = 64, h = 64;
    constexpr auto fmt = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    auto& s = g_surfaces12;
    g_tgt[2] = {w, h, 4};
    g_tgt[3] = {MenuW, MenuH, 4};
    test.Begin();
    for (int i = 0; i < 4; ++i) {
        auto& input = s.input[i];
        input.width = w; input.height = h;
        assert(gpu.Texture(input.texture, w, h, DXGI_FORMAT_R8G8B8A8_TYPELESS));
        std::vector<DWORD> px(w*h, i < 2 ? 0xffff0000 : i == 2 ? 0 : 0xffffffff);
        if (i >= 2) {
            // Opaque green near Unity's upper edge and a small red icon at the centre.
            for (int y = 50; y < 60; ++y) for (int x = 5; x < 13; ++x) px[y*w+x] = 0x0000ff00;
            for (int y = 30; y < 34; ++y) for (int x = 30; x < 34; ++x) px[y*w+x] = 0x000000ff;
        }
        assert(gpu.Upload(input.texture.Get(), px.data(), w*4));
    }
    s.ready = 15;
    s.more[0] = 1;
    s.more[4] = 1; s.more[5] = s.more[10] = 2;
    assert(panels.Prepare(gpu) && panels.hud && !panels.menu && !panels.hidden);
    test.Submit();
    auto draw = [&](int i, int W, int H) {
        test.Begin();
        assert(gpu.Texture(output, W, H, fmt));
        assert(panels.Draw(gpu, i, output.Get(), fmt, W, H));
        return test.Read(output.Get());
    };
    auto hud = draw(uni2vr::Hud, 72, 72);
    assert(hud[3] == 0 && hud[4*(12*72+12)+1] == 255 && hud[4*(59*72+12)+3] == 0);
    assert(hud[4*(36*72+36)] == 255);
    for (int i = 0; i < 2; ++i) {
        test.Begin();
        assert(panels.Prepare(gpu) && g_solidOk);
        test.Submit();
    }
    assert(panels.hole > 0);
    hud = draw(uni2vr::Hud, 72, 72);
    assert(hud[4*(36*72+36)+3] == 0);
    test.Begin();
    assert(gpu.Texture(output, w, h, fmt));
    assert(gpu.Draw({output.Get(),fmt}, kPost, "copy", {{s.input[0].texture.Get(),fmt}}));
    assert(panels.Icon(gpu, 0, output.Get(), fmt, w, h));
    auto eye = test.Read(output.Get());
    assert(eye[4*(32*w+32)] == 255 && eye[2] == 255);
    test.Begin();
    s.menu = true;
    g_hudOff = 1;
    assert(panels.Prepare(gpu) && panels.menu && panels.hidden);
    test.Submit();
    dotOn = true;
    auto menu = draw(uni2vr::Menu, 88, 68);
    auto red = 4*(34*88+44), dot = 4*(19*88+44);
    assert(menu[red] >= 187 && menu[red] <= 189 && menu[red+3] == 128);
    assert(menu[dot+2] == 255 && menu[dot+3] == 255 && menu[3] == 0);
    g_sharp = .4f;
    auto scaled = draw(uni2vr::Menu, 22, 17);
    assert(scaled[4*(8*22+11)+3] >= 126);
    auto fps = draw(uni2vr::Fps, FpsPicW, FpsPicH);
    assert(fps[0] == 128 && fps[1] == 64 && fps[3] == 255 && fps[7] == 0);
    dotOn = false;
    test.Begin();
    assert(gpu.Texture(output, w, h, DXGI_FORMAT_R8G8B8A8_TYPELESS));
    assert(panels.Mirror(gpu, output.Get(), w, h));
    auto mirror = test.Read(output.Get());
    assert(mirror[2] == 255 && mirror[4*(32*w+32)] == 255);
    test.Begin();
    s.ready = 3; s.menu = false;
    assert(panels.Prepare(gpu) && !panels.hud && !panels.menu && panels.hole == 0);
    assert(panels.Mirror(gpu, output.Get(), w, h));
    mirror = test.Read(output.Get());
    assert(mirror[4*(32*w+32)] == 0 && mirror[4*(32*w+32)+2] == 255);
    DeleteCriticalSection(&m_cs);
    puts("D3D12 WARP panel, icon, menu, FPS and mirror tests passed");
}
