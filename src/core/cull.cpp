// Many games sort out invisible plants, fish or enemies themselves: GeometryUtility.CalculateFrustumPlanes(game camera). That camera knows nothing about the head, so things
// vanish at the edge of the view or while looking around. Outside of our own rendering, the planes of the main camera are replaced by those of the headset view.
#include <windows.h>
#include <math.h>
#include <string.h>
#include <initializer_list>
#include "../../third_party/minhook/include/MinHook.h"
#define API extern "C" __declspec(dllexport)
void Log(const char* fmt, ...);
typedef void* P; typedef void (*FPlanes)(P, float*);   // Plane[], Matrix4x4& (columns first)
static FPlanes o_planes; static float g_wide[16], g_px, g_py, g_pos[3], g_near; static volatile LONG g_active; static bool g_told;
static void h_planes(P planes, float* m) {
    if (!g_active || !m) { o_planes(planes, m); return; }
    float r0[3] = {m[0], m[4], m[8]}, r1[3] = {m[1], m[5], m[9]}, r3[3] = {m[3], m[7], m[11]}; auto len = [](float* v) { return sqrtf(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); };
    float a = len(r0), b = len(r1), c = len(r3);   // for a symmetric perspective camera: its two zoom factors and 1
    if (fabsf(c - 1) > .02f || fabsf(a - g_px) > g_px * .05f || fabsf(b - g_py) > g_py * .05f) { o_planes(planes, m); return; }
    float t0 = m[12] / a, t1 = m[13] / b, t3 = m[15], d = 0; for (int i = 0; i < 3; i++) { float p = -(r0[i] / a * t0 + r1[i] / b * t1 + r3[i] * t3) - g_pos[i]; d += p * p; }   // camera position
    if (d > g_near * g_near) { o_planes(planes, m); return; }
    if (!g_told) { g_told = true; Log("the game culls by itself: it gets the headset view now"); } float w[16]; memcpy(w, g_wide, sizeof w); o_planes(planes, w);
}
// type: MonoType* of UnityEngine.GeometryUtility
API void guvr_cull_init(void* type) {
    if (HMODULE g = GetModuleHandleW(L"GameAssembly.dll")) if (auto icall = (P(*)(const char*))GetProcAddress(g, "il2cpp_resolve_icall")) { for (auto n : {"UnityEngine.GeometryUtility::Internal_ExtractPlanes_Injected", "UnityEngine.GeometryUtility::INTERNAL_CALL_Internal_ExtractPlanes"}) { P f = icall(n); if (f && MH_CreateHook(f, (void*)h_planes, (void**)&o_planes) == MH_OK && MH_EnableHook(f) == MH_OK) { Log("culling hook: ok"); return; } } Log("culling hook: not possible"); return; }
    HMODULE mono = nullptr; for (auto n : {L"mono.dll", L"mono-2.0-bdwgc.dll", L"mono-2.0-sgen.dll", L"mono-2.0-boehm.dll"}) if (!mono) mono = GetModuleHandleW(n); if (!mono || !type) return;
    auto cls = (P(*)(P))GetProcAddress(mono, "mono_class_from_mono_type"); auto met = (P(*)(P, const char*, int))GetProcAddress(mono, "mono_class_get_method_from_name"); auto ic = (P(*)(P))GetProcAddress(mono, "mono_lookup_internal_call"); if (!cls || !met || !ic) return;
    P k = cls(type); if (!k) return; for (auto n : {"Internal_ExtractPlanes_Injected", "INTERNAL_CALL_Internal_ExtractPlanes", "Internal_ExtractPlanes"}) { P m = met(k, n, 2), f = m ? ic(m) : nullptr; if (!f) continue; if (MH_CreateHook(f, (void*)h_planes, (void**)&o_planes) == MH_OK && MH_EnableHook(f) == MH_OK) { Log("culling hook: ok"); return; } }
    Log("culling hook: not possible");
}
// wide: view-projection of the headset; px, py: zoom of the game camera; pos: its position; nearby: how far it may have moved
API void guvr_cull(int on, const float* wide, float px, float py, const float* pos, float nearby) { if (on && wide && pos) { memcpy(g_wide, wide, sizeof g_wide); g_px = px; g_py = py; memcpy(g_pos, pos, sizeof g_pos); g_near = nearby; } InterlockedExchange(&g_active, on && o_planes ? 1 : 0); }
