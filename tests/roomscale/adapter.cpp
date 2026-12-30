// Exercise the production bridge with a scripted icall and Mono invocation.
// No Unity process, runtime DLL, or headset is involved.
#include <cassert>
#include <cstdio>
#include <thread>
#include "../../third_party/minhook/include/MinHook.h"
#define API
static DWORD g_mainId = GetCurrentThreadId();
static int token = 42;
static bool tracked = true, fresh = true;
static int guvr_room_tracking(int slot) { return tracked && slot == token; }
namespace room { static bool Current(int slot) { return fresh && slot == token; } }
#include "../../src/core/roomscale.h"

struct Motor {
    int calls = 0, flags = 0;
    bool grounded = false, blocked = false;
    room::Delta last{};
};
static Motor player, npc;
static int before, after, cancelled;
static bool fail, stop, recurse;
static int method, callback, owner;
static void* Domain() { return &owner; }

static int GameMove(void* self, room::Delta* motion) {
    auto& motor = *(Motor*)self;
    ++motor.calls;
    motor.last = *motion;
    motor.grounded = motion->y < 0;
    motor.flags = (motor.grounded ? 4 : 0) | (motor.blocked ? 1 : 0);
    if (stop) guvr_room_stop();
    if (recurse) {
        recurse = false;
        room::Delta other{7, 0, 1};
        room::MoveInjected(&npc, &other);
        assert(npc.last.x == 7);
    }
    return motor.flags;
}

static void* Managed(void* cb, void* instance, void** args, void** error) {
    assert(cb == &callback && !instance);
    if (args[0] != &player) return nullptr;
    int& phase = *(int*)args[2];
    if (phase == 0) {
        ++before;
        ((room::Delta*)args[1])->x += .125f;
        if (fail) *error = &fail;
        phase = 1;
    } else if (phase == 2) {
        ++after;
        assert(*(int*)args[3] == player.flags);
        *(int*)args[3] = 0; // the game must still get its own result
    } else {
        assert(phase == -1);
        ++cancelled;
    }
    return nullptr;
}

static void Arm() { assert(guvr_room_arm(token, &method, &callback)); }

static void Call(bool combined) {
    int calls = player.calls;
    room::Delta game{.25f, -.125f, 2};
    int result = room::MoveInjected(&player, &game);
    assert(result == (player.blocked ? 5 : 4) && player.flags == result && player.grounded);
    assert(player.calls == calls + 1 && game.x == .25f);
    assert(player.last.x == (combined ? .375f : .25f) && player.last.y == game.y && player.last.z == game.z);
}

int main() {
    assert(!guvr_room_arm(token, &method, &callback)); // no Mono host
    room::target = &method;
    room::original = GameMove;
    room::domain = Domain;
    room::invoke = Managed;

    tracked = false;
    assert(!guvr_room_arm(token, &method, &callback));
    tracked = true;
    assert(!guvr_room_arm(token, &owner, &callback));
    Call(false);
    Arm();
    std::thread worker([] { Call(false); });
    worker.join();
    room::Delta other{1, 2, 3};
    room::MoveInjected(&npc, &other);
    assert(npc.calls == 1 && npc.last.x == 1 && !npc.grounded);
    Call(true);
    Call(false);
    assert(before == 1 && after == 1);
    player.blocked = true;
    Arm();
    Call(true);
    assert(before == 2 && after == 2);
    Arm();
    guvr_room_stop();
    Call(false);
    Arm();
    ++token;
    Call(false);
    Arm();
    fresh = false;
    Call(false);
    fresh = true;
    Call(false);
    Arm();
    room::pending.owner = &method;
    Call(false);
    assert(before == 2 && after == 2);
    Arm();
    fail = true;
    Call(false);
    fail = false;
    Call(false);
    assert(before == 3 && after == 2);
    Arm();
    stop = true;
    Call(true);
    stop = false;
    Call(false);
    assert(before == 4 && after == 2);
    Arm();
    recurse = true;
    Call(true);
    assert(cancelled == 1 && after == 2);
    Arm();
    Call(true);
    assert(before == 6 && after == 3);
    puts("Roomscale adapter passed.");
}
