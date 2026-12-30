// The virtual gamepad, made of hooks inside the game process. No driver, no extra software.
//  1. XInput (Rewired, InControl, XInputDotNet, Unity's new Input System)
//  2. UnityEngine.Input (old input manager): axes, buttons, joystick key codes, joystick names
#include <windows.h>
#include <xinput.h>
#include <hidsdi.h>
#include <string>
#include <map>
#include <vector>
#include <math.h>
#include <intrin.h>
#include "../../third_party/minhook/include/MinHook.h"
#define API extern "C" __declspec(dllexport)
void Log(const char* fmt, ...);

static XINPUT_GAMEPAD g_pad, g_prev; static DWORD g_packet; static bool g_on; BYTE g_rumble[2];
static CRITICAL_SECTION g_cs; static bool g_csInit = (InitializeCriticalSection(&g_cs), true);

// ---- XInput ----
typedef DWORD(WINAPI* FGet)(DWORD, XINPUT_STATE*); typedef DWORD(WINAPI* FSet)(DWORD, XINPUT_VIBRATION*); typedef DWORD(WINAPI* FCaps)(DWORD, DWORD, XINPUT_CAPABILITIES*);
static const int N = 6; static FGet o_get[N]; static FSet o_set[N]; static FCaps o_caps[N]; static volatile LONG g_seen;
// who asks what, each combination once
static void Asked(int what, DWORD u) { static volatile LONG seen[4]; LONG bit = 1 << ((u & 3) * 2 + (g_on ? 1 : 0)); if (u < 4 && !(InterlockedOr(&seen[what], bit) & bit) && u == 0) Log("XInput %s asked, pad %s", what == 0 ? "state" : what == 1 ? "capabilities" : "extended capabilities", g_on ? "on" : "off"); }
float g_simPad[8]; static volatile bool g_block;   // g_block: our menu is open, the game gets nothing from any gamepad
static volatile int g_copy = -1, g_realAt = -1; API void guvr_pad_copy(int on) { g_copy = on ? g_realAt : -1; }   // the slot of a virtual gamepad that repeats the VR controllers: for the game it is not there
static DWORD Get(FGet o, DWORD u, XINPUT_STATE* s) {
    if (o && (int)u == g_copy) o = nullptr;
    Asked(0, u); if (g_block && s) { DWORD r = o ? o(u, s) : ERROR_DEVICE_NOT_CONNECTED; if (r == ERROR_SUCCESS || (!u && g_on)) { DWORD n = r == ERROR_SUCCESS ? s->dwPacketNumber : 0; ZeroMemory(s, sizeof *s); s->dwPacketNumber = n + g_packet; return ERROR_SUCCESS; } return r; }
    DWORD r = o ? o(u, s) : ERROR_DEVICE_NOT_CONNECTED; if (u || !s || !g_on) return r;
    if (InterlockedExchange(&g_seen, 1) == 0) Log("game reads the gamepad through XInput");
    if (r != ERROR_SUCCESS) ZeroMemory(s, sizeof *s);
    EnterCriticalSection(&g_cs); XINPUT_GAMEPAD p = g_pad; DWORD n = g_packet; LeaveCriticalSection(&g_cs);
    auto big = [](SHORT a, SHORT b) { return abs((int)a) > abs((int)b) ? a : b; }; auto& g = s->Gamepad;   // a real gamepad keeps working
    g.wButtons |= p.wButtons; g.bLeftTrigger = max(g.bLeftTrigger, p.bLeftTrigger); g.bRightTrigger = max(g.bRightTrigger, p.bRightTrigger); g.sThumbLX = big(g.sThumbLX, p.sThumbLX); g.sThumbLY = big(g.sThumbLY, p.sThumbLY); g.sThumbRX = big(g.sThumbRX, p.sThumbRX); g.sThumbRY = big(g.sThumbRY, p.sThumbRY);
    s->dwPacketNumber += n; return ERROR_SUCCESS;
}
static DWORD Set(FSet o, DWORD u, XINPUT_VIBRATION* v) { DWORD r = o ? o(u, v) : ERROR_DEVICE_NOT_CONNECTED; if (u || !v || !g_on) return r; g_rumble[0] = v->wLeftMotorSpeed >> 8; g_rumble[1] = v->wRightMotorSpeed >> 8; return ERROR_SUCCESS; }
static DWORD Caps(FCaps o, DWORD u, DWORD f, XINPUT_CAPABILITIES* c) {
    Asked(1, u);
    DWORD r = o ? o(u, f, c) : ERROR_DEVICE_NOT_CONNECTED; if (u || !c || !g_on || r == ERROR_SUCCESS) return r;
    ZeroMemory(c, sizeof *c); c->Type = XINPUT_DEVTYPE_GAMEPAD; c->SubType = XINPUT_DEVSUBTYPE_GAMEPAD; c->Gamepad.wButtons = 0xF3FF; c->Gamepad.bLeftTrigger = c->Gamepad.bRightTrigger = 255; c->Gamepad.sThumbLX = c->Gamepad.sThumbLY = c->Gamepad.sThumbRX = c->Gamepad.sThumbRY = (SHORT)0xFFC0; c->Vibration.wLeftMotorSpeed = c->Vibration.wRightMotorSpeed = 0xFF; return ERROR_SUCCESS;
}
// XInputGetCapabilitiesEx, number 108: the same plus maker and product
struct CapsEx { XINPUT_CAPABILITIES c; WORD vid, pid, ver; DWORD res; }; typedef DWORD(WINAPI* FCapsEx)(DWORD, DWORD, DWORD, CapsEx*); static FCapsEx o_capsx;
static DWORD WINAPI h_capsx(DWORD a, DWORD u, DWORD f, CapsEx* c) {
    Asked(2, u); DWORD r = o_capsx(a, u, f, c); if (u || !c || !g_on || r == ERROR_SUCCESS) return r; ZeroMemory(c, sizeof *c); Caps(nullptr, u, f, &c->c); c->vid = 0x045E; c->pid = 0x028E; c->ver = 0x0114; return ERROR_SUCCESS;
}
// which part of the game asks, each once: a streaming overlay reading the slot does not mean that the game does
static volatile LONG g_reads; static HMODULE g_unity; API int guvr_pad_reads() { return g_reads; }   // how often Unity itself has read our slot
static void Asker(void* at) { static void* volatile seen[6]; HMODULE m = nullptr; if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)at, &m)) return; if (!g_unity) g_unity = GetModuleHandleW(L"UnityPlayer.dll"); if (m == g_unity || m == GetModuleHandleW(nullptr)) InterlockedIncrement(&g_reads); for (auto& x : seen) { if (x == m) return; if (!x) { x = m; wchar_t n[MAX_PATH] = L""; GetModuleFileNameW(m, n, MAX_PATH); wchar_t* b = wcsrchr(n, L'\\'); Log("XInput asked by %ls", b ? b + 1 : n); return; } } }
template<int I> static DWORD WINAPI h_get(DWORD u, XINPUT_STATE* s) { if (!u) Asker(_ReturnAddress()); return Get(o_get[I], u, s); }
template<int I> static DWORD WINAPI h_set(DWORD u, XINPUT_VIBRATION* v) { return Set(o_set[I], u, v); }
template<int I> static DWORD WINAPI h_caps(DWORD u, DWORD f, XINPUT_CAPABILITIES* c) { return Caps(o_caps[I], u, f, c); }
static bool Hook(void* t, void* h, void** o) { if (!t) return false; MH_STATUS s = MH_CreateHook(t, h, o); if (s == MH_OK) s = MH_EnableHook(t); return s == MH_OK; }
template<int I> static void HookDll(const wchar_t* n) {
    HMODULE m = LoadLibraryW(n); if (!m) return; void* g = (void*)GetProcAddress(m, "XInputGetState");
    bool a = Hook(g, (void*)h_get<I>, (void**)&o_get[I]); Hook((void*)GetProcAddress(m, "XInputSetState"), (void*)h_set<I>, (void**)&o_set[I]); Hook((void*)GetProcAddress(m, "XInputGetCapabilities"), (void*)h_caps<I>, (void**)&o_caps[I]);
    void* e = (void*)GetProcAddress(m, (LPCSTR)100); if (e && e != g) Hook(e, (void*)h_get<I + 3>, (void**)&o_get[I + 3]);   // XInputGetStateEx
    if (void* x = (void*)GetProcAddress(m, (LPCSTR)108)) if (!o_capsx) Hook(x, (void*)h_capsx, (void**)&o_capsx);
    Log("XInput hook %ls: %s", n, a ? "ok" : "failed");
}

