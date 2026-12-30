#pragma once

// Win32 signatures from Unity 2019.4 and 6000.0 IL2CPP output. The managed
// adapter validates every static void signature and the Unity version first.
// MethodInfo starts with methodPointer in both versions. Never use x64 FAny.
namespace frames32 {
    struct Method { void* code; };
    using Step = void (__cdecl*)(void*, intptr_t, const Method*);
    using Event = void (__cdecl*)(const Method*);
    using Camera = void (__cdecl*)(void*, const Method*);
    static Step next;
    static Event canvas, force, quit;
    static Camera cull, render;
    static void* targets[6];
    static void* enumerator;
    static Moment finish, layout, leave;
    static OfCamera camera;
    static DWORD owner;
    static int depth, forced;
    static bool begun, drawing, active, closing;

    // Only the Unity thread may enter the CLR. Worker calls go straight to
    // their originals, including during shutdown. Leave the disabled native
    // trampolines resident for any worker already executing one.
    static bool OnMain() { return owner == GetCurrentThreadId() && active; }
    static void Stop() {
        active = false;
        for (void* p : targets) if (p) MH_DisableHook(p);
        enumerator = nullptr;
        finish = layout = leave = nullptr;
        camera = nullptr;
    }
    static void Drain() {
        if (depth || !closing) return;
        Moment notify = leave;
        closing = false;
        Stop();
        notify();
    }
    struct Entry {
        Entry() { ++depth; }
        ~Entry() { --depth; Drain(); }
    };
    static void __cdecl Move(void* it, intptr_t output, const Method* method) {
        if (!OnMain() || it != enumerator || !output) return next(it, output, method);
        Entry hold;
        auto result = reinterpret_cast<uint8_t*>(output);
        if (!begun) {
            next(it, output, method);
            begun = *result != 0;
            return;
        }
        if (!drawing) {
            drawing = true;
            finish();
            drawing = false;
        }
        *result = active ? 1 : 0;
    }
    static void __cdecl Canvas(const Method* method) {
        canvas(method);
        if (OnMain() && !drawing && !forced) { Entry hold; layout(); }
    }
    static void __cdecl Force(const Method* method) {
        if (!OnMain()) return force(method);
        struct Scope { Scope() { ++forced; } ~Scope() { --forced; } } scope;
        force(method);
    }
    static void __cdecl Cull(void* c, const Method* method) {
        cull(c, method);
        if (OnMain() && c) { Entry hold; camera(c, 0); }
    }
    static void __cdecl Render(void* c, const Method* method) {
        render(c, method);
        if (OnMain() && c) { Entry hold; camera(c, 1); }
    }
    static void __cdecl Quit(const Method* method) {
        if (OnMain()) { active = false; closing = true; Drain(); }
        quit(method);
    }
}

API int __cdecl guvr_il2cpp_hooks32(const frames32::Method** methods, void* it,
        Moment end, Moment canvases, OfCamera cam, Moment onQuit) {
    using namespace frames32;
    if (owner || !methods || !it || !end || !canvases || !cam || !onQuit) return 0;
    HMODULE module = GetModuleHandleW(L"GameAssembly.dll");
    if (!module) return 0;
    for (int i = 0; i < 6; ++i) {
        MEMORY_BASIC_INFORMATION info{};
        if (!methods[i] || !VirtualQuery(methods[i]->code, &info, sizeof info) ||
            info.AllocationBase != module || info.State != MEM_COMMIT ||
            !(info.Protect & (PAGE_EXECUTE_READ | PAGE_EXECUTE | PAGE_EXECUTE_READWRITE | PAGE_EXECUTE_WRITECOPY)) ||
            (info.Protect & PAGE_GUARD)) return 0;
        for (int j = 0; j < i; ++j) if (methods[i]->code == methods[j]->code) return 0;
    }
    MH_STATUS s = MH_Initialize();
    if (s != MH_OK && s != MH_ERROR_ALREADY_INITIALIZED) return 0;
    void* detours[] = { (void*)Move, (void*)Canvas, (void*)Force, (void*)Cull, (void*)Render, (void*)Quit };
    void** originals[] = { (void**)&next, (void**)&canvas, (void**)&force, (void**)&cull, (void**)&render, (void**)&quit };
    owner = GetCurrentThreadId();
    for (int i = 0; i < 6; ++i) {
        void* code = methods[i]->code;
        if (MH_CreateHook(code, detours[i], originals[i]) != MH_OK) { Stop(); return 0; }
        targets[i] = code;
    }
    for (void* code : targets) if (MH_EnableHook(code) != MH_OK) { Stop(); return 0; }
    enumerator = it;
    finish = end; layout = canvases; camera = cam; leave = onQuit;
    active = true;
    return 1;
}

// StartCoroutine must synchronously advance our enumerator to its first wait.
API int __cdecl guvr_il2cpp_started32() { return frames32::OnMain() && frames32::begun; }
API void __cdecl guvr_il2cpp_abort32() {
    if (frames32::OnMain() && !frames32::depth) frames32::Stop();
}
