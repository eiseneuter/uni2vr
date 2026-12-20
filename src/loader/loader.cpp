// GUVR loader: injected into a running Unity game. Waits for Mono and the game window, then starts GUVR.Managed.dll on Unity's main thread.
#include <windows.h>
#include <psapi.h>
#include <stdio.h>
#include <metahost.h>
#include <string.h>
#include <string>
#include "../shared/ipc.h"

static HINSTANCE g_self; static std::wstring g_dir, g_log; static GuvrShared* g_shm;   // g_dir: folder of this DLL
static void Log(const char* fmt, ...) {
    char b[1024]; va_list a; va_start(a, fmt); _vsnprintf_s(b, _TRUNCATE, fmt, a); va_end(a);
    FILE* f = nullptr; _wfopen_s(&f, g_log.c_str(), L"a"); if (f) { fprintf(f, "loader: %s\n", b); fclose(f); }
}
static void Status(const char* s) { Log("%s", s); if (g_shm) strncpy_s(g_shm->status, s, _TRUNCATE); }
static std::string U8(const std::wstring& w) {
    int n = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, nullptr, 0, nullptr, nullptr); std::string s(n, 0); WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, &s[0], n, nullptr, nullptr); s.resize(n - 1); return s;
}
typedef void* P;
static P (*m_domain_get)(); static P (*m_invoke)(P, P, P*, P*); static P (*m_assembly_open)(P, const char*); static P (*m_get_image)(P); static P (*m_class_from_name)(P, const char*, const char*);
static P (*m_get_method)(P, const char*, int); static P (*m_obj_class)(P); static const char* (*m_class_name)(P); static P (*m_to_string)(P, P*); static char* (*m_utf8)(P);
static HHOOK g_hook; static ULONGLONG g_after; static volatile LONG g_started;