// ---- UnityEngine.Input ----
struct Axis { std::string pos, neg, apos, aneg; float dead, sens; bool invert; int type, axis, joy; };
static std::multimap<std::string, Axis> g_axes;
typedef void* P; static char* (*m_utf8)(P); static void (*m_free)(void*); static P (*m_domain)(); static P (*m_strclass)(); static P (*m_arrnew)(P, P, uintptr_t); static P (*m_strnew)(P, const char*); static char* (*m_arraddr)(P, int, uintptr_t); static void (*m_setref)(P, P, P);
static P (*m_class)(P); static P (*m_method)(P, const char*, int); static P (*m_icall)(P);
static int g_text; // how the functions get a name: 0 Mono string, 1 IL2CPP string, 2 address and length of the characters (Unity 2023 and later)
static std::string Str(P s) {
    if (!s) return ""; if (g_text) { const wchar_t* c = g_text == 2 ? *(wchar_t**)s : (wchar_t*)((char*)s + 2 * sizeof(P) + 4); int n = g_text == 2 ? *(int*)((char*)s + sizeof(P)) : *(int*)((char*)s + 2 * sizeof(P)); std::string r; if (c) for (int i = 0; i < n && i < 200; i++) r += c[i] < 128 ? (char)c[i] : '?'; return r; }
    char* c = m_utf8(s); std::string r = c ? c : ""; if (c && m_free) m_free(c); return r; }
static bool Btn(const XINPUT_GAMEPAD& p, int i) {   // Unity's Windows numbering of an Xbox pad
    static const WORD m[10] = {XINPUT_GAMEPAD_A, XINPUT_GAMEPAD_B, XINPUT_GAMEPAD_X, XINPUT_GAMEPAD_Y, XINPUT_GAMEPAD_LEFT_SHOULDER, XINPUT_GAMEPAD_RIGHT_SHOULDER, XINPUT_GAMEPAD_BACK, XINPUT_GAMEPAD_START, XINPUT_GAMEPAD_LEFT_THUMB, XINPUT_GAMEPAD_RIGHT_THUMB}; return i >= 0 && i < 10 && (p.wButtons & m[i]);
}
static int NameToBtn(const std::string& s) { int j = 0, b = -1; if (sscanf_s(s.c_str(), "joystick button %d", &b) == 1) return b; if (sscanf_s(s.c_str(), "joystick %d button %d", &j, &b) == 2 && j == 1) return b; return -1; }
static float Ax(const XINPUT_GAMEPAD& p, int a) {
    auto n = [](SHORT v) { return v / 32767.f; }; float l = p.bLeftTrigger / 255.f, r = p.bRightTrigger / 255.f;
    switch (a) { case 0: return n(p.sThumbLX); case 1: return -n(p.sThumbLY); case 2: return l - r; case 3: return n(p.sThumbRX); case 4: return -n(p.sThumbRY);
        case 5: return (p.wButtons & XINPUT_GAMEPAD_DPAD_RIGHT ? 1.f : 0) - (p.wButtons & XINPUT_GAMEPAD_DPAD_LEFT ? 1.f : 0); case 6: return (p.wButtons & XINPUT_GAMEPAD_DPAD_UP ? 1.f : 0) - (p.wButtons & XINPUT_GAMEPAD_DPAD_DOWN ? 1.f : 0); case 8: return l; case 9: return r; } return 0;
}
static float AxisValue(const std::string& name) {
    float best = 0; auto e = g_axes.equal_range(name);
    for (auto i = e.first; i != e.second; ++i) {
        auto& a = i->second; float v = 0; if (a.joy > 1) continue;
        if (a.type == 2) { v = Ax(g_pad, a.axis); if (fabsf(v) < a.dead) v = 0; v *= a.sens; if (a.invert) v = -v; }
        else if (a.type == 0) { if (Btn(g_pad, NameToBtn(a.pos)) || Btn(g_pad, NameToBtn(a.apos))) v += 1; if (Btn(g_pad, NameToBtn(a.neg)) || Btn(g_pad, NameToBtn(a.aneg))) v -= 1; if (a.invert) v = -v; }
        if (fabsf(v) > fabsf(best)) best = v;
    }
    return best;
}
static bool Held(const XINPUT_GAMEPAD& p, const std::string& name) {
    auto e = g_axes.equal_range(name); for (auto i = e.first; i != e.second; ++i) { auto& a = i->second; if (a.joy > 1) continue; if (a.type == 2) { float v = Ax(p, a.axis) * (a.invert ? -1 : 1); if (v > .5f) return true; } else if (Btn(p, NameToBtn(a.pos)) || Btn(p, NameToBtn(a.apos))) return true; } return false;
}
static bool Key(const XINPUT_GAMEPAD& p, int k) { return k >= 330 && k < 370 && Btn(p, (k - 330) % 20); }   // JoystickButton0.. and Joystick1Button0..
static float (*o_ax)(P), (*o_axr)(P); static char (*o_b)(P), (*o_bd)(P), (*o_bu)(P), (*o_k)(int), (*o_kd)(int), (*o_ku)(int); static P (*o_names)(); static bool g_seen2;
// Which entries of the axis table does the game really ask for? Plenty of games carry a table full of gamepad buttons from some asset and never use it.
static int g_asked = -1;
// Which buttons does it ask for right now? Many games listen either to the gamepad or to the keyboard, whichever moved last, and hand aim is the mouse. Buttons nobody asks for go out as keys instead.
static char g_keysAsked[330]; API int guvr_keys_asked() { int n = 0; for (char c : g_keysAsked) n += c; return n; }   // different keys of the old input the game has asked for
static DWORD g_frame = 1000, g_want[10]; static DWORD g_wantT[2] /* left, right trigger */; static bool g_keyAsk[20]; static void Want(int b) { if (b >= 0 && b < 10) { if (!g_want[b]) Log("game asks for gamepad button %d", b); g_want[b] = g_frame; } }
static int Level(const Axis& a) { int m = a.type == 2 && a.axis >= 2 ? 4 : -1; for (auto* n : {&a.pos, &a.neg, &a.apos, &a.aneg}) m = max(m, NameToBtn(*n)); return m; }
static void Ask(P n) { auto e = g_axes.equal_range(Str(n)); for (auto i = e.first; i != e.second; ++i) if (i->second.type == 2 && i->second.joy < 2) { int a = i->second.axis; if (a == 2 || a == 8) g_wantT[0] = g_frame; if (a == 2 || a == 9) g_wantT[1] = g_frame; } for (auto i = e.first; i != e.second; ++i) for (auto* s : {&i->second.pos, &i->second.neg, &i->second.apos, &i->second.aneg}) if (!s->empty()) Want(NameToBtn(*s)); if (g_asked > 3) return; for (auto i = e.first; i != e.second; ++i) if (i->first.compare(0, 6, "Debug ") && i->first.compare(0, 12, "Enable Debug")) g_asked = max(g_asked, Level(i->second)); if (g_asked > 3) Log("game asks for gamepad input: %s", Str(n).c_str()); }
static void AskKey(int k) {   // "press any key" and text fields run through all key codes, up to buttons no gamepad has: those rounds do not count
    static int n[20]; if (k > 0 && k < 330) g_keysAsked[k] = 1; if (k < 330 || k >= 370) return; int i = (k - 330) % 20; g_keyAsk[i] = true; if (g_asked > 3) return; n[i]++; if (i < 10 && n[i] - 2 * n[19] > 60) { g_asked = 99; Log("game asks for joystick button %d", i); } }
