// Shared memory between GUVR.exe (src/app, same layout by offsets) and the game process.
#pragma once
#include <windows.h>
#include <wchar.h>
#include <initializer_list>
#define GUVR_SHM L"Local\\GUVR_Shared"
#define GUVR_MAGIC 0x52565547
#pragma pack(push, 4)
struct GuvrShared {
    DWORD magic;            // 0
    LONG  simulate;         // 4
    DWORD gamePid;          // 8    game -> host
    char  status[256];      // 12   game -> host, UTF-8
    wchar_t root[260];      // 268  data folder: settings.ini, rules, games, logs
    LONG  early;            // 788  host -> game: 1 = the game stands still at its very start, game sets 0 when it may run
};
#pragma pack(pop)
// profile and log name of this game, same rule as Game.Key in src/app/Games.cs
inline const wchar_t* GameKey() {
    static wchar_t k[MAX_PATH]; if (k[0]) return k; wchar_t e[MAX_PATH]; GetModuleFileNameW(nullptr, e, MAX_PATH); wchar_t* n = wcsrchr(e, L'\\'); *n++ = 0; if (wchar_t* d = wcsrchr(n, L'.')) *d = 0;
    for (auto v : {L"game", L"main", L"app", L"start", L"play", L"client", L"windows", L"win64", L"build", L"launcher", L"player"}) if (!_wcsicmp(n, v)) { wchar_t* f = wcsrchr(e, L'\\'); swprintf_s(k, L"%s %s", f ? f + 1 : e, n); return k; }
    wcscpy_s(k, n); return k;
}
inline GuvrShared* OpenShared() { HANDLE h = OpenFileMappingW(FILE_MAP_ALL_ACCESS, FALSE, GUVR_SHM); return h ? (GuvrShared*)MapViewOfFile(h, FILE_MAP_ALL_ACCESS, 0, 0, sizeof(GuvrShared)) : nullptr; }   // handle stays open on purpose
