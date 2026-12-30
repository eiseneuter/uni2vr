// Test-only end of the managed ABI. These are opaque sentinels, never COM pointers.
#include "../../src/core/depth.h"
#define API extern "C" __declspec(dllexport)
static int captures, poses;
static bool warp;
API void guvr_space_warp_enable() { warp = true; }
API void guvr_space_warp_pose(int token, int eye, int camera, const XrPosef* pose) {
    if (token != 267 || eye != 1 || camera != 123 || pose->orientation.y != -.6f || pose->orientation.w != .8f ||
        pose->position.x != 1 || pose->position.y != 2 || pose->position.z != -3) poses = -100;
    ++poses;
}
API int test_poses() { return poses; }
API void guvr_depth_enable() { captures = 0; }
API int guvr_depth_ticket(int token, depth::Id* id, int recentered) {
    *id = {9, 11};
    return token == 267 && !recentered ? (warp ? 2 : 1) : 0;
}
API void guvr_depth_eye(int token, const depth::Eye* e) {
    if (token != 267 || e->size != sizeof(*e) || e->version != 1 || !depth::Same(e->id, {9, 11}) ||
        e->eye != 1 || e->width != 64 || e->height != 48 || e->reversed != 1 ||
        e->nearZ != .25f || e->farZ != 200 || e->metresPerUnit != .5f ||
        e->left != -1 || e->right != 1 || e->up != 1 || e->down != -1 ||
        e->color != 12 || e->resource != 22) captures = -100;
    ++captures;
}
API int test_captures() { return captures; }