// ---- walking with keys ----
// Four keys know eight directions. The stick, seen from the hand that turns the camera, points anywhere between them. Games that ask for an axis made of these keys get its exact value.
// Games that ask for the keys themselves get the second key for a share of the frames, so that the way comes out right on average. The real key presses stay as they are: double taps never happen.
static int g_wold; static float g_wx, g_wy, g_wlx, g_wly, g_share; static bool g_walk, g_wk[4]; static int g_wcode[4]; static std::string g_wname[4]; static DWORD g_wend, g_waxis, g_wstep; static float g_wf; static void WalkShare();   // up, down, left, right
API int guvr_walk_exact() { return GetTickCount() - g_waxis < 500; }
API void guvr_walk(int on, float x, float y, int arrows, float bend) {
    if (!on) { if (g_walk) { g_walk = false; g_wend = GetTickCount(); g_share = 0; } return; }
    static int was = -1; if (was != arrows) { was = arrows; static const int c[2][4] = {{'w', 's', 'a', 'd'}, {273, 274, 276, 275}}; static const char* n[2][4] = {{"w", "s", "a", "d"}, {"up", "down", "left", "right"}}; for (int i = 0; i < 4; i++) { g_wcode[i] = c[arrows][i]; g_wname[i] = n[arrows][i]; } }
    g_wold = 0; float big = max(fabsf(x), fabsf(y)), len = sqrtf(x * x + y * y); if (big < .001f) return; float s = min(1.f, len / .9f) / big; x *= s; y *= s; if (fabsf(x) < .06f) x = 0; if (fabsf(y) < .06f) y = 0; g_wx = g_wlx = x; g_wy = g_wly = y; g_walk = true;
    float a = fabsf(x), b = fabsf(y), hi = max(a, b), lo = min(a, b); float t = hi > 0 ? atanf(lo / hi) : 0, p = sinf(t), q = sinf(.7853982f - t), f = p + q > 0 ? p / (p + q) : 0;   // share of the frames with both keys
    if (f > 0 && f < 1) f = powf(f, bend);   // games smooth their keys in their own ways: Controls.cs measures where the player really goes
    g_wf = f; if (GetTickCount() - g_wstep > 300) WalkShare();
}
// Games that move the player in physics steps read the keys there. Changed once per picture, the steps would see the second key in an uneven pattern and the figure zigzags
// sideways in slow waves. So while physics steps run, the share moves on once per step (guvr_walk_step from FixedUpdate), else once per picture.
static void WalkShare() { float x = g_wx, y = g_wy, a = fabsf(x), b = fabsf(y); g_share += g_wf; bool both = g_share >= 1 - 1e-3f; if (both) g_share -= 1; bool kx = a >= b || both, ky = b > a || both; g_wk[0] = ky && y > 0; g_wk[1] = ky && y < 0; g_wk[2] = kx && x < 0; g_wk[3] = kx && x > 0; }
API void guvr_walk_step() { if (!g_walk) return; g_wstep = GetTickCount(); WalkShare(); }
static int WalkKey(const std::string& s) { for (int i = 0; i < 4; i++) if (!s.empty() && s == g_wname[i]) return i; return -1; }
static bool WalkAxis(P n, float& v) {
    bool tail = !g_walk && GetTickCount() - g_wend < 600; if (!g_walk && !tail) return false; auto e = g_axes.equal_range(Str(n));
    for (auto i = e.first; i != e.second; ++i) { auto& a = i->second; if (a.type != 0) continue; int p = max(WalkKey(a.pos), WalkKey(a.apos)), m = max(WalkKey(a.neg), WalkKey(a.aneg)); if (p < 0 || m < 0 || p / 2 != m / 2 || p == m) continue;
        float w = p >= 2 ? (g_walk ? g_wx : g_wlx) : (g_walk ? g_wy : g_wly); if (p == 1 || p == 2) w = -w; if (a.invert) w = -w; if (!g_waxis) Log("walking: the game takes exact directions"); if (g_walk) { g_waxis = GetTickCount(); v = w; } else v = max(-fabsf(w), min(fabsf(w), v)); return true; } return false; }
