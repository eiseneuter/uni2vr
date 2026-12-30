// Frames per second and below it how busy processor and graphics card are, small and without a background, up on the left. The brake is orange.
// A layer of its own above everything else, so no HUD, menu or loading screen covers it, and fixed to the headset.
static std::atomic<float> g_fpsNow[3]; static Target g_fpsT; static int g_fpsWas[3] = {-2, -2, -2}; static bool g_fpsBad;
static const float FpsW = .015f, FpsH = .0135f, FpsT = .0018f, FpsPx = 1500;   // metres: width of a digit, half its height, half a stroke; pixels per metre
static const int FpsPicW = 256, FpsPicH = 188;
// fps -1: off, kept one higher so that nothing told is off as well. cpu, gpu in percent, -1: not known
API void guvr_fps(float fps, float cpu, float gpu) { g_fpsNow[1] = cpu; g_fpsNow[2] = gpu; g_fpsNow[0] = fps + 1; }
struct FpsPen {
    std::vector<float> a = std::vector<float>(FpsPicW * FpsPicH * 3);   // coverage in the two colours, green and orange
    int ink = 0;
    void Stroke(float x0, float y0, float x1, float y1) {   // metres, y down
        float k = FpsPx, m = 6 / k, dx = x1 - x0, dy = y1 - y0, len = sqrtf(dx * dx + dy * dy); dx /= len; dy /= len; float cx = ((x0 + x1) / 2 + m) * k, cy = ((y0 + y1) / 2 + m) * k, hl = (len / 2 + FpsT) * k, ht = FpsT * k, r = hl + ht + 2;
        for (int y = max(0, (int)(cy - r)); y < min(FpsPicH, (int)(cy + r) + 1); y++) for (int x = max(0, (int)(cx - r)); x < min(FpsPicW, (int)(cx + r) + 1); x++) {
            float px = x + .5f - cx, py = y + .5f - cy, u = fabsf(px * dx + py * dy) - hl, v = fabsf(py * dx - px * dy) - ht, c = min(1.f, max(0.f, .5f - u)) * min(1.f, max(0.f, .5f - v)); float& o = a[(y * FpsPicW + x) * 3 + ink]; o = max(o, c);
        }
    }
    void Seven(float x, float y, int s) {   // the middle of the left side
        const float w = FpsW, h = FpsH; if (s & 1) Stroke(x, y - h, x + w, y - h); if (s & 2) Stroke(x + w, y - h, x + w, y); if (s & 4) Stroke(x + w, y, x + w, y + h); if (s & 8) Stroke(x, y + h, x + w, y + h); if (s & 16) Stroke(x, y, x, y + h); if (s & 32) Stroke(x, y - h, x, y); if (s & 64) Stroke(x, y, x + w, y);
    }
};
static void FpsPicture(const int v[3], bool bgra, std::vector<BYTE>& out) {
    static const BYTE segs[] = {0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F}, says[] = {0x71, 0x73, 0x6D, 0x39, 0x73, 0x3E, 0x3D, 0x73, 0x3E};   // FPS CPU GPU
    FpsPen p; int top = v[1] < 90 && v[2] < 90 ? 0 : v[2] >= v[1] ? 2 : 1; const float w = FpsW, h = FpsH;
    for (int row = 0; row < 3; row++) {
        if (v[row] < 0) continue; p.ink = row && row == top; float x = 0, y = h + row * h * 3.4f; for (int n = 0; n < 3; n++) p.Seven(n * w * 1.5f, y, says[row * 3 + n]);
        x = w * 5.3f; char t[8]; sprintf_s(t, "%d", min(v[row], 999)); for (char* c = t; *c; c++, x += w * 1.5f) p.Seven(x, y, segs[*c - '0']); if (!row) continue;
        p.Stroke(x, y + h, x + w, y - h); p.Stroke(x, y - h * .75f, x + w * .15f, y - h * .75f); p.Stroke(x + w * .85f, y + h * .75f, x + w, y + h * .75f);   // %
    }
    static const float inks[2][4] = {{.22f, 1, .08f, .9f}, {1, .55f, .05f, .95f}}; out.assign(FpsPicW * FpsPicH * 4, 0);
    for (int i = 0; i < FpsPicW * FpsPicH; i++) {
        float g = p.a[i * 3], o = p.a[i * 3 + 1]; const float* c = inks[o > g]; float a = max(g, o) * c[3]; if (a <= 0) continue;
        for (int k = 0; k < 3; k++) { float l = powf(c[k], 2.2f) * a; out[i * 4 + (bgra ? 2 - k : k)] = (BYTE)(powf(l, 1 / 2.2f) * 255 + .5f); } out[i * 4 + 3] = (BYTE)(a * 255 + .5f);   // the layer wants the colour times its opacity, in light and not in bytes
    }
}
// false: nothing to show. A new picture only when a number changes, the headset keeps the last one.
static int g_fpsPending[3];
static DXGI_FORMAT g_fpsFormat;
template<class Write>
static bool FpsReady(FrameResult& xr, Write write) {
    auto& v = g_fpsPending; for (int i = 0; i < 3; i++) { float x = g_fpsNow[i] - (i ? 0 : 1); v[i] = x < 0 ? -1 : (int)(x + .5f); } if (v[0] < 0) return false;
    if (g_fpsBad || !g_sim && !g_useOpenVR && !g_headSpace) return false; Target& t = g_fpsT; auto& fmt = g_fpsFormat;
    if (g_dx12 ? t.images12.empty() : t.img.empty()) { if (!MakeChain(xr, t, FpsPicW, FpsPicH, true, fmt)) { Log("fps display: not possible here"); xr.Retired("retire partial FPS", DropChain(t), 4); t = Target(); g_fpsBad = true; return false; } t.w = FpsPicW; t.h = FpsPicH; g_fpsWas[0] = -2; }
    if (!memcmp(v, g_fpsWas, sizeof v)) return true;
    // Even a cleanup release changes which image the compositor would use.
    g_fpsWas[0] = -2;
    if (!WriteTarget(xr, t, 4, write)) return false;
    memcpy(g_fpsWas, v, sizeof v); return true;
}
static bool WriteFps(uint32_t ix) {
    std::vector<BYTE> px;
    FpsPicture(g_fpsPending, g_fpsFormat == DXGI_FORMAT_B8G8R8A8_UNORM_SRGB, px);
    g_ctx->UpdateSubresource(g_fpsT.img[ix].Get(), 0, nullptr, px.data(), FpsPicW * 4, 0);
    return true;
}
static void FpsLayer(XrCompositionLayerQuad& q) {
    q = {XR_TYPE_COMPOSITION_LAYER_QUAD}; q.layerFlags = XR_COMPOSITION_LAYER_BLEND_TEXTURE_SOURCE_ALPHA_BIT; q.space = g_headSpace; q.eyeVisibility = XR_EYE_VISIBILITY_BOTH; q.subImage.swapchain = g_fpsT.sc; q.subImage.imageRect = {{0, 0}, {FpsPicW, FpsPicH}};
    float m = 6 / FpsPx; q.size = {FpsPicW / FpsPx, FpsPicH / FpsPx}; q.pose.orientation.w = 1; q.pose.position = {-.5f - m + q.size.width / 2, .45f + FpsH + m - q.size.height / 2, -1.5f};
}
static void FpsDrop() { g_fpsT = Target(); g_fpsWas[0] = -2; g_fpsBad = false; }
