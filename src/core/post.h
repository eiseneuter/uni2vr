// Post-process anti-aliasing (FXAA, SMAA 1x) and sharpening, done in GUVR's own D3D11 pass: works with every game and render path. Included by core.cpp.
#include "post_shared.h"
static ComPtr<ID3D11PixelShader> p_copy, p_fxaa, p_sharp, p_edge, p_weight, p_blend; static ComPtr<ID3D11VertexShader> v_plain; static ComPtr<ID3D11SamplerState> s_point; static ComPtr<ID3D11Buffer> g_cb; static ComPtr<ID3D11ShaderResourceView> t_area, t_search;
struct Tmp { ComPtr<ID3D11Texture2D> t; ComPtr<ID3D11RenderTargetView> rtv, rtvS; ComPtr<ID3D11ShaderResourceView> srv, srvS; };   // S = sRGB view
static ComPtr<ID3D11PixelShader> p_down, p_shrink, p_crisp, p_taa, p_merge, p_panel, p_probe, p_icon, p_tone, p_mirror; static ComPtr<ID3D11VertexShader> v_icon; static ComPtr<ID3D11Buffer> g_cb2; static ComPtr<ID3D11BlendState> b_over;
struct Hist : TemporalPose { Tmp t[2]; int at = 0, w = 0, h = 0; }; static Hist g_hist[2];
static Tmp g_ui; static int g_uiW, g_uiH; static bool g_uiOk, g_uiMip; static float g_hole, g_holeX, g_holeY;   // the panel with its true transparency; half size of the middle part that is shown in the world (1 = panel height)
static Tmp g_tmp[4]; static int g_tmpW, g_tmpH;   // 0, 1 colour, 2 edges, 3 weights