static bool WalkHeld(int k, char& r) { if (!g_walk) return false; for (int i = 0; i < 4; i++) if (k == g_wcode[i]) { static bool said; if (!said) { said = true; Log("walking: the game asks for single keys"); } r = g_wk[i]; return true; } return false; }
static float Mix(float a, P n) { Ask(n); if (WalkAxis(n, a)) return a; if (!g_on) return a; float b = AxisValue(Str(n)); if (b && !g_seen2) { g_seen2 = true; Log("game reads the gamepad through UnityEngine.Input"); } return fabsf(b) > fabsf(a) ? b : a; }
static float h_ax(P n) { float v = Mix(o_ax(n), n); return g_block ? 0 : v; }
static float h_axr(P n) { float v = Mix(o_axr(n), n); return g_block ? 0 : v; }
static char h_b(P n) { Ask(n); if (g_block) return 0; return o_b(n) || (g_on && Held(g_pad, Str(n))); }
static char h_bd(P n) { Ask(n); if (g_block) return 0; if (o_bd(n)) return 1; if (!g_on) return 0; std::string s = Str(n); return Held(g_pad, s) && !Held(g_prev, s); }
static char h_bu(P n) { Ask(n); if (o_bu(n)) return 1; if (!g_on) return 0; std::string s = Str(n); return !Held(g_pad, s) && Held(g_prev, s); }
static char h_k(int k) { AskKey(k); if (g_block && k >= 330) return 0; char w; if (WalkHeld(k, w)) return w; return o_k(k) || (g_on && Key(g_pad, k)); }
static char h_kd(int k) { AskKey(k); if (g_block && k >= 330) return 0; return o_kd(k) || (g_on && Key(g_pad, k) && !Key(g_prev, k)); }
static char h_ku(int k) { AskKey(k); return o_ku(k) || (g_on && !Key(g_pad, k) && Key(g_prev, k)); }
// GetKey("joystick 1 button 0"): the way InControl asks for buttons
static char (*o_ks)(P), (*o_kds)(P), (*o_kus)(P);
static char KeyStr(char real, P n, int what) {
    if (real || !g_on || !n) return real; int b = NameToBtn(Str(n)); if (b < 0) return 0; g_asked = 99; Want(b); bool now = Btn(g_pad, b), was = Btn(g_prev, b);
    if (now && !g_seen2) { g_seen2 = true; Log("game reads the gamepad through UnityEngine.Input"); } return what == 0 ? now : what == 1 ? now && !was : !now && was;
}
static char h_ks(P n) { if (g_walk && n) { char w; int i = WalkKey(Str(n)); if (i >= 0 && WalkHeld(g_wcode[i], w)) return w; } return KeyStr(o_ks(n), n, 0); }
static char h_kds(P n) { return KeyStr(o_kds(n), n, 1); }
static char h_kus(P n) { return KeyStr(o_kus(n), n, 2); }
// "Press any key": the buttons of a gamepad count as well
static char (*o_any)(), (*o_anyd)(); static bool Some(const XINPUT_GAMEPAD& p) { for (int i = 0; i < 10; i++) if (Btn(p, i)) return true; return false; }
static char h_any() { return !g_block && (o_any() || (g_on && Some(g_pad))); }
static char h_anyd() { if (g_block) return 0; if (o_anyd()) return 1; if (!g_on) return 0; for (int i = 0; i < 10; i++) if (Btn(g_pad, i) && !Btn(g_prev, i)) return 1; return 0; }
static P (*l_class)(P, const char*, const char*); static P (*l_corlib)(); static P (*l_new)(P, uintptr_t); static P (*l_str)(const char*);
static P h_names() {
    if (g_text) { P a = o_names(); if (!g_on) return a; P k = l_class(l_corlib(), "System", "String"), r = k ? l_new(k, 1) : nullptr; if (!r) return a; P s = l_str("Controller (XBOX 360 For Windows)"); static auto set = (void(*)(P, P*, P))GetProcAddress(GetModuleHandleW(L"GameAssembly.dll"), "il2cpp_gc_wbarrier_set_field"); if (set) set(r, (P*)r + 4, s); else ((P*)r)[4] = s; return r; }
    P a = o_names(); if (!g_on) return a; P d = m_domain(), r = m_arrnew(d, m_strclass(), 1); if (!r) return a;
    m_setref(r, m_arraddr(r, sizeof(void*), 0), m_strnew(d, "Controller (XBOX 360 For Windows)")); return r;
}
// Does the game know gamepads at all? It reads XInput, or its axis table names more buttons (above 3) or joystick axes (above 1) than Unity's default table does.
API int guvr_pad_wants() {   // XInput button bits; -1: reads the whole pad at once or nothing is known
    if (g_seen || g_asked <= 3) return -1; static const int m[10] = {0x1000, 0x2000, 0x4000, 0x8000, 0x100, 0x200, 0x20, 0x10, 0x40, 0x80}; int r = 0; for (int i = 0; i < 10; i++) if (g_frame - g_want[i] < 40) r |= m[i]; for (int i = 0; i < 2; i++) if (g_frame - g_wantT[i] < 40) r |= 0x10000 << i; return r; }
