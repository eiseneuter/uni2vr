// In menus the pointer needs a free mouse, even when the game has locked it. The game must not notice, and what it wants has to stay known: "locked" means it is being played.
#include <windows.h>
#include <string>
#include "../../third_party/minhook/include/MinHook.h"
#define API extern "C" __declspec(dllexport)
void Log(const char* fmt, ...);
typedef void* P; static void (*o_set)(int); static int (*o_get)(); static int g_wish = -1; static bool g_free, g_byte;   // 1: locked. Unity 4 only knows a truth value.
static void h_set(int v) { g_wish = g_byte ? (v & 0xFF) != 0 : v; if (!g_free) o_set(g_wish); }
static int h_get() { if (g_wish < 0) g_wish = g_byte ? (o_get() & 0xFF) != 0 : o_get(); return g_wish; }
// type: MonoType* of UnityEngine.Cursor, in Unity 4 of UnityEngine.Screen
API void guvr_cursor_init(void* type, int unity4) {
    g_byte = unity4 != 0; void *s = nullptr, *g = nullptr; std::string n = unity4 ? "lockCursor" : "lockState";
    if (HMODULE m = GetModuleHandleW(L"GameAssembly.dll")) { auto icall = (P(*)(const char*))GetProcAddress(m, "il2cpp_resolve_icall"); if (icall) { s = icall(("UnityEngine.Cursor::set_" + n).c_str()); g = icall(("UnityEngine.Cursor::get_" + n).c_str()); } }
    else {
        HMODULE mono = nullptr; for (auto d : {L"mono.dll", L"mono-2.0-bdwgc.dll", L"mono-2.0-sgen.dll", L"mono-2.0-boehm.dll"}) if (!mono) mono = GetModuleHandleW(d); if (!mono || !type) return;
        auto cls = (P(*)(P))GetProcAddress(mono, "mono_class_from_mono_type"); auto met = (P(*)(P, const char*, int))GetProcAddress(mono, "mono_class_get_method_from_name"); auto ic = (P(*)(P))GetProcAddress(mono, "mono_lookup_internal_call"); P k = cls && met && ic ? cls(type) : nullptr; if (!k) return;
        P a = met(k, ("set_" + n).c_str(), 1), b = met(k, ("get_" + n).c_str(), 0); s = a ? ic(a) : nullptr; g = b ? ic(b) : nullptr;
    }
    bool ok = s && g && s != g && MH_CreateHook(s, (void*)h_set, (void**)&o_set) == MH_OK && MH_CreateHook(g, (void*)h_get, (void**)&o_get) == MH_OK && MH_EnableHook(s) == MH_OK && MH_EnableHook(g) == MH_OK; if (!ok) { o_set = nullptr; o_get = nullptr; } Log("mouse lock hook: %s", ok ? "ok" : "not possible");
}
// 1: free the mouse for the pointer, 0: give the game what it wants. Returns 0 when the hook is missing.
API int guvr_cursor_free(int on) { if (!o_set || !o_get) return 0; if (on && !g_free) { if (h_get() == 1) { g_free = true; o_set(0); } } else if (!on && g_free) { g_free = false; o_set(g_wish); } return 1; }
