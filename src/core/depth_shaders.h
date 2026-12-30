#pragma once
#include "spacewarp.h"

namespace depth {
// Same source coordinates as the full-screen color pass, without filtering
// across silhouettes. The single Y flip is explicit and relies on 1:1 extents.
constexpr char shader[] =
    "Texture2D<float> z : register(t0);"
    "float main(float4 p:SV_Position):SV_Depth {"
    " uint w,h; z.GetDimensions(w,h);"
    " return z.Load(int3(uint(p.x),h-1-uint(p.y),0)); }";

// OpenXR motion = CurrNDC.xyz - PrevNDC.xyz. D3D depth already is NDC Z.
// Source textures are bottom-up like the color blit. All history and XR
// targets are top-down. Camera space is right-handed, forward along -Z.
constexpr char flowShader[] = R"(
cbuffer Params : register(b0) {
    float4 rotation;
    float3 translation; float reversed;
    float4 bounds; // left, up, width, down-up
    float2 extent; float2 clipRange; // near, far (metres)
};
Texture2D<float4> current : register(t0);
Texture2D<float4> prior : register(t1);

float4 packEye(float4 p:SV_Position):SV_Target {
    uint w,h;
    current.GetDimensions(w,h);
    uint2 src = min(uint2(p.xy / extent * float2(w,h)), uint2(w-1,h-1));
    src.y = h - 1 - src.y;
    return float4(current.Load(int3(src,0)).rgb, prior.Load(int3(src,0)).r);
}
float warpDepth(float4 p:SV_Position):SV_Depth {
    return current.Load(int3(p.xy,0)).a;
}
// Use the distance from far depth to avoid cancellation at reversed-Z infinity.
float reciprocalMetres(float z) {
    return lerp(1/clipRange.y, 1/clipRange.x, reversed ? z : 1-z);
}
float score(int2 pos, int2 old, float invExpected) {
    if (any(old < 1) || any(old >= int2(extent)-1)) return 100;
    float4 c = current.Load(int3(pos,0));
    float4 h = prior.Load(int3(old,0));
    float3 error = abs(c.rgb-h.rgb) * 4;
    [unroll] for(int i=0; i<4; i++) {
        int2 d = int2(i==0 ? 1 : i==1 ? -1 : 0, i==2 ? 1 : i==3 ? -1 : 0);
        error += abs(current.Load(int3(pos+d,0)).rgb - prior.Load(int3(old+d,0)).rgb);
    }
    return dot(error, float3(.3,.5,.2))/8 + .08 * min(2,abs(reciprocalMetres(h.a)/invExpected-1));
}
float4 flow(float4 p:SV_Position):SV_Target {
    int2 pos = int2(p.xy);
    float z = current.Load(int3(pos,0)).a;
    float distanceNow = 1/reciprocalMetres(z);
    float2 uv = p.xy/extent;
    float3 pointNow = float3(bounds.xy+uv*bounds.zw, -1)*distanceNow;
    float3 q = 2*cross(rotation.xyz,pointNow);
    float3 old = pointNow + rotation.w*q + cross(rotation.xyz,q) + translation;
    float inv = 1/max(clipRange.x,-old.z);
    float2 oldUV = (old.xy*inv-bounds.xy)/bounds.zw;
    float fromFar = (inv-1/clipRange.y)/(1/clipRange.x-1/clipRange.y);
    float oldZ = reversed ? fromFar : 1-fromFar;

    // Predict a static surface analytically. Where it disagrees with the
    // previous image, search a small patch for independent object motion.
    // Keep subpixel camera motion when a match is ambiguous or occluded.
    int2 best = int2(floor(oldUV * extent));
    if (all(pos >= 1) && all(pos < int2(extent)-1) && all(oldUV >= 0) && all(oldUV < 1)) {
        float cost = score(pos,best,inv);
        if (cost > .002) {
            float initial = cost;
            [loop] for(int stepSize=4; stepSize>=1; stepSize>>=1) {
                [unroll] for(int axis=0; axis<2; axis++) {
                    int2 origin = best;
                    int2 d = axis==0 ? int2(stepSize,0) : int2(0,stepSize);
                    [unroll] for(int side=-1; side<=1; side+=2) {
                        int2 test = origin + side*d;
                        float value = score(pos,test,inv);
                        if (value < cost) { cost = value; best = test; }
                    }
                }
            }
            float matchZ = prior.Load(int3(best,0)).a;
            float ratio = reciprocalMetres(matchZ)/inv;
            if (cost < .065 && ratio > .6 && ratio < 1.6) {
                if (cost + .01 < initial && cost < .7*initial) {
                    oldUV = (float2(best)+.5)/extent;
                    oldZ = matchZ;
                } else if (cost == initial && abs(ratio-1) > .025 && cost < .03) {
                    oldZ = matchZ; // a surface approaching along the ray
                }
            }
        }
    }
    return float4(clamp((uv-oldUV)*float2(2,-2),-2,2), z-oldZ, 0);
}
)";

struct FlowParams {
    XrQuaternionf rotation;
    XrVector3f translation;
    float reversed;
    float left, up, width, height, w, h, nearZ, farZ;
};
static_assert(sizeof(FlowParams) == 64);

inline FlowParams Constants(const Eye& e, int i, const SpaceWarp& warp, const Motion& motion) {
    const XrPosef delta = motion.discontinuity ? XrPosef{{0,0,0,1},{}} : Difference(warp.eyeWorld[i], motion.eye[i].world);
    return {delta.orientation, delta.position, float(e.reversed),
        e.left,e.up,e.right-e.left,e.down-e.up,float(warp.width),float(warp.height),
        e.nearZ*e.metresPerUnit,e.farZ*e.metresPerUnit};
}
} // namespace depth