// "A device was plugged in", said to every window of the game, also to the invisible ones of input libraries: those look at the XInput slots only at their start and at such moments.
API int guvr_pad_arrive() {
    struct D { DWORD size, type, res; GUID g; wchar_t name[120]; }; static D d; d.size = sizeof d; d.type = 5 /* DBT_DEVTYP_DEVICEINTERFACE */; d.g = {0x4D1E55B2, 0xF16F, 0x11CF, {0x88, 0xCB, 0x00, 0x11, 0x11, 0x00, 0x00, 0x30}};
    wcscpy_s(d.name, L"\\\\?\\HID#VID_045E&PID_028E&IG_00#1&0&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}"); std::vector<HWND> w; DWORD me = GetCurrentProcessId(), p;
    EnumWindows([](HWND h, LPARAM l) -> BOOL { ((std::vector<HWND>*)l)->push_back(h); return TRUE; }, (LPARAM)&w); for (HWND h = nullptr; (h = FindWindowExW(HWND_MESSAGE, h, nullptr, nullptr)) != nullptr;) w.push_back(h);
    int n = 0; DWORD_PTR r; for (HWND h : w) { GetWindowThreadProcessId(h, &p); if (p != me) continue; wchar_t c[64] = L""; GetClassNameW(h, c, 64); SendMessageTimeoutW(h, WM_DEVICECHANGE, 0x8000, (LPARAM)&d, SMTO_ABORTIFHUNG, 200, &r); SendMessageTimeoutW(h, WM_DEVICECHANGE, 7, 0, SMTO_ABORTIFHUNG, 200, &r); n++; Log("  told window %ls", c); } return n;
}
// Input libraries that count the devices Windows lists (raw input) ask XInput only once such a list holds a gamepad. Ours is in no list, so it is added to the one this game gets.
static XINPUT_GAMEPAD g_rawLast; static HANDLE const g_rawPad = (HANDLE)(INT_PTR)0x0E1BE17; static const wchar_t g_rawName[] = L"\\\\?\\HID#VID_045E&PID_028E&IG_00#1&0&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
static UINT(WINAPI* o_rlist)(PRAWINPUTDEVICELIST, PUINT, UINT); static UINT(WINAPI* o_rinfoW)(HANDLE, UINT, LPVOID, PUINT); static UINT(WINAPI* o_rinfoA)(HANDLE, UINT, LPVOID, PUINT);
static UINT WINAPI h_rlist(PRAWINPUTDEVICELIST l, PUINT n, UINT size) {
    if (!n || size != sizeof(RAWINPUTDEVICELIST)) return o_rlist(l, n, size); if (!l) { UINT r = o_rlist(l, n, size); if (r != (UINT)-1) ++*n; return r; }
    UINT real = 0; if (o_rlist(nullptr, &real, size) == (UINT)-1) return (UINT)-1; if (*n < real + 1) { *n = real + 1; SetLastError(ERROR_INSUFFICIENT_BUFFER); return (UINT)-1; }
    UINT room = *n - 1, r = o_rlist(l, &room, size); if (r == (UINT)-1) { *n = room + 1; return r; } l[r].hDevice = g_rawPad; l[r].dwType = RIM_TYPEHID; return r + 1;
}
static UINT RawInfo(bool wide, UINT what, void* d, PUINT n) {
    static volatile LONG said; if (!(InterlockedOr(&said, 1 << (what & 7)) & (1 << (what & 7)))) Log("raw input: asked for %s of the added gamepad", what == RIDI_DEVICENAME ? "the name" : what == RIDI_DEVICEINFO ? "the kind" : "the reports");
    if (!n) return (UINT)-1; UINT need = what == RIDI_DEVICENAME ? _countof(g_rawName) : what == RIDI_DEVICEINFO ? sizeof(RID_DEVICE_INFO) : 0; if (!d) { *n = need; return 0; } if (!need) { *n = 0; return 0; } if (*n < need) { *n = need; SetLastError(ERROR_INSUFFICIENT_BUFFER); return (UINT)-1; }
    if (what == RIDI_DEVICENAME) for (UINT i = 0; i < need; i++) if (wide) ((wchar_t*)d)[i] = g_rawName[i]; else ((char*)d)[i] = (char)g_rawName[i];
    if (what == RIDI_DEVICEINFO) { auto* k = (RID_DEVICE_INFO*)d; ZeroMemory(k, sizeof *k); k->cbSize = sizeof *k; k->dwType = RIM_TYPEHID; k->hid.dwVendorId = 0x045E; k->hid.dwProductId = 0x028E; k->hid.dwVersionNumber = 0x0114; k->hid.usUsagePage = 1; k->hid.usUsage = 5; } return need;
}
static UINT WINAPI h_rinfoW(HANDLE h, UINT w, LPVOID d, PUINT n) { return h == g_rawPad ? RawInfo(true, w, d, n) : o_rinfoW(h, w, d, n); }
static UINT WINAPI h_rinfoA(HANDLE h, UINT w, LPVOID d, PUINT n) { return h == g_rawPad ? RawInfo(false, w, d, n) : o_rinfoA(h, w, d, n); }
// The overlay of Steam takes any gamepad of that name for its own and reports "Steam Controller": the library would have no layout for it. So maker, product and name are answered here.
static decltype(&HidD_GetAttributes) o_hattr; static decltype(&HidD_GetProductString) o_hname; static decltype(&GetRawInputData) o_rdata; static HWND g_rawWnd; static PHIDP_PREPARSED_DATA g_rawPre; static HIDP_CAPS g_rawCaps; static HMODULE g_hid;
static BOOLEAN WINAPI h_hattr(HANDLE h, PHIDD_ATTRIBUTES a) { if (h != g_rawPad || !a) return o_hattr(h, a); a->VendorID = 0x045E; a->ProductID = 0x028E; a->VersionNumber = 0x0114; return TRUE; }
static BOOLEAN WINAPI h_hname(HANDLE h, PVOID b, ULONG n) { static const wchar_t s[] = L"Controller (XBOX 360 For Windows)"; if (h != g_rawPad || !b || n < sizeof s) return o_hname(h, b, n); memcpy(b, s, sizeof s); return TRUE; }
// Its state goes out as the reports a real one would send.
static const int RAWS = 64; static BYTE g_rawRep[RAWS][256]; static volatile LONG g_rawAt; static const UINT_PTR RAWH = 0x0E1BE100;
static UINT WINAPI h_rdata(HRAWINPUT h, UINT cmd, LPVOID d, PUINT n, UINT head) {
    UINT_PTR k = (UINT_PTR)h; if (k < RAWH || k >= RAWH + RAWS || !n) return o_rdata(h, cmd, d, n, head); UINT len = g_rawCaps.InputReportByteLength, all = (UINT)(offsetof(RAWINPUT, data.hid.bRawData) + len), need = cmd == RID_HEADER ? sizeof(RAWINPUTHEADER) : all; if (!d) { *n = need; return 0; } if (*n < need) { SetLastError(ERROR_INSUFFICIENT_BUFFER); return (UINT)-1; }
    auto* r = (RAWINPUT*)d; ZeroMemory(r, need); r->header.dwType = RIM_TYPEHID; r->header.dwSize = all; r->header.hDevice = g_rawPad; r->header.wParam = RIM_INPUT; if (cmd != RID_HEADER) { r->data.hid.dwSizeHid = len; r->data.hid.dwCount = 1; memcpy(r->data.hid.bRawData, g_rawRep[k - RAWH], len); if (InterlockedExchange(&g_seen, 1) == 0) Log("game reads the gamepad through raw input"); } return need;
}
// The overlay also answers whatever is read out of a report, always with sticks at rest. So a report of ours carries a mark and the plain state, and is read here.
static const DWORD RAWMARK = 0x52563255; static HIDP_VALUE_CAPS g_rawV[32]; static USHORT g_rawNv; static HIDP_BUTTON_CAPS g_rawB[8]; static USHORT g_rawNb;
static bool RawMine(const char* b, ULONG n, XINPUT_GAMEPAD& p) { DWORD m; if (!b || n < 2 || n > 256) return false; memcpy(&m, b + 1, n >= 6 ? 4 : 0); if (n < 6 || m != RAWMARK) return false; int at = (BYTE)b[5] % RAWS; memcpy(&p, g_rawRep[at] + 200, sizeof p); return true; }
static bool RawValue(const XINPUT_GAMEPAD& p, const HIDP_VALUE_CAPS& v, USAGE u, ULONG& o) {
    double lo = v.LogicalMin, hi = v.LogicalMax, x; if (hi <= lo) hi = lo + pow(2, v.BitSize) - 1; static bool two; if (u == 0x35) two = true;
    if (u == 0x39) { int dx = !!(p.wButtons & 8) - !!(p.wButtons & 4), dy = !!(p.wButtons & 1) - !!(p.wButtons & 2); static const int way[3][3] = {{5, 4, 3}, {6, -1, 2}, {7, 0, 1}}; int w = way[dy + 1][dx + 1]; o = w < 0 ? (ULONG)(lo > 0 ? lo - 1 : hi + 1) : (ULONG)(lo + w); return true; }
    auto s = [](int a) { return (a + 32768) / 65535.; }; for (int i = 0; i < g_rawNv; i++) if (!g_rawV[i].IsRange && g_rawV[i].NotRange.Usage == 0x35) two = true;
    switch (u) { case 0x30: x = s(p.sThumbLX); break; case 0x31: x = 1 - s(p.sThumbLY); break; case 0x33: x = s(p.sThumbRX); break; case 0x34: x = 1 - s(p.sThumbRY); break; case 0x32: x = two ? p.bLeftTrigger / 255. : .5 + (p.bLeftTrigger - p.bRightTrigger) / 510.; break; case 0x35: x = p.bRightTrigger / 255.; break; default: return false; }
    o = (ULONG)(LONG)floor(lo + x * (hi - lo)); return true;
}
static int RawButtons(const XINPUT_GAMEPAD& p, USAGE* on) { static const WORD m[10] = {0x1000, 0x2000, 0x4000, 0x8000, 0x100, 0x200, 0x20, 0x10, 0x40, 0x80}; int c = 0; for (USAGE i = 0; i < 10; i++) if (p.wButtons & m[i]) on[c++] = i + 1; return c; }
static decltype(&HidP_GetData) o_hdata; static decltype(&HidP_GetUsageValue) o_hvalue; static decltype(&HidP_GetUsages) o_huse;
static NTSTATUS WINAPI h_hdata(HIDP_REPORT_TYPE t, PHIDP_DATA d, PULONG n, PHIDP_PREPARSED_DATA k, PCHAR b, ULONG len) {
    XINPUT_GAMEPAD p; if (t != HidP_Input || !d || !n || !RawMine(b, len, p)) return o_hdata(t, d, n, k, b, len); ULONG c = 0; auto add = [&](USHORT i, ULONG v, bool on) { if (c < *n) { ZeroMemory(d + c, sizeof *d); d[c].DataIndex = i; if (on) d[c].On = TRUE; else d[c].RawValue = v; } c++; };
    for (int i = 0; i < g_rawNv; i++) { auto& v = g_rawV[i]; USAGE u = v.IsRange ? v.Range.UsageMin : v.NotRange.Usage, e = v.IsRange ? v.Range.UsageMax : u; USHORT x = v.IsRange ? v.Range.DataIndexMin : v.NotRange.DataIndex; for (; u <= e; u++, x++) { ULONG o; if (RawValue(p, v, u, o)) add(x, o, false); } }
    USAGE on[10]; int m = RawButtons(p, on); for (int j = 0; j < m; j++) for (int i = 0; i < g_rawNb; i++) { auto& q = g_rawB[i]; if (q.UsagePage != 9) continue; if (q.IsRange ? on[j] >= q.Range.UsageMin && on[j] <= q.Range.UsageMax : on[j] == q.NotRange.Usage) { add(q.IsRange ? q.Range.DataIndexMin + on[j] - q.Range.UsageMin : q.NotRange.DataIndex, 0, true); break; } }
    bool full = c > *n; *n = c; return full ? HIDP_STATUS_BUFFER_TOO_SMALL : HIDP_STATUS_SUCCESS;
}
static NTSTATUS WINAPI h_hvalue(HIDP_REPORT_TYPE t, USAGE page, USHORT col, USAGE u, PULONG o, PHIDP_PREPARSED_DATA k, PCHAR b, ULONG len) {
    XINPUT_GAMEPAD p; if (t == HidP_Input && o && RawMine(b, len, p)) for (int i = 0; i < g_rawNv; i++) { auto& v = g_rawV[i]; if (v.UsagePage == page && (v.IsRange ? u >= v.Range.UsageMin && u <= v.Range.UsageMax : u == v.NotRange.Usage) && RawValue(p, v, u, *o)) return HIDP_STATUS_SUCCESS; } return o_hvalue(t, page, col, u, o, k, b, len);
}
static NTSTATUS WINAPI h_huse(HIDP_REPORT_TYPE t, USAGE page, USHORT col, PUSAGE l, PULONG n, PHIDP_PREPARSED_DATA k, PCHAR b, ULONG len) {
    XINPUT_GAMEPAD p; if (t != HidP_Input || page != 9 || !l || !n || !RawMine(b, len, p)) return o_huse(t, page, col, l, n, k, b, len); USAGE on[10]; ULONG c = RawButtons(p, on); bool full = c > *n; if (!full) memcpy(l, on, c * sizeof(USAGE)); *n = c; return full ? HIDP_STATUS_BUFFER_TOO_SMALL : HIDP_STATUS_SUCCESS;
}
static void RawReport(const XINPUT_GAMEPAD& p) {
    LONG at = (InterlockedIncrement(&g_rawAt) & 0x7fffffff) % RAWS; BYTE* b = g_rawRep[at]; ZeroMemory(b, 200); b[0] = g_rawV[0].ReportID; memcpy(b + 1, &RAWMARK, 4); b[5] = (BYTE)at; memcpy(b + 200, &p, sizeof p); PostMessageW(g_rawWnd, WM_INPUT, RIM_INPUT, (LPARAM)(RAWH + at));
}
// The library's own window gets the reports. 1: the gamepad is listed
API int guvr_pad_raw() {
    static int r = -1; if (r >= 0) return r; HMODULE u = GetModuleHandleW(L"user32.dll"); g_hid = LoadLibraryW(L"hid.dll"); auto at = [](HMODULE m, const char* n) { return (void*)GetProcAddress(m, n); }; if (!g_hid) return r = 0;
    return r = Hook(at(g_hid, "HidP_GetData"), (void*)h_hdata, (void**)&o_hdata) && Hook(at(g_hid, "HidP_GetUsageValue"), (void*)h_hvalue, (void**)&o_hvalue) && Hook(at(g_hid, "HidP_GetUsages"), (void*)h_huse, (void**)&o_huse) && Hook(at(g_hid, "HidD_GetAttributes"), (void*)h_hattr, (void**)&o_hattr) && Hook(at(g_hid, "HidD_GetProductString"), (void*)h_hname, (void**)&o_hname) && Hook(at(u, "GetRawInputData"), (void*)h_rdata, (void**)&o_rdata) && Hook(at(u, "GetRawInputDeviceInfoW"), (void*)h_rinfoW, (void**)&o_rinfoW) && Hook(at(u, "GetRawInputDeviceInfoA"), (void*)h_rinfoA, (void**)&o_rinfoA) && Hook(at(u, "GetRawInputDeviceList"), (void*)h_rlist, (void**)&o_rlist);
}
// Once the library has taken the gamepad: the reports begin. 0: nobody describes them (no overlay of Steam)
API int guvr_pad_raw_start(const wchar_t* cls) {
    HWND h = nullptr; DWORD p; for (HWND parent : {(HWND)HWND_MESSAGE, (HWND)nullptr}) for (HWND w = nullptr; !h && (w = FindWindowExW(parent, w, cls, nullptr)) != nullptr;) { GetWindowThreadProcessId(w, &p); if (p == GetCurrentProcessId()) h = w; } if (!h) return 0;
    auto pre = (decltype(&HidD_GetPreparsedData))GetProcAddress(g_hid, "HidD_GetPreparsedData"); auto caps = (decltype(&HidP_GetCaps))GetProcAddress(g_hid, "HidP_GetCaps"); if (!pre(g_rawPad, &g_rawPre) || !g_rawPre || caps(g_rawPre, &g_rawCaps) != HIDP_STATUS_SUCCESS || !g_rawCaps.InputReportByteLength || g_rawCaps.InputReportByteLength > 200 || g_rawCaps.InputReportByteLength < 6) return 0;
    g_rawNv = 32; g_rawNb = 8; auto vc = (decltype(&HidP_GetValueCaps))GetProcAddress(g_hid, "HidP_GetValueCaps"); auto bc = (decltype(&HidP_GetButtonCaps))GetProcAddress(g_hid, "HidP_GetButtonCaps"); if (vc(HidP_Input, g_rawV, &g_rawNv, g_rawPre) != HIDP_STATUS_SUCCESS || !g_rawNv) { g_rawNv = 0; return 0; } if (bc(HidP_Input, g_rawB, &g_rawNb, g_rawPre) != HIDP_STATUS_SUCCESS) g_rawNb = 0; g_rawWnd = h; RawReport(g_rawLast); /* the first one: whoever reads it knows gamepads */ return 1;
}
static int g_maxBtn = -1; API int guvr_pad_known() { return g_seen || g_asked > 3 ? 1 : g_maxBtn > 3 ? 2 : 0; }   // 2: only the table says so
API void guvr_axis(const char* name, const char* pos, const char* neg, const char* apos, const char* aneg, float dead, float sens, int invert, int type, int axis, int joy) { bool debug = !strncmp(name, "Debug ", 6) || !strncmp(name, "Enable Debug", 12); /* render pipelines add these to every game */ if (!debug) { for (auto n : {pos, neg, apos, aneg}) g_maxBtn = max(g_maxBtn, NameToBtn(n)); if (type == 2 && axis >= 2) g_maxBtn = max(g_maxBtn, 4); } g_axes.emplace(name, Axis{pos, neg, apos, aneg, dead, sens, invert != 0, type, axis, joy}); }
// ---- Unity's new Input System (NewInput.cs) ----
API void guvr_pad_claim() { g_seen = 1; }
API void guvr_pad_state(void* to) { EnterCriticalSection(&g_cs); memcpy(to, &g_pad, sizeof g_pad); LeaveCriticalSection(&g_cs); }
// Looks for a text in the files of the game, in the background. 0: still looking, 1: found, 2: not there
static volatile LONG g_found; static std::string g_find; API int guvr_found() { return g_found; }
static bool InFile(const std::wstring& f, ULONGLONG& left) {
    HANDLE h = CreateFileW(f.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, 0, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, 0); if (h == INVALID_HANDLE_VALUE) return false; const DWORD size = 1 << 20, keep = 64; std::vector<char> b(size + keep); DWORD had = 0, n; bool hit = false; size_t len = g_find.size();
    while (!hit && left > size && ReadFile(h, b.data() + had, size, &n, 0) && n) {
        left -= n; DWORD all = had + n; const char* p = b.data(), *e = p + all - min((size_t)all, len * 2);
        while (p < e && (p = (const char*)memchr(p, g_find[0], e - p))) { bool a = !memcmp(p, g_find.data(), len), w = p[1] == 0; for (size_t i = 0; w && i < len; i++) w = p[2 * i] == g_find[i] && p[2 * i + 1] == 0; if (a || w) { hit = true; break; } p++; }
        had = min(all, keep); memmove(b.data(), b.data() + all - had, had);
    }
    CloseHandle(h); return hit;
}
static DWORD WINAPI FindIt(void*) {
    SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_LOWEST); wchar_t e[MAX_PATH]; GetModuleFileNameW(0, e, MAX_PATH); std::wstring d = e; d = d.substr(0, d.rfind(L'.')) + L"_Data\\"; ULONGLONG left = 6ull << 30; ULONGLONG t0 = GetTickCount64();
    for (auto s : {L"il2cpp_data\\Metadata\\global-metadata.dat", L"Managed\\Assembly-CSharp*.dll", L"globalgamemanagers.assets", L"resources.assets", L"data.unity3d", L"sharedassets*.assets", L"level*", L"StreamingAssets\\aa\\StandaloneWindows64\\*.bundle", L"StreamingAssets\\*.bundle", L"Managed\\*.dll"}) {
        std::wstring m = d + s, at = m.substr(0, m.rfind(L'\\') + 1); WIN32_FIND_DATAW f; HANDLE h = FindFirstFileW(m.c_str(), &f); if (h == INVALID_HANDLE_VALUE) continue;
        do { if (f.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY || !_wcsnicmp(f.cFileName, L"Unity", 5) || wcsstr(f.cFileName, L".res")) continue; if (InFile(at + f.cFileName, left)) { Log("%s is in %ls (%d ms)", g_find.c_str(), f.cFileName, (int)(GetTickCount64() - t0)); FindClose(h); g_found = 1; return 0; } } while (FindNextFileW(h, &f)); FindClose(h);
    }
    Log("%s is in none of the game's files (%d ms)", g_find.c_str(), (int)(GetTickCount64() - t0)); g_found = 2; return 0;
}
API void guvr_find(const char* s) { if (!g_find.empty()) return; g_find = s; if (HANDLE t = CreateThread(0, 0, FindIt, 0, 0, 0)) CloseHandle(t); else g_found = 2; }

