#pragma once

// Mono on Windows x64, non-moving GC only. The managed side first verifies
// instance CollisionFlags Move_Injected(ref Vector3) on CharacterController.
// Resolve that exact MonoMethod, never a JIT entry point or a name-only icall.
namespace room {
using Ptr = void*;
struct Delta { float x, y, z; };
using Move = int (*)(Ptr, Delta*);
using Invoke = Ptr (*)(Ptr, Ptr, Ptr*, Ptr*);

static Move original;
static Ptr (*domain)();
static Invoke invoke;
static Ptr target;

struct Request {
    Ptr callback, owner;
    int token;
};
static thread_local Request pending{};
static thread_local bool inside, nested, cancelled;

static int MoveInjected(Ptr self, Delta* motion) {
    if (inside) { nested = true; return original(self, motion); }
    Request step = pending;
    if (!step.callback || !self || !motion) return original(self, motion);
    if (!Current(step.token) || domain() != step.owner) {
        pending = {};
        return original(self, motion);
    }

    // Invoke with a copy. A declined or failed callback cannot corrupt the
    // original argument. Other controllers leave the one-shot request armed.
    Delta combined = *motion;
    int phase = 0, flags = 0;
    Ptr error = nullptr;
    Ptr args[] = {self, &combined, &phase, &flags};
    inside = true;
    nested = cancelled = false;
    invoke(step.callback, nullptr, args, &error);
    if (error || nested || phase != 1 || pending.callback != step.callback || !Current(step.token)) {
        if (error || nested || phase == 1) pending = {};
        inside = false;
        return original(self, motion);
    }

    pending = {};
    const int result = original(self, &combined);
    if (!cancelled && domain() == step.owner) {
        phase = nested || !Current(step.token) ? -1 : 2;
        flags = result;
        invoke(step.callback, nullptr, args, &error);
    }
    inside = false;
    return result;
}

static bool Install(Ptr method) {
#if defined(_M_X64)
    HMODULE mono = GetModuleHandleW(L"mono-2.0-bdwgc.dll");
    if (!method || !mono || GetModuleHandleW(L"GameAssembly.dll")) return false;
    auto lookup = (Ptr (*)(Ptr))GetProcAddress(mono, "mono_lookup_internal_call");
    domain = (Ptr (*)())GetProcAddress(mono, "mono_domain_get");
    invoke = (Invoke)GetProcAddress(mono, "mono_runtime_invoke");
    if (!lookup || !domain || !invoke || !domain()) return false;
    Ptr icall = lookup(method);
    if (!icall || MH_CreateHook(icall, (Ptr)MoveInjected, (Ptr*)&original) != MH_OK) return false;
    if (MH_EnableHook(icall) != MH_OK) {
        MH_RemoveHook(icall);
        return false;
    }
    target = method;
    return true;
#else
    return false;
#endif
}
}

// Like the other Unity hooks, the trampoline lives with the process. Only
// the game thread ever holds a callback and only for one prediction.
API int guvr_room_arm(int token, void* method, void* callback) {
    if (!callback || GetCurrentThreadId() != g_mainId || !guvr_room_tracking(token)) return 0;
    if (!room::target && !room::Install(method)) return 0;
    if (method != room::target) return 0;
    room::pending = {callback, room::domain(), token};
    return 1;
}
API void guvr_room_stop() { room::pending = {}; room::cancelled = true; }
