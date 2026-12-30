// IL2CPP games: calls of engine functions with any arguments, and the moments of a frame.
#include <windows.h>
#include "il2cpp_callbacks.h"
#include "../../third_party/minhook/include/MinHook.h"
#define API extern "C" __declspec(dllexport)
void Log(const char* fmt, ...);
typedef uint64_t U;

// Windows x64: a function without a prototype gets its first four numbers in the integer and in the floating point registers. So every function finds its arguments where it looks for them.
API U __cdecl guvr_icall(void* f, const U* a, int n, int floating, int* failed) {
    *failed = 0;
#ifdef _WIN64
    double d[12]; U z[12] = {}; for (int i = 0; i < n && i < 12; i++) z[i] = a[i]; memcpy(d, z, sizeof d);
    try {
        if (floating) { double r = ((double(*)(...))f)(d[0], d[1], d[2], d[3], d[4], d[5], d[6], d[7], d[8], d[9], d[10], d[11]); U u; memcpy(&u, &r, 8); return u; }
        return ((U(*)(...))f)(d[0], d[1], d[2], d[3], d[4], d[5], d[6], d[7], d[8], d[9], d[10], d[11]);
    } catch (...) { *failed = 1; return 0; }
#else
    *failed = 1; return 0;
#endif
}

#ifndef _WIN64
#include "il2cpp_x86.h"
#else
typedef U(*FAny)(U, U, U, U, U);
static FAny o_move, o_canvas, o_force, o_cull, o_render; static Moment g_end, g_layout; static OfCamera g_cam; static U g_enum; static bool g_begun, g_inEnd; static int g_forced; static FAny o_quit; static Moment g_quit;
// Methods of older versions have an unused first argument in front
static U h_move(U a, U b, U c, U d, U e) {
    bool old = !a && b == g_enum; if (a != g_enum && !old) return o_move(a, b, c, d, e); if (!g_begun) { g_begun = true; return o_move(a, b, c, d, e); }
    if (!g_inEnd) { g_inEnd = true; g_end(); g_inEnd = false; } *(uint8_t*)(old ? c : b) = 1; return 0;
}
static U h_canvas(U a, U b, U c, U d, U e) { U r = o_canvas(a, b, c, d, e); if (!g_inEnd && !g_forced) g_layout(); return r; }   // the game may lay out its canvases at any time, only the engine's own call counts
static U h_force(U a, U b, U c, U d, U e) { g_forced++; U r = o_force(a, b, c, d, e); g_forced--; return r; }
static U h_cull(U a, U b, U c, U d, U e) { U r = o_cull(a, b, c, d, e); g_cam((void*)(a ? a : b), 0); return r; }
static U h_render(U a, U b, U c, U d, U e) { U r = o_render(a, b, c, d, e); g_cam((void*)(a ? a : b), 1); return r; }
static U h_quit(U a, U b, U c, U d, U e) { g_quit(); return o_quit(a, b, c, d, e); }
static int Hook(void* t, void* h, FAny* o, int bit) { if (!t) return 0; MH_STATUS s = MH_CreateHook(t, h, (void**)o); if (s == MH_OK) s = MH_EnableHook(t); return s == MH_OK ? bit : 0; }
#endif
API int __cdecl guvr_il2cpp_hooks(void* move, void* canvas, void* force, void* cull, void* render, void* en, Moment end, Moment layout, OfCamera cam, void* quit, Moment leave) {
#ifndef _WIN64
    // The x86 adapter requires validated metadata, never this raw-pointer API.
    return 0;
#else
    MH_Initialize(); g_enum = (U)(uintptr_t)en; g_end = end; g_layout = layout; g_cam = cam; g_quit = leave; return Hook(move, (void*)h_move, &o_move, 1) | Hook(canvas, (void*)h_canvas, &o_canvas, 2) | Hook(force, (void*)h_force, &o_force, 4) | Hook(cull, (void*)h_cull, &o_cull, 8) | Hook(render, (void*)h_render, &o_render, 16) | Hook(quit, (void*)h_quit, &o_quit, 32);
#endif
}