// type: MonoType* of UnityEngine.Input
static void HookUnityInput(HMODULE mono, P type) {
    auto get = [&](auto& f, const char* s) { *(FARPROC*)&f = GetProcAddress(mono, s); return f != nullptr; };
    if (!(get(m_utf8, "mono_string_to_utf8") & get(m_domain, "mono_domain_get") & get(m_strclass, "mono_get_string_class") & get(m_arrnew, "mono_array_new") & get(m_strnew, "mono_string_new") & get(m_arraddr, "mono_array_addr_with_size") & get(m_setref, "mono_gc_wbarrier_set_arrayref") & get(m_class, "mono_class_from_mono_type") & get(m_method, "mono_class_get_method_from_name") & get(m_icall, "mono_lookup_internal_call"))) { Log("UnityEngine.Input: mono exports missing, only XInput and keyboard"); return; }
    if (!get(m_free, "g_free")) get(m_free, "mono_free");
    P k = m_class(type); if (!k) { Log("UnityEngine.Input not found"); return; } std::string ok;
    // Unity 2022.3 and later: the functions that take a name moved to a class of their own
    P k2 = nullptr; { P(*image)(P) = nullptr; P(*byName)(P, const char*, const char*) = nullptr; if (get(image, "mono_class_get_image") && get(byName, "mono_class_from_name")) for (auto ns : {"UnityEngine.Internal", "UnityEngine"}) if (!k2) k2 = byName(image(k), ns, "InputUnsafeUtility"); }
    auto hook = [&](std::initializer_list<const char*> names, int argc, void* h, void* o) { for (P c : {k2, k}) if (c) for (auto n : names) { P m = m_method(c, n, argc); P f = m ? m_icall(m) : nullptr; if (f && Hook(f, h, (void**)o)) { ok += std::string(" ") + n; return; } } ok += std::string(" -") + *names.begin(); };
    hook({"GetAxis"}, 1, (void*)h_ax, &o_ax); hook({"GetAxisRaw"}, 1, (void*)h_axr, &o_axr); hook({"GetButton"}, 1, (void*)h_b, &o_b); hook({"GetButtonDown"}, 1, (void*)h_bd, &o_bd); hook({"GetButtonUp"}, 1, (void*)h_bu, &o_bu);
    hook({"GetKeyInt"}, 1, (void*)h_k, &o_k); hook({"GetKeyDownInt"}, 1, (void*)h_kd, &o_kd); hook({"GetKeyUpInt"}, 1, (void*)h_ku, &o_ku); hook({"GetKeyString"}, 1, (void*)h_ks, &o_ks); hook({"GetKeyDownString"}, 1, (void*)h_kds, &o_kds); hook({"GetKeyUpString"}, 1, (void*)h_kus, &o_kus); hook({"GetJoystickNames"}, 0, (void*)h_names, &o_names); hook({"get_anyKey"}, 0, (void*)h_any, &o_any); hook({"get_anyKeyDown"}, 0, (void*)h_anyd, &o_anyd); Log("UnityEngine.Input hooks:%s", ok.c_str());
}
// IL2CPP: the same functions, asked for by name
static void HookIl2cpp(HMODULE g) {
    auto icall = (P(*)(const char*))GetProcAddress(g, "il2cpp_resolve_icall"); *(FARPROC*)&l_class = GetProcAddress(g, "il2cpp_class_from_name"); *(FARPROC*)&l_corlib = GetProcAddress(g, "il2cpp_get_corlib"); *(FARPROC*)&l_new = GetProcAddress(g, "il2cpp_array_new"); *(FARPROC*)&l_str = GetProcAddress(g, "il2cpp_string_new"); if (!icall) return; std::string ok; g_text = 1;
    auto hook = [&](const char* n, void* h, void* o) {
        for (auto end : {"_Injected", ""}) for (auto c : {"UnityEngine.Internal.InputUnsafeUtility::", "UnityEngine.Input::"}) { P f = icall((std::string(c) + n + end).c_str()); if (!f) continue; if (*end && strncmp(n, "GetKey", 6) | !strcmp(n + strlen(n) - 6, "String")) g_text = 2; if (Hook(f, h, (void**)o)) { ok += std::string(" ") + n; return; } } ok += std::string(" -") + n; };
    hook("GetAxis", (void*)h_ax, &o_ax); hook("GetAxisRaw", (void*)h_axr, &o_axr); hook("GetButton", (void*)h_b, &o_b); hook("GetButtonDown", (void*)h_bd, &o_bd); hook("GetButtonUp", (void*)h_bu, &o_bu); hook("GetKeyInt", (void*)h_k, &o_k); hook("GetKeyDownInt", (void*)h_kd, &o_kd); hook("GetKeyUpInt", (void*)h_ku, &o_ku);
    hook("GetKeyString", (void*)h_ks, &o_ks); hook("GetKeyDownString", (void*)h_kds, &o_kds); hook("GetKeyUpString", (void*)h_kus, &o_kus); if (l_class && l_corlib && l_new && l_str) hook("GetJoystickNames", (void*)h_names, &o_names); hook("get_anyKey", (void*)h_any, &o_any); hook("get_anyKeyDown", (void*)h_anyd, &o_anyd); Log("UnityEngine.Input hooks:%s", ok.c_str());
}
// Input libraries look once, when they start: the gamepad has to be plugged in by then. So the loader calls this long before the rest can start.
API void guvr_pad_early() { static volatile LONG done; if (InterlockedExchange(&done, 1)) return; MH_Initialize(); g_on = true; HookDll<0>(L"xinput1_4.dll"); HookDll<1>(L"xinput1_3.dll"); HookDll<2>(L"xinput9_1_0.dll"); }
API void guvr_pad_init(void* type) {
    guvr_pad_early();
    HMODULE mono = nullptr; for (auto n : {L"mono.dll", L"mono-2.0-bdwgc.dll", L"mono-2.0-sgen.dll", L"mono-2.0-boehm.dll"}) if (!mono) mono = GetModuleHandleW(n); if (mono && type) HookUnityInput(mono, type); else if (HMODULE g = GetModuleHandleW(L"GameAssembly.dll")) HookIl2cpp(g);
}
API void guvr_pad_block(int on) { g_block = on != 0; }
// The real gamepad on the desk, untouched by us: buttons, triggers, sticks. Empty slots are asked rarely, that takes Windows long.
API int guvr_real_pad(float* o) {
    memset(o, 0, 7 * sizeof(float)); if (g_simPad[7]) { memcpy(o, g_simPad, 7 * sizeof(float)); return 1; } FGet f = nullptr; for (int i = 0; i < 3 && !f; i++) f = o_get[i]; if (!f) return 0; static int at = -1; static ULONGLONG next; XINPUT_STATE s;
    if (at < 0) { if (GetTickCount64() < next) return 0; next = GetTickCount64() + 3000; for (DWORD u = 0; u < 4 && at < 0; u++) if (f(u, &s) == ERROR_SUCCESS) { at = (int)u; Log("a real gamepad is connected (number %d)", at + 1); } if (at < 0) return 0; }
    g_realAt = at; if (f(at, &s) != ERROR_SUCCESS) { Log("the real gamepad is gone"); at = g_copy = -1; return 0; } auto n = [](SHORT v) { return fabsf(v / 32767.f) < .22f ? 0 : v / 32767.f; }; auto& g = s.Gamepad; o[0] = g.wButtons; o[1] = g.bLeftTrigger / 255.f; o[2] = g.bRightTrigger / 255.f; o[3] = n(g.sThumbLX); o[4] = n(g.sThumbLY); o[5] = n(g.sThumbRX); o[6] = n(g.sThumbRY); return 1;
}
// Called once per frame, at its end: the next frame sees the new state, button edges last exactly one frame.
API void guvr_pad(int on, int buttons, float lt, float rt, float lx, float ly, float rx, float ry) {
    auto ax = [](float v) { return (SHORT)(v < -1 ? -32767 : v > 1 ? 32767 : v * 32767); }; XINPUT_GAMEPAD p = {};
    if (on) { p.wButtons = (WORD)buttons; p.bLeftTrigger = (BYTE)(lt * 255); p.bRightTrigger = (BYTE)(rt * 255); p.sThumbLX = ax(lx); p.sThumbLY = ax(ly); p.sThumbRX = ax(rx); p.sThumbRY = ax(ry); }
    if (g_walk && ++g_wold > 3) guvr_walk(0, 0, 0, 0, 1);
    g_frame++; if (!g_keyAsk[19]) for (int i = 0; i < 10; i++) if (g_keyAsk[i]) Want(i); memset(g_keyAsk, 0, sizeof g_keyAsk);
    EnterCriticalSection(&g_cs); g_prev = g_pad; if (memcmp(&p, &g_pad, sizeof p)) g_packet++; bool news = memcmp(&p, &g_rawLast, sizeof p) != 0; g_rawLast = p; g_pad = p; g_on = on != 0; if (!on) g_rumble[0] = g_rumble[1] = 0; LeaveCriticalSection(&g_cs); if (g_rawWnd && news) { if (g_block) ZeroMemory(&p, sizeof p); RawReport(p); }
}

// Preserve the virtual device's connection while tracking is interrupted.
void NeutralizePad() {
    guvr_walk(0, 0, 0, 0, 1);
    guvr_pad(g_on, 0, 0, 0, 0, 0, 0, 0);
    // No next managed update is guaranteed to advance the release edge.
    EnterCriticalSection(&g_cs);
    g_prev = g_pad;
    LeaveCriticalSection(&g_cs);
}
