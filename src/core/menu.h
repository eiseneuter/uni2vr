// The settings menu is painted here (GDI+, own thread) and not with Unity's old GUI: the same sharp picture in every game, also where the game was shipped without that GUI. Included by core.cpp.
#include <objidl.h>
#include <gdiplus.h>
#pragma comment(lib, "gdiplus.lib")
#pragma comment(lib, "gdi32.lib")
static const int MenuW = 1800, MenuH = 1350; static const float MenuK = 1.5f;   // the layout is made for 1200 x 900
struct MenuCmd { int kind; float x, y, w, h, r; DWORD c; int align; std::wstring s; bool operator==(const MenuCmd& o) const { return kind == o.kind && x == o.x && y == o.y && w == o.w && h == o.h && r == o.r && c == o.c && align == o.align && s == o.s; } };
static std::vector<MenuCmd> m_new, m_last, m_todo; static std::vector<DWORD> m_pix; static CRITICAL_SECTION m_cs; static bool m_csOk = (InitializeCriticalSection(&m_cs), true); static HANDLE m_ev; static std::atomic<bool> m_fresh{false}, m_have{false}; static ComPtr<ID3D11Texture2D> m_tex; static std::atomic<DWORD> m_count{1};
static std::wstring m_font;
static void SetThreadDpiAwarenessContextSafe() { typedef void*(WINAPI* F)(void*); if (auto f = (F)GetProcAddress(GetModuleHandleW(L"user32.dll"), "SetThreadDpiAwarenessContext")) f((void*)-4); }
// a help text that names CPU or GPU: the words bold, orange where it is about the one that slows the game down ("GPU: helps"), otherwise green, as in the FPS display. Middle of the box, lines broken here.
static void MenuRich(Gdiplus::Graphics& g, const Gdiplus::FontFamily* fam, const MenuCmd& c) {
    using namespace Gdiplus; Font fonts[2] = {Font(fam, c.r, FontStyleRegular, UnitPixel), Font(fam, c.r, FontStyleBold, UnitPixel)}; StringFormat sf(StringFormat::GenericTypographic()); sf.SetFormatFlags(sf.GetFormatFlags() | StringFormatFlagsMeasureTrailingSpaces | StringFormatFlagsNoWrap | StringFormatFlagsNoClip);
    const std::wstring& t = c.s; size_t n = t.size(); std::vector<char> kind(n, 0); auto unit = [&](size_t i) { return i + 3 <= n && (t[i] == L'C' || t[i] == L'G') && t[i + 1] == L'P' && t[i + 2] == L'U'; }; auto colon = [&](size_t i) { if (i < n && (t[i] == L' ' || t[i] == 0xA0)) i++; return i < n && (t[i] == L':' || t[i] == 0xFF1A); };
    for (size_t i = 0; i < n; i++) if (unit(i)) { bool hot = colon(i + 3); if (!hot && i + 3 < n && t[i + 3] == L' ') { size_t e = t.find(L' ', i + 4); hot = e != std::wstring::npos && e - i <= 10 && unit(e + 1) && colon(e + 4); } kind[i] = kind[i + 1] = kind[i + 2] = hot ? 1 : 2; i += 2; }
    auto wide = [&](size_t a, size_t b) { float w = 0; while (a < b) { size_t e = a; while (e < b && kind[e] == kind[a]) e++; RectF r; g.MeasureString(t.c_str() + a, (int)(e - a), &fonts[kind[a] != 0], PointF(0, 0), &sf, &r); w += r.Width; a = e; } return w; };
    auto cjk = [](wchar_t w) { return (w >= 0x3000 && w <= 0x9FFF) || (w >= 0xFF00 && w <= 0xFFEF); }; auto shut = [](wchar_t w) { return w && wcschr(L"\x3001\x3002\x300D\xFF09\x201D\xFF1A\xFF0C\xFF1B\xFF01\xFF1F\x30FC", w); }; auto open = [](wchar_t w) { return w && wcschr(L"\x300C\xFF08\x201C", w); };
    std::vector<std::pair<size_t, size_t>> lines; size_t from = 0, last = 0;   // last: where the line may end
    for (size_t i = 0; i <= n; i++) {
        bool end = i == n || t[i] == L'\n'; if (!end && !(i > from && (t[i] == L' ' || ((cjk(t[i]) || cjk(t[i - 1])) && !shut(t[i]) && !open(t[i - 1]) && t[i - 1] != L' ')))) continue;
        if (last > from && wide(from, i) > c.w) { lines.push_back({from, last}); from = last; while (from < i && t[from] == L' ') from++; } last = i; if (end) { lines.push_back({from, i}); from = last = i + 1; }
    }
    float h = fonts[0].GetHeight(&g), y = c.y + (c.h - h * lines.size()) / 2;
    for (auto& l : lines) { float x = c.x + c.r / 6; for (size_t a = l.first; a < l.second;) { size_t e = a; while (e < l.second && kind[e] == kind[a]) e++; SolidBrush b(Color((ARGB)(kind[a] == 1 ? 0xFFFF9628 : kind[a] == 2 ? 0xFF50DC64 : c.c))); g.DrawString(t.c_str() + a, (int)(e - a), &fonts[kind[a] != 0], PointF(x, y), &sf, &b); x += wide(a, e); a = e; } y += h; }
}
static DWORD WINAPI MenuPainter(void*) {
    using namespace Gdiplus; GdiplusStartupInput in; ULONG_PTR tok; if (GdiplusStartup(&tok, &in, nullptr) != Ok) { Log("menu: GDI+ not available"); return 0; }
    Bitmap bmp(MenuW, MenuH, PixelFormat32bppPARGB); FontFamily seg(L"Segoe UI"), ari(L"Arial"); FontFamily* fam = seg.IsAvailable() ? &seg : &ari; std::unique_ptr<FontFamily> own; std::wstring ownName;
    for (;;) {
        WaitForSingleObject(m_ev, INFINITE); std::vector<MenuCmd> l; std::wstring want; EnterCriticalSection(&m_cs); l.swap(m_todo); want = m_font; LeaveCriticalSection(&m_cs); if (l.empty()) continue;
        /* the language decides the font: Segoe UI has no Chinese, Japanese or Korean */ if (want != ownName) { ownName = want; own.reset(want.empty() ? nullptr : new FontFamily(want.c_str())); fam = own && own->IsAvailable() ? own.get() : seg.IsAvailable() ? &seg : &ari; }
        { Graphics g(&bmp); g.Clear(Color(0, 0, 0, 0)); g.SetSmoothingMode(SmoothingModeAntiAlias); g.SetTextRenderingHint(TextRenderingHintAntiAlias); g.ScaleTransform(MenuK, MenuK);
            for (auto& c : l) {
                if (c.kind == 3) { if (c.w > 0) g.SetClip(RectF(c.x, c.y, c.w, c.h)); else g.ResetClip(); continue; } SolidBrush b(Color((ARGB)c.c));
                if (c.kind == 0) { if (c.r < 1) { g.FillRectangle(&b, c.x, c.y, c.w, c.h); continue; } float d = min(c.r * 2, min(c.w, c.h)); GraphicsPath p; p.AddArc(c.x, c.y, d, d, 180, 90); p.AddArc(c.x + c.w - d, c.y, d, d, 270, 90); p.AddArc(c.x + c.w - d, c.y + c.h - d, d, d, 0, 90); p.AddArc(c.x, c.y + c.h - d, d, d, 90, 90); p.CloseFigure(); g.FillPath(&b, &p); continue; }
                if (c.align == 0 && c.s.size() > 40 && (c.s.find(L"CPU") != std::wstring::npos || c.s.find(L"GPU") != std::wstring::npos)) { MenuRich(g, fam, c); continue; }
                Font f(fam, c.r, c.kind == 2 ? FontStyleBold : FontStyleRegular, UnitPixel); StringFormat sf(StringFormatFlagsNoClip); sf.SetLineAlignment(StringAlignmentCenter); sf.SetAlignment(c.align == 0 ? StringAlignmentNear : c.align == 1 ? StringAlignmentCenter : StringAlignmentFar); sf.SetTrimming(StringTrimmingNone);
                g.DrawString(c.s.c_str(), -1, &f, RectF(c.x, c.y, c.w, c.h), &sf, &b);
            } }
        BitmapData d; Rect r(0, 0, MenuW, MenuH); if (bmp.LockBits(&r, ImageLockModeRead, PixelFormat32bppARGB, &d) != Ok) continue; std::vector<DWORD> o((size_t)MenuW * MenuH);
        for (int y = 0; y < MenuH; y++) { const DWORD* s = (const DWORD*)((BYTE*)d.Scan0 + (ptrdiff_t)y * d.Stride); DWORD* t = &o[(size_t)(MenuH - 1 - y) * MenuW]; for (int x = 0; x < MenuW; x++) { DWORD p = s[x]; t[x] = (p & 0xFF00FF00u) | ((p >> 16) & 0xFF) | ((p & 0xFF) << 16); } }   // bottom up like Unity's textures
        bmp.UnlockBits(&d); EnterCriticalSection(&m_cs); m_pix.swap(o); LeaveCriticalSection(&m_cs); m_fresh = true; m_count++; m_have = true;
    }
}
static std::atomic<int> m_dot{-1}; static std::atomic<float> m_dotR{8}; API void guvr_menu_dot(float x, float y, float r) { m_dotR = r; m_dot = x < 0 ? -1 : (int)y << 16 | (int)x; }   // pointer, drawn by the graphics card: it must not wait for the painter
API void guvr_menu_open() { m_have = false; m_last.clear(); }
API void guvr_menu_begin() { m_new.clear(); }
API void guvr_menu_box(float x, float y, float w, float h, float round, unsigned argb) { m_new.push_back({0, x, y, w, h, round, argb, 0, L""}); }
API void guvr_menu_clip(float x, float y, float w, float h) { m_new.push_back({3, x, y, w, h, 0, 0, 0, L""}); }   // only inside this box from here on, w = 0: everywhere
// align: 0 left, 1 centre, 2 right
API void guvr_menu_font(const wchar_t* f) { EnterCriticalSection(&m_cs); m_font = f ? f : L""; LeaveCriticalSection(&m_cs); }
API void guvr_menu_text(float x, float y, float w, float h, const wchar_t* s, float size, unsigned argb, int align, int bold) { m_new.push_back({bold ? 2 : 1, x, y, w, h, size, argb, align, s ? s : L""}); }
API void guvr_menu_end() {
    if (m_new == m_last) return; m_last = m_new; if (!m_ev) { m_ev = CreateEventW(0, FALSE, FALSE, 0); if (HANDLE t = CreateThread(0, 0, MenuPainter, 0, 0, 0)) CloseHandle(t); }
    EnterCriticalSection(&m_cs); m_todo = m_new; LeaveCriticalSection(&m_cs); SetEvent(m_ev);
}
// ---- the same picture as a window of its own on the monitor, for the mouse. It never takes the focus: many games stand still without it. ----
static HWND GameWindow(); static HWND d_wnd; static std::atomic<int> d_on{0} /* 1: for the mouse, 2: only to be seen, while the game is in front */; static std::atomic<bool> d_quit{false}, d_in{false}, d_down{false}, d_click{false}; static std::atomic<int> d_x{0}, d_y{0}, d_wheel{0}, d_w{0}, d_h{0}; static POINT d_grab; static bool d_drag;
static LRESULT CALLBACK DeskProc(HWND w, UINT m, WPARAM a, LPARAM l) {
    auto at = [&](LPARAM p) { int cw = max(1, d_w.load()), ch = max(1, d_h.load()); d_x = (short)LOWORD(p) * 1200 / cw; d_y = (short)HIWORD(p) * 900 / ch; };
    switch (m) {
    case WM_MOUSEACTIVATE: return MA_NOACTIVATE; case WM_SETCURSOR: SetCursor(LoadCursorW(0, (LPCWSTR)IDC_ARROW)); return TRUE; case WM_CLOSE: d_quit = true; return 0;
    case WM_MOUSEMOVE: { if (d_drag) { POINT p; GetCursorPos(&p); SetWindowPos(w, 0, p.x - d_grab.x, p.y - d_grab.y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE); return 0; } at(l); d_in = true; TRACKMOUSEEVENT t{sizeof t, TME_LEAVE, w, 0}; TrackMouseEvent(&t); return 0; }
    case WM_MOUSELEAVE: if (!d_down) d_in = false; return 0; case WM_MOUSEWHEEL: d_wheel += (short)HIWORD(a); return 0; case WM_RBUTTONUP: d_quit = true; return 0;
    case WM_LBUTTONDOWN: at(l); SetCapture(w); if (d_y < 58 && d_x < 1120) { d_drag = true; d_grab = {(short)LOWORD(l), (short)HIWORD(l)}; return 0; } d_in = d_down = d_click = true; return 0;
    case WM_LBUTTONUP: ReleaseCapture(); d_drag = d_down = false; return 0; }
    return DefWindowProcW(w, m, a, l);
}
static DWORD WINAPI DeskThread(void*) {
    using namespace Gdiplus; GdiplusStartupInput in; ULONG_PTR tok; if (GdiplusStartup(&tok, &in, nullptr) != Ok) return 0; SetThreadDpiAwarenessContextSafe(); WNDCLASSEXW c{sizeof c}; c.lpfnWndProc = DeskProc; c.hInstance = GetModuleHandleW(0); c.lpszClassName = L"GUVR_Desk"; RegisterClassExW(&c); bool shown = false; HDC dc = CreateCompatibleDC(0); HBITMAP dib = 0; void* bits = nullptr; DWORD seen = 0;
    for (;;) {
        MSG m; while (PeekMessageW(&m, 0, 0, 0, PM_REMOVE)) { TranslateMessage(&m); DispatchMessageW(&m); } int on = d_on; static int made; if (on == 2 && GetForegroundWindow() != GameWindow()) on = 0; if (on && d_wnd && on != made) { DestroyWindow(d_wnd); d_wnd = 0; if (dib) { DeleteDC(dc); dc = CreateCompatibleDC(0); DeleteObject(dib); dib = 0; } d_drag = d_down = d_in = false; }
        if (on && !d_wnd) {
            HWND g = GameWindow(); RECT r{0, 0, 1280, 720}; if (g) GetWindowRect(g, &r); MONITORINFO mi{sizeof mi}; GetMonitorInfoW(MonitorFromWindow(g, MONITOR_DEFAULTTOPRIMARY), &mi); int sh = mi.rcWork.bottom - mi.rcWork.top, sw = mi.rcWork.right - mi.rcWork.left, h = min(max((int)(sh * .78f), 600), sh), w = min(h * 4 / 3, sw); h = w * 3 / 4; d_w = w; d_h = h;
            int x = mi.rcWork.left + (sw - w) / 2, y = mi.rcWork.top + (sh - h) / 2; d_wnd = CreateWindowExW((on == 2 ? WS_EX_TRANSPARENT : 0) | WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, L"GUVR_Desk", L"GUVR", WS_POPUP, x, y, w, h, 0, 0, c.hInstance, 0); if (!d_wnd) { Log("menu window: error %lu", GetLastError()); d_on = 0; continue; } made = on;
            BITMAPINFO bi{}; bi.bmiHeader = {sizeof(BITMAPINFOHEADER), w, -h, 1, 32, BI_RGB}; dib = CreateDIBSection(dc, &bi, DIB_RGB_COLORS, &bits, 0, 0); SelectObject(dc, dib); seen = 0; shown = false;
        }
        if (!on && d_wnd) { DestroyWindow(d_wnd); d_wnd = 0; if (dib) { DeleteDC(dc); dc = CreateCompatibleDC(0); DeleteObject(dib); dib = 0; } d_drag = d_down = d_in = false; }
        if (!on) { Sleep(50); continue; } if (on == 1) ClipCursor(nullptr);
        if (m_have && m_count != seen) {
            seen = m_count; std::vector<DWORD> p; EnterCriticalSection(&m_cs); p = m_pix; LeaveCriticalSection(&m_cs); if (p.size() == (size_t)MenuW * MenuH && bits) {
                for (int y = 0; y < MenuH / 2; y++) for (int x = 0; x < MenuW; x++) std::swap(p[(size_t)y * MenuW + x], p[(size_t)(MenuH - 1 - y) * MenuW + x]); for (auto& q : p) { q = (q & 0xFF00FF00u) | ((q >> 16) & 0xFF) | ((q & 0xFF) << 16); if (DWORD e = q >> 24) if (e > 200) q = (q & 0xFFFFFF) | 0xF6000000u; }
                Bitmap from(MenuW, MenuH, MenuW * 4, PixelFormat32bppARGB, (BYTE*)p.data()), to(d_w, d_h, d_w * 4, PixelFormat32bppPARGB, (BYTE*)bits); { Graphics g(&to); g.SetCompositingMode(CompositingModeSourceCopy); g.SetInterpolationMode(InterpolationModeHighQualityBicubic); g.SetPixelOffsetMode(PixelOffsetModeHalf); g.DrawImage(&from, Rect(0, 0, d_w, d_h), 0, 0, MenuW, MenuH, UnitPixel); }
                SIZE s{d_w, d_h}; POINT o{0, 0}; BLENDFUNCTION b{AC_SRC_OVER, 0, 255, AC_SRC_ALPHA}; UpdateLayeredWindow(d_wnd, 0, nullptr, &s, dc, &o, 0, &b, ULW_ALPHA); if (!shown) { shown = true; ShowWindow(d_wnd, SW_SHOWNOACTIVATE); RECT r; GetWindowRect(d_wnd, &r); if (on == 1) SetCursorPos((r.left + r.right) / 2, (r.top + r.bottom) / 2); }
            }
        }
        MsgWaitForMultipleObjects(0, nullptr, FALSE, 8, QS_ALLINPUT);
    }
}
API void guvr_desk(int on) { static bool t; if (on && !t) { t = true; if (HANDLE h = CreateThread(0, 0, DeskThread, 0, 0, 0)) CloseHandle(h); } d_quit = d_click = false; d_wheel = 0; d_on = on; }
// x, y (1200 x 900), button, wheel. Returns 1 while the mouse is on the window, -1 when it was closed there.
API int guvr_desk_mouse(float* o) { if (d_quit.exchange(false)) return -1; o[0] = (float)d_x; o[1] = (float)d_y; bool c = d_click.exchange(false); o[2] = d_down || c ? 1.f : 0.f; o[3] = d_wheel.exchange(0) / 120.f; return d_in ? 1 : 0; }
// render thread
static ID3D11Texture2D* MenuPicture() {
    if (!m_have) return nullptr; ComPtr<ID3D11Device> d; if (m_tex) m_tex->GetDevice(&d); if (!m_tex || d != g_dev) { m_tex.Reset(); CD3D11_TEXTURE2D_DESC td(DXGI_FORMAT_R8G8B8A8_UNORM, MenuW, MenuH, 1, 1, D3D11_BIND_SHADER_RESOURCE); if (FAILED(g_dev->CreateTexture2D(&td, 0, &m_tex))) return nullptr; m_fresh = true; }
    if (m_fresh.exchange(false)) { EnterCriticalSection(&m_cs); if (!m_pix.empty()) g_ctx->UpdateSubresource(m_tex.Get(), 0, nullptr, m_pix.data(), MenuW * 4, 0); LeaveCriticalSection(&m_cs); } return m_tex.Get();
}
static bool MenuPointer(float (&dot)[4], int w, int h, int ox, int oy, bool up) {
    int d = m_dot;
    if (d < 0) return false;
    dot[0] = ox + (d & 0xFFFF) * (w / 1200.f);
    float y = (d >> 16) * (h / 900.f);
    dot[1] = oy + (up ? h - y : y);
    float radius = m_dotR;
    for (int ring = 0; ring < 2; ++ring)
        dot[2 + ring] = max(3.f, min(90.f, (ring ? .9f : 1.3f) * radius * (h / 900.f)));
    return true;
}
static void MenuDot(ID3D11RenderTargetView* v, int w, int h, int ox, int oy, bool up) {   // up: the picture lies there bottom up
    float dot[4]; if (!MenuPointer(dot, w, h, ox, oy, up)) return;
    float x = dot[0], y = dot[1];
    for (int ring = 0; ring < 2; ring++) { float r = dot[2 + ring]; const float c[2][4] = {{0, 0, 0, 1}, {.25f, .7f, 1, 1}}; D3D11_RECT l[128]; int n = 0; for (float t = -r; t < r && n < 128; t += 1.5f) { float s = sqrtf(max(0.f, r * r - t * t)); l[n++] = {(LONG)(x - s), (LONG)(y + t), (LONG)(x + s), (LONG)(y + t + 1.5f)}; } g_ctx1->ClearView(v, c[ring], l, n); }
}