static HMODULE FindMono() {
    for (auto n : {L"mono.dll", L"mono-2.0-bdwgc.dll", L"mono-2.0-sgen.dll", L"mono-2.0-boehm.dll"}) if (HMODULE m = GetModuleHandleW(n)) return m;
    return nullptr;
}
// Unity writes its own version into the game's exe
static int UnityMajor(int& minor) {
    wchar_t e[MAX_PATH]; GetModuleFileNameW(nullptr, e, MAX_PATH); DWORD z, n = GetFileVersionInfoSizeW(e, &z); std::string b(n, 0); VS_FIXEDFILEINFO* f = nullptr; UINT l = 0;
    if (!n || !GetFileVersionInfoW(e, 0, n, &b[0]) || !VerQueryValueW(&b[0], L"\\", (void**)&f, &l) || !f) return 0; minor = LOWORD(f->dwFileVersionMS); return HIWORD(f->dwFileVersionMS);
}
static bool g_il2cpp;
// IL2CPP games carry no .NET runtime. The one that belongs to Windows comes in and runs GUVR next to the game.
static void StartClr() {
    LoadLibraryW((g_dir + L"\\openxr_loader.dll").c_str()); if (!LoadLibraryW((g_dir + L"\\guvr_core.dll").c_str())) { Log("guvr_core.dll error %lu", GetLastError()); Status("Error: guvr_core.dll does not load"); return; }
    HMODULE m = LoadLibraryW(L"mscoree.dll"); auto make = m ? (CLRCreateInstanceFnPtr)GetProcAddress(m, "CLRCreateInstance") : nullptr; ICLRMetaHost* meta = nullptr; ICLRRuntimeInfo* info = nullptr; ICLRRuntimeHost* host = nullptr; DWORD ret = 0; HRESULT r = E_FAIL;
    if (make && SUCCEEDED(r = make(CLSID_CLRMetaHost, IID_ICLRMetaHost, (void**)&meta)) && SUCCEEDED(r = meta->GetRuntime(L"v4.0.30319", IID_ICLRRuntimeInfo, (void**)&info)) && SUCCEEDED(r = info->GetInterface(CLSID_CLRRuntimeHost, IID_ICLRRuntimeHost, (void**)&host)) && SUCCEEDED(r = host->Start()))
        r = host->ExecuteInDefaultAppDomain((g_dir + L"\\GUVR.Il2Cpp.dll").c_str(), L"GUVR.Boot", L"Start", L"", &ret);
    if (FAILED(r)) { Log(".NET runtime: 0x%08lx", r); Status("Error: the .NET runtime does not start in the game"); } else if (ret) Status("Error at startup in the game, see log"); else Log("managed part started (IL2CPP)");
}
static void StartManaged(P domain) {
    if (g_il2cpp) { StartClr(); return; }
    LoadLibraryW((g_dir + L"\\openxr_loader.dll").c_str());
    if (!LoadLibraryW((g_dir + L"\\guvr_core.dll").c_str())) { Log("guvr_core.dll error %lu", GetLastError()); Status("Error: guvr_core.dll does not load"); return; }
    int minor = 0, major = UnityMajor(minor); const wchar_t* dll = major == 4 ? (minor < 6 ? L"\\GUVR.Managed43.dll" : L"\\GUVR.Managed4.dll") : L"\\GUVR.Managed.dll"; Log("exe version %d.%d", major, minor);
    if (major != 4 && !m_assembly_open(domain, U8(g_dir + L"\\GUVR.Rescue.dll").c_str())) Log("GUVR.Rescue.dll does not load");   // Unity's native functions, for games that stripped Unity's C#
    P as = m_assembly_open(domain, U8(g_dir + dll).c_str()); if (!as) { Status("Error: GUVR.Managed does not load"); return; }
    P k = m_class_from_name(m_get_image(as), "GUVR", "Entry"), m = k ? m_get_method(k, "Init", 0) : nullptr; if (!m) { Status("Error: GUVR.Entry.Init is missing"); return; }
    P exc = nullptr; m_invoke(m, nullptr, nullptr, &exc);
    if (exc) { Log("Init threw: %s", m_obj_class && m_class_name ? m_class_name(m_obj_class(exc)) : "?"); P inner = nullptr, t = m_to_string && m_utf8 ? m_to_string(exc, &inner) : nullptr; if (t && !inner) { char* u = m_utf8(t); if (u) Log("%s", u); }   /* the message says what is missing */
        Status("Error at startup in the game, see log"); }
    else Log("managed part started");
}
// Runs on the window thread = Unity's main thread, between two frames.
static LRESULT CALLBACK OnMessage(int code, WPARAM w, LPARAM l) {
    if (code >= 0 && !g_started && GetTickCount64() > g_after) { P d = m_domain_get(); if (d && InterlockedExchange(&g_started, 1) == 0) StartManaged(d); }
    return CallNextHookEx(nullptr, code, w, l);
}
static HWND g_wnd;
static BOOL CALLBACK OnWnd(HWND h, LPARAM) { DWORD p = 0; GetWindowThreadProcessId(h, &p); if (p != GetCurrentProcessId() || !IsWindowVisible(h)) return TRUE; wchar_t c[64] = L""; GetClassNameW(h, c, 64); if (wcscmp(c, L"UnityWndClass")) return TRUE; g_wnd = h; return FALSE; }
// Unity up to 2018 may ask for the resolution first. Nobody wants to take the headset off for that: press its Play button.
static BOOL CALLBACK OnDialog(HWND h, LPARAM) { DWORD p = 0; GetWindowThreadProcessId(h, &p); wchar_t c[16] = L""; GetClassNameW(h, c, 16); if (p != GetCurrentProcessId() || !IsWindowVisible(h) || wcscmp(c, L"#32770") || !GetDlgItem(h, 1) || !GetDlgItem(h, 1016)) return TRUE; Log("start dialog confirmed"); PostMessageW(h, WM_COMMAND, 1, (LPARAM)GetDlgItem(h, 1)); return FALSE; }
// "Failed to initialize player": the game was built without the graphics interface it has been told to use
static bool g_failed;
static BOOL CALLBACK OnFailed(HWND h, LPARAM) { DWORD p = 0; GetWindowThreadProcessId(h, &p); wchar_t c[16] = L"", t[32] = L""; GetClassNameW(h, c, 16); GetWindowTextW(h, t, 32); if (p != GetCurrentProcessId() || !IsWindowVisible(h) || wcscmp(c, L"#32770") || wcscmp(t, L"Error") || GetDlgItem(h, 1016)) return TRUE; g_failed = true; return FALSE; }
static DWORD WINAPI Main(void*) {
    g_shm = OpenShared(); if (!g_shm || g_shm->magic != GUVR_MAGIC) return 0;
    wchar_t e[MAX_PATH]; GetModuleFileNameW(nullptr, e, MAX_PATH); std::wstring n = GameKey(); g_log = std::wstring(g_shm->root) + L"\\logs\\" + n + L".log"; DeleteFileW(g_log.c_str());
    g_shm->gamePid = GetCurrentProcessId(); Log("%s, pid %lu, %d bit", U8(e).c_str(), GetCurrentProcessId(), (int)sizeof(void*) * 8);
    // The host started the game and holds it: what must be in place before the game creates its graphics happens now, then the status lets it run.
    if (!FindMono() && !GetModuleHandleW(L"GameAssembly.dll") && g_shm->early) {
        LoadLibraryW((g_dir + L"\\openxr_loader.dll").c_str()); HMODULE c = LoadLibraryW((g_dir + L"\\guvr_core.dll").c_str()); auto f = c ? (int(*)())GetProcAddress(c, "guvr_early9") : nullptr; if (f) f(); else Log("guvr_core.dll early: error %lu", GetLastError()); g_shm->early = 0;
    }
    HMODULE mono = nullptr; for (int i = 0; !(mono = FindMono()); i++) { if ((mono = GetModuleHandleW(L"GameAssembly.dll"))) { g_il2cpp = true; break; } if (i > 1200) { Status("No Mono runtime found"); return 0; } Sleep(100); }
    if (g_il2cpp && sizeof(void*) == 4) { Status("32-bit IL2CPP game: not supported"); return 0; }
    auto get = [&](auto& f, const char* s) { *(FARPROC*)&f = GetProcAddress(mono, s); if (!f) Log("missing export %s", s); return f != nullptr; };
    if (g_il2cpp) { if (!get(m_domain_get, "il2cpp_domain_get")) { Status("IL2CPP game with hidden functions: not supported"); return 0; } }
    else if (!(get(m_domain_get, "mono_domain_get") & get(m_invoke, "mono_runtime_invoke") & get(m_assembly_open, "mono_domain_assembly_open") & get(m_get_image, "mono_assembly_get_image") & get(m_class_from_name, "mono_class_from_name") & get(m_get_method, "mono_class_get_method_from_name"))) { Status("Error: Mono runtime does not fit"); return 0; }
    if (!g_il2cpp) { get(m_obj_class, "mono_object_get_class"); get(m_class_name, "mono_class_get_name"); get(m_to_string, "mono_object_to_string"); get(m_utf8, "mono_string_to_utf8"); }
    LoadLibraryW((g_dir + L"\\openxr_loader.dll").c_str()); if (HMODULE c = LoadLibraryW((g_dir + L"\\guvr_core.dll").c_str())) if (auto f = (void(*)())GetProcAddress(c, "guvr_pad_early")) f();
    Status("Waiting for the game window"); for (int i = 0; !g_wnd; i++) { EnumWindows(OnWnd, 0); if (i % 15 == 5) { EnumWindows(OnDialog, 0); EnumWindows(OnFailed, 0); if (g_failed) { Log("the game cannot start with these arguments"); Status("NO_PLAYER"); return 0; } } Sleep(200); }
    g_after = GetTickCount64() + 2500; DWORD tid = GetWindowThreadProcessId(g_wnd, nullptr);   // let the first scene load
    g_hook = SetWindowsHookExW(WH_GETMESSAGE, OnMessage, g_self, tid); if (!g_hook) { Log("hook error %lu", GetLastError()); Status("Error: window hook failed"); return 0; }
    Status("Starting VR in the game"); while (!g_started) { PostMessageW(g_wnd, WM_NULL, 0, 0); Sleep(100); }
    Sleep(1000); UnhookWindowsHookEx(g_hook); return 0;
}
BOOL WINAPI DllMain(HINSTANCE self, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) { DisableThreadLibraryCalls(self); g_self = self; wchar_t p[MAX_PATH]; GetModuleFileNameW(self, p, MAX_PATH); *wcsrchr(p, L'\\') = 0; g_dir = p; CloseHandle(CreateThread(nullptr, 0, Main, nullptr, 0, nullptr)); }
    return TRUE;
}
