// inject.exe <pid> <dll>: loads a DLL into a running process of the same bitness. Exit code 0 = ok.
#include <windows.h>
#include <stdlib.h>
int wmain(int c, wchar_t** v) {
    if (c < 3) return 1;
    HANDLE p = OpenProcess(PROCESS_CREATE_THREAD | PROCESS_QUERY_INFORMATION | PROCESS_VM_OPERATION | PROCESS_VM_WRITE | PROCESS_VM_READ, FALSE, _wtoi(v[1])); if (!p) return 2;
    BOOL a = FALSE, b = FALSE; IsWow64Process(p, &a); IsWow64Process(GetCurrentProcess(), &b); if (a != b) return 3;
    SIZE_T n = (wcslen(v[2]) + 1) * 2; void* m = VirtualAllocEx(p, nullptr, n, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE); if (!m || !WriteProcessMemory(p, m, v[2], n, nullptr)) return 4;
    HANDLE t = CreateRemoteThread(p, nullptr, 0, (LPTHREAD_START_ROUTINE)GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "LoadLibraryW"), m, 0, nullptr); if (!t) return 5;
    if (WaitForSingleObject(t, 15000) != WAIT_OBJECT_0) return 6;
    DWORD r = 0; GetExitCodeThread(t, &r); VirtualFreeEx(p, m, 0, MEM_RELEASE); return r ? 0 : 7;
}
