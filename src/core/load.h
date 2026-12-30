// How busy the processor and the graphics card are, for the FPS display. Measured only while somebody asks for it.
// Processor: the busier one of the two threads every picture has to pass through, the game's main thread and its render thread. At 100 % it is the brake, however idle the other cores are.
// Graphics card: the load Windows itself counts (the same numbers as in the Task Manager), all programs together, on the card the game runs on.
#include <pdh.h>
#include <pdhmsg.h>
#include <intrin.h>
static std::atomic<float> g_cpuLoad{-1}, g_gpuLoad{-1}; static std::atomic<ULONGLONG> g_loadAsked{0}; static std::atomic<bool> g_loadRuns{false}; static std::atomic<DWORD> g_loadMain{0}, g_loadRender{0}; static std::atomic<ULONGLONG> g_loadCard{0};
struct Busy {
    DWORD id = 0; HANDLE h = nullptr; ULONG64 was = 0, tsc = 0;
    float Take(DWORD now) {   // share of the time since the last call, -1: not known yet
        if (now != id) { if (h) CloseHandle(h); h = now ? OpenThread(THREAD_QUERY_LIMITED_INFORMATION, FALSE, now) : nullptr; id = now; tsc = 0; } ULONG64 c = 0, t = __rdtsc(); if (!h || !QueryThreadCycleTime(h, &c)) return -1;
        float r = tsc && t > tsc ? (float)((double)(c - was) / (double)(t - tsc)) * 100 : -1; was = c; tsc = t; return r > 100 ? 100 : r;
    }
    ~Busy() { if (h) CloseHandle(h); }
};
static float GpuLoad(const std::vector<BYTE>& b, DWORD n, LUID card) {
    wchar_t id[48]; swprintf_s(id, L"luid_0x%08X_0x%08X_", (unsigned)card.HighPart, (unsigned)card.LowPart); double sum[64] = {}; bool any = false; auto* it = (const PDH_FMT_COUNTERVALUE_ITEM_W*)b.data();
    for (DWORD i = 0; i < n; i++) {   // pid_1234_luid_0x00000000_0x0000C2A1_phys_0_eng_0_engtype_3D
        const wchar_t* s = it[i].szName; if (!s || it[i].FmtValue.CStatus != PDH_CSTATUS_VALID_DATA && it[i].FmtValue.CStatus != PDH_CSTATUS_NEW_DATA) continue; const wchar_t* l = wcsstr(s, L"luid_"); if (!l || _wcsnicmp(l, id, wcslen(id)) || !wcsstr(s, L"engtype_3D")) continue;
        const wchar_t* e = wcsstr(l, L"_eng_"); int k = e ? _wtoi(e + 5) : 0; if (k >= 0 && k < 64) { sum[k] += it[i].FmtValue.doubleValue; any = true; }
    }
    double m = 0; for (double x : sum) m = max(m, x); return any ? (float)min(m, 100.0) : -1;
}
static DWORD WINAPI LoadWatch(void*) {
    SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL); Busy a, b; HMODULE m = LoadLibraryExW(L"pdh.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32); PDH_HQUERY q = nullptr; PDH_HCOUNTER c = nullptr; bool ok = false;
#define PDHF(n) auto n##_ = m ? (decltype(&n))GetProcAddress(m, #n) : nullptr
    PDHF(PdhOpenQueryW); PDHF(PdhAddEnglishCounterW); PDHF(PdhCollectQueryData); PDHF(PdhGetFormattedCounterArrayW); PDHF(PdhCloseQuery);
#undef PDHF
    if (PdhOpenQueryW_ && PdhAddEnglishCounterW_ && PdhCollectQueryData_ && PdhGetFormattedCounterArrayW_ && PdhCloseQuery_ && PdhOpenQueryW_(nullptr, 0, &q) == ERROR_SUCCESS) {
        PDH_STATUS s = PdhAddEnglishCounterW_(q, L"\\GPU Engine(*engtype_3D)\\Utilization Percentage", 0, &c); ok = s == ERROR_SUCCESS; if (ok) PdhCollectQueryData_(q); else Log("load of the graphics card: not known here (0x%lx)", s);
    }
    std::vector<BYTE> buf; while (GetTickCount64() - g_loadAsked < 3000) {
        float x = a.Take(g_loadMain), y = b.Take(g_loadRender); g_cpuLoad = max(x, y); float g = -1;
        if (ok && PdhCollectQueryData_(q) == ERROR_SUCCESS) { DWORD size = 0, n = 0; if (PdhGetFormattedCounterArrayW_(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &size, &n, nullptr) == (PDH_STATUS)PDH_MORE_DATA) { buf.resize(size); if (PdhGetFormattedCounterArrayW_(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &size, &n, (PPDH_FMT_COUNTERVALUE_ITEM_W)buf.data()) == ERROR_SUCCESS) { ULONGLONG k = g_loadCard; LUID l; memcpy(&l, &k, sizeof l); g = GpuLoad(buf, n, l); } } }
        g_gpuLoad = g; Sleep(1000);
    }
    if (q) PdhCloseQuery_(q); g_cpuLoad = g_gpuLoad = -1; g_loadRuns = false; return 0;
}
// percent, -1: not known (yet)
API void guvr_load(float* o) {
    static ID3D11Device* of; if (g_dev && of != g_dev.Get()) { of = g_dev.Get(); ComPtr<IDXGIDevice> d; ComPtr<IDXGIAdapter> a; DXGI_ADAPTER_DESC s; if (SUCCEEDED(g_dev.As(&d)) && SUCCEEDED(d->GetAdapter(&a)) && SUCCEEDED(a->GetDesc(&s))) { ULONGLONG k; memcpy(&k, &s.AdapterLuid, sizeof k); g_loadCard = k; } }
    if (g_dx12 && g_binding12.device) { auto id = g_binding12.device->GetAdapterLuid(); ULONGLONG k; memcpy(&k, &id, sizeof k); g_loadCard = k; }
    g_loadMain = GetCurrentThreadId(); g_loadRender = g_rendId; g_loadAsked = GetTickCount64(); if (!g_loadRuns.exchange(true)) { if (HANDLE t = CreateThread(0, 0, LoadWatch, 0, 0, 0)) CloseHandle(t); else g_loadRuns = false; }
    o[0] = g_cpuLoad; o[1] = g_gpuLoad;
}