static void CompilePost(ComPtr<ID3D11Device> dev) {
    ULONGLONG t = GetTickCount64(); bool ok = true;
    const auto& smaa = SmaaSource();
    auto comp = [&](const std::string& src, const char* e, const char* p) { ComPtr<ID3DBlob> b, err; if (FAILED(D3DCompile(src.data(), src.size(), 0, 0, 0, e, p, D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &b, &err))) { ok = false; Log("shader %s: %.600s", e, err ? (char*)err->GetBufferPointer() : "?"); } return b; };
    auto ps = [&](const std::string& src, const char* e, ComPtr<ID3D11PixelShader>& o) { auto b = comp(src, e, "ps_4_0"); if (b && FAILED(dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), 0, &o))) ok = false; };
    auto v = comp(kPost, "vs", "vs_4_0"); if (v) dev->CreateVertexShader(v->GetBufferPointer(), v->GetBufferSize(), 0, &v_plain);
    ps(kPost, "copy", p_copy); ps(kPost, "down", p_down); ps(kPost, "shrink", p_shrink); ps(kPost, "crisp", p_crisp); ps(kPost, "fxaa", p_fxaa); ps(kPost, "sharp", p_sharp); ps(kPost, "taa", p_taa); ps(kPost, "merge", p_merge); ps(kPost, "panel", p_panel); ps(kPost, "probe", p_probe); ps(kPost, "icon", p_icon); ps(kPost, "tone", p_tone); ps(kPost, "mirror", p_mirror); { auto x = comp(kPost, "vicon", "vs_4_0"); if (x) dev->CreateVertexShader(x->GetBufferPointer(), x->GetBufferSize(), 0, &v_icon); CD3D11_BUFFER_DESC d(128, D3D11_BIND_CONSTANT_BUFFER); dev->CreateBuffer(&d, nullptr, &g_cb2); D3D11_BLEND_DESC bs = {}; auto& r = bs.RenderTarget[0]; r.BlendEnable = TRUE; r.SrcBlend = r.SrcBlendAlpha = D3D11_BLEND_ONE; r.DestBlend = r.DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA; r.BlendOp = r.BlendOpAlpha = D3D11_BLEND_OP_ADD; r.RenderTargetWriteMask = 15; dev->CreateBlendState(&bs, &b_over); } ps(smaa, "edge", p_edge); ps(smaa, "weight", p_weight); ps(smaa, "blend", p_blend);
    D3D11_SAMPLER_DESC sd = {}; sd.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT; sd.AddressU = sd.AddressV = sd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; sd.MaxLOD = D3D11_FLOAT32_MAX; dev->CreateSamplerState(&sd, &s_point);
    CD3D11_BUFFER_DESC bd(32, D3D11_BIND_CONSTANT_BUFFER); dev->CreateBuffer(&bd, nullptr, &g_cb);
    auto tex = [&](int w, int h, DXGI_FORMAT f, const void* p, int pitch, ComPtr<ID3D11ShaderResourceView>& o) { CD3D11_TEXTURE2D_DESC d(f, w, h, 1, 1, D3D11_BIND_SHADER_RESOURCE, D3D11_USAGE_IMMUTABLE); D3D11_SUBRESOURCE_DATA s = {p, (UINT)pitch, 0}; ComPtr<ID3D11Texture2D> t; if (FAILED(dev->CreateTexture2D(&d, &s, &t)) || FAILED(dev->CreateShaderResourceView(t.Get(), nullptr, &o))) ok = false; };
    tex(AREATEX_WIDTH, AREATEX_HEIGHT, DXGI_FORMAT_R8G8_UNORM, areaTexBytes, AREATEX_PITCH, t_area); tex(SEARCHTEX_WIDTH, SEARCHTEX_HEIGHT, DXGI_FORMAT_R8_UNORM, searchTexBytes, SEARCHTEX_PITCH, t_search);
    Log("anti-aliasing shaders %s (%llu ms)", ok ? "ready" : "failed", GetTickCount64() - t); g_postState = ok ? 2 : 3;
}
static void ResetPost() { for (auto& t : g_tmp) t = Tmp(); g_tmpW = 0; for (auto& h : g_hist) h = Hist(); }
static bool MakeTmp(int w, int h) {
    if (g_tmpW == w && g_tmpH == h) return true; ResetPost();
    for (int i = 0; i < 4; i++) {
        bool col = i < 2; Tmp& t = g_tmp[i]; CD3D11_TEXTURE2D_DESC d(col ? DXGI_FORMAT_R8G8B8A8_TYPELESS : DXGI_FORMAT_R8G8B8A8_UNORM, w, h, 1, 1, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE); if (FAILED(g_dev->CreateTexture2D(&d, 0, &t.t))) return false;
        for (int s = 0; s < (col ? 2 : 1); s++) { DXGI_FORMAT f = s ? DXGI_FORMAT_R8G8B8A8_UNORM_SRGB : DXGI_FORMAT_R8G8B8A8_UNORM; CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); CD3D11_SHADER_RESOURCE_VIEW_DESC vd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, 1);
            if (FAILED(g_dev->CreateRenderTargetView(t.t.Get(), &rd, s ? &t.rtvS : &t.rtv)) || FAILED(g_dev->CreateShaderResourceView(t.t.Get(), &vd, s ? &t.srvS : &t.srv))) return false; }
    }
    g_tmpW = w; g_tmpH = h; return true;
}
static void Pass(ID3D11PixelShader* ps, std::initializer_list<ID3D11ShaderResourceView*> in, ID3D11RenderTargetView* out, int w, int h, bool clear = false) {
    ID3D11ShaderResourceView* sr[3] = {}; ID3D11RenderTargetView* none = nullptr; int n = 0; g_ctx->OMSetRenderTargets(1, &none, nullptr); g_ctx->PSSetShaderResources(0, 3, sr); for (auto x : in) sr[n++] = x;
    float z[4] = {}; if (clear) g_ctx->ClearRenderTargetView(out, z); D3D11_VIEWPORT vp = {(float)g_off, (float)g_off, (float)w, (float)h, 0, 1}; ID3D11SamplerState* sm[2] = {g_smp.Get(), s_point.Get()};
    g_ctx->OMSetRenderTargets(1, &out, nullptr); g_ctx->OMSetBlendState(nullptr, nullptr, ~0u); g_ctx->OMSetDepthStencilState(nullptr, 0); g_ctx->RSSetState(g_rs.Get()); g_ctx->RSSetViewports(1, &vp); g_ctx->IASetInputLayout(nullptr); g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->VSSetShader(v_plain.Get(), 0, 0); g_ctx->PSSetShader(ps, 0, 0); g_ctx->PSSetSamplers(0, 2, sm); { ID3D11Buffer* cb[2] = {g_cb.Get(), g_cb2.Get()}; g_ctx->PSSetConstantBuffers(0, 2, cb); } g_ctx->PSSetShaderResources(0, 3, sr); g_ctx->Draw(3, 0);
    ID3D11ShaderResourceView* nul[3] = {}; g_ctx->PSSetShaderResources(0, 3, nul); g_ctx->OMSetRenderTargets(1, &none, nullptr);
}
static bool MakeTex(Tmp& t, int w, int h, DXGI_FORMAT tex, DXGI_FORMAT view, DXGI_FORMAT srgb = DXGI_FORMAT_UNKNOWN, int mips = 1) {
    t = Tmp(); CD3D11_TEXTURE2D_DESC d(tex, w, h, 1, mips, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE); if (mips > 1) d.MiscFlags = D3D11_RESOURCE_MISC_GENERATE_MIPS; if (FAILED(g_dev->CreateTexture2D(&d, 0, &t.t))) return false;
    for (int s = 0; s < (srgb ? 2 : 1); s++) { DXGI_FORMAT f = s ? srgb : view; CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); CD3D11_SHADER_RESOURCE_VIEW_DESC vd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, mips); if (FAILED(g_dev->CreateRenderTargetView(t.t.Get(), &rd, s ? &t.rtvS : &t.rtv)) || FAILED(g_dev->CreateShaderResourceView(t.t.Get(), &vd, s ? &t.srvS : &t.srv))) return false; }
    return true;
}
static ComPtr<ID3D11ShaderResourceView> ViewOf(ID3D11Texture2D* src, bool& gamma) {
    D3D11_TEXTURE2D_DESC d; src->GetDesc(&d); DXGI_FORMAT f = d.Format; gamma = f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM; if (f == DXGI_FORMAT_R8G8B8A8_TYPELESS) f = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; else if (f == DXGI_FORMAT_B8G8R8A8_TYPELESS) f = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    CD3D11_SHADER_RESOURCE_VIEW_DESC sd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, 1); ComPtr<ID3D11ShaderResourceView> v; g_dev->CreateShaderResourceView(src, &sd, &v); return v;
}
// Black and white picture of the panel -> colour and real transparency
// g: what the old GUI (OnGUI) drew. Its colours carry their transparency already, and the transparency itself is squared there; laid over the usual way soft writing came out far too dark.
static bool MergeUi(ID3D11Texture2D* b, ID3D11Texture2D* w, ID3D11Texture2D* g) {
    g_uiOk = false; if (!b || g_postState != 2) return false; D3D11_TEXTURE2D_DESC d; b->GetDesc(&d); if (g_uiW != (int)d.Width || g_uiH != (int)d.Height || !g_ui.t) { g_uiW = d.Width; g_uiH = d.Height; if (!MakeTex(g_ui, g_uiW, g_uiH, DXGI_FORMAT_R8G8B8A8_TYPELESS, DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_FORMAT_R8G8B8A8_UNORM_SRGB, 5)) { g_uiW = 0; return false; } }
    bool gm, g2; auto vb = ViewOf(b, gm); ComPtr<ID3D11ShaderResourceView> vw; if (w) vw = ViewOf(w, g2); ComPtr<ID3D11ShaderResourceView> vg; if (g) vg = ViewOf(g, g2); if (!vb) return false; float cb[8] = {1.f / g_uiW, 1.f / g_uiH, (float)g_uiW, (float)g_uiH, gm ? 1.f : 0.f, vw ? 1.f : 0.f, vg ? 1.f : 0.f, (float)g_uiW / g_uiH}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0);
    Pass(p_merge.Get(), {vb.Get(), vw.Get(), vg.Get()}, g_ui.rtvS.Get(), g_uiW, g_uiH); g_uiMip = true; return g_uiOk = true;
}
static void MenuDot(ID3D11RenderTargetView* v, int w, int h, int ox, int oy, bool up);
// menu: our own menu, as large as the window allows, in its middle
static void DrawMirror(ID3D11Texture2D* to, ID3D11Texture2D* eye, bool ui, ID3D11Texture2D* menu, bool portal) {
    if (!to || !eye || g_postState != 2) return; D3D11_TEXTURE2D_DESC d, e; to->GetDesc(&d); eye->GetDesc(&e); DXGI_FORMAT f = d.Format; bool enc = f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM, gm; if (f == DXGI_FORMAT_R8G8B8A8_TYPELESS) f = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; else if (f == DXGI_FORMAT_B8G8R8A8_TYPELESS) f = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); ComPtr<ID3D11RenderTargetView> v; auto s = ViewOf(eye, gm); if (!s || FAILED(g_dev->CreateRenderTargetView(to, &rd, &v))) return; ui = ui && g_uiOk;
    float cut = portal ? 1.f : (float)d.Height / d.Width * e.Width / e.Height, mh = min(d.Height * .86f, d.Width * .86f * .75f), mw = mh / .75f; bool mg; ComPtr<ID3D11ShaderResourceView> ms; if (menu) ms = ViewOf(menu, mg);
    float cb[8] = {cut < 1 ? cut : 1, mw / d.Width, mh / d.Height, 0, gm ? 1.f : 0.f, enc ? 1.f : 0.f, ui ? 1.f : 0.f, ms ? 1.f : 0.f}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); Pass(p_mirror.Get(), {s.Get(), ui ? g_ui.srvS.Get() : nullptr, ms.Get()}, v.Get(), d.Width, d.Height);
    if (ms) MenuDot(v.Get(), (int)mw, (int)mh, (int)((d.Width - mw) / 2), (int)((d.Height - mh) / 2), true);
}
// Crosshairs, hands, frames around a held thing: whatever stands by itself in the very middle of the panel. Looks for an empty ring around it, so a line of text that merely crosses the middle stays whole.
static Tmp g_pr; static ComPtr<ID3D11Texture2D> g_prS[3]; static unsigned g_prN; static int g_prSeen;
static void FindIcon(bool want) {
    if (!want || !g_uiOk) { g_hole = 0; g_prSeen = 0; return; }
    if (!g_pr.t) { if (!MakeTex(g_pr, 32, 32, DXGI_FORMAT_R8_UNORM, DXGI_FORMAT_R8_UNORM)) return; CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_R8_UNORM, 32, 32, 1, 1, 0, D3D11_USAGE_STAGING, D3D11_CPU_ACCESS_READ); for (auto& s : g_prS) g_dev->CreateTexture2D(&d, 0, &s); g_prN = 0; }
    if (!g_prS[2]) return; Pass(p_probe.Get(), {g_ui.srv.Get()}, g_pr.rtv.Get(), 32, 32); g_ctx->CopyResource(g_prS[g_prN % 3].Get(), g_pr.t.Get()); if (++g_prN < 3) return;
    D3D11_MAPPED_SUBRESOURCE m; auto s = g_prS[g_prN % 3].Get(); if (FAILED(g_ctx->Map(s, 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &m))) return;
    IconCells(static_cast<const BYTE*>(m.pData), m.RowPitch, g_prSeen, g_hole);
    g_ctx->Unmap(s, 0);
}
static void DrawPanel(ID3D11RenderTargetView* dst, int W, int H) { float cb[8] = {g_holeX, g_holeY, 0, 0, 0, 0, g_hole, (float)g_uiW / g_uiH}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); Pass(p_panel.Get(), {g_ui.srvS.Get()}, dst, W, H, true); }
// c: middle of the panel, x and y: one panel height to the right and up, all as clip coordinates of this eye
static void DrawIcon(ID3D11RenderTargetView* dst, int W, int H, const float* c) {
    if (g_hole <= 0 || !g_uiOk) return; if (g_uiMip) { g_uiMip = false; g_ctx->GenerateMips(g_ui.srvS.Get()); } float cb[32] = {}; cb[16] = g_hole; cb[17] = (float)g_uiW / g_uiH; cb[18] = g_holeX; cb[19] = -g_holeY; memcpy(cb + 20, c, 48); g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
    D3D11_VIEWPORT vp = {0, 0, (float)W, (float)H, 0, 1}; g_ctx->OMSetRenderTargets(1, &dst, nullptr); g_ctx->OMSetBlendState(b_over.Get(), nullptr, ~0u); g_ctx->OMSetDepthStencilState(nullptr, 0); g_ctx->RSSetState(g_rs.Get()); g_ctx->RSSetViewports(1, &vp); g_ctx->IASetInputLayout(nullptr); g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->VSSetConstantBuffers(1, 1, g_cb2.GetAddressOf()); g_ctx->VSSetShader(v_icon.Get(), 0, 0); g_ctx->PSSetShader(p_icon.Get(), 0, 0); g_ctx->PSSetSamplers(0, 1, g_smp.GetAddressOf()); g_ctx->PSSetShaderResources(0, 1, g_ui.srvS.GetAddressOf()); g_ctx->Draw(6, 0);
    ID3D11ShaderResourceView* nul = nullptr; ID3D11RenderTargetView* none = nullptr; g_ctx->PSSetShaderResources(0, 1, &nul); g_ctx->OMSetRenderTargets(1, &none, nullptr); g_ctx->OMSetBlendState(nullptr, nullptr, ~0u);
}
// g_tmp[in] -> g_tmp[1 - in]. e: valid, rotation of the eye in the world xyzw, position xyz (in metres of the player), fov: tangents left right up down
static bool Temporal(int in, int eye, const float* e, const float* fov, int w, int h) {
    Hist& t = g_hist[eye]; if (t.w != w || t.h != h) { t = Hist(); for (auto& x : t.t) if (!MakeTex(x, w, h, DXGI_FORMAT_R16G16B16A16_FLOAT, DXGI_FORMAT_R16G16B16A16_FLOAT)) return false; t.w = w; t.h = h; }
    float cb[32]{};
    t.Constants(cb, e, fov, g_aa == 5);
    g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
    int n = 1 - t.at; Pass(p_taa.Get(), {g_tmp[in].srv.Get(), t.t[t.at].srv.Get()}, t.t[n].rtv.Get(), w, h); t.at = n; t.Remember(e); Pass(p_copy.Get(), {t.t[n].srv.Get()}, g_tmp[1 - in].rtv.Get(), w, h); return true;
}
// Smooths edges at the rendered size (or the output size if that is smaller), sharpens, scales. dst is the sRGB view of the headset picture.
static bool BlitEye(ID3D11Texture2D* src, ID3D11RenderTargetView* dst, int W, int H, int eye, const float* e, const float* fov, const float* window) {
    // vicon draws C + (X*x + Y*y)/2. With aspect 1 it maps the full
    // Unity texture, bottom left (0,0) to top right (1,1). Blit clears
    // the surround and samples it once, before the usual eye filters.
    ID3D11VertexShader* quad = nullptr;
    int aa = g_aa;
    if (window) {
        float cb[32] = {};
        cb[16] = .5f; cb[17] = 1.f;
        memcpy(cb + 20, window, 12 * sizeof(float));
        g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
        g_ctx->VSSetConstantBuffers(1, 1, g_cb2.GetAddressOf());
        quad = v_icon.Get();
        g_hist[eye].valid = false;
        if (aa >= 3) aa = 2;  // no temporal reprojection across the window edge
    }
    float sh = g_sharp, bl = g_low; bool tone = fabsf(bl) > .001f; D3D11_TEXTURE2D_DESC d = {}; if (src) src->GetDesc(&d); int w = d.Width, h = d.Height; bool big = w > W + W / 50 || h > H + H / 50; if (aa >= 3) sh = max(sh, aa == 5 ? .16f : .11f); /* mixing pictures costs a little sharpness */ if ((aa == 0 && sh <= 0 && !big && !tone) || !src || g_postState != 2) return Blit(src, dst, W, H, -1, quad);
    if (!MakeTmp(w, h)) return Blit(src, dst, W, H, -1, quad);
    float cb[8] = {1.f / w, 1.f / h, (float)w, (float)h, sh, 0, 0, 0}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); if (!Blit(src, g_tmp[0].rtvS.Get(), w, h, -1, quad)) return false; int cur = 0;
    if (aa == 2 || aa == 4 || aa == 5) {
        Pass(p_edge.Get(), {g_tmp[0].srv.Get()}, g_tmp[2].rtv.Get(), w, h, true); Pass(p_weight.Get(), {g_tmp[2].srv.Get(), t_area.Get(), t_search.Get()}, g_tmp[3].rtv.Get(), w, h, true);
        bool last = aa == 2 && sh <= 0 && !tone && w == W && h == H; Pass(p_blend.Get(), {g_tmp[0].srvS.Get(), g_tmp[3].srv.Get()}, last ? dst : g_tmp[1].rtvS.Get(), w, h); if (last) return true; cur = 1;
    } else if (aa == 1) { Pass(p_fxaa.Get(), {g_tmp[0].srv.Get()}, g_tmp[1].rtv.Get(), w, h); cur = 1; }
    if (aa >= 3 && Temporal(cur, eye, e, fov, w, h)) cur = 1 - cur;
    if (sh > 0) { Pass(p_sharp.Get(), {g_tmp[cur].srv.Get()}, g_tmp[1 - cur].rtv.Get(), w, h); cur = 1 - cur; }
    if (tone) { float c3[8] = {bl}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, c3, 0, 0); Pass(p_tone.Get(), {g_tmp[cur].srv.Get()}, g_tmp[1 - cur].rtv.Get(), w, h); cur = 1 - cur; }
    if (big) { float c2[8] = {1.f / W, 1.f / H}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, c2, 0, 0); } Pass(big ? p_down.Get() : p_copy.Get(), {g_tmp[cur].srvS.Get()}, dst, W, H); return true;
}
// aa: 0 none, 1 FXAA, 2 SMAA, 3 temporal, 4 both
API void guvr_tone(float black) { g_low = black < -.3f ? -.3f : black > .3f ? .3f : black; }
API void guvr_post(int aa, float sharpness) { g_aa = aa; g_sharp = sharpness < 0 ? 0 : sharpness > 1 ? 1 : sharpness; }
